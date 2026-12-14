namespace FFMP;

using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommandLine;

class FFMP
{
    private const int ExitSuccess = 0;
    private const int ExitError = 1;
    private const int ExitCancelled = 130;

    private enum FileResult
    {
        Success,
        Skipped,
        Failed,
        Cancelled
    }

    // Running ffmpeg processes. We keep the Process objects (not just PIDs) so that a
    // PID that has been reused by the OS after ffmpeg exited can never be killed by mistake.
    private static readonly ConcurrentDictionary<int, Process> RunningProcesses = new();
    private static readonly CancellationTokenSource Cancellation = new();

    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

    static int Main(string[] args)
    {
        try
        {
            Console.WriteLine("Starting application...");

            var appArgs = args.TakeWhile(arg => arg != "--").ToArray();
            var ffmpegArgs = args.SkipWhile(arg => arg != "--").Skip(1).ToArray();

            if (!appArgs.Any())
            {
                Console.WriteLine("Error: No arguments provided. Use --help to see all available options.");
                return ExitError;
            }

            Console.CancelKeyPress += (sender, e) =>
            {
                // Don't terminate immediately: kill ffmpeg, let the workers clean up partial
                // output files and then exit normally.
                e.Cancel = true;
                if (Cancellation.IsCancellationRequested)
                {
                    return;
                }

                Console.WriteLine("Terminating processes...");
                Cancellation.Cancel();
                KillRunningProcesses();
            };

            return Parser.Default.ParseArguments<Options>(appArgs)
                .MapResult(
                    options =>
                    {
                        if (!ValidateOptions(options) || !IsFfmpegAvailable())
                        {
                            return ExitError;
                        }

                        return Run(options, ffmpegArgs).GetAwaiter().GetResult();
                    },
                    errors =>
                    {
                        if (errors.Any(error => error is HelpRequestedError || error is VersionRequestedError))
                        {
                            return ExitSuccess;
                        }

                        Console.WriteLine("Error: Invalid arguments provided.");
                        return ExitError;
                    });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            return ExitError;
        }
    }

    private static void KillRunningProcesses()
    {
        foreach (var process in RunningProcesses.Values)
        {
            try
            {
                if (!process.HasExited)
                {
                    var id = process.Id;
                    process.Kill(entireProcessTree: true);
                    Console.WriteLine($"Terminated FFmpeg process with ID {id}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error terminating FFmpeg process: {ex.Message}");
            }
        }
    }

    static async Task<int> Run(Options options, string[] ffmpegArgs)
    {
        var inputFiles = GetInputFiles(options);

        if (!inputFiles.Any())
        {
            Console.WriteLine("No input files found.");
            return ExitSuccess;
        }

        var jobs = PlanJobs(inputFiles, options.OutputPattern, out var skippedDuringPlanning);

        Console.WriteLine($"Found {jobs.Count} files to process:");
        foreach (var job in jobs)
        {
            Console.WriteLine(job.Input);
        }

        if (!jobs.Any())
        {
            return skippedDuringPlanning > 0 ? ExitError : ExitSuccess;
        }

        var progress = new ProgressBar(jobs.Count);
        var results = new ConcurrentBag<FileResult>();
        var tasks = new List<Task>();
        using var semaphore = new SemaphoreSlim(options.ThreadCount);

        foreach (var job in jobs)
        {
            try
            {
                await semaphore.WaitAsync(Cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            tasks.Add(Task.Run(async () =>
            {
                var result = FileResult.Failed;
                try
                {
                    Console.WriteLine($"Processing file: {job.Input}");
                    result = await ProcessFile(job.Input, job.Output, options, ffmpegArgs);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing file {job.Input}: {ex.Message}");
                }
                finally
                {
                    results.Add(result);
                    if (result != FileResult.Cancelled)
                    {
                        progress.Increment();
                    }

                    semaphore.Release();
                }
            }));
        }

        await Task.WhenAll(tasks);
        progress.Dispose();

        var succeeded = results.Count(r => r == FileResult.Success);
        var skipped = results.Count(r => r == FileResult.Skipped) + skippedDuringPlanning;
        var failed = results.Count(r => r == FileResult.Failed);

        if (Cancellation.IsCancellationRequested)
        {
            Console.WriteLine($"Processing cancelled. Succeeded: {succeeded}, skipped: {skipped}, failed: {failed}.");
            return ExitCancelled;
        }

        Console.WriteLine($"Processing complete. Succeeded: {succeeded}, skipped: {skipped}, failed: {failed}.");
        return failed > 0 || skippedDuringPlanning > 0 ? ExitError : ExitSuccess;
    }

    private sealed record Job(string Input, string Output);

    /// <summary>
    /// Maps every input to its output path and drops jobs that can't be processed safely:
    /// outputs that would overwrite their own input, and several inputs writing to the same output.
    /// </summary>
    private static List<Job> PlanJobs(IEnumerable<string> inputFiles, string pattern, out int skipped)
    {
        var jobs = new List<Job>();
        var usedOutputs = new Dictionary<string, string>(PathComparer);
        skipped = 0;

        foreach (var input in inputFiles)
        {
            var output = Path.GetFullPath(GenerateOutputFilePath(input, pattern));

            if (PathComparer.Equals(input, output))
            {
                Console.WriteLine($"Error: Output path for {input} is the input file itself. Skipping (check --output-pattern).");
                skipped++;
                continue;
            }

            if (usedOutputs.TryGetValue(output, out var otherInput))
            {
                Console.WriteLine($"Error: {input} and {otherInput} would both be written to {output}. Skipping {input}.");
                skipped++;
                continue;
            }

            usedOutputs[output] = input;
            jobs.Add(new Job(input, output));
        }

        return jobs;
    }

    static List<string> GetInputFiles(Options options)
    {
        IEnumerable<string> files = Enumerable.Empty<string>();

        try
        {
            if (!string.IsNullOrEmpty(options.InputDirectory))
            {
                var excludedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    // Non-Media file filter
                    ".txt",
                    ".doc",
                    ".docx",
                    ".xls",
                    ".xlsx",
                    ".csv",
                    ".json",
                    ".xml",
                    ".html",
                    ".htm",
                    ".exe",
                    ".dll",
                    ".bat",
                    ".cmd",
                    ".zip",
                    ".rar",
                    ".7z",
                    ".tar",
                    ".gz",
                    ".iso",
                    ".bin",
                    ".log",
                    ".ini",
                    ".cfg",
                    ".tmp"
                };

                files = Directory
                    .EnumerateFiles(Path.GetFullPath(options.InputDirectory), "*", SearchOption.AllDirectories)
                    .Where(file => !excludedExtensions.Contains(Path.GetExtension(file)))
                    .ToList();
            }
            else if (!string.IsNullOrEmpty(options.InputFile))
            {
                var listed = new List<string>();
                foreach (var rawLine in File.ReadLines(Path.GetFullPath(options.InputFile)))
                {
                    // Ignore blank lines and strip quotes (e.g. from Windows' "Copy as path")
                    var line = rawLine.Trim().Trim('"').Trim();
                    if (line.Length == 0)
                    {
                        continue;
                    }

                    var fullPath = Path.GetFullPath(line);
                    if (!File.Exists(fullPath))
                    {
                        Console.WriteLine($"Warning: Listed file '{line}' does not exist. Skipping.");
                        continue;
                    }

                    listed.Add(fullPath);
                }

                files = listed;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error reading input files: {ex.Message}");
        }

        return files.Distinct(PathComparer).ToList();
    }

    static async Task<FileResult> ProcessFile(string inputFile, string outputFile, Options options, string[] ffmpegArgs)
    {
        var token = Cancellation.Token;
        if (token.IsCancellationRequested)
        {
            return FileResult.Cancelled;
        }

        var outputDirectory = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var outputExisted = File.Exists(outputFile);
        if (outputExisted && !options.Overwrite)
        {
            Console.WriteLine($"Skipping {inputFile}, output already exists.");
            return FileResult.Skipped;
        }

        var previousWriteTime = outputExisted ? File.GetLastWriteTimeUtc(outputFile) : default;

        var startInfo = new ProcessStartInfo
        {
            FileName = "ffmpeg",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // ffmpeg syntax: [global options] -i input [output options] output
        // Output options (codec, preset, extra args) must come BEFORE the output file,
        // otherwise ffmpeg ignores them as "trailing options".
        var arguments = startInfo.ArgumentList;
        arguments.Add("-hide_banner");
        arguments.Add("-loglevel");
        arguments.Add(options.Verbose ? "verbose" : "error");
        arguments.Add("-nostdin"); // parallel ffmpeg processes must not compete for console input
        arguments.Add(options.Overwrite ? "-y" : "-n");

        arguments.Add("-i");
        arguments.Add(inputFile);

        if (!string.IsNullOrWhiteSpace(options.Codec))
        {
            arguments.Add("-c:v");
            arguments.Add(options.Codec);
        }

        if (!string.IsNullOrWhiteSpace(options.Preset))
        {
            arguments.Add("-preset");
            arguments.Add(options.Preset);
        }

        foreach (var arg in ffmpegArgs)
        {
            arguments.Add(arg);
        }

        arguments.Add(outputFile);

        using var process = new Process { StartInfo = startInfo };
        var succeeded = false;
        int? processId = null;

        try
        {
            process.Start();
            processId = process.Id;
            RunningProcesses[processId.Value] = process;

            // Ctrl+C may have arrived between the check above and registering the process
            if (token.IsCancellationRequested && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            var stdoutTask = PumpStream(process.StandardOutput, options.Verbose);
            var stderrTask = PumpStream(process.StandardError, options.Verbose);

            await process.WaitForExitAsync();
            await Task.WhenAll(stdoutTask, stderrTask);

            if (token.IsCancellationRequested)
            {
                return FileResult.Cancelled;
            }

            if (process.ExitCode != 0)
            {
                var stderr = (await stderrTask).Trim();
                if (!options.Verbose && stderr.Length > 0)
                {
                    Console.WriteLine(stderr);
                }

                Console.WriteLine($"FFmpeg process exited with code {process.ExitCode} for file: {inputFile}");
                return FileResult.Failed;
            }

            succeeded = true;
            Console.WriteLine($"FFmpeg process completed successfully for file: {inputFile}");

            if (options.DeleteSource)
            {
                DeleteSourceFile(inputFile, outputFile);
            }

            return FileResult.Success;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error executing FFmpeg for file {inputFile}: {ex.Message}");
            return token.IsCancellationRequested ? FileResult.Cancelled : FileResult.Failed;
        }
        finally
        {
            if (processId.HasValue)
            {
                RunningProcesses.TryRemove(processId.Value, out _);
            }

            if (!succeeded)
            {
                RemovePartialOutput(outputFile, outputExisted, previousWriteTime);
            }
        }
    }

    /// <summary>
    /// Reads a redirected stream to the end (so ffmpeg never blocks on a full pipe),
    /// echoing it live in verbose mode. Returns the collected text.
    /// </summary>
    private static async Task<string> PumpStream(StreamReader reader, bool echo)
    {
        var buffer = new System.Text.StringBuilder();
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            buffer.AppendLine(line);
            if (echo)
            {
                Console.WriteLine(line);
            }
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Removes an incomplete output file after a failed or cancelled run, so that the next
    /// run doesn't skip it as "already exists". An output that existed before and was not
    /// touched by ffmpeg (e.g. ffmpeg failed before opening it) is kept.
    /// </summary>
    private static void RemovePartialOutput(string outputFile, bool outputExisted, DateTime previousWriteTime)
    {
        try
        {
            if (!File.Exists(outputFile))
            {
                return;
            }

            if (outputExisted && File.GetLastWriteTimeUtc(outputFile) == previousWriteTime)
            {
                return;
            }

            File.Delete(outputFile);
            Console.WriteLine($"Removed incomplete output file: {outputFile}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not remove incomplete output file {outputFile}: {ex.Message}");
        }
    }

    private static void DeleteSourceFile(string inputFile, string outputFile)
    {
        try
        {
            var output = new FileInfo(outputFile);
            if (!output.Exists || output.Length == 0)
            {
                Console.WriteLine($"Not deleting {inputFile}: output file is missing or empty.");
                return;
            }

            File.Delete(inputFile);
            Console.WriteLine($"Deleted source file: {inputFile}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not delete source file {inputFile}: {ex.Message}");
        }
    }

    static string GenerateOutputFilePath(string inputFile, string pattern)
    {
        var directory = Path.GetDirectoryName(inputFile) ?? string.Empty;
        var fileName = Path.GetFileNameWithoutExtension(inputFile);
        var extension = Path.GetExtension(inputFile);

        var outputPath = pattern.Replace("{{dir}}", directory)
            .Replace("{{name}}", fileName)
            .Replace("{{ext}}", extension);

        // Ensure the output path has a directory; default to input file's directory
        if (string.IsNullOrWhiteSpace(Path.GetDirectoryName(outputPath)))
        {
            outputPath = Path.Combine(directory, outputPath);
        }

        return outputPath;
    }

    private static bool IsFfmpegAvailable()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "ffmpeg",
                ArgumentList = { "-version" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (process == null)
            {
                throw new Win32Exception();
            }

            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return true;
        }
        catch (Exception)
        {
            Console.WriteLine("Error: FFmpeg was not found. FFMP does not include FFmpeg; please install it " +
                              "(https://ffmpeg.org/download.html) and make sure 'ffmpeg' is on your PATH.");
            return false;
        }
    }

    private static bool ValidateOptions(Options options)
    {
        bool isValid = true;

        if (!options.Convert && string.IsNullOrWhiteSpace(options.Codec))
        {
            Console.WriteLine("Error: The 'codec' argument is required (unless '--convert' is used).");
            isValid = false;
        }

        if (string.IsNullOrWhiteSpace(options.OutputPattern))
        {
            Console.WriteLine(options.Convert
                ? "Error: The 'output-pattern' argument is required when using '--convert'."
                : "Error: The 'output-pattern' argument is required.");
            isValid = false;
        }

        if (options.ThreadCount < 1)
        {
            Console.WriteLine("Error: The 'threads' argument must be at least 1.");
            isValid = false;
        }

        var hasDirectory = !string.IsNullOrWhiteSpace(options.InputDirectory);
        var hasFile = !string.IsNullOrWhiteSpace(options.InputFile);

        if (!hasDirectory && !hasFile)
        {
            Console.WriteLine("Error: Either 'directory' or 'file' argument must be provided for input.");
            isValid = false;
        }

        if (hasDirectory && hasFile)
        {
            Console.WriteLine("Error: Use either 'directory' or 'file' for input, not both.");
            isValid = false;
        }

        if (hasFile && !File.Exists(options.InputFile))
        {
            Console.WriteLine($"Error: Specified input file '{options.InputFile}' does not exist.");
            isValid = false;
        }

        if (hasDirectory && !Directory.Exists(options.InputDirectory))
        {
            Console.WriteLine($"Error: Specified input directory '{options.InputDirectory}' does not exist.");
            isValid = false;
        }

        return isValid;
    }
}

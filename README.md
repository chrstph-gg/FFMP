<div align="center">

# FFMP - FFMPEG Multi-Processing

![License](https://img.shields.io/github/license/chrstph-gg/FFMP)
![Issues](https://img.shields.io/github/issues/chrstph-gg/FFMP)
![Forks](https://img.shields.io/github/forks/chrstph-gg/FFMP)
![Stars](https://img.shields.io/github/stars/chrstph-gg/FFMP)
![Last Commit](https://img.shields.io/github/last-commit/chrstph-gg/FFMP)
![GitHub release (latest by date including pre-releases)](https://img.shields.io/github/v/release/chrstph-gg/FFMP?include_prereleases)
![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/chrstph-gg/FFMP/total?label=Total%20Users)

</div>

## 🚀 Overview

A multithreaded C# CLI for digital media processing using FFMPEG. Transcode as many files in parallel as your system can handle.

## 🎯 Features

- Processing Multiple video files at once
- As many concurrent processes as your system can handle

## ℹ️ Requirements
- [FFmpeg](https://ffmpeg.org/download.html) installed and available on your `PATH` (FFMP does **not** ship FFmpeg)
  - Windows: `winget install ffmpeg`
  - macOS: `brew install ffmpeg`
  - Linux: e.g. `sudo apt install ffmpeg`

The release builds are self-contained: they include everything FFMP needs to run, so you do **not** need to install .NET.
Only if you want to build FFMP yourself, you need the [.NET 10 SDK](https://dotnet.microsoft.com/download) (see [Building from Source](#-building-from-source)).

## 🛠️ Installation

1. Go to the [Releases](https://github.com/chrstph-gg/FFMP/releases/latest) page and download the ZIP for your system:

   | System | File |
   |---|---|
   | Windows (x64) | `FFMP-<version>-win.zip` |
   | macOS (Apple Silicon) | `FFMP-<version>-mac-arm64.zip` |
   | macOS (Intel) | `FFMP-<version>-mac-x64.zip` |
   | Linux (x64) | `FFMP-<version>-linux.zip` |

2. Extract the ZIP into a folder of your choice, e.g. `C:\Tools\FFMP` or `~/ffmp`. Keep all files together: `FFMP` depends on the other files in that folder.
3. Open a terminal (Command Prompt / PowerShell on Windows) and check that it works:

   ```bash
   # Windows
   C:\Tools\FFMP\FFMP.exe --version

   # macOS / Linux
   ~/ffmp/FFMP --version
   ```

4. *(Optional)* Add the folder to your `PATH`, so you can simply run `FFMP` from anywhere.

**macOS:** FFMP is not notarized by Apple, so macOS may block it after downloading ("cannot be opened because the developer cannot be verified"). Remove the quarantine flag once:

```bash
xattr -dr com.apple.quarantine ~/ffmp
```

**macOS / Linux:** If you get a "permission denied" error, make the file executable with `chmod +x ~/ffmp/FFMP`.

## 💻 Usage

The examples below call `FFMP`, assuming the folder is on your `PATH`. Otherwise, use the full path to the program, e.g. `C:\Tools\FFMP\FFMP.exe` on Windows or `~/ffmp/FFMP` on macOS/Linux.
Run `FFMP --help` to see all options.

### General Usage

FFMP's usage is almost identical to FFMPEG, consider this simple example:

```bash
FFMP --codec libx265 --preset fast -d "/path/to/input/files" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2
```
Using FFMP for a single file doesn't really make sense. Use this tool if you have a folder of videos you want to process.

You can also use a text-file with paths to video files as an input like this:

```bash
FFMP --codec libx265 --preset fast -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2
```

You can adjust your codec by using any codec that is installed on your system behind the `--codec` parameter. Same goes for the preset in `--preset`.

If you need to pass any other arguments to FFMPEG (like audio codecs, video bitrate, subtitle processing, etc.) you can do it like this:

### Advanced Arguments for FFMPEG

```bash
FFMP --codec libx265 --preset fast -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2 -- -crf 22 -pix_fmt yuv420p10le -c:a libopus -b:a 320k -c:s copy
```
Everything behind the `--` indicator is passed directly to FFMPEG.

### Mass-Converting Files

Introduced in Version 1.3.0, FFMP now features "Mass-Converting" Files. This takes advantage of everything FFMP already offers and enables Mass-Converting files from one format to another.
Not only can you provide directories or txt-files as sources, multiple videos are converted in parallel.

**Converting using a directory**

```bash
FFMP --convert -d "/path/to/videos/directory" --output-pattern "/path/to/output/files/{{name}}_compressed.mkv"
```

**Converting using a txt-file**
```bash
FFMP --convert -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed.mkv"
```

### Other Options

| Option | Description |
|---|---|
| `-t`, `--threads` | Number of files processed in parallel (default: 2, minimum: 1) |
| `--overwrite` | Overwrite output files that already exist (otherwise they are skipped) |
| `--delete` | Delete the source file after it was processed successfully |
| `--verbose` | Show all of FFMPEG's output |

In a txt-file, put one path per line. Empty lines are ignored and surrounding quotes are removed. Relative paths are resolved from the current working directory.

If a file fails or processing is cancelled with `Ctrl+C`, incomplete output files are removed so they aren't skipped on the next run. FFMP exits with code `0` on success, `1` if any file failed, and `130` if it was cancelled.

For more ffmpeg options, visit [ffmpeg's documentation](https://ffmpeg.org/ffmpeg.html).

## 🔨 Building from Source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/chrstph-gg/FFMP.git
cd FFMP

# Run directly
dotnet run -- --help

# Build a self-contained release for your system
# (runtime identifiers: win-x64, osx-x64, osx-arm64, linux-x64)
dotnet publish -c Release -r win-x64 --self-contained true -o publish/win-x64
```

A plain `dotnet build` produces `FFMP.dll` in `bin/`, which you can run with `dotnet path/to/FFMP.dll` (requires the .NET 10 Runtime).

## 🤝 Contributing

Contributions, issues, and feature requests are welcome!  
Feel free to check the [issues page](https://github.com/chrstph-gg/FFMP/issues).

1. Fork the project.
2. Create your feature branch (`git checkout -b feature/AmazingFeature`).
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`).
4. Push to the branch (`git push origin feature/AmazingFeature`).
5. Open a pull request.

## 📜 License

This project is licensed under the MIT License. See the [LICENSE](LICENSE) file for details.

## 📊 Repository Metrics

![Repo Size](https://img.shields.io/github/repo-size/chrstph-gg/FFMP)
![Contributors](https://img.shields.io/github/contributors/chrstph-gg/FFMP)
![Commit Activity](https://img.shields.io/github/commit-activity/m/chrstph-gg/FFMP)

---

### 🌟 Acknowledgments

- [Inspiration for this Project comes from CodeF0x](https://github.com/CodeF0x)
- [FFZAP - The same thing just based on RUST](https://github.com/CodeF0x/ffzap)
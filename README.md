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
- .NET 10.0 Runtime
- [FFmpeg](https://ffmpeg.org/download.html) installed and available on your `PATH` (FFMP does **not** ship FFmpeg)
  - Windows: `winget install ffmpeg`
  - macOS: `brew install ffmpeg`
  - Linux: e.g. `sudo apt install ffmpeg`

## 🛠️ Installation

1. Go to the [Releases](https://github.com/chrstph-gg/FFMP/releases/latest) page and Download the latest Version for your OS
2. Open a Terminal/CMD Window

## 💻 Usage

### General Usage

FFMP's usage is almost identical to FFMPEG, consider this simple example:

```bash
dotnet path/to/FFMP.dll --codec libx265 --preset fast -d "/path/to/input/files" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2
```
Using FFMP for a single file doesn't really make sense. Use this tool if you have a folder of videos you want to process.

You can also use a text-file with paths to video files as an input like this:

```bash
dotnet path/to/FFMP.dll --codec libx265 --preset fast -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2
```

You can adjust your codec by using any codec that is installed on your system behind the `--codec` parameter. Same goes for the preset in `--preset`.

If you need to pass any other arguments to FFMPEG (like audio codecs, video bitrate, subtitle processing, etc.) you can do it like this:

### Advanced Arguments for FFMPEG

```bash
dotnet path/to/FFMP.dll --codec libx265 --preset fast -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed{{ext}}" --threads 2 -- -crf 22 -pix_fmt yuv420p10le -c:a libopus -b:a 320k -c:s copy
```
Everything behind the `--` indicator is passed directly to FFMPEG.

### Mass-Converting Files

Introduced in Version 1.3.0, FFMP now features "Mass-Converting" Files. This takes advantage of everything FFMP already offers and enables Mass-Converting files from one format to another.
Not only can you provide directories or txt-files as sources, multiple videos are converted in parallel.

**Converting using a directory**

```bash
dotnet path/to/FFMP.dll --convert -d "/path/to/videos/directory" --output-pattern "/path/to/output/files/{{name}}_compressed.mkv"
```

**Converting using a txt-file**
```bash
dotnet path/to/FFMP.dll --convert -f "/path/to/videos.txt" --output-pattern "/path/to/output/files/{{name}}_compressed.mkv"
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
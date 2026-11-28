# YT Downloader

A free, open-source Windows app for saving YouTube videos and playlists in a clean, simple interface. Choose video, audio, or combined formats; manage download progress; and customize quality, filenames, and save locations.

## Download and run

1. Open this repository's **Releases** page and download the single `YouTubeDownloader-Setup.exe` installer.
2. Run the installer. It installs the app and adds a Start Menu shortcut; a desktop shortcut is optional.
3. Launch **YT Downloader** from the Start Menu. The interface is a native C# Windows app and does not use a browser, WebView2, or Electron. On first launch, it downloads yt-dlp, FFmpeg, and Deno and shows setup progress.
4. When setup finishes, paste a video or playlist link, choose a format and save location, then select **Download**.

The installer is smaller because it does not bundle the download tools. They are downloaded from their upstream releases into `%LOCALAPPDATA%\YTDownloader\bin`; the app can retry setup if a download fails. Internet is required during first launch to set up the download tools, and to access YouTube and update yt-dlp. The app is installed under `%LOCALAPPDATA%\Programs\YTDownloader`; settings and logs are stored in `%LOCALAPPDATA%\YTDownloader`. Downloads go to your `Downloads\YouTube` folder by default.

## Features

- Video, audio-only, and combined formats
- Playlist downloads with optional filename numbering
- Link analysis shows progress, can be cancelled, and stops after 20 seconds for videos or 60 seconds for playlists
- Quality and output format choices, including MP3 audio conversion
- Download queue, progress, retry, cancel, and file actions
- Configurable save folder, filename template, temporary folder, and concurrency
- Dark, light, and Windows system themes with rounded controls
- Local logs and tool version details

## Build the Windows installer

Requirements: Windows, Python 3.12 or newer, the Windows .NET Framework C# compiler, Inno Setup 6, and an internet connection for build dependencies. Install Inno Setup with:

```powershell
winget install --id JRSoftware.InnoSetup
```

Then run the build script in PowerShell. It compiles the native C# desktop interface, packages the Python download backend, and produces one installer. The app downloads its media tools on first launch:

```powershell
.\scripts\build_windows.ps1
```

The single distributable is `dist\YouTubeDownloader-Setup.exe`. To compile just the native interface, run:

```powershell
.\scripts\build_desktop.ps1
```

The full installer build packages the Python backend alongside the C# interface. Neither requires WebView2 or Electron at runtime.

Run the focused tests with:

```powershell
$env:PYTHONPATH = "src"
python -m unittest discover -s tests
```

## Publish a GitHub release

Push a version tag such as `v1.0.0`. GitHub Actions runs the tests, builds the installer, and attaches `YouTubeDownloader-Setup.exe` to a GitHub Release automatically. The workflow needs no manually configured publishing secret.

## Publish the website with GitHub Pages

The repository root contains the YT Downloader product website in `index.html`, `styles.css`, and `valley.js`. The Download buttons link to the latest GitHub Release. The animated background reduces its workload on lower-power devices and pauses while the page is hidden. To publish the site:

1. Push the project to a GitHub repository.
2. Open **Settings → Pages** for that repository.
3. Under **Build and deployment**, choose **Deploy from a branch**, select the default branch and `/(root)`, then save.
4. Wait for GitHub Pages to publish the site.

No web server, backend, or separate hosting service is needed. The animated night-valley canvas is decorative; the page content and navigation work independently of it. Google Fonts are loaded from Google Fonts, with system fallbacks if the fonts are unavailable.

## Open source and third-party tools

This project's code is licensed under the [MIT License](LICENSE). The installer bundles upstream versions of yt-dlp, Deno, and an LGPL FFmpeg build. Their notices and license texts are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/); the tools remain under their own licenses. The installer is not code-signed, so Windows may display a SmartScreen warning.

Only download content you own or have permission to download, and follow applicable laws and YouTube's Terms of Service. This app does not bypass DRM, logins, or paywalls.

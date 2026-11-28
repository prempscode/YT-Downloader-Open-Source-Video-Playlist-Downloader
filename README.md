# YT Downloader

A free, open-source Windows app for saving YouTube videos and playlists in a clean, simple interface. Choose video, audio, or combined formats; manage download progress; and customize quality, filenames, and save locations.

## Download and run

1. Open this repository's **Releases** page and download the single `YouTubeDownloader-Setup.exe` installer.
2. Run the installer. It installs the app and adds a Start Menu shortcut; a desktop shortcut is optional.
3. Launch **YT Downloader** from the Start Menu. It opens in its own Windows desktop window, not a separate browser. The installer installs the Microsoft Edge WebView2 Runtime if needed. On first launch, the app downloads yt-dlp, FFmpeg, and Deno and shows setup progress.
4. When setup finishes, paste a video or playlist link, choose a format and save location, then select **Download**.

The installer is smaller because it does not bundle the download tools. They are downloaded from their upstream releases into `%LOCALAPPDATA%\YTDownloader\bin`; the app can retry setup if a download fails. Internet is required during installation for WebView2 if missing, and during first launch to set up the download tools. Internet is also needed to access YouTube and update yt-dlp. The app is installed under `%LOCALAPPDATA%\Programs\YTDownloader`; settings and logs are stored in `%LOCALAPPDATA%\YTDownloader`. Downloads go to your `Downloads\YouTube` folder by default.

## Features

- Video, audio-only, and combined formats
- Playlist downloads with optional filename numbering
- Quality and output format choices, including MP3 audio conversion
- Download queue, progress, retry, cancel, and file actions
- Configurable save folder, filename template, temporary folder, and concurrency
- Black, deep blue, bright blue, and cream styling with inline icons and an optional light theme
- Local logs and tool version details

## Build the Windows installer

Requirements: Windows, Python 3.12 or newer, Inno Setup 6, and an internet connection for build dependencies and the Microsoft WebView2 bootstrapper. Install Inno Setup with:

```powershell
winget install --id JRSoftware.InnoSetup
```

Then run the build script in PowerShell. It creates the branded app icon, packages the native desktop window and setup runtime, and produces one installer. The app downloads its media tools on first launch:

```powershell
.\scripts\build_windows.ps1
```

The single distributable is `dist\YouTubeDownloader-Setup.exe`. To run from source, install the desktop runtime first:

```powershell
py -3 -m pip install -r requirements.txt
$env:PYTHONPATH = "src"
py -3 -m ytdownloader
```

Running from source also requires the Microsoft Edge WebView2 Runtime.

Run the focused tests with:

```powershell
$env:PYTHONPATH = "src"
python -m unittest discover -s tests
```

## Publish a GitHub release

Push a version tag such as `v1.0.0`. GitHub Actions runs the tests, builds the installer, and attaches `YouTubeDownloader-Setup.exe` to a GitHub Release automatically. The workflow needs no manually configured publishing secret.

## Publish the website with GitHub Pages

The repository root contains the YT Downloader product website in `index.html`, `styles.css`, `site.js`, and `valley.js`. The Download buttons link to the latest GitHub Release. To publish the site:

1. Push the project to a GitHub repository.
2. Open **Settings → Pages** for that repository.
3. Under **Build and deployment**, choose **Deploy from a branch**, select the default branch and `/(root)`, then save.
4. Wait for GitHub Pages to publish the site.

No web server, backend, or separate hosting service is needed. The animated night-valley canvas is decorative; the page content and navigation work independently of it. Google Fonts are loaded from Google Fonts, with system fallbacks if the fonts are unavailable.

## Open source and third-party tools

This project's code is licensed under the [MIT License](LICENSE). The installer bundles upstream versions of yt-dlp, Deno, and an LGPL FFmpeg build. Their notices and license texts are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/); the tools remain under their own licenses. The installer is not code-signed, so Windows may display a SmartScreen warning.

Only download content you own or have permission to download, and follow applicable laws and YouTube's Terms of Service. This app does not bypass DRM, logins, or paywalls.

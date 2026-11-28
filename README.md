# YT Downloader

A free, open-source Windows app for saving YouTube videos and playlists in a clean, simple interface. Choose video, audio, or combined formats; manage download progress; and customize quality, filenames, and save locations.

## Download and run

1. Open this repository's **Releases** page and download the single `YouTubeDownloader-Setup.exe` installer.
2. Run the installer. It installs the app and adds a Start Menu shortcut; a desktop shortcut is optional.
3. Launch **YT Downloader** from the Start Menu. On first launch, the app downloads yt-dlp, FFmpeg, and Deno and shows setup progress. An internet connection is required for this one-time setup.
4. When setup finishes, paste a video or playlist link, choose a format and save location, then select **Download**.

The installer is smaller because it does not bundle the runtime tools. They are downloaded from their upstream releases into `%LOCALAPPDATA%\YTDownloader\bin`; the app can retry setup if a download fails. Internet is also needed to access YouTube and update yt-dlp. The app is installed under `%LOCALAPPDATA%\Programs\YTDownloader`; settings and logs are stored in `%LOCALAPPDATA%\YTDownloader`. Downloads go to your `Downloads\YouTube` folder by default.

## Features

- Video, audio-only, and combined formats
- Playlist downloads with optional filename numbering
- Quality and output format choices, including MP3 audio conversion
- Download queue, progress, retry, cancel, and file actions
- Configurable save folder, filename template, temporary folder, and concurrency
- Dark black-and-cyan cards, inline icons, system-font typography, and optional light theme
- Local logs and tool version details

## Build the Windows installer

Requirements: Windows, Python 3.12 or newer, Inno Setup 6, and an internet connection for installing build dependencies. Install Inno Setup with:

```powershell
winget install --id JRSoftware.InnoSetup
```

Then run the build script in PowerShell. It produces one installer; the app downloads its runtime tools on first launch:

```powershell
.\scripts\build_windows.ps1
```

The single distributable is `dist\YouTubeDownloader-Setup.exe`. Running the source version:

```powershell
$env:PYTHONPATH = "src"
python -m ytdownloader
```

Run the focused tests with:

```powershell
$env:PYTHONPATH = "src"
python -m unittest discover -s tests
```

## Publish a GitHub release

Push a version tag such as `v1.0.0`. GitHub Actions runs the tests, builds the installer, and attaches `YouTubeDownloader-Setup.exe` to a GitHub Release automatically. The workflow needs no manually configured publishing secret.

## Publish the website with GitHub Pages

The repository root contains a separate Fernhollow concept landing page in `index.html`, `styles.css`, `site.js`, and `valley.js`. It is independent of the YT Downloader app and its releases. To publish the site:

1. Push the project to a GitHub repository.
2. Open **Settings → Pages** for that repository.
3. Under **Build and deployment**, choose **Deploy from a branch**, select the default branch and `/(root)`, then save.
4. Wait for GitHub Pages to publish the site.

No web server, backend, or separate hosting service is needed. Add a public email address to `contactEmail` in `site.js` to enable the contact link. The Fernhollow valley is an original canvas illustration and does not use Gladeye's engine or assets. Google Fonts are loaded from Google Fonts; system fallbacks are used if the fonts are unavailable.

## Open source and third-party tools

This project's code is licensed under the [MIT License](LICENSE). The installer bundles upstream versions of yt-dlp, Deno, and an LGPL FFmpeg build. Their notices and license texts are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/); the tools remain under their own licenses. The installer is not code-signed, so Windows may display a SmartScreen warning.

Only download content you own or have permission to download, and follow applicable laws and YouTube's Terms of Service. This app does not bypass DRM, logins, or paywalls.

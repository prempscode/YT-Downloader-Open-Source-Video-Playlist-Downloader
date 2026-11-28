# Third-party software

The Windows installer includes separate upstream tools alongside this app. They are not part of this project's MIT-licensed code, have not been modified here, and remain under their own licenses.

## yt-dlp

Downloaded from the [yt-dlp releases](https://github.com/yt-dlp/yt-dlp/releases). Licensed under the Unlicense; the license text is included in `licenses/yt-dlp/LICENSE.txt`.

## FFmpeg

The installer uses the LGPL Windows build from [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds). The applicable LGPL 2.1 license text is included in `licenses/FFmpeg/COPYING.LGPLv2.1`. FFmpeg and build information are available from [FFmpeg](https://ffmpeg.org/) and [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds).

## Deno

Downloaded from the [Deno releases](https://github.com/denoland/deno/releases). Licensed under MIT; the license text is included in `licenses/Deno/LICENSE.txt`.

## Desktop window

The app uses [pywebview](https://pywebview.flowrl.com/) and Python.NET to display the interface in a native Windows window. Their license texts and those of their runtime Python dependencies are included in `licenses/Python/`. The installer includes Microsoft's WebView2 bootstrapper and installs the Microsoft Edge WebView2 Runtime when needed; the runtime is downloaded from Microsoft and remains subject to Microsoft's license terms.

The installer bundles these upstream programs for convenience. Review each included license and the upstream project notices for the exact tool versions in a release.

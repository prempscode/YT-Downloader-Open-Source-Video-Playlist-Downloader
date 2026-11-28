#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{6A6BC063-BF0C-4D05-BDFB-8C46E26E1F59}
AppName=YT Downloader
AppVersion={#AppVersion}
AppPublisher=YT Downloader contributors
DefaultDirName={localappdata}\Programs\YTDownloader
DefaultGroupName=YT Downloader
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
InfoAfterFile=..\THIRD_PARTY_NOTICES.md
OutputDir=..\dist
OutputBaseFilename=YouTubeDownloader-Setup
SetupLogging=yes
UninstallDisplayIcon={app}\YouTubeDownloader.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
CloseApplications=yes
SetupIconFile=..\assets\yt-downloader.ico

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\build\app\YouTubeDownloader.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\build\app\MicrosoftEdgeWebView2Setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\YT Downloader"; Filename: "{app}\YouTubeDownloader.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\YT Downloader"; Filename: "{app}\YouTubeDownloader.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\MicrosoftEdgeWebView2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "Installing the Windows app runtime..."; Flags: runhidden waituntilterminated
Filename: "{app}\YouTubeDownloader.exe"; Description: "Launch YT Downloader"; Flags: nowait postinstall skipifsilent

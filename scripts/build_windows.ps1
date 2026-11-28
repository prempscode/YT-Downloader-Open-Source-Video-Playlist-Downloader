$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$compiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
if (-not $compiler) {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    )
    $compiler = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $compiler) {
    throw "Inno Setup 6 is required. Install it with: winget install --id JRSoftware.InnoSetup"
}

Write-Host "Installing pinned build tools..."
& py -3 -m pip install -r requirements-build.txt
if ($LASTEXITCODE -ne 0) {
    throw "Could not install the build requirements."
}

$icon = Join-Path $root "assets\yt-downloader.ico"
Write-Host "Creating the YT Downloader app icon..."
& py -3 (Join-Path $root "scripts\create_icon.py")
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $icon)) {
    throw "Could not create the YT Downloader app icon."
}

Write-Host "Building the Python download backend..."
$entrypoint = Join-Path $root "scripts\entrypoint.py"
$appDir = Join-Path $root "build\app-native"
& py -3 -m PyInstaller `
    --noconfirm `
    --clean `
    --onefile `
    --console `
    --name YouTubeDownloader.Backend `
    --paths src `
    --distpath build\app-native `
    --workpath build\pyinstaller-backend `
    --specpath build\spec-backend `
    $entrypoint
if ($LASTEXITCODE -ne 0) {
    throw "PyInstaller failed to build the download backend."
}

$backend = Join-Path $appDir "YouTubeDownloader.Backend.exe"
if (-not (Test-Path -LiteralPath $backend)) {
    throw "Build finished without creating the download backend."
}

& (Join-Path $root "scripts\build_desktop.ps1") -OutputDir $appDir
if ($LASTEXITCODE -ne 0) {
    throw "Could not compile the native C# Windows UI."
}

$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$staleOutputs = @(
    (Join-Path $distDir "YouTubeDownloader-Setup.exe")
)
foreach ($output in $staleOutputs) {
    if (Test-Path -LiteralPath $output) {
        Remove-Item -LiteralPath $output -Force
    }
}

Write-Host "Creating the Windows installer..."
if ($env:APP_VERSION) {
    if ($env:APP_VERSION -notmatch "^v?(\d+\.\d+\.\d+)$") {
        throw "APP_VERSION must be a semantic version such as v1.0.0."
    }
    $appVersion = $Matches[1]
} else {
    $appVersion = "1.0.0"
}
& $compiler "/DAppVersion=$appVersion" /Qp (Join-Path $root "installer\setup.iss")
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed to create the installer."
}

$installer = Join-Path $distDir "YouTubeDownloader-Setup.exe"
if (-not (Test-Path -LiteralPath $installer)) {
    throw "Inno Setup finished without creating the installer."
}
Write-Host "Build complete: $installer"

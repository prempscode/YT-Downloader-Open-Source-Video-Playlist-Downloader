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

Write-Host "Building YouTubeDownloader.exe..."
$entrypoint = Join-Path $root "scripts\entrypoint.py"
$uiFile = Join-Path $root "src\ytdownloader\ui\index.html"
& py -3 -m PyInstaller `
    --noconfirm `
    --clean `
    --onefile `
    --noconsole `
    --name YouTubeDownloader `
    --paths src `
    --add-data "$uiFile;ui" `
    --distpath build\app `
    --workpath build\pyinstaller `
    --specpath build\spec `
    $entrypoint
if ($LASTEXITCODE -ne 0) {
    throw "PyInstaller failed to build the executable."
}

$exe = Join-Path $root "build\app\YouTubeDownloader.exe"
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Build finished without creating the application executable."
}

$distDir = Join-Path $root "dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$staleOutputs = @(
    (Join-Path $distDir "YouTubeDownloader.exe"),
    (Join-Path $distDir "YouTubeDownloader-Setup.exe")
)
foreach ($output in $staleOutputs) {
    if (Test-Path -LiteralPath $output) {
        Remove-Item -LiteralPath $output -Force
    }
}

Write-Host "Creating the single-file Windows installer..."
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

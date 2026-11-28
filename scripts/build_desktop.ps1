param(
    [string]$OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) "build\app")
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)
$compiler = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) {
    throw "The .NET Framework C# compiler is required to build the native Windows UI."
}

$outputDir = [System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$source = Join-Path $root "src\windows\YTDownloader\Program.cs"
$output = Join-Path $outputDir "YouTubeDownloader.exe"
$arguments = @(
    "/nologo",
    "/platform:x64",
    "/target:winexe",
    "/out:$output",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Web.Extensions.dll",
    "/reference:System.Core.dll"
)
$icon = Join-Path $root "assets\yt-downloader.ico"
if (Test-Path -LiteralPath $icon) {
    $arguments += "/win32icon:$icon"
}
$arguments += $source
$arguments += (Join-Path $root "src\windows\YTDownloader\Theme.cs")
$arguments += (Join-Path $root "src\windows\YTDownloader\ModernControls.cs")

Write-Host "Compiling the native C# Windows UI..."
& $compiler @arguments
if ($LASTEXITCODE -ne 0) {
    throw "The native Windows UI did not compile."
}
if (Test-Path -LiteralPath $icon) {
    Copy-Item -LiteralPath $icon -Destination (Join-Path $outputDir "yt-downloader.ico") -Force
}
Write-Host "Built: $output"

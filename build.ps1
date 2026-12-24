# Tests and builds the app into dist\GraphicsMemory. Installs nothing. With -Zip it also makes the download.
# Uses the .NET 10 SDK in .tools\dotnet if it is there, otherwise the one installed in Windows.
param([switch]$Zip)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $t = Join-Path $here '.tools'; $dotnet = "$t\dotnet\dotnet.exe"
if (Test-Path $dotnet) { $env:DOTNET_ROOT = "$t\dotnet"; $env:DOTNET_CLI_HOME = "$t\home" }
else { $found = Get-Command dotnet -ErrorAction SilentlyContinue; if (-not $found) { throw 'The .NET 10 SDK is missing. Get it from https://dotnet.microsoft.com/download/dotnet/10.0' }; $dotnet = $found.Source }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'; $env:MSBUILDDISABLENODEREUSE = '1'; $env:UseSharedCompilation = 'false'
$out = Join-Path $here 'dist\GraphicsMemory'
function Invoke-Step($what, $list) { Write-Host $what; & $dotnet @list; if ($LASTEXITCODE -ne 0) { throw "$what failed" } }
Invoke-Step 'Testing' @('run', '--project', "$here\tests\GraphicsMemory.Tests", '-c', 'Release')
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
Invoke-Step 'Building the helper' @('publish', "$here\src\GraphicsMemory.Helper", '-c', 'Release', '-o', $out, '-v', 'q')
Invoke-Step 'Building the app' @('publish', "$here\src\GraphicsMemory.App", '-c', 'Release', '-o', $out, '-v', 'q')
# licence texts of the Microsoft parts that are inside the folder
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$t\packages" }
foreach ($name in 'microsoft.netcore.app.runtime.win-x64', 'microsoft.windowsappsdk.winui', 'microsoft.windowsappsdk.foundation', 'microsoft.web.webview2', 'communitytoolkit.mvvm', 'communitytoolkit.winui.controls.settingscontrols', 'system.management') {
    $from = Get-ChildItem "$packages\$name" -Directory | Sort-Object LastWriteTime | Select-Object -Last 1
    $files = @(Get-ChildItem $from.FullName -File | Where-Object { $_.Name -match '^(licen[sc]e|notice|third-?party-?notices)\b' }); if ($files.Count -eq 0) { throw "No licence text found for $name" }
    New-Item -ItemType Directory -Force "$out\licenses\$name" | Out-Null; $files | Copy-Item -Destination "$out\licenses\$name"
}
if ($Zip) {
    $version = ([xml](Get-Content "$here\Directory.Build.props")).SelectSingleNode('//Version').InnerText; $file = Join-Path $here "dist\GraphicsMemory-$version.zip"
    if (Test-Path $file) { Remove-Item $file }; Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($out, $file, 'Optimal', $true); Write-Host "Download: $file"
}
Write-Host "Ready: $out\GraphicsMemory.exe"

# Tests and builds the app into dist\GraphicsMemory. Installs nothing.
# Uses the .NET 10 SDK in .tools\dotnet if it is there, otherwise the one installed in Windows.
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
Write-Host "Ready: $out\GraphicsMemory.exe"

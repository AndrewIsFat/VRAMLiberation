# Runs the real admin helper: change, undo, reset, and with -RestorePoint also a real restore point.
# It changes Windows settings, so it only runs on a machine that GitHub throws away afterwards.
param([switch]$RestorePoint, [switch]$App, [string]$Folder = "$PSScriptRoot\..\dist\GraphicsMemory")
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'This test changes Windows settings. It only runs on a throwaway GitHub machine.' }
$helper = (Resolve-Path "$Folder\GraphicsMemory.Helper.exe").Path; $key = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MemoryManager'; $backups = 'C:\ProgramData\GraphicsMemory'
$lines = New-Object Collections.Generic.List[string]; $script:bad = 0
function Get-Values { if (-not (Test-Path $key)) { return 'none' }; $k = Get-Item $key; $n = @($k.GetValueNames() | Sort-Object); if ($n.Count -eq 0) { return 'none' }; ($n | ForEach-Object { "$_=$($k.GetValue($_)) $($k.GetValueKind($_))" }) -join ', ' }
function Values($f, $c) { "ProcessBudgetCapBuffer=$c DWord, VideoMemoryFragmentationBuffer=$f DWord" }
function Test-That($what, $ok, $got) { if ($ok) { $lines.Add("ok: $what") } else { $script:bad++; $lines.Add("WRONG: $what (got: $got)") } }
function Invoke-Helper([string]$a) { $p = Start-Process $helper -ArgumentList $a -PassThru; if (-not $p.WaitForExit(600000)) { $p.Kill(); return -1 }; $p.ExitCode }
function Get-Last { Get-ChildItem $backups -Filter *.json | Sort-Object Name | ForEach-Object { Get-Content $_.FullName -Raw | ConvertFrom-Json } | Where-Object { $_.Status -eq 'Done' } | Select-Object -Last 1 }
$skip = '--without-restore-point'
try {
    $lines.Add("$((Get-CimInstance Win32_OperatingSystem).Caption), build $([Environment]::OSVersion.Version.Build)"); $start = Get-Values; $lines.Add("values at the start: $start")
    foreach ($a in 'raise 0 1', 'raise 11 1', 'undo ..\x', 'nonsense') { $r = Invoke-Helper $a; Test-That "refuses '$a'" ($r -eq 20 -and (Get-Values) -eq $start) "$r, $(Get-Values)" }
    if ($RestorePoint) {
        Enable-ComputerRestore -Drive 'C:\'; $r = Invoke-Helper 'raise 4 2'; $list = @(Get-ComputerRestorePoint | Where-Object { $_.Description -eq 'Before Graphics Memory change' })
        Test-That 'raise 4 2 with a restore point' ($r -eq 0 -and (Get-Values) -eq (Values 4 2)) "$r, $(Get-Values)"; Test-That 'the restore point is in the Windows list' ($list.Count -eq 1) $list.Count
        Test-That 'the backup says a restore point was created' ((Get-Last).Restore.Outcome -eq 'Created') (Get-Last).Restore.Outcome
        $r = Invoke-Helper 'raise 3 2'; Test-That 'a second one within 24 hours: stops and changes nothing' ($r -eq 10 -and (Get-Values) -eq (Values 4 2)) "$r, $(Get-Values)"
    } else {
        $r = Invoke-Helper 'raise 4 2'; Test-That "no restore point possible here (code $r): stops and changes nothing" ($r -in 10, 11, 12 -and (Get-Values) -eq $start) "$r, $(Get-Values)"
        $r = Invoke-Helper "raise 4 2 $skip"; Test-That 'raise 4 2 after going on without one' ($r -eq 0 -and (Get-Values) -eq (Values 4 2)) "$r, $(Get-Values)"
    }
    $first = (Get-Last).Id; Start-Sleep 1
    $r = Invoke-Helper "raise 1 1 $skip"; Test-That 'custom 1 and 1' ($r -eq 0 -and (Get-Values) -eq (Values 1 1)) "$r, $(Get-Values)"
    $r = Invoke-Helper "undo $((Get-Last).Id) $skip"; Test-That 'undo goes back to 4 and 2' ($r -eq 0 -and (Get-Values) -eq (Values 4 2)) "$r, $(Get-Values)"
    $r = Invoke-Helper "undo $first $skip"; Test-That 'undo of the first change goes back to the start' ($r -eq 0 -and (Get-Values) -eq $start) "$r, $(Get-Values)"
    $r = Invoke-Helper "raise 3 2 $skip"; $r2 = Invoke-Helper "default $skip"; Test-That 'reset deletes both values' ($r -eq 0 -and $r2 -eq 0 -and (Get-Values) -eq 'none') "$r, $r2, $(Get-Values)"
    $r = Invoke-Helper "undo 20200101-000000 $skip"; Test-That 'undo of an unknown backup is refused' ($r -eq 24) $r
    $open = @((Get-Acl $backups).Access | Where-Object { $_.AccessControlType -eq 'Allow' -and "$($_.FileSystemRights)" -match 'Write|Modify|FullControl|Delete' -and "$($_.IdentityReference)" -notmatch 'Administrators|SYSTEM' }); Test-That 'only administrators can change the backups' ($open.Count -eq 0) ($open.IdentityReference -join ', ')
    if ($App) {
        foreach ($a in '--example 8gb', '--page report') {
            $p = Start-Process "$Folder\GraphicsMemory.exe" -ArgumentList $a -PassThru; Start-Sleep 12; $p.Refresh(); $code = if ($p.HasExited) { "ended with $($p.ExitCode)" } else { "window '$($p.MainWindowTitle)'" }
            Test-That "the app opens with $a" (-not $p.HasExited -and $p.MainWindowHandle -ne 0) $code; if (-not $p.HasExited) { [void]$p.CloseMainWindow(); if (-not $p.WaitForExit(8000)) { $p.Kill() } }
        }
        $log = "$env:LOCALAPPDATA\GraphicsMemory\errors.txt"; Test-That 'the app logged no errors' (-not (Test-Path $log)) $(if (Test-Path $log) { (Get-Content $log -TotalCount 6) -join ' / ' })
    }
} catch { $script:bad++; $lines.Add("WRONG: stopped by $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)") }
$lines | ForEach-Object { Write-Host $_ }
Write-Host "::$(if ($script:bad) { 'error' } else { 'notice' }) title=Admin part on a throwaway machine::$(($lines -join '%0A'))"
exit [int]($script:bad -gt 0)

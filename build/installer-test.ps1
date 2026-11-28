# Installs Telly for real, uninstalls it, and checks that nothing is left behind:
#   1. install, simulated use, uninstall keeping the channels: only the viewer's data remains;
#   2. install, uninstall erasing everything: no Telly folder at all;
#   3. install, Telly's own « Désinstaller Telly » (--uninstall keep): no install folder left.
# Each time Telly.exe, the Start menu shortcut and the start-up entry must be gone.
#
# Usage:
#   pwsh build/installer-test.ps1 [-Releases releases] [-Force]
#
# Requires: a packed release (build/pack.ps1). In CI it uses the runner's own profile; on a PC it needs -Force, uses a
# temporary data folder (TELLY_DATA_DIR, inherited by the uninstall hook) and puts the start-up entry back as it was.
# Telly itself ends up uninstalled.
param([string]$Releases = (Join-Path (Split-Path $PSScriptRoot -Parent) 'releases'), [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'This test installs and uninstalls Telly for real: run it in CI, or pass -Force.' }

$setup = Join-Path $Releases 'Telly-win-Setup.exe'
if (-not (Test-Path $setup)) { throw "Missing $setup (run build/pack.ps1 first)" }
$install = Join-Path $env:LOCALAPPDATA 'Telly'
$exe = Join-Path $install 'current\Telly.exe'
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Telly.lnk'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

$data = if ($env:CI) { Join-Path $env:APPDATA 'Telly' } else { Join-Path ([IO.Path]::GetTempPath()) "telly-installer-test-$PID" }
if (-not $env:CI) { $env:TELLY_DATA_DIR = $data }
$savedRun = (Get-ItemProperty $runKey -Name Telly -ErrorAction SilentlyContinue).Telly

$results = [System.Collections.Generic.List[object]]::new()
function Check([string]$what, [bool]$ok) {
  $results.Add([pscustomobject]@{ Check = $what; Result = $(if ($ok) { 'ok' } else { 'FAILED' }) })
  "{0,-6} {1}" -f $(if ($ok) { 'ok' } else { 'FAILED' }), $what
}
function Wait-Until([scriptblock]$cond, [int]$seconds = 60) {
  $end = (Get-Date).AddSeconds($seconds)
  while ((Get-Date) -lt $end) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 500 }
  return $false
}
function Install {
  Start-Process $setup -ArgumentList '--silent' -Wait
  $ok = Wait-Until { Test-Path $exe }
  Get-Process Telly -ErrorAction SilentlyContinue | Stop-Process -Force   # the installer may start Telly
  return $ok
}
function Uninstall {
  Get-Process Telly -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Process (Join-Path $install 'Update.exe') -ArgumentList 'uninstall', '--silent' -Wait
  Wait-Until { -not (Test-Path $exe) } | Out-Null
}
function Use-Telly {
  # What weeks of use leave behind: réglages, favourites, an added list, caches, the web profile, autostart.
  New-Item -ItemType Directory -Force (Join-Path $data 'imports'), (Join-Path $data 'logos'), (Join-Path $data 'epg'), (Join-Path $data 'WebView2\EBWebView') | Out-Null
  '{}' | Set-Content (Join-Path $data 'prefs.json')
  'bfmtv' | Set-Content (Join-Path $data 'favorites.txt')
  '#EXTM3U' | Set-Content (Join-Path $data 'imports\abc.m3u')
  'x' | Set-Content (Join-Path $data 'logos\tf1.png'), (Join-Path $data 'WebView2\EBWebView\Cookies'), (Join-Path $data 'diagnostic.log')
  # A fresh profile (as on some runners) has no Run key yet.
  # (Never New-Item -Force on it: that recreates an existing key and wipes its other values.)
  if (-not (Test-Path $runKey)) { New-Item $runKey | Out-Null }
  Set-ItemProperty $runKey -Name Telly -Value "`"$exe`""
}

try {
  # 1. Uninstall keeping the viewer's channels (also what Windows Settings does: it cannot ask)
  Check 'install: Telly.exe in place' (Install)
  Check 'install: Start menu shortcut' (Test-Path $startMenu)
  Use-Telly
  Uninstall
  Check 'keep: Telly.exe removed' (-not (Test-Path $exe))
  Check 'keep: Start menu shortcut removed' (-not (Test-Path $startMenu))
  Check 'keep: start-up entry removed' ($null -eq (Get-ItemProperty $runKey -Name Telly -ErrorAction SilentlyContinue))
  Check 'keep: web profile (france.tv sign-in) removed' (-not (Test-Path (Join-Path $data 'WebView2')))
  Check 'keep: caches and logs removed' (-not ((Test-Path (Join-Path $data 'logos')) -or (Test-Path (Join-Path $data 'diagnostic.log'))))
  Check 'keep: réglages, favourites and lists kept' ((Test-Path (Join-Path $data 'prefs.json')) -and (Test-Path (Join-Path $data 'favorites.txt')) -and (Test-Path (Join-Path $data 'imports\abc.m3u')))

  # 2. Uninstall erasing everything (answer "Non, tout effacer" in Telly)
  Check 'reinstall: Telly.exe in place' (Install)
  Use-Telly
  'erase' | Set-Content (Join-Path $data 'uninstall-choice.txt')
  Uninstall
  Check 'erase: Telly.exe removed' (-not (Test-Path $exe))
  Check 'erase: start-up entry removed' ($null -eq (Get-ItemProperty $runKey -Name Telly -ErrorAction SilentlyContinue))
  Check 'erase: no Telly data folder left' (-not (Test-Path $data))

  # 3. Telly's own « Désinstaller Telly » (Réglages), the path the viewer takes, with its watcher. The watcher once
  #    concluded too early that the uninstall had failed, and its working directory locked the install folder.
  Check 'own uninstall: reinstall' (Install)
  Start-Process $exe -ArgumentList '--no-setup', '--uninstall', 'keep'
  Check 'own uninstall: Telly.exe removed' (Wait-Until { -not (Test-Path $exe) } 90)
  Check 'own uninstall: no install folder left' (Wait-Until { -not (Test-Path $install) } 90)
  # The watcher's final message box would wait for a click: close it.
  Get-CimInstance Win32_Process -Filter "Name = 'powershell.exe'" | Where-Object CommandLine -match 'EncodedCommand' |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}
finally {
  if (-not $env:CI) {
    if ($savedRun) { Set-ItemProperty $runKey -Name Telly -Value $savedRun }
    if (Test-Path $data) { Remove-Item -Recurse -Force $data }
  }
}

if ($env:GITHUB_STEP_SUMMARY) {
  @('### Installer: install → uninstall', '', '| Check | Result |', '| --- | --- |') + ($results | ForEach-Object { "| $($_.Check) | $($_.Result) |" }) |
    Add-Content $env:GITHUB_STEP_SUMMARY
}
$failed = @($results | Where-Object Result -ne 'ok').Count
if ($failed) { throw "$failed installer check(s) failed" }
'All installer checks passed.'

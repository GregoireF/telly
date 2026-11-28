# Plays channels in the real app and reports what the viewer gets: the picture size, or the cut, fallback or backup
# that happened. Telly runs once per channel in a 1280×720 window and writes everything to its journal; this script
# reads the journal lines of each run. check-channels.ps1 checks that a source answers; this checks that it plays.
#
# Usage:
#   pwsh build/check-playback.ps1 [-Numbers 2,13,14] [-Seconds 30] [-Report playback.md] [-Engine mpv -Libmpv <libmpv-2.dll>]
#
# Requires: a Debug build (dotnet build src/Telly.App). Without -Numbers, every TV channel (about 45 minutes).
# Do not use the PC meanwhile.
param([string[]]$Numbers = @(), [int]$Seconds = 30, [string]$Report = '', [string]$Exe = '', [ValidateSet('vlc', 'mpv')][string]$Engine = 'vlc', [string]$Libmpv = '')
$ErrorActionPreference = 'Stop'
$wanted = @($Numbers | ForEach-Object { $_ -split ',' } | Where-Object { $_ } | ForEach-Object { [int]$_ })
$root = Split-Path $PSScriptRoot -Parent
if (-not $Exe) { $Exe = Join-Path $root 'src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe' }
if (-not (Test-Path $Exe)) { throw "Build Telly first: $Exe not found" }
$journalDir = Join-Path ($env:TELLY_DATA_DIR ?? (Join-Path $env:APPDATA 'Telly')) 'journal'

$channels = (Get-Content (Join-Path $root 'src\Telly.App\channels.json') -Raw | ConvertFrom-Json).channels |
    Where-Object { $_.kind -eq 'tv' -and ($wanted.Count -eq 0 -or $wanted -contains $_.number) }

$rows = foreach ($c in $channels) {
    $since = Get-Date
    if ($Libmpv) { $env:TELLY_LIBMPV = $Libmpv }
    $telly = Start-Process $Exe -ArgumentList "--no-setup --engine $Engine --channel $($c.number) --window 1280x720" -PassThru
    Start-Sleep $Seconds
    Stop-Process -Id $telly.Id -ErrorAction SilentlyContinue
    Start-Sleep 1
    $events = Get-ChildItem $journalDir -Filter *.log | Sort-Object LastWriteTime | Select-Object -Last 2 |
        ForEach-Object { Get-Content $_.FullName } | ForEach-Object { $_ | ConvertFrom-Json } |
        Where-Object { [datetime]$_.At -ge $since -and $_.Channel -like "$($c.number) *" }
    $kinds = @($events.Kind)
    $picture = ($events | Where-Object Kind -eq 'picture' | Select-Object -Last 1).Text -replace '^image ([^ ]+).*', '$1'
    $ready = ($events | Where-Object Kind -eq 'ready' | Select-Object -First 1).Text -replace '^(\d+) ms.*', '$1'
    $state = if ($kinds -contains 'fallback') { 'official page' }
        elseif ($picture) { if ($kinds -contains 'backup') { 'plays (backup)' } else { 'plays' } }
        elseif ($kinds -contains 'unavailable') { 'down' }
        elseif ($kinds -contains 'stall' -or $kinds -contains 'reconnect') { 'cuts' }
        else { 'no picture' }
    $row = [pscustomobject]@{ N = $c.number; Channel = $c.name; State = $state; Picture = $picture; ReadyMs = $ready; Cuts = @($kinds | Where-Object { $_ -in 'stall', 'reconnect' }).Count }
    Write-Host ("{0,4} {1,-28} {2,-15} {3,-10} {4,6} ms" -f $row.N, $row.Channel, $row.State, $row.Picture, $row.ReadyMs)
    $row
}

$ok = @($rows | Where-Object State -like 'plays*').Count
$md = @("# Playback check — $(Get-Date -Format 'yyyy-MM-dd HH:mm')", '', "$ok / $(@($rows).Count) play", '',
    '| N° | Channel | State | Picture | First picture | Cuts |', '|---|---|---|---|---|---|') +
    ($rows | ForEach-Object { "| $($_.N) | $($_.Channel) | $($_.State) | $($_.Picture) | $(if ($_.ReadyMs) { "$($_.ReadyMs) ms" }) | $($_.Cuts) |" })
if ($Report) { Set-Content $Report $md -Encoding utf8; "Report: $Report" }
"$ok / $(@($rows).Count) channels play"

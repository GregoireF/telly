# Compares playback engines on Telly's own channels: for each channel and engine, whether it plays, the time to the
# first picture, the picture size, the cuts, and the CPU used. Every run gets a freshly resolved address (Telly's
# resolver, Telly's user agent) and plays it in a small real window, as Telly would. Times include the engine's own
# start (a few hundred ms, about the same for all), so compare engines with each other, not with Telly's zap times.
#
# Usage:
#   pwsh build/bench-players.ps1 -Vlc3 <vlc.exe> -Vlc4 <vlc.exe> -Mpv <mpv.exe> [-Numbers 2,13,15] [-Seconds 25] [-Report bench.md]
#
# Requires: the .NET SDK (build/resolve-channels.cs), and the engines' executables: VLC 3 (the LibVLC Telly ships),
# a VLC 4 nightly (artifacts.videolan.org), mpv (winget install shinchiro.mpv). Windows appear; do not use the PC.
param(
    [Parameter(Mandatory)][string]$Vlc3, [Parameter(Mandatory)][string]$Vlc4, [Parameter(Mandatory)][string]$Mpv,
    [string[]]$Numbers = @('2', '3', '7', '13', '14', '15', '21', '23', '30', '31', '41', '301'),
    [int]$Seconds = 25, [string]$Report = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$wanted = @($Numbers | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$ua = 'Telly/1.0 (+https://github.com/GregoireF/telly)'
$work = Join-Path ([IO.Path]::GetTempPath()) "telly-bench-$PID"
New-Item -ItemType Directory -Force $work | Out-Null
$names = @{}
(Get-Content (Join-Path $root 'src\Telly.App\channels.json') -Raw | ConvertFrom-Json).channels | ForEach-Object { $names["$($_.number)"] = $_.name }

function Resolve-Address([string]$n) {
    $line = dotnet run (Join-Path $PSScriptRoot 'resolve-channels.cs') -- $n 2>$null | Where-Object { $_ -match "^$n`t" } | Select-Object -First 1
    $parts = "$line" -split "`t"
    if ($parts.Count -lt 3 -or $parts[1] -in 'error', 'web') { return $null }
    $parts[2]
}

# One run: start the engine, watch its log for the first picture, sample its CPU, stop it, read the log.
function Measure-Engine([string]$engine, [string]$url) {
    Get-Process vlc, mpv -ErrorAction SilentlyContinue | Stop-Process -Force
    $log = Join-Path $work "$engine-$([guid]::NewGuid().ToString('N').Substring(0, 6)).log"
    if ($engine -eq 'mpv') {
        $exe = $Mpv
        $argv = @('--no-config', '--force-window=yes', '--geometry=640x360', '--ao=null', '--hwdec=auto-copy', "--user-agent=`"$ua`"",
            '--hls-bitrate=max', "--log-file=`"$log`"", '--msg-level=all=v', "`"$url`"")
        $ready = 'playback restart complete'
    }
    else {
        $exe = if ($engine -eq 'vlc3') { $Vlc3 } else { $Vlc4 }
        $argv = @('--no-one-instance', '-I', 'dummy', '--dummy-quiet', '--no-video-title-show', '--aout=dummy', '--avcodec-hw=any',
            '--adaptive-logic=highest', '--adaptive-maxheight=1080', "--http-user-agent=`"$ua`"", '--width=640', '--height=360',
            '--file-logging', "--logfile=`"$log`"", '--log-verbose=2', '--verbose=2', "`"$url`"")
        $ready = 'using vout display module'
    }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -ArgumentList $argv -PassThru
    $first = $null
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        Start-Sleep -Milliseconds 40
        if (-not $first -and (Test-Path $log) -and (Select-String -Path $log -Pattern $ready -SimpleMatch -Quiet)) { $first = [int]$clock.Elapsed.TotalMilliseconds }
    }
    $cpu = try { (Get-Process -Id $p.Id).TotalProcessorTime.TotalSeconds } catch { $null }
    Stop-Process -Id $p.Id -ErrorAction SilentlyContinue
    Start-Sleep 1
    $text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    $size = if ($engine -eq 'mpv') { [regex]::Matches($text, 'VO: \[[^\]]+\] (\d+x\d+)') | Select-Object -Last 1 | ForEach-Object { $_.Groups[1].Value } }
            else { [regex]::Matches($text, "VoutDisplayEvent 'resize' (\d+x\d+)|vsz (\d+x\d+)") | Select-Object -Last 1 | ForEach-Object { $_.Groups[1].Value + $_.Groups[2].Value } }
    $cuts = if ($engine -eq 'mpv') { ([regex]::Matches($text, 'Enter buffering')).Count - 1 }
            else { ([regex]::Matches($text, 'picture is too late to be displayed|buffer deadlock prevented')).Count }
    Remove-Item $log -ErrorAction SilentlyContinue
    [pscustomobject]@{
        Engine = $engine; FirstMs = $first; Size = $size; Cuts = [Math]::Max(0, $cuts)
        CpuPct = if ($cpu -and $first) { [int](100 * $cpu / $Seconds / [Environment]::ProcessorCount) } else { $null }
    }
}

$rows = foreach ($n in $wanted) {
    foreach ($engine in 'vlc3', 'vlc4', 'mpv') {
        $url = Resolve-Address $n
        $r = if ($url) { Measure-Engine $engine $url } else { [pscustomobject]@{ Engine = $engine; FirstMs = $null; Size = 'no address'; Cuts = $null; CpuPct = $null } }
        $r | Add-Member -NotePropertyName N -NotePropertyValue $n
        $r | Add-Member -NotePropertyName Channel -NotePropertyValue $names[$n]
        Write-Host ("{0,4} {1,-24} {2,-5} {3,6} ms  {4,-10} cuts {5}  cpu {6}%" -f $n, $names[$n], $engine, $r.FirstMs, $r.Size, $r.Cuts, $r.CpuPct)
        $r
    }
}

$md = @("# Player bench — $(Get-Date -Format 'yyyy-MM-dd HH:mm')", '', "$Seconds s per run. First picture includes the engine's start.", '',
    '| N° | Channel | Engine | First picture | Size | Cuts | CPU |', '|---|---|---|---|---|---|---|') +
    ($rows | ForEach-Object { "| $($_.N) | $($_.Channel) | $($_.Engine) | $(if ($_.FirstMs) { "$($_.FirstMs) ms" } else { 'no picture' }) | $($_.Size) | $($_.Cuts) | $(if ($null -ne $_.CpuPct) { "$($_.CpuPct) %" }) |" })
$summary = $rows | Group-Object Engine | ForEach-Object {
    $ok = @($_.Group | Where-Object FirstMs)
    $median = if ($ok.Count) { ($ok.FirstMs | Sort-Object)[[int][Math]::Floor($ok.Count / 2)] } else { $null }
    "| $($_.Name) | $($ok.Count) / $($_.Count) | $median ms | $(($_.Group | Measure-Object Cuts -Sum).Sum) |"
}
$md += @('', '| Engine | Plays | Median first picture | Cuts |', '|---|---|---|---|') + $summary
if ($Report) { Set-Content $Report $md -Encoding utf8; "Report: $Report" }
$summary
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue

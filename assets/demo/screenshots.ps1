# Takes the screenshots of the README and the docs (assets/screenshots/*.png), lossless, one Telly run per screen:
# Telly opens as a 1600×900 window in a known state (--window, --channel, --home, --keys), and ffmpeg grabs one PNG
# frame per second of that window only. The frame kept for each screen is the one at its `At` second; every frame
# stays in -Out, to pick another.
#
# Usage:
#   pwsh assets/demo/screenshots.ps1 [-Out <folder>] [-Only home,watch]
#
# Requires: a Debug build (dotnet build src/Telly.App) and ffmpeg. About two minutes; do not touch the PC.
param([string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'telly-shots'), [string]$Exe = '', [string[]]$Only = @())
$ErrorActionPreference = 'Stop'
$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Exe) { $Exe = Join-Path $root 'src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe' }
$ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
$shots = Join-Path $root 'assets\screenshots'
New-Item -ItemType Directory -Force $shots, $Out | Out-Null
Add-Type -Namespace Shots -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r); [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }'

# Screen, Telly's arguments, and the second (from the start of the grab) of the frame kept. Channels that play well:
# France 2 (2), BFMTV (13), FIP (103). Avoid channels whose adverts may be for adults (a game rated 18).
$screens = @(
    @{ Name = 'home';  Args = '--home --channel 2 --keys "wait9000 Down wait1200 Up"';  At = 9 }
    @{ Name = 'watch'; Args = '--channel 13 --keys "wait9000 Up"';                      At = 11 }
    @{ Name = 'guide'; Args = '--home --channel 2 --keys "wait7000 G"';                 At = 16 }
    @{ Name = 'radio'; Args = '--channel 103';                                          At = 12 }
    @{ Name = 'help';  Args = '--channel 2 --keys "wait5000 F1 wait1500 D1 B A D9 X"';  At = 12 }
)
foreach ($s in $screens | Where-Object { $Only.Count -eq 0 -or $Only -contains $_.Name }) {
    $telly = Start-Process $Exe -ArgumentList "--no-setup --topmost --window 1600x900 $($s.Args)" -PassThru
    try {
        $hwnd = [IntPtr]::Zero
        for ($i = 0; $i -lt 60 -and $hwnd -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 500; $hwnd = (Get-Process -Id $telly.Id).MainWindowHandle }
        Start-Sleep 2
        $r = New-Object Shots.Win+RECT
        [void][Shots.Win]::GetWindowRect($hwnd, [ref]$r)
        $w = ($r.R - $r.L) - ($r.R - $r.L) % 2; $h = ($r.B - $r.T) - ($r.B - $r.T) % 2
        $frames = Join-Path $Out $s.Name
        New-Item -ItemType Directory -Force $frames | Out-Null
        Remove-Item "$frames\*.png" -ErrorAction SilentlyContinue
        # One lossless frame per second, scaled to 1600 px wide whatever the display scaling.
        & $ffmpeg -y -loglevel error -f gdigrab -draw_mouse 0 -framerate 1 -t ($s.At + 4) -offset_x $r.L -offset_y $r.T `
            -video_size "${w}x$h" -i desktop -vf 'scale=1600:-2:flags=lanczos' (Join-Path $frames '%02d.png')
    } finally { Stop-Process -Id $telly.Id -ErrorAction SilentlyContinue; Start-Sleep 2 }
    Copy-Item (Join-Path $frames ('{0:D2}.png' -f $s.At)) (Join-Path $shots "$($s.Name).png") -Force
    "$($s.Name).png"
}
"assets/screenshots written; every frame is in $Out"

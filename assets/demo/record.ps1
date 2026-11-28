# Records the README's demo GIF (assets/demo/demo.gif): Accueil, a channel in the preview, full screen, zapping, the
# strip, the guide, and the help screen with a code typed in its boxes (five characters, so Quick Assist does not
# open). Telly opens as a 1600×900 window at the top left (--window) on France 2 (--channel), replays its keys itself
# (--keys), and ffmpeg films only that window, without the cursor.
#
# Usage:
#   pwsh assets/demo/record.ps1
#
# Requires: a Debug build (dotnet build src/Telly.App) and ffmpeg (winget install Gyan.FFmpeg). About a minute; do
# not touch the PC. Check every frame before committing (docs/how-to/record-the-demo.md).
param([string]$Exe = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Exe) { $Exe = Join-Path $root 'src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe' }
$ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
$tmp = Join-Path ([IO.Path]::GetTempPath()) "telly-demo-$PID.mp4"

# Only channels checked to play, all in the TNT row: it starts on France 2 (--channel 2). Accueil: ▶ France 3 in
# the preview › Entrée full screen › ◀ zap back to 2 › ▲ strip › Espace back to the Accueil › G guide, ▼ France 3 ›
# Échap › F1 Aide à distance, a code in its boxes › Échap. Never Échap on the Accueil itself ("Fermer Telly ?").
$keys = 'wait8000 Right wait5000 Enter wait5000 Left wait5000 Up wait3500 Space wait3000 G wait3000 Down wait4500 ' +
        'Escape wait2000 F1 wait2500 D1 wait600 B wait600 A wait600 D9 wait600 X wait3500 Escape'
$telly = Start-Process $Exe -ArgumentList "--no-setup --topmost --home --channel 2 --window 1600x900 --keys `"$keys`"" -PassThru
try {
    Start-Sleep 14 # cold start of a Debug build, then the first picture
    # The window's real rectangle in screen pixels (Windows' display scaling included).
    Add-Type -Namespace Demo -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r); [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }'
    $r = New-Object Demo.Win+RECT
    [void][Demo.Win]::GetWindowRect((Get-Process -Id $telly.Id).MainWindowHandle, [ref]$r)
    $w = ($r.R - $r.L) - ($r.R - $r.L) % 2; $h = ($r.B - $r.T) - ($r.B - $r.T) % 2
    & $ffmpeg -y -loglevel error -f gdigrab -draw_mouse 0 -framerate 12 -t 52 -offset_x $r.L -offset_y $r.T -video_size "${w}x$h" -i desktop -vf 'scale=1280:-2' `
        -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p $tmp
} finally { Stop-Process -Id $telly.Id -ErrorAction SilentlyContinue }

# 760 px wide like the other READMEs, 1.5× faster, 8 images/s, an optimised 128-colour palette (~6 MB).
& $ffmpeg -y -loglevel error -t 50 -i $tmp -vf ('setpts=PTS/1.5,fps=8,scale=760:-1:flags=lanczos,split[a][b];' +
    '[a]palettegen=max_colors=128:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle') `
    (Join-Path $PSScriptRoot 'demo.gif')
Remove-Item $tmp
'assets/demo/demo.gif written'

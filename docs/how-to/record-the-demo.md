# Record the demo and the screenshots

Use this after a visible change, to refresh the README's GIF ([`assets/demo/demo.gif`](../../assets/demo/demo.gif))
and the screenshots ([`assets/screenshots/`](../../assets/screenshots)). Like ship-it's `demo.tape`, both are made by
committed scripts, so anyone gets the same result. Install ffmpeg once: `winget install Gyan.FFmpeg`.

Both scripts open Telly as a 1600×900 window at the top left (`--window`), in a known state (`--channel`, `--home`),
replaying its keys by itself (`--keys`), and film only that window, without the cursor: nothing else of your desktop
(nor Windows' activation watermark) is recorded. Do not touch the PC while they run.

## The GIF

```powershell
dotnet build src/Telly.App
pwsh assets/demo/record.ps1
```

About a minute: Accueil, France 3 in the preview, full screen, zapping, the strip, the guide, the help screen with a
code. 760 px wide, 1.5× faster than real time, 8 images per second, an optimised palette (about 4 MB).

## The screenshots

```powershell
pwsh assets/demo/screenshots.ps1                 # all five: home, watch, guide, radio, help
pwsh assets/demo/screenshots.ps1 -Only watch     # one of them
```

One Telly run per screen, one lossless PNG frame per second, 1600 px wide. The frame kept for each screen is set in
the script (`At`); every frame stays in the `-Out` folder (default `%TEMP%\telly-shots`) to pick another one.

## Check before committing

```powershell
ffmpeg -i assets/demo/demo.gif -vf "fps=1/2.5,scale=380:-2,tile=4x4" -frames:v 1 contact.png
```

Every channel shown must play, with no black frame, no « Le direct arrive… », no web page instead of the picture,
and no advert that is not for everyone (a game rated 18 once showed up on a sports channel). If a channel of the path
misbehaves that day, change it in the script rather than committing the frame.
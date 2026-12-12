# Files and folders

Telly keeps two folders apart: the installer's, which Velopack replaces at each update, and Telly's own data, which
survives updates and, if the viewer chooses, the uninstall.

## `%LOCALAPPDATA%\Telly`: the installer's

| Path | What |
|---|---|
| `current\` | The installed version: `Telly.exe`, LibVLC, WebView2 loader, `channels.json` shipped with it |
| `Update.exe` | Velopack's updater and uninstaller |
| `packages\` | Downloaded updates waiting to be installed |

Velopack owns this folder: never write in it.

## `%APPDATA%\Telly`: Telly's data

| Path | What |
|---|---|
| `prefs.json` | Choices of the welcome and the Réglages (town, start-up, background, accent, text size, quality…) |
| `favorites.txt` | Favourite channel ids, one per line |
| `last-channel.txt`, `last-tv-channel.txt` | Where Telly reopens, and where « Retour à la télé » goes from the radio |
| `channels.json` | The last downloaded channel list whose signature was verified; used at the next start |
| `imports\` | Lists added by the viewer (`index.json` + one `.m3u` each) |
| `journal\` | One file per day (JSON lines), kept 30 days |
| `epg\` | The TV guide (`xmltv_tnt.zip` from xmltvfr.fr), refreshed when older than 12 h |
| `logos\` | Channel logos, downloaded once |
| `WebView2\` | The web view's profile (cookies of the official players) |
| `diagnostic.log`, `startup-error.log` | Details of unexpected errors |
| `uninstall-choice.txt` | Written by Telly's uninstall screen for the uninstaller (keep or erase) |

`TELLY_DATA_DIR` moves this folder elsewhere (tests, portable use): see [Command line](command-line.md).

## Windows settings

| Where | What |
|---|---|
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `Telly` | « La télé démarre toute seule »: present only when chosen |

## Outside the PC

| Where | What |
|---|---|
| `%USERPROFILE%\.telly\channels-signing-key.pem` | The maintainer's private Ed25519 key (never on a viewer's PC, never committed) |
| `CHANNELS_SIGNING_KEY`, secret of the `channels` environment | The same key, for the nightly workflow (written by GregoireF/iac) |

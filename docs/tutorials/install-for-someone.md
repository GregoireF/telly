# Install Telly for someone

In this tutorial you install Telly on a relative's PC, go through its welcome, and check the three things they will
use every day: the TV, a channel change, and the help screen. Allow fifteen minutes. You can do it in person, or
remotely with [Quick Assist](../how-to/help-remotely.md).

You need a Windows 10 or 11 PC (64-bit) with an internet connection. No administrator rights are needed.

## 1. Download and run the installer

1. Open the [latest release](https://github.com/GregoireF/telly/releases/latest) and download
   **`Telly-win-Setup.exe`**.
2. Run it. Windows may show **"Windows a protégé votre ordinateur"**: Telly's installer is not code-signed yet
   (see [ADR 0002](../adr/0002-velopack-and-github-releases.md)). Click **Informations complémentaires**, then
   **Exécuter quand même**.

   To be sure the file is the one built by this repository, check it before running it:

   ```powershell
   gh attestation verify Telly-win-Setup.exe -R GregoireF/telly
   ```

3. The installer needs no questions: Telly lands in `%LOCALAPPDATA%\Telly`, adds a Start menu entry, and opens.

## 2. Go through the welcome

Telly opens a five-step welcome, in big text. Answer it with your relative if you can: the choices are theirs.

1. **Bienvenue**: what Telly is.
2. **Vos chaînes préférées**: BFMTV, CNews and L'Équipe are ticked; tick the ones they watch. They come first.
3. **Town**, for the weather in the corner of the Accueil. Only the name typed is used (Open-Meteo).
4. **« La télé démarre toute seule »**: choose **Oui, toujours** for someone who should never have to look for it.
5. **« 4 touches à retenir »**: ◀ ▶, a number, Entrée, and F1 for help. Then the TV starts.

## 3. Watch, change channel, come back

1. The last channel opens full screen. The first time, it is the first favourite.
2. Type **`2`**: France 2 opens; a small card shows its number and name for three seconds.
3. Press **◀** or **▶**: the previous or next channel of the same category.
4. Press **▲**: the strip shows the categories and the tiles. It hides by itself after five seconds.
5. Press **Échap** (or Espace): the **Accueil** opens. Move with the arrows and press **Entrée** on a tile.

Show your relative only these keys at first: the numbers, ◀ ▶, and the volume (`+` `−`). Everything else can wait.

## 4. Try the help screen together

1. Press **F1**. The screen « Aide à distance » explains the three steps.
2. On your own PC, open Quick Assist and choose **Aider quelqu'un**: it shows a six-character code.
3. Read the code to your relative. They type it in the six boxes of Telly (or paste it with `Ctrl+V`).
4. Telly opens Quick Assist on their PC, writes the code there and sends it. They click **Autoriser**.

You now know the whole loop. The [help guide](../how-to/help-remotely.md) covers the details and what to do if a step
fails.

## What you did

- Installed Telly for the current user, with updates that will come by themselves.
- Chose favourites and start-up with your relative.
- Used the three daily gestures: a number, ◀ ▶, the Accueil.
- Ran a remote-help session from Telly's own help screen.

Next, for you as the helper: [Troubleshoot](../how-to/troubleshoot.md) explains the journal and the Diagnostic
screen you will use over Quick Assist.

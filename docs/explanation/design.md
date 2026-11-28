# Designing for an elderly viewer

Telly's screens were designed for one viewer who is not at ease with a PC, and checked against them. These rules came
out of that work; any change to the interface should keep them.

## One screen at a time, nothing to learn

- Telly opens on the picture. Every other screen (Accueil, guide, radio, help, Réglages) comes back to the picture with
  `Échap`.
- Four keys are enough for everyday use: ◀ ▶, a number, `Entrée`, `F1`. The welcome teaches only those.
- Remote-control habits are kept: numbers like on a TV (1 then 3 for BFMTV), ◀ ▶ to zap, `Entrée` to confirm.

## Nothing that looks like a dead end

- No Windows dialog ever: errors become a calm message over the picture, with what Telly is doing about it
  (« Reconnexion… », « Telly reprendra tout seul »).
- Every question has a **safe default**: « Fermer Telly ? » defaults to « Continuer à regarder », uninstalling defaults
  to keeping the channels, `Échap` always picks the safe answer.
- What looks like a field is a field. The help screen's six boxes invited typing; when they did not accept it, the
  viewer was stuck. They now take the code, and Telly carries it to Quick Assist
  ([ADR 0006](../adr/0006-quick-assist-bridge.md)).
- Keys never do something surprising on the wrong screen: on the help screen, letters and digits fill the code; they
  do not change the channel, mute, or open the Réglages.

## Big, calm, readable

- Text at 24 px and more, messages at 48 px, high contrast, a single accent colour (amber), dark backgrounds.
- No information carried by colour alone; numbers are always written.
- Animations are fades and short slides only.
- The interface is laid out on a 1280×720 grid scaled to the screen, so it looks the same on every PC.

## Telly never fights the viewer

- It never takes the keyboard from another app, and steps aside (minimised, the TV still playing) when Quick Assist
  opens.
- After four hours without a key, it asks « Vous regardez toujours ? » and then pauses, to save the connection;
  any key resumes.
- Updates install when Telly closes or during that pause, never while someone watches.

## What the screens are

| Screen | Purpose |
|---|---|
| Picture | The channel, full screen; a small card when zapping |
| Strip | Categories and tiles over the picture, for a quick change; hides after 5 s |
| Accueil | Rows of tiles by category, the live in a preview, the time and the weather |
| Guide | Channels of a category with what is on now and next; typing searches a show |
| Radio | Stations with their logo, filters Info / Musique / Culture |
| Aide à distance | Three steps and six boxes for the helper's code |
| Réglages | My channels, added lists, background and colours, weather and time, start-up, help and diagnostic, uninstall |

Screenshots: [Accueil](../../assets/screenshots/home.png), [full screen and strip](../../assets/screenshots/watch.png),
[guide](../../assets/screenshots/guide.png), [radio](../../assets/screenshots/radio.png), [help](../../assets/screenshots/help.png).

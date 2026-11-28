# Help someone remotely

Use this when your relative calls because something is wrong and you want to see and control their screen. Telly
uses Windows **Quick Assist**, which ships with Windows 10 and 11.

```mermaid
sequenceDiagram
    actor H as You (helper)
    actor V as Your relative
    participant T as Telly
    participant Q as Quick Assist (their PC)
    H->>H: Quick Assist › Aider quelqu'un › code (e.g. 1BA9XZ)
    H->>V: reads the code on the phone
    V->>T: F1, then types or pastes the code in the six boxes
    T->>Q: opens Quick Assist, writes the code, presses « Soumettre »
    Q->>H: connection request
    H->>Q: you accept, then they click « Autoriser »
    Note over T: Telly steps aside (minimised), the TV keeps playing,<br>and comes back when Quick Assist closes
```

## Steps

1. **On your PC**, open Quick Assist and choose **Aider quelqu'un**. Sign in with your Microsoft account if asked.
   Quick Assist shows a six-character **security code**, valid for ten minutes.
2. **Call your relative** and ask them to press **F1** (or the **Aide** button at the top right of the Accueil).
3. **Read them the code.** They type it in the six boxes of Telly's help screen. If they received it by text message,
   they can copy it and press `Ctrl+V` in Telly. `Retour arrière` erases a character.
4. At the sixth character Telly opens Quick Assist, writes the code in its box and sends it. Nothing to click there.
5. **Accept** the request on your side, choose to take control, and ask them to click **Autoriser**.

When you close the session, Telly comes back full screen on its own.

## If a step fails

| What you see | What to do |
|---|---|
| Telly says « Code copié : collez-le (Ctrl+V) dans la case de l'Assistance rapide » | Telly could not find Quick Assist's box within 20 s (another Quick Assist window was open, or a new version renamed it). Ask them to click in Quick Assist's code box and press `Ctrl+V`. |
| « Assistance rapide est introuvable » | Quick Assist was removed. Install it from the Microsoft Store (`winget install 9P7BP5VNWKX5`), or use another tool. |
| The code is refused | It expired (ten minutes) or was misread: ask for a new one in your Quick Assist. |
| Your Quick Assist shows the code screen and nothing happens | That screen is yours: the code is only typed on **their** PC. |

## Why it is built this way

The six boxes were drawn to invite typing, and an elderly viewer naturally types where they are told. So the boxes
are real: Telly keeps the code, and writes it into Quick Assist through Windows UI Automation (the interface screen
readers use). Nothing is sent anywhere else. See [ADR 0006](../adr/0006-quick-assist-bridge.md).

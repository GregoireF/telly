# 0006 · Remote help through Quick Assist, the code typed in Telly

- Status: accepted, 2026-11-27
- Deciders: the maintainer

## Context

Remote help uses Windows Quick Assist, which ships with Windows. The helper gets a six-character code and the viewer
must type it in Quick Assist's small box. Telly's help screen showed six big boxes under « Tapez son code »; the viewer
typed the code there, where nothing received it, and Telly even used the letters as commands (a digit changed the
channel, `M` muted, `R` opened the Réglages). Separately, Telly took the keyboard back from Quick Assist when it
stepped aside.

## Decision

- The help screen's design stays. Its six boxes are **real**: letters and digits fill them, `Ctrl+V` pastes,
  `Retour arrière` erases; on that screen no key acts on the TV.
- At the sixth character (or `Entrée`), Telly opens Quick Assist, finds its code box and its « Soumettre » button
  through **Windows UI Automation** (by their automation ids, `passcode-input-field` and `passcode-submit-button`),
  writes the code and submits it.
- If the box is not found within 20 s, the code is put on the clipboard and Telly says to paste it.
- Telly never takes the keyboard from another app ([`FocusPolicy`](../../src/Telly.Core/FocusPolicy.cs)), and comes
  back full screen when Quick Assist closes.

## Consequences

- One gesture for the viewer: type what the helper reads. Tested end to end on 2026-11-27 (« Connexion en cours… En
  attente de l'acceptation »).
- Depends on Quick Assist's automation ids; a new Quick Assist may rename them. The fallback (first edit box, then the
  clipboard) keeps the flow working, and the journal says which path was taken.

# Telly documentation

These docs follow [Diátaxis](https://diataxis.fr/): each page answers one kind of need, so you know where to look.
Diagrams are written in [Mermaid](https://mermaid.js.org/) and render on GitHub.

```mermaid
flowchart LR
    subgraph Learning["When you are learning"]
        T["Tutorials<br>learn by doing"]
        E["Explanation<br>understand why"]
    end
    subgraph Working["When you are working"]
        H["How-to guides<br>get a task done"]
        R["Reference<br>look it up"]
    end
    T -. practice .- H
    E -. theory .- R
```

| You want to… | Read |
|---|---|
| **learn** by doing it once, start to finish | [Tutorials](#tutorials) |
| **get one task done** | [How-to guides](#how-to-guides) |
| **look up** a key, a field, a file, a flag | [Reference](#reference) |
| **understand why** Telly works the way it does | [Explanation](#explanation) and the [decision records](adr/README.md) |

## Tutorials

- [Install Telly for someone](tutorials/install-for-someone.md): from the download to the first evening of TV, for
  the person who sets Telly up for a relative.
- [Develop Telly](tutorials/develop-telly.md): build it, run it, test it, change something small and see it.

## How-to guides

- [Help someone remotely](how-to/help-remotely.md): take control of their PC with Quick Assist, from Telly.
- [Add or fix a channel](how-to/add-or-fix-a-channel.md): edit `channels.json` and check the new stream.
- [Release a version](how-to/release.md): tag, approve, and let installed copies update themselves.
- [Rotate the signing key](how-to/rotate-the-signing-key.md): replace the Ed25519 key of the channel list.
- [Troubleshoot](how-to/troubleshoot.md): a channel that cuts, a blurry picture, help that does not open.
- [Record the demo](how-to/record-the-demo.md): the README's GIF and the screenshots of these docs.

## Reference

- [Keyboard and mouse](reference/keyboard-and-mouse.md): every key, screen by screen.
- [Channel format](reference/channel-format.md): the fields of `channels.json`.
- [Files and folders](reference/files-and-folders.md): where Telly keeps what, and what the installer owns.
- [Command line](reference/command-line.md): arguments and environment variables (mostly test hooks).
- [Workflows](reference/workflows.md): every GitHub Actions workflow and what it guards.

## Explanation

- [Why Telly](explanation/why-telly.md): the problem it solves, and for whom.
- [Architecture](explanation/architecture.md): the parts and how a channel reaches the screen.
- [The signed channel list](explanation/signed-channel-list.md): how the list fixes itself every night, safely.
- [Picture quality](explanation/picture-quality.md): what decides how sharp the picture is.
- [Channel sources](explanation/channel-sources.md): which streams Telly plays, and which it refuses.
- [Designing for an elderly viewer](explanation/design.md): the rules behind every screen.
- [Decision records](adr/README.md): the choices made, with their reasons and consequences.

What is planned: the [roadmap](ROADMAP.md).

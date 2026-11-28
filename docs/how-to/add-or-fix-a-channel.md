# Add or fix a channel

Use this when a channel's address changed, a channel should be added, or one should go. Every channel lives in a
single file, [`src/Telly.App/channels.json`](../../src/Telly.App/channels.json); the fields are in the
[channel format](../reference/channel-format.md) reference.

## 1. Find a clean source

Telly only plays free, official streams ([why](../explanation/channel-sources.md)). In order of preference:

1. the broadcaster's own player API (`francetv`, `arte`, `tf1`, `dailymotion` on the broadcaster's verified account);
2. an HLS address the broadcaster or its distributor publishes (`hls`), ideally with several qualities;
3. the official live page, played in Telly's web view (`page`), when nothing else exists.

Check what a stream really offers before choosing it:

```powershell
curl.exe -s -L "https://…/master.m3u8" | Select-String RESOLUTION
```

Prefer the source with the highest resolution (up to 1080p) and several steps for weak connections. If two sources
are clean, put the better one in `url` and the other in `backup`: Telly switches to it when the first one fails.

## 2. Edit `channels.json`

- **Fix an address**: change `url`, and say in `provenance` where the new one comes from and when you checked it.
- **Add a channel**: copy a channel of the same `type`, give it a unique `id` and a free `number` (TNT numbers below
  100, radios 101–199, curated free channels 200 and up), its `category`, and a `logo` in https.
- **Remove a channel**: delete its entry.

Keep every address in `https://`. The only exception is a host that has no https at all, kept on purpose: add its
`id` to `ChannelFeed.HttpOnly` in [`ChannelFeed.cs`](../../src/Telly.Core/ChannelFeed.cs), or installed copies
would refuse the whole list.

## 3. Check it

```powershell
dotnet test                                   # unique ids and numbers, categories, https, no kids' channels
pwsh build/check-channels.ps1                 # every stream answers, best picture per source, signs the list
```

The script writes `channels/report.md` (git-ignored) with one line per channel: its state, its best picture, its
backup. Then watch the channel for a minute in Telly:

```powershell
dotnet build src/Telly.App
src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe --no-setup --channel 46 --window 1280x720
```

Ten seconds after the picture comes, the journal of the day (`%APPDATA%\Telly\journal`) has a line like
`image 1920×1080 · plafond 1080p`: the real size of the picture, measured, not guessed.

## 4. Ship it

Open a pull request. Once it is merged into `main`, the [channels workflow](../reference/workflows.md) runs at once:
it tests the list again, signs it and publishes it on the `channels` branch. Installed copies use it at their next
start, with no new release.

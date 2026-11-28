# Why Telly

## The evening that kept going wrong

Telly started with one person: an elderly relative who watches the news and sport live, every day, on a modest
Windows PC. There is no TV set in the house. The channels are free, so the PC should be enough.

It was not. Each evening went the same way:

- find the channel's website, then its live page;
- refuse the cookies, close an advert, find the player, put it full screen;
- watch the picture freeze after a while, reload the page, start again;
- and when a window appeared that made no sense, stop, and phone for help.

None of this is the viewer's fault. A news website loads the video, the adverts, a dozen trackers and the consent
scripts all at once, on a machine that was never meant for it. The live stream itself is light; everything around it
is not.

## What the problem really is

The obvious answer, "a better browser" or "a bookmark", does not touch the real issues:

| What hurts | Where it comes from |
|---|---|
| Too many clicks | The website is built to show pages and adverts, not to play one channel |
| Freezes and reloads | The web player on a weak PC, plus a network that varies (ADSL, fibre, phone hotspot) |
| Dead ends | Any unexpected dialog: consent, update, error |
| Remote help is hard | The helper must explain, over the phone, where to click to share the screen |

So the job is not "play a stream". It is: **open on the TV and stay there, heal by itself, and make help one step**.

## What Telly does about it

- **No clicks to start.** Telly opens on the last channel, full screen, at PC start-up if wanted.
- **A real player.** The same official streams, read by LibVLC with hardware decoding, use a fraction of what the
  website needs. Telly picks the best picture the source offers, steps down when the network struggles, and climbs
  back up.
- **It heals itself.** A frozen picture restarts quietly; a dropped stream is retried with a calm message and a
  countdown; a channel with a second source switches to it. No error box, ever.
- **Help in one step.** The helper reads a code on the phone; the viewer types it in six big boxes; Telly does the
  rest in Quick Assist.
- **It stays right without anyone.** A GitHub Action tests every stream each night and publishes a signed list.
  When a broadcaster changes an address, installed copies are fixed the next day, with no reinstall.

## For whom

| Who | What they need |
|---|---|
| The viewer: not at ease with a PC | One button, full screen, big text, French, nothing to configure |
| The helper: family, often far away | Nothing to maintain, a journal to read, remote help that works |
| Anyone in the same situation | Seniors, expatriates on a laptop: the same, installable without a technician |

## What Telly will not be

- Not a media centre: no recording, replay or video on demand.
- Not a way around anything: no paid channels, no DRM, no restreams of unknown origin, no ad blocking inside
  official players ([channel sources](channel-sources.md)).
- Not watching you: no account, no telemetry, nothing sent about the viewer.

The rules behind each screen are in [Designing for an elderly viewer](design.md).

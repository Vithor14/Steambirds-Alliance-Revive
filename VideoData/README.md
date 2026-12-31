# VideoData

The gameplay videos of Steambirds Alliance that the project knows, and what was already read of them, so that nobody has
to read a video twice. The Release Tools and the Steambirds Video Analyser bring it into their own videos when they open;
the Video Analyser can also download the newest one from GitHub ("Get new analyses"). *(reviewed 30/12/2026)*

| File | What |
|---|---|
| `videos.json` | the list: one video per line. `off` says why a video is left out; `retired` lists videos taken off the list (a program drops those it did nothing with) |
| `readings\<video>.json` | what an AI read in the video |
| `reference\<video>.json` | readings made by hand (the ground truth) |
| `closeups\<unit>.json` | close looks at a unit |
| `index.json` | every file with its hash, and when the set was written |

**Do not edit these files by hand.** The maintainer's Release Tools write them from what is on the maintainer's screen
(`ReleaseTools\Videos\SharedExport.cs`): they only add and update, never delete. To take a video off the list, add its id
to `retired` in `videos.json` and remove its line and its files. *(reviewed 30/12/2026)*

Left out of every file: the videos' own files, tokens and costs, warnings and the lines heard in a video. Videos that are
not on YouTube (files of your own) are never written. *(reviewed 30/12/2026)*

What players send with *Send my analyses* does not arrive here by itself: the maintainer takes it in first, in the Release Tools
(*Received*). More: `docs\video-analyser.md`. *(reviewed 30/12/2026)*

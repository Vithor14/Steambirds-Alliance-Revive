# Steambirds Video Analyser

Last reviewed: 30/12/2026.

The videos part of the Release Tools, for everybody: it reads gameplay videos of Steambirds Alliance with AI and notes which
enemies show up, and when, so that their AI can be made or checked against what the game did. Players can send what they read
to the community server. It ships in the release from 0.20.2.

## Use

### Opening it

Double-click **`Steambirds Video Analyser.exe`** in the launcher's folder (the release, or `Launcher\dist` of a testing copy).
It needs the Microsoft Edge WebView2 Runtime (part of Windows 11 and of Edge) and can be open together with the launcher. It
is in Portuguese (Brazil), English, Spanish, French or Simplified Chinese: the first time in the launcher's language (else
Windows'), or English when that is none of these; *Settings* changes it, and the AIs write their close looks in it. The
translations were made with AI and no native speaker has reviewed them. *(reviewed 30/12/2026)*

It reads the unit names and pictures from your own copy of the game, so finish the launcher's first-time setup once. Without
those files it still shows the videos and the analyses that came with it, but it cannot read new ones, and it says so.
*(reviewed 30/12/2026)*

### What it has

*Videos*, *Queue*, *Analysis*, *Units*, *Zones*, *Ground truth* and *Settings*, as in `docs/release-tools.md`, without the
maintainer's parts (the package for Claude Code and the video index). Nothing of the maintainer's is inside: each player types
their own AI keys, in *Settings*, and they are kept encrypted by Windows for that account. *(reviewed 30/12/2026)*

- **The list comes filled.** The videos the project knows and everything already read of them come with the program, so nothing
  has to be read twice. *Get new analyses* downloads the newest ones from GitHub (only the files that changed). What you
  changed stays yours. *(reviewed 30/12/2026)*
- **Videos from YouTube as files.** Only Gemini opens a YouTube link; other AIs need a file. With `yt-dlp` installed
  (`winget install yt-dlp.yt-dlp`, which brings ffmpeg and deno), *Download* on a video gets it (720p at most, about 1.3 GB per
  hour of video), and a queued video is downloaded for those AIs when one of them has nothing else to read and deleted once
  read (*Settings > Download videos for your other AIs*). A file you attach yourself is never deleted. *(reviewed 30/12/2026)*

### Sending your analyses

*Send my analyses* sends what you read that the shared set does not have: your finished readings, the ones you made by hand,
your close looks, the videos you added and the looks for cuts, with your pilot name from the launcher. Nothing else of yours
goes: no files of videos, keys, settings or token counts, and a reading still going on waits. Nothing is sent by itself.
*(reviewed 30/12/2026)*

It goes to the community server (the address in the launcher's server list), which keeps it for the maintainer to review.
When that server is closed or does not take analyses, the program saves a `.zip` in `video-analyser-data\to-send\` and offers
to show it: pass it to the maintainer on Discord. *(reviewed 30/12/2026)*

### Where your data is

`video-analyser-data\` in the launcher's data folder (the launcher's folder, or RecompLauncher's `recompdata`): your list,
readings, settings, keys and downloads. An update replaces `video-analyser\` (the program's pages and the shared set) and leaves
your data. Close the program before updating: the launcher asks. *(reviewed 30/12/2026)*

## Development

- It is built from the sources of the Release Tools with `VIDEOANALYSER`: `VideoAnalyser\VideoAnalyser.csproj`, a library inside
  the launcher that leaves out the `*.Tools.cs` files and the maintainer's pages (`web\js` of *Scripts*, *Differences* and the
  others). Buttons of the maintainer that sit on a shared screen carry the CSS class `tools-only`. *(reviewed 30/12/2026)*
- `SteambirdsLauncher.exe --video-analyser` runs it (`Launcher\Core\VideoAnalyserStart.cs`, which passes the data folder, the
  language, the pilot name, the community server and the repository). `Steambirds Video Analyser.exe` is a small net46 program
  (`VideoAnalyser\Start\`) that starts the launcher that way. *(reviewed 30/12/2026)*
- `Build launcher.ps1` and `Build launcher release.ps1` build that small program and put `video-analyser\` (pages, texts and
  `shared\`, a copy of `VideoData\`) beside the launcher. `recomplauncher.json` lists the player's data as saves.
  *(reviewed 30/12/2026)*
- **Languages.** The texts are the English ones of the Release Tools' code; `video-analyser\lang\` holds the Release Tools'
  `pt-BR.json` and the analyser's own `es`, `fr` and `zh-CN` (`VideoAnalyser\lang\`, only the texts it shows), which
  `tools\check_translations.py` checks. *(reviewed 30/12/2026)*
- **The shared set** is `VideoData\` of the repository (see its README). The maintainer's Release Tools write it; every program
  brings it into its own videos at start (`Videos\SharedSync.cs`, a three-way merge with what was brought before, so your own
  changes stay) from the newest of the copy it came with and the one downloaded. *(reviewed 30/12/2026)*
- **A send** is a zip with `manifest.json` (`from`, `program`, `sent`, `videos`) and `readings\`, `reference\` and `closeups\`
  files in the shared form (`Videos\Contribution.cs`). The server (`Server\Admin\VideoInbox.cs`) takes it at
  `POST /revive/videoanalyser` while `network.json` `videoInbox` is true (20 MB at most, one send per address every 30 s, 300
  files or 300 MB kept) and opens nothing; the Release Tools check the content when the maintainer imports it
  (`docs/release-tools.md`, *Received*). *(reviewed 30/12/2026)*

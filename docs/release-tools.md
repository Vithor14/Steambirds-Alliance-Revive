# Release Tools

Last reviewed: 30/12/2026.

The maintainer's window for building, sending and checking releases, and for reading gameplay videos. It lives in
`ReleaseTools\`, and the maintainer's screens **never go into a release**. The videos screens are also a program for everybody,
the *Steambirds Video Analyser*, which ships in it (`docs/video-analyser.md`). The `.ps1` scripts in `scripts\` stay the source of
truth and keep working on their own: the program runs them, it does not replace them. *(reviewed 30/12/2026)*

## Use

### Opening it

Run `Open release tools.ps1` (right-click > *Run with PowerShell*), the one script in the root of the project. It builds the
program into `ReleaseTools\data\app` when its code changed and opens it; a second run brings the open window to the front. It
needs the .NET 8 SDK and the Microsoft Edge WebView2 Runtime (part of Windows 11 and of Edge). The window is in Portuguese or
English (*Settings > Appearance > Language*); screens and buttons are named here as in the code, in English.

### What works now (phases 0 to 6)

- **Home:** the version in progress, the last tagged release and what needs you: a testing copy older than the project,
  project files your testing copy has not got, settings to check before a release, settings files listed wrong for the release, a
  last run that failed, commits to get or to send, files not committed. The release trail shows the nine steps of *Publish*.
- **Scripts:** a button for each script of `scripts\` with its options, its output in a console with the colors of `Write-Host`,
  its questions as buttons or a field, *Stop*, and the log of each run. A script the program does not know shows up with a
  plain *Run* button.
- **Differences:** what the project, your testing copy and the last release have that the others do not (below).
- **Defaults:** what each setting is worth in the release, who gets it, and setups to try in your test (below).
- **Publish:** the nine steps of a release checked one by one, with the install and update proofs (below).
- **Videos, Queue, Analysis and Units:** which enemies show up in gameplay videos, and when (below).
- **Ground truth:** how much each AI gets right, on a recording of your own (below).
- **Zones:** how much of each place has an AI and was seen on video, skipping a zone, map outlines and the video index
  (below).
- **Received:** the analyses that players sent from the Video Analyser (below).
- **Settings:** theme (dark, light or as Windows), language, Windows PowerShell 5.1 or PowerShell 7, the folders it uses, the API
  keys, what to skip in videos and the limits of each Gemini model.
- **Ctrl+K** finds a screen, a script, a unit or a video; **Ctrl+'** opens the console from any screen.

### Running a script

- **One at a time.** Closing the window while a script runs asks first, then stops it.
- **Options** of each script are checkboxes and fields (only build the content, skip the server, only list, the commit
  message, the version...), the same as its command-line switches.
- **Questions** become Yes/No buttons, or a field with the script's default. Some can be answered before running (*Answers
  given ahead*), so the script does not stop. "Press Enter to close" and "everything ok?" are answered by the program.
- ***Clean the project*** has *only list* on until you turn it off. A real clean still asks, with *No* selected.
- **The content window** opens only from *Compare content*; the program says the script is waiting in its window and can bring
  it to the front. Building and sending no longer open it: they bring the project's changes into the testing copy by themselves
  and leave yours as they are.
- A run ends **with errors** when the script fails, exits with an error code or writes a line in red, and **with warnings**
  when it has warning or error lines but did not fail. The first error stays on top of the console, one click from its place.
- ***Send to GitHub* first shows what would be sent** (everything `git add -A` would commit, and the commits not pushed yet) and
  points out game files, password and player files, keys and webhook addresses (only the file and the kind are shown, never
  the value), large files, new pictures and forgotten copies. With something serious, sending stays disabled until you say
  you checked it. A commit message is required.
- ***Build the release zip* asks for a confirmation**, then runs the script, which keeps its own checks and also stops when
  this program is in the zip.

**Pushing, building a release and publishing it happen only on your click:** nothing in the program starts them by itself.

### Differences

Two views: **project and my test** (`Server\` against `Launcher\dist\server`) and **project and release** (everything that came
in since the last tag). Maps, rooms, AI, formations, loot tables and settings, grouped by kind, each with its status (missing or
old in the test, changed or new in the test, changed in both, removed from the project...), who gets it, and what differs
(settings files key by key, AI files by field).

- The actions of a file: *Use the project's*, *Send to the project*, *Copy and delete the previous*, *Add the new keys*, *Delete
  from test* or *from the project*, *Restore in test*, *Leave as it is*, and for two AIs of one unit, which to keep. Each one can
  be undone; what it replaces is copied to `_backup` first, and what it changes in `Server\` gets a line in
  `docs\notes\pending-notes.md`.
- *Update my testing copy* brings every file your test has an older version of.
- While a setup is on, a settings file it changed does not offer to go to the project.
- A click answers at once: the row, the side panel and the title say what is being done, the next file is selected, and more
  choices can be clicked while it runs (they wait their turn). A choice that could not be done (a file in use, a folder in
  the way) says which file and why. *(reviewed 30/12/2026)*

The comparison itself is `tools\content_sync.ps1`, the same one the build uses. It is loaded once and stays open while the
window is, so only the first comparison reads every file. *(reviewed 30/12/2026)*

### Defaults

For every setting of the host's settings files: what **goes in the release** (the file in `Server\`), **who gets it** (a new
install, and whoever updates from an earlier version), and what your testing copy and the last release have.

- **To check:** what is new since the last tag, what is different on purpose for whoever updates, and what changed since the tag.
- Change a value and **Save in the project** writes it into `Server\`, keeping the file's comments, with a line in
  `pending-notes.md`; the toast undoes it. Lists (dungeons, events...) are read here and edited in the launcher or in the file.
- **Different in my test:** bring a value of yours into the release, or keep them as a setup. It also says when your test has
  `world-enemies.json` (the AI and formation chosen for each biome), which no release takes.
- **Setups:** a name and only the values it changes. *On in my test* writes them into the settings files of
  `Launcher\dist\server` (a bar at the bottom says so while it is on); turning it off puts back what was there, except files
  changed since, where it restores key by key and lists what it left. *Use as the release default* loads the values as unsaved
  changes, so you see who gets each one before saving. A setup never reaches a release by itself.
- **Release files:** the settings files and the lists that name them by hand (release script, launcher reset,
  `recomplauncher.json`, `docs\adding-content-to-the-release.md`), flagging what is missing from one.

### Publishing a release

*Publish* walks the nine steps of the recipe in `docs\releasing.md` (which stays the source of truth), each read from the
project and from GitHub with what is missing. When the program opens it runs `git fetch --tags origin`, which only adds tags and
moves `origin/*` (nothing of the work tree or of your branches), so "the last release" is the one on GitHub; *Check again* runs
it too. *(reviewed 29/12/2026)*

1. **Project up to date:** on `main`, nothing on GitHub your `main` lacks, the version the same in the launcher, the two notes,
   `CLAUDE.md` and `CHECKLIST.md`, and every AI, behavior and formation file saying how it was made (the zip script stops on
   one that does not).
2. **Who to thank:** from the commits, the pull requests merged since the last release came out and the `author` of the content
   files changed, minus you and the project; and whether each one is in both notes' *Thanks* and in the README's *Credits*.
   *Copy the thanks* puts drafts on the clipboard; *I checked who to thank* marks it, asked again when the list changes.
3. **Notes and translations:** the short text against its 4,096 characters, lines still waiting (`pending-notes.md`, or noted
   at the start of the cycle), `tools\check_translations.py`, and the release notes as players read them. *Put today's date*
   opens the date (today, or the day you choose) and shows the changes first (both notes, `CLAUDE.md`, `CHECKLIST.md`), with
   undo. Once dated, the button stays as *Change the date*: another day, or *Take the date off*, which puts the lines back as
   they were. *Copy the translation request* is a
   message for Claude Code.
4. **Build and test:** the five builds and four launcher self-tests of the recipe, asked again when a file changes after. It
   also builds Release Tools itself, which uses some of the launcher's files: if that fails it only warns, and *Publish* is
   not held back for it.
5. **Commit:** the files not committed and the commits since the last release; *Commit (without sending)* is *Send to GitHub*
   with *Only commit* on.
6. **Build the zip** (your click) runs *Build launcher release*, then the two proofs run on that zip, in
   `%TEMP%\SteambirdsProofs` (deleted when they pass, kept when they fail); a result counts only for the zip it ran on.
   - **Installation:** unpacked into a new folder, checked for game and player files, given the game data of your testing copy
     (never its accounts or settings); the launcher opens (`--startup-selftest`) and the server answers, on other ports.
   - **Update:** the previous version is installed and opened, changed as a player would (a content file deleted, others
     edited, a server name, an account, an AI of their own) and updated with its own updater; then what was the player's stayed,
     what the release brings arrived and the server opens with the player's data. It takes the previous zip from `Release\` or
     downloads it (*Download <version>*, about 150 MB) and checks it against the published one. A launcher window shows for a
     few seconds, and Windows may ask about the firewall the first time.
7. **Send to GitHub** (your click): what would go, as *Send to GitHub* shows it.
8. **Publish the release** (your click): `gh release create <version>` with the zip and the short notes, which needs the GitHub
   CLI signed in. It stays locked until steps 1 to 7 are ready; *Publish anyway* asks you to type the version. The
   repository's workflow tells Discord.
9. **Check and open the next cycle:** the release is the latest with its zip, the Discord run; *Start next cycle* sets the next
   version in the launcher, writes the two new notes with what waited in `pending-notes.md` and updates `CLAUDE.md` and
   `CHECKLIST.md` (shown first, can be undone).

### Videos

For finding where each enemy shows up in gameplay videos, so that its AI can be made or checked against what the game did.
No picture of a video or of the game goes into the project. What the project keeps is links, times and what was read: the
video index (below) and `VideoData\`, the videos and analyses everybody gets (below). *(reviewed 30/12/2026)*

- **Videos:** the list. Add YouTube links (one per line), search YouTube (with a YouTube Data API key), choose a video file of your
  own (from OBS, for example; an mkv, flv or avi gets an mp4 copy without re-encoding, which needs `ffmpeg`) or *Import* a
  list of videos or a reading made by hand. *Get new analyses* brings the newest shared videos and analyses from GitHub.
  Filters by status, place and channel;
  several at once with Shift+click or Ctrl+A; *Ignore* leaves a video out, with its reason.
- **Queue:** the videos waiting; pause, reorder, remove, and choose the AI of each. The queue and what was sent today are
  on disk, so closing the window loses nothing.
- **Analysis:** the video next to a redraw of what the AI understood, a timeline of the scenes and units, the questions it has
  and your corrections. A reading made by hand is kept apart, and the AI's answer is compared with it: how many of its units the
  AI found, and how many of the AI's are in it. In a narrow window the video keeps the smallest size YouTube's player allows
  (200 pixels tall) and the redraw gets narrower.
- **Correcting one plane:** a correction is of a unit, so it changes every plane the AI gave that unit, in the frame or in the
  video. Where it took two different units for one, click a plane in the redraw: under its unit, *Swap…* and *Not here* change
  that plane alone, in that frame. *(reviewed 31/12/2026)*
- **What you corrected, by AI:** *Mark as checked* closes a video. Beside each AI, on *Queue* and *Ground truth*, the program
  shows how many units you took out, added or swapped in the videos you checked. It is a count, not a score: what you did not
  look at may be wrong too. A reading made by hand, and a video two AIs read, count for none. *(reviewed 29/12/2026)*
- **Units:** every enemy with the videos and seconds it shows in, what it shows up with, and the ones seen that have no AI.
  *Open its AI* opens your testing copy's launcher on it, in the *Enemy AI* tab with that unit (a launcher already open there
  switches to it). It needs a testing copy built from this version: the program says so when it is older.
- **Videos edited from cuts** (guides, montages, highlights, with or without voice) are left out without being read: nothing
  can be decided from them. Before a video is read, its first 5 minutes are looked at (a frame every 5 s at low quality, with
  the transcript of what is said; where Google takes no transcript, the sound). *Bring back* keeps a video, *Check for cuts*
  looks without reading, and *Settings > Leave out videos edited from cuts* turns it off.
- **The file of a video.** Only Gemini opens a YouTube link; the other AIs need a file. *Download* on a video gets it with
  `yt-dlp` of this PC (`winget install yt-dlp.yt-dlp`, which brings ffmpeg and deno), at 720p at most, and the file stays. With
  *Settings > Download videos for your other AIs* on, a queued video is downloaded for them when one has nothing else to read,
  and deleted once read; a refusal by YouTube pauses the downloads for 2 hours. Or attach a file of your own: *Attach its file*
  on the video, or *Attach files* for a whole folder (matched by the video's id in the name, else by its title and length; a
  file of another length is asked about). A file you recorded shows what this project does, not how the original game moved
  its units, so its stretches come last and unticked in a close look, the package takes no pictures from it and tells Claude
  Code to take no movement or attacks from it. Turn on *It is footage of the original game* for a file from someone who played
  the original. *(reviewed 30/12/2026)*

### Reading a video

- **Keys** are typed in *Settings* and kept encrypted by Windows (only your account on this PC can read them), outside the
  project. The program never shows one again.
- **Triage** looks at one frame in 15 s (10 to 20, *What to skip*) at low quality, to tell fights from the Nexus, menus and
  loading screens, which are skipped. When no zone name is on screen, a sheet of the floors of the zones goes along.
- **Reading** sends only the fights: one frame every 5 s by default (1 to 30, for the queue or for one video) at high quality
  (low or medium take a quarter of the tokens a frame), with photo sheets of the units of the zone. Only the frames are sent,
  never the audio.
- **Loot is not an enemy:** an AI takes the small glowing icons on the ground for small planes, so a sheet of them, with no
  numbers, goes with the photo sheets (to every AI except a model on this PC, which copies what it is shown; the instructions
  say it to all). Its pictures are `editor-assets\items\`, drawn from your game by the game files step (export 1.48.0 or
  newer); without them only the instructions say it. *(reviewed 31/12/2026)*
- **Dialog lines** of the game read on screen (bubbles, chat) confirm a unit known only by its look, and settle a doubt between
  look-alikes. They never add a unit: who speaks may be off the screen.
- **Free plan** (the default): up to 8 hours of YouTube video a day; used up, the queue waits for midnight in California, when
  Google's day starts. It is free only with a key of a project without billing, which the program cannot see, and Google may use
  what the free plan receives to improve its products. Each model has its own limits (requests a minute and a day, tokens a
  minute, frames a request): *Settings > Free plan limits* starts them as a free account had them in December 2026 (AI Studio
  shows yours), and the queue and the tests keep under them. `gemini-helium` sends bigger groups of frames, since it has few
  requests a day.
- **Tokens** are counted from Google's answers: today's in the status bar and the Queue, each reading's in Videos and Analysis,
  and an estimate before reading, corrected by what earlier readings measured.
- **Paid plan:** the cost is shown and asked before a queue starts, and the day stops at the limit set (US$ 5 by default).
- **Models:** `gemini-helium` (default) or `gemini-3.5-flash-lite`, cheaper and worse.
- **One video, one AI.** A video of the queue is read by one AI, never by two at once. With *Read two videos at once* (on by
  default) the two Gemini models read different videos at the same time: each takes the first one in the queue that it can
  finish with the requests it has left today, so a video is not cut in two (one that neither can finish goes to whichever is
  free). The menu on each video chooses its AI, and it waits for that one; *Automatic* leaves it to the program. When a
  video's model runs out for the day, the other goes on from where it stopped (or, under *When a model runs out for the day*,
  its videos wait for tomorrow). The looks for cuts go to flash-lite, which has the most requests a day. The 8 hours of
  YouTube a day are shared by both models: two at once get through the day's hours sooner, not through more of them.
- **Your other AIs in the queue:** *Your other AIs* on the *Queue* screen switches on Claude Code, Grok Build, Ollama or
  another service (the ones added in *Ground truth*), each with what it scored on your last ground truth. None starts switched
  on. They read the videos you have a file of, and take those first; Gemini takes one of them only when nothing else is left for
  it. The look for cuts of such a video is still Gemini's, on a clip of the file's first 5 minutes (none of the day's YouTube
  hours), then the triage and the fights are read from frames cut on this PC. An AI that cannot go on (its program, key or model
  is missing) stops at once and its videos go to the others; other failures stop it after the third in a row; a limit of the day
  lets another take the video, or waits (the same setting as for Gemini). *Start* tries a stopped AI again.
- **Several AIs at once:** the queue, the ground truth tests, the close looks and the looks for cuts each go to the AI they
  use, and different AIs work at the same time. One AI does one thing at a time, and the models on your PC run one at a
  time (they share the graphics card).
- **Signposts:** the game points at a boss or a goal off the screen with a round picture and *Target <name>*. That is not the
  enemy on screen, which has its own label with its level: a frame with only the signpost does not count it (also in the
  readings made before this rule, without touching your corrections).

### A close look and the package

What the reading says (who shows up, and when) is not enough to write an AI. Two steps more, per unit, from *Units* or from a
video's *Analysis*:

1. **Look closer** watches the stretches where the unit shows up (tick them, or add your own), at 2 to 4 frames a second, with
   its game sheet (health, speed, guns, lines, summons), its photos and the original script when the old game had one. The
   report says phases and what starts each, attacks and how often, movement, summons, health and lines, each with a moment that
   opens the video. It runs from the *Queue* screen, ahead of the queue on its model, inside the free limits; the report
   before it stays until the new one has watched something. Only Gemini opens YouTube links. A recording of your own is sent
   to Google whole, once, and its stretches come last and unticked unless you marked it as footage of the original game.
   *Delete the report* can be undone from the notice.
2. **Package for Claude Code** puts `request.md`, the game sheet, where the unit shows up, the close look and pictures (from
   your files of the original game: downloaded videos and recordings marked as footage of it) into
   `ReleaseTools\data\packs\<unit>\`, and copies the message to paste into Claude Code, which reads
   the folder, `docs\writing-enemy-ai.md` and the project's files and writes the AI as `madeBy: assisted`, `ready: false`, with
   the video times in `basedOn`. The program never runs Claude Code for this: you paste the message. Each video in
   `sightings.md` says about which year it is and the game version seen on screen, when known, and the request tells Claude Code
   that the newest wins where videos disagree (the game changed from 2019 to 2021).

### Zones, map outlines and the video index

*Zones* shows every place (the zones of the open world, the dungeons, the event bosses) with a card: how many of its enemies
have an AI (reviewed, or made in a batch or taken from the old game, or none), how many the videos read showed, the faces of
those without one, and buttons to see its videos or search YouTube for one. *(reviewed 29/12/2026)*

- **Skip** leaves a zone's fights out of the readings (and of their request estimates), to spend the free plan on the zones
  you want. Only stretches where the zone's name is written on screen are skipped, carried up to a minute within the same
  fight; the look of the ground never skips anything, and the stretches at a zone's edges are still read. What was read stays.
  A video's analysis shows the skipped stretches and can read one anyway; turning the zone back on offers to queue the videos
  with stretches left.
- **Map outline** (a dungeon with a video file): put the ring on the radar of your recording, or of a copy you downloaded
  and attached, and the program reads it into an outline of each dungeon in the video, at the map editor's scale
  (`videos\outlines\`). In the launcher, the map editor's *View > Tracing image* puts it under the map to trace over, or
  paints its floor and walls.
- **Video index** writes `docs\video-index.md` when you ask: by place and by enemy, the YouTube videos and the seconds where
  each one is on screen, for whoever writes its AI. Only moments where the game named the enemy (or it said a line of its
  own), or that you confirmed, are listed; files of your own, videos left out and videos of this project's game are not. The
  dialog says what changes against the file before writing, and the file goes to GitHub with your next push.

### Ground truth

For choosing an AI by numbers: you record yourself playing while your server writes down what was around you, and each AI is
compared with that.

1. Start your server from a build of this project (the testing copy) and join it from the same PC.
2. In the game, type `/truth on` (the host only; off by default), then record the game window alone with OBS
   (*Game Capture* or *Window Capture* at the size of the window; 10 minutes of fights are enough).
3. Type `/truth off`, stop OBS and add the recording with *New test*. MP4 and WebM play as they are; other files (MKV) get an
   MP4 copy without re-encoding. It needs `ffmpeg` on the PC.

- The truth file of the same time (`truth\truth-<date>-<time>.jsonl` next to the server) is picked by itself: the recording's
  start comes from its OBS name (`2026-12-28 15-00-00`) or else from the file's times. Circles over the video show where the
  server says each enemy was, seen through the game's camera (the Nexus view and the zoom of some bosses included), and move
  between the server's samples. The **time offset** is found by itself from the movement of the ground (*Find it by the
  movement*; the game's camera follows your plane, so the picture slides the opposite way of the places the server says you
  looked at) and can be moved by hand: it changes the score only, not what the AIs see.
- **Video or the frames of the AIs:** *Frames of the AIs* steps through the exact frames they read, with the truth and each
  AI's answer on top (square: where the AI marked it, green when it was there, red when not).
- **The AIs:** `gemini-helium` and `gemini-3.5-flash-lite` read a small copy of the recording (2 frames a second, no sound)
  the way they read a video (a recording of yours does not count in the 8 hours of YouTube a day). **Claude Code** reads a
  package instead: the frames, the photo sheets and `request.md`, whose text you paste into Claude Code; the `answer.json` it
  writes is taken in by itself. That costs nothing extra but uses your subscription (about 100 thousand tokens for 10 minutes).
  The AIs of a test read at the same time (those on your PC one after the other).
- **Other AIs** (*Add an AI*): **Claude Code** run by the program (your subscription; any API key found on the PC is taken out
  of its environment, and it may only read the pictures), **Grok Build** (your Grok subscription; reading pictures without its
  window is not documented by xAI, so press *Test* first), **Ollama** (free, on your PC) and any other service that speaks
  the OpenAI chat protocol. A key is typed in *Settings* and only goes to its service's address. *Frames in a picture* sends
  four frames as one grid to a service that takes few pictures a request. A test can be stopped, continued or started over.
- **Ollama:** download a model that reads pictures and does not think before it answers
  (`ollama pull qwen3-vl:8b-instruct`, about 6 GB, for a graphics card of 8 GB; `qwen3-vl:8b` itself thinks first, which
  takes many times longer) and pick it with *List models*, which shows their sizes. Nothing has to be set in Ollama: every
  request asks for a context of 8192 tokens (the whole model fits an 8 GB card with it; the program warns when a part runs
  on the processor), and the model leaves the card two minutes after the last one. A small model reads much worse than the
  online ones, so the program helps it: two pictures a request (the photo sheet of the frame's place, of two places at
  most, and one frame cut 1280 pixels wide), no example unit to copy, a second try when it goes round in circles or lists
  the whole sheet, and no unit for a frame that still lists more than seven kinds. *(reviewed 29/12/2026)*
- **What to expect of it**, measured on 29/12/2026 with an RX 7600 (8 GB) on 2.5 minutes of a recording in Bomb Factory:
  14 minutes, and 32 of 51 appearances of enemies found with 4 wrong, where Claude Code found 53 of 54 (1 wrong),
  `gemini-helium` 47 (3 wrong), `gemini-3.5-flash-lite` 46 (6 wrong) and Grok Build 29 (12 wrong). It misses the units that
  are rare or have no name. *(reviewed 29/12/2026)*
- A frame stands for the stretch up to the next one, and the AIs see its middle (as Google samples a video; the frames the
  program cuts take the same moment). Each answer is scored against the moment its picture was taken.
- **The score**, over the fight frames with truth (not the ones while your plane is down): *Found* (of the kinds of enemy well
  inside the screen, frame by frame), *Wrong* (named but not there), *Kinds* (different enemies seen at least once), *How many*
  (how far off the number of each kind was), *Delay* (from coming onto the screen to the first frame that names it), *Tokens*
  and *Paid price* (what the paid plan would charge). A wreck, scenery, a unit with no picture and what is at the very edge are
  never counted as missed, and naming one is not wrong; allies are not enemies, so naming one is. Units the game gives the same
  name or picture count as one kind.
- *Where two AIs disagree* shows the frames to look at, with the truth beside them, and *Enemy by enemy* the units each AI
  misses or invents.
- Deleting a test can be undone from the notice (until another test is deleted or the program is opened again).

### The shared videos and analyses

`VideoData\`, in the repository, is what everybody gets: the list of videos, what was read of each (the AI's readings, the
ones made by hand and the close looks) and why a video is left out. The release brings a copy of it with the Video Analyser,
and *Get new analyses* downloads the newest one. *(reviewed 30/12/2026)*

- The program writes it from your videos, a few seconds after you change one and when it closes. It only adds and updates,
  never deletes, and leaves out what belongs to this PC (files, quota, warnings, the words heard). A reading still going on
  goes too and is updated when it ends. *Push to GitHub* then carries it, so send it often: nobody has to read a video you
  already read. *(reviewed 30/12/2026)*
- To take a video off the list for everybody, add its id to `retired` in `VideoData\videos.json` and remove its line and its
  files. A program drops it only if it did nothing with it. *(reviewed 30/12/2026)*
- Only the program opened on the project with its own data writes it (not one with `--data`). *(reviewed 30/12/2026)*

### Received: analyses players send

Players of the Video Analyser send what they read to your community server, or pass you the file it saves when the server
is closed. *(reviewed 30/12/2026)*

- **Turning it on:** the switch on the screen (`videoInbox` in the testing copy's `network.json`; the launcher does not show
  it) makes your server take them. It needs the server of this testing copy built from this version
  (*Build launcher*) and running; the Release Tools need not be open. They wait in `Launcher\dist\server\video-inbox\`.
  *(reviewed 30/12/2026)*
- **Reviewing:** each send shows who sent it, when and what is in it, next to what you have. Tick what to import; what you
  already have starts unticked, and so does a video that was taken off the list. *Import* puts them into your videos (and
  so into `VideoData\`), with what they replace copied to `videos\replaced\`; *Discard* and *Import* move the file to `done\`.
  A file passed to you is added with *Add a file*. *(reviewed 30/12/2026)*
- **What is accepted:** only the known names of files, up to 25 MB a zip, text cleaned of tags, and readings the program can
  read. Anyone who knows the server's address can send while the switch is on, so look before you import. *(reviewed 30/12/2026)*

### Where its data is

`ReleaseTools\data\`, ignored by git: the settings and ready answers (`settings.json`), the setups (`setups.json`, and the copies
of what one replaced in `setups-backup\`), what each save and action can undo (`undo\`), the last 20 runs of each script
(`runs.json`, `logs\`), the built program (`app\`) and the page's browser profile (`webview2\`). For the videos: the list and
queue, the settings, today's use and the readings (`videos\`, hand-made ones in `videos\reference\`), the ground truth tests
with a copy of their truth file and their readings (`videos\trials\`), the videos downloaded from YouTube (`downloads\`), the
shared set downloaded from GitHub (`videos\shared-download\`), the files passed to you and what an import replaced
(`videos\received\`, `videos\replaced\`), the packages for Claude Code (`videos\claude\` for the
tests, `packs\` for a unit), the mp4 copies of your recordings (`videos\files\`), the close looks (`videos\closeups\`), the map outlines (`videos\outlines\`), the AIs you added (`videos\ais.json`), the keys
(`keys.json`, encrypted) and the pictures it makes (`cache\`). For publishing: what the screen remembers of each version
(`publish.json`: the credits you checked, the last builds and proofs) and `publish\` (their logs, the downloaded zips and the
copies that undo the date and the new cycle). Deleting the folder forgets all of it: turn a setup off first. Deleting a test
leaves your recording and the server's truth file where they are.

The program reads the unit names and pictures from your own copy of the game (the testing copy's `data\` and
`Launcher\editor-assets\`), so it needs the launcher's game files step run once.

## Development

- The Video Analyser is built from these sources with `VIDEOANALYSER` (`VideoAnalyser\VideoAnalyser.csproj`): the files named
  `*.Tools.cs` and the pages of the maintainer's screens are the only ones left out, so a new one for the maintainer alone takes
  that name, and a button of the maintainer on a shared screen takes the class `tools-only` (`docs/video-analyser.md`).
  *(reviewed 30/12/2026)*
- A .NET 8 WinForms window holding a WebView2 page (`web\`: plain HTML, CSS and JavaScript, no build step). The page talks to
  the C# side with JSON messages (`Bridge\`). It links a few launcher and shared files (`TextFiles`, `JsoncFile`,
  `ConfigBinaryReader`, `LzmaDecoder`, the setting labels, `UnitRoleLists`). The page's scripts share one global scope: a
  `const` declared in two of them stops a whole file and a `function` declared twice is silently replaced, neither of which
  `node --check` on each file shows. *(reviewed 30/12/2026)*
- `Scripts\`: the catalog of the scripts (`ScriptCatalog.cs`: title, switches, texts, questions), the runner and `wrap.ps1`,
  which replaces `Read-Host` and `Write-Host` inside a run so questions and colors reach the window. A question the catalog
  does not list is still asked, with the script's own words.
- `Content\`: the differences (`ContentEngine.cs` runs `Scripts\content_report.ps1`, which dot-sources
  `tools\content_sync.ps1`; `Differences*.cs`), the defaults (`Defaults*.cs`; `CodeDefaults.cs` reads the settings classes of
  `Server\` and `Shared\` for what an older file gets; `JsoncEdit.cs` writes one value and keeps the rest), the setups
  (`Setups.cs`), the release lists (`ReleaseLists.cs`) and the setting titles (`SettingNames*.cs`: the launcher's labels, plus
  the program's own for the keys it does not name).
- Speed: `ContentEngine.cs` keeps one PowerShell open with the engine loaded (`content_report.ps1 -Serve`: a JSON request per
  line, `##done##` after the answer), started again when the engine or the chosen shell changes. The engine and `FileCache.cs`
  keep what they worked out from a file while its size and time stand. The page's own addresses end in `.example`, never
  `.local`: Windows looks a `.local` name up on the network first, which held the page back two seconds. *(reviewed 30/12/2026)*
- `Git\`: the push preview. `Project\`: what the start page reads (version, tags, testing copy, git).
- `Publishing\`: the publish screen. `PublishReport` (the facts of the steps), `Credits`, `NotesCheck`, `BuildChecks`,
  `Proofs*.cs`, `Cycle` (the two text edits and their undo), `Publisher` and `GitHubCli` (`gh`), `PublishJob` (one job at a
  time, its progress as events) and `PublishState` (`publish.json`); `Bridge\Bridge.Publish.cs` and `web\js\publish.js`.
- `Videos\`: the list and queue (`VideoStore`, `VideoImport`, `YouTube`); the reader (`Reader`: triage, reading, pacing and
  quota; `Reader.Lanes.cs`: each AI's own lane, so several work at once, and the waiting; `Reader.Queue.cs`: which AI
  reads which video; `Reader.QueueOther.cs`: a video of the queue read by your other AIs, with `Bridge\Bridge.QueueAis.cs` for
  switching them on and attaching files; `Prompts`; `PhotoSheets` and `Backgrounds` make the pictures sent; `UnitCatalog` and `Places`, from the game data and
  the project); `Analysis` (a reading as the screens show it, with your corrections and the dialog lines of `Barks`) and
  `Compare`. `Ai\`: `Gemini` (the Interactions API and file upload), `OpenAiCompatible` (services that speak the OpenAI chat
  protocol; `OpenAiCompatible.Ollama.cs` uses Ollama's own `/api/chat`, the one that can set the context),
  `AgentCli` (Claude Code and Grok Build run as programs) and `KeyStore`. `Content\GameUnits.cs`: the game's unit
  data and pictures. `web\player\`: the video player, on a host of its own.
- Close look and package: `Videos\` `Dossier` (the game sheet of a unit), `CloseLook` (the jobs), `Prompts.CloseUp.cs`,
  `Reader.CloseUps.cs`, `ClosePack`; `Bridge\Bridge.CloseUps.cs` and `web\js\closeup.js`. `Videos\Signposts.cs` takes the
  off-screen pointers out of a reading as it is loaded.
- Ground truth: `Videos\` `TrialStore` (the tests), `TestAis` (the AIs and their services), `Truth` (the server's files),
  `GameCamera` (world position to screen, from the camera of `configBinary`), `AutoSync` (the offset from the movement),
  `Score`, `ClaudePack`, `Ffmpeg`, `Reader.Trials.cs` and `Reader.Others.cs` (the AIs reading a recording) and
  `Reader.Cuts.cs` (the look for cuts); `Bridge\Bridge.Truth.cs`, `web\js\truth.js` and `truth-ais.js`. `Shell\LocalMedia.cs` hands your own
  video files to the page (WebView2 does not see a folder mapped after the page loaded). On the server side:
  `Server\Admin\TruthRecorder.cs` and `Server\Enemies.Truth.cs` (off unless `/truth on`).
- Zones: `web\js\zones.js`; `Videos\ZoneSkip.cs` (the stretches a skipped zone leaves out), `Videos\VideoIndex.cs` with
  `Bridge\Bridge.Index.cs`, and `Videos\Outline\` (`RadarReader`, `OutlineBuilder`, `OutlineImage`, `OutlineJob`,
  `OutlineStore`) with `Bridge\Bridge.Outline.cs` and `web\js\outline.js`.
- Code is in English. The window's texts go through `t(...)` in the page and `Strings.T(...)` in C#, with their Portuguese in
  `ReleaseTools\lang\pt-BR.json`.
- Command line: `--project <folder>` and `--data <folder>` (tests use scratch copies of both). The environment variable
  `RELEASE_TOOLS_DEVTOOLS=1` turns the page's developer tools on; `RELEASE_TOOLS_GEMINI` and `RELEASE_TOOLS_YOUTUBE` point the
  program at a stand-in server on this PC, for tests (only loopback addresses are taken), and `RELEASE_TOOLS_CLAUDE` and
  `RELEASE_TOOLS_GROK` name a stand-in for the command-line programs.
- A new script in `scripts\` shows up by itself. To give it a title, switches or answers, add it to `ScriptCatalog.cs` and its
  texts to `lang\pt-BR.json`.
- The release lock is in `scripts\Build launcher release.ps1` (it refuses a `SteambirdsReleaseTools*` file in the zip), and
  `scripts\Clean project.ps1` removes the program's `bin\` and `obj\`.

# Release Tools

Last reviewed: 28/12/2026.

The maintainer's window for building, sending and checking releases, and later for reading gameplay videos. It lives in
`ReleaseTools\` and **never goes into a release**. The `.ps1` scripts stay the source of truth and keep working on their own:
the program runs them, it does not replace them.

## Use

### Opening it

Run `Open release tools.ps1` (right-click > *Run with PowerShell*). It builds the program into `ReleaseTools\data\app` when
its code changed and opens it; a second run brings the open window to the front. It needs the .NET 8 SDK and the Microsoft
Edge WebView2 Runtime (part of Windows 11 and of Edge). The window is in Portuguese; screens and buttons are named here
as in the code, in English.

### What works now (phase 0)

- **Home:** the version in progress, the last tagged release and what needs you: a testing copy older than the project, a
  last run that failed, commits to get or to send, files not committed. The release trail is greyed out until phase 5.
- **Scripts:** a button for each `.ps1` of the root, its output in a console with the colors of `Write-Host`, its questions as
  buttons or a field, *Stop*, and the log of each run. A script the program does not know shows up with a plain *Run* button.
- **Settings:** theme (dark, light or as Windows), Windows PowerShell 5.1 or PowerShell 7, and the folders it uses.
- **Ctrl+K** finds a screen or a script; **Ctrl+'** opens the console from any screen.

The screens of later phases are greyed out and say when they arrive: *Differences* and *Defaults* (phase 1), *Videos*,
*Units* and *Queue* (phase 2), *Publish* (phase 5) and *Zones* (phase 6).

### Running a script

- **One at a time.** Closing the window while a script runs asks first, then stops it.
- **Questions** become Yes/No buttons, or a field with the script's default. Some can be answered before running (*Answers
  given ahead*), so the script does not stop. "Press Enter to close" and "everything ok?" are answered by the program.
- ***Clean the project*** has *only list* on until you turn it off. A real clean still asks, with *No* selected.
- **The content window** of the build and of *Compare content* still opens; the program says the script is waiting in its
  window and can bring it to the front.
- A run ends **with errors** when the script fails, exits with an error code or writes a line in red, and **with warnings**
  when it has warning or error lines but did not fail. The first error stays on top of the console, one click from its place.
- ***Send to GitHub* first shows what would be sent** (everything `git add -A` would commit, and the commits not pushed yet) and
  points out game files, password and player files, keys and webhook addresses (only the file and the kind are shown, never
  the value), large files, new pictures and forgotten copies. With something serious, sending stays disabled until you say
  you checked it. A commit message is required.
- ***Build the release zip* asks for a confirmation**, then runs the script, which keeps its own checks and also stops when
  this program is in the zip.

**Pushing and building a release happen only on your click:** nothing in the program starts them by itself.

### Where its data is

`ReleaseTools\data\`, ignored by git: the settings and ready answers (`settings.json`), the last 20 runs of each script
(`runs.json`, `logs\`), the built program (`app\`) and the page's browser profile (`webview2\`). Deleting the folder only
forgets settings and history.

## Development

- A .NET 8 WinForms window holding a WebView2 page (`web\`: plain HTML, CSS and JavaScript, no build step). The page talks to
  the C# side with JSON messages (`Bridge\`). It links `Launcher\Core\TextFiles.cs`.
- `Scripts\`: the catalog of the scripts (`ScriptCatalog.cs`: title, switches, texts, questions), the runner and `wrap.ps1`,
  which replaces `Read-Host` and `Write-Host` inside a run so questions and colors reach the window. A question the catalog
  does not list is still asked, with the script's own words.
- `Git\`: the push preview. `Project\`: what the start page reads (version, tags, testing copy, git).
- Code is in English. The window's texts go through `t(...)` in the page and `Strings.T(...)` in C#, with their Portuguese in
  `ReleaseTools\lang\pt-BR.json`.
- Command line: `--project <folder>` and `--data <folder>` (tests use scratch copies of both). The environment variable
  `RELEASE_TOOLS_DEVTOOLS=1` turns the page's developer tools on.
- A new script at the root shows up by itself. To give it a title, switches or answers, add it to `ScriptCatalog.cs` and its
  texts to `lang\pt-BR.json`.
- The release lock is in `Build launcher release.ps1` (it refuses a `SteambirdsReleaseTools*` file in the zip), and
  `Clean project.ps1` removes the program's `bin\` and `obj\`.

# Sync content.ps1
# Compares Server\ with Launcher\dist\server and opens the content window, without building anything. Use it after making
# or changing maps, rooms, AI or loot tables in the launcher, to send them to the project (and so to the next push and
# release), or to bring the project's changes into your testing copy. ("Build launcher.ps1" brings them in by itself,
# without the window, for the files you did not change in the testing copy.)
# Right click > Run with PowerShell.
#
#   -ListOnly   only says what differs, changes nothing, no window
#   -NoPause    does not wait for Enter at the end

param(
    [switch]$ListOnly,
    [switch]$NoPause
)

# The project folder: the one above this scripts folder.
$root = if ($PSScriptRoot) { Split-Path -Parent $PSScriptRoot } else { "C:\Steambirds" }
$serverFolder     = Join-Path $root "Server"
$distServerFolder = Join-Path $root "Launcher\dist\server"

function Say($text, $color) {
    if ($color) { Write-Host $text -ForegroundColor $color } else { Write-Host $text }
}

if (-not (Test-Path -LiteralPath $distServerFolder)) {
    Say "There is no testing copy yet (Launcher\dist\server). Run ""Build launcher.ps1"" first." Yellow
    if (-not $NoPause) { Read-Host "Press Enter to close" }
    exit 1
}

. (Join-Path $root "tools\content_sync.ps1")
. (Join-Path $root "tools\content_window.ps1")

Say "=== Server <-> Launcher\dist\server ===" Cyan
$backup = Join-Path $distServerFolder ("_backup\" + (Get-Date -Format "yyyyMMdd-HHmmss"))
Sync-ServerContent $root $serverFolder $distServerFolder $backup $(if ($ListOnly) { "list" } else { "ask" }) "Apply"
if (-not $NoPause) { Read-Host "Press Enter to close" }

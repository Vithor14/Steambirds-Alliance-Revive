# Sync content.ps1
# Compares Server\ with Launcher\dist\server and opens the content window, without building anything. Use it after making
# or changing maps, rooms, AI or loot tables in the launcher, to send them to the project (and so to the next push and
# release), or to bring the project's changes into your testing copy. "Build launcher.ps1" opens the same window.
# Right click > Run with PowerShell.

$root = $PSScriptRoot
if (-not $root) { $root = "C:\Steambirds" }
$serverFolder     = Join-Path $root "Server"
$distServerFolder = Join-Path $root "Launcher\dist\server"

function Say($text, $color) {
    if ($color) { Write-Host $text -ForegroundColor $color } else { Write-Host $text }
}

if (-not (Test-Path -LiteralPath $distServerFolder)) {
    Say "There is no testing copy yet (Launcher\dist\server). Run ""Build launcher.ps1"" first." Yellow
    Read-Host "Press Enter to close"
    exit 1
}

. (Join-Path $root "tools\content_sync.ps1")
. (Join-Path $root "tools\content_window.ps1")

Say "=== Server <-> Launcher\dist\server ===" Cyan
$backup = Join-Path $distServerFolder ("_backup\" + (Get-Date -Format "yyyyMMdd-HHmmss"))
Sync-ServerContent $root $serverFolder $distServerFolder $backup "Apply"
Read-Host "Press Enter to close"

# Push to GitHub.ps1 "message"
# Builds the testing copy (Build launcher.ps1), commits everything on main and pushes main.
#
#   -SkipBuild    commits and pushes without building first
#   -CommitOnly   commits on main and stops: nothing is pushed
#   -CloseOpen    handed to the build: closes the open testing copy without asking
#   -NoPause      does not wait for Enter at the end
param(
    [Parameter(Mandatory = $true)]
    [string]$Message,
    [switch]$SkipBuild,
    [switch]$CommitOnly,
    [switch]$CloseOpen,
    [switch]$NoPause
)

# Always run in the project folder (the one above this scripts folder).
# One maintainer: every commit and every push is on main. This script never creates or pushes another branch.
$root = Split-Path -Parent $PSScriptRoot
Set-Location -Path $root

function Stop-Script($code) {
    if (-not $NoPause) { Read-Host -Prompt "Press Enter to close" }
    exit $code
}

$branch = ((git rev-parse --abbrev-ref HEAD) | Out-String).Trim()
if (-not $branch -or $branch -eq "HEAD") {
    Write-Host "ERROR: no branch is checked out (detached HEAD). Check out main and run this again." -ForegroundColor Red
    Stop-Script 1
}

if ($branch -ne "main") {
    $leftBehind = ((git rev-list --count "main..$branch") | Out-String).Trim()
    if ($leftBehind -and $leftBehind -ne "0") {
        Write-Host "ERROR: $branch has $leftBehind commit(s) that are not on main." -ForegroundColor Red
        Write-Host "Move them onto main first (git checkout main; git merge $branch), then run this again." -ForegroundColor Red
        Stop-Script 1
    }
    Write-Host "Switching from $branch to main. This script only commits and pushes main." -ForegroundColor Yellow
    git checkout main
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: could not switch to main. The push was not done." -ForegroundColor Red
        Stop-Script 1
    }
}

Write-Host "Branch: main" -ForegroundColor Cyan

# The build first: only a project that builds is committed, and the testing copy (Launcher\dist) matches what is sent.
if ($SkipBuild) { Write-Host "Not building first (-SkipBuild)." -ForegroundColor Cyan }
else {
    Write-Host "Building first (Build launcher.ps1)..." -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot "Build launcher.ps1") -ForPush -CloseOpen:$CloseOpen
    $buildResult = $LASTEXITCODE
    Set-Location -Path $root
    if ($buildResult -ne 0) {
        Write-Host "ERROR: the build failed. Nothing was committed or pushed." -ForegroundColor Red
        Stop-Script 1
    }
}

Write-Host "Adding changes..." -ForegroundColor Cyan
git add -A

$status = git status --porcelain
if ($status) {
    Write-Host "Creating commit: '$Message'..." -ForegroundColor Cyan
    git commit -m "$Message"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: the commit failed. Nothing was pushed." -ForegroundColor Red
        Stop-Script 1
    }
} else {
    Write-Host "No new changes to commit. Going on to the sync..." -ForegroundColor Yellow
}

if ($CommitOnly) {
    Write-Host "Not pushing (-CommitOnly): the commit stays on local main." -ForegroundColor Cyan
    Stop-Script 0
}

Write-Host "Checking the remote repository..." -ForegroundColor Cyan
git fetch origin main
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: could not reach the remote repository. Nothing was pushed." -ForegroundColor Red
    Stop-Script 1
}
$behind = ((git rev-list --count "main..origin/main") | Out-String).Trim()
if ($behind -and $behind -ne "0") {
    # The remote has commits we do not have: replay ours on top of them. --rebase=merges keeps the merge commits
    # (a plain rebase flattens them and replays every commit, which makes conflicts that were already solved).
    Write-Host "The remote has $behind new commit(s). Syncing (pull --rebase=merges origin main)..." -ForegroundColor Cyan
    git pull --rebase=merges origin main
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Error while syncing (possible conflict). Resolve the conflicts by hand before pushing." -ForegroundColor Red
        Stop-Script 1
    }
} else {
    Write-Host "The remote has nothing new: no sync needed." -ForegroundColor Green
}

Write-Host "Pushing main to GitHub..." -ForegroundColor Cyan
git push origin main
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: the push of main failed." -ForegroundColor Red
    Stop-Script 1
}

Stop-Script 0

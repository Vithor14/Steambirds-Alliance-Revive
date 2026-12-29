# Always run in the project folder (the one above this scripts folder).
# One maintainer: updates local main from GitHub without committing or pushing local changes. It shows the new commits
# first; local changes are stashed during the pull and put back.
#
#   -Build     builds the testing copy afterwards (Build launcher.ps1)
#   -NoPause   does not wait for Enter at the end
param(
    [switch]$Build,
    [switch]$NoPause
)
Set-Location -Path (Split-Path -Parent $PSScriptRoot)
try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }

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
    Write-Host "Switching from $branch to main. This script only updates main." -ForegroundColor Yellow
    git checkout main
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: could not switch to main. The pull was not done." -ForegroundColor Red
        Stop-Script 1
    }
}

Write-Host "Branch: main" -ForegroundColor Cyan
Write-Host "Checking GitHub..." -ForegroundColor Cyan
git fetch origin main
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: could not reach GitHub. Nothing was changed." -ForegroundColor Red
    Stop-Script 1
}

$incoming = @(git log --oneline --no-decorate "HEAD..origin/main")
if ($incoming.Count -eq 0) {
    Write-Host "Nothing new on GitHub: local main already has every commit of it." -ForegroundColor Green
}
else {
    Write-Host "New on GitHub ($($incoming.Count) commit(s)):" -ForegroundColor Cyan
    foreach ($line in $incoming) { Write-Host "  $line" }

    # Check for uncommitted local changes before pulling
    $status = git status --porcelain
    $stashed = $false
    if ($status) {
        Write-Host "Uncommitted local changes detected. Stashing temporarily..." -ForegroundColor Yellow
        git stash push -u -m "Auto-stash before pull.ps1"
        if ($LASTEXITCODE -ne 0) {
            Write-Host "ERROR: could not stash local changes. Pull aborted to avoid losing work." -ForegroundColor Red
            Stop-Script 1
        }
        $stashed = $true
    }

    Write-Host "Pulling latest changes from GitHub (pull --rebase origin main)..." -ForegroundColor Cyan
    git pull --rebase origin main
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: pull failed (possible conflict). Resolve conflicts manually." -ForegroundColor Red
        if ($stashed) {
            Write-Host "Note: Your local changes are safely saved in 'git stash' (run 'git stash pop' after resolving)." -ForegroundColor Yellow
        }
        Stop-Script 1
    }

    if ($stashed) {
        Write-Host "Restoring stashed local changes..." -ForegroundColor Cyan
        git stash pop
        if ($LASTEXITCODE -ne 0) {
            Write-Host "WARNING: conflicts occurred while restoring local changes. Resolve them manually." -ForegroundColor Red
            Stop-Script 1
        }
    }

    Write-Host "Local main is up to date with GitHub." -ForegroundColor Green
}

if ($Build) {
    Write-Host "Building the testing copy (Build launcher.ps1)..." -ForegroundColor Cyan
    & (Join-Path $PSScriptRoot "Build launcher.ps1") -NoPause
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: the build failed." -ForegroundColor Red
        Stop-Script 1
    }
}

Stop-Script 0

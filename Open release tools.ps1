# Open release tools.ps1
# Opens the Release Tools: the maintainer's program to build, send and check releases. It is never part of a release.
# The program is built first when its code changed, into ReleaseTools\data\app (git-ignored), and runs from there, so a
# build or a clean started from inside it never touches the files it is running.

$root = $PSScriptRoot
$app = Join-Path $root "ReleaseTools\data\app"
$exe = Join-Path $app "SteambirdsReleaseTools.exe"

function Stop-Here($message) {
    Write-Host $message -ForegroundColor Red
    Read-Host "Press Enter to close"
    exit 1
}

# Already open: starting it again only brings its window to the front.
$running = @(Get-Process -Name "SteambirdsReleaseTools" -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
if ($running.Count -gt 0) {
    Write-Host "The Release Tools are already open. To pick up changes in their code, close them and run this again."
}
else {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Stop-Here "The .NET 8 SDK is needed: https://dotnet.microsoft.com/download/dotnet/8.0"
    }
    Write-Host "Preparing the Release Tools..." -ForegroundColor Cyan
    & dotnet build (Join-Path $root "ReleaseTools\SteambirdsReleaseTools.csproj") -c Release -o $app -nologo -v q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { Stop-Here "The build failed: the errors are above." }
}
Start-Process -FilePath $exe -ArgumentList "--project `"$root`""

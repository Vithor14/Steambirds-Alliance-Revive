# Release Tools: what differs between Server\ and the testing copy, and doing the chosen actions. It runs the same engine as
# "Build launcher.ps1" (tools\content_sync.ps1), so the screen and the build cannot disagree. The program runs it; not by hand.
#   -Mode report   writes the differences to -Out; nothing on either side changes
#   -Mode apply    does the decisions of -In and keeps a journal for Undo
#   -Mode undo     puts back what an apply changed (-In is its journal)
#   -Serve         stays loaded and answers one request per line of its input, {"mode":..., "in":..., "out":...}, each with
#                  its file and a "##done##" line. The program keeps one, so that a file is read once while it does not change.
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [ValidateSet("report", "apply", "undo")][string]$Mode,
    [string]$In,
    [string]$Out,
    [switch]$Serve
)

$script:log = New-Object System.Collections.Generic.List[string]
function Say($text, $color) { $script:log.Add([string]$text) }

function Write-Out($path, $object) {
    [System.IO.File]::WriteAllText($path, ($object | ConvertTo-Json -Depth 8 -Compress))
}

$serverFolder = Join-Path $Root "Server"
$testFolder = Join-Path $Root "Launcher\dist\server"

$loadError = $null
try { . (Join-Path $Root "tools\content_sync.ps1") }
catch { $loadError = $_.Exception.Message }

# The texts (README, LEIA-ME) are not part of the engine: the build copies the newer one over the older. The same rule here.
function Find-TextDifferences {
    $rels = @{}
    foreach ($base in $serverFolder, $testFolder) {
        foreach ($folder in @($script:sync.Folders)) {
            $dir = Join-Path $base $folder
            if (-not [System.IO.Directory]::Exists($dir)) { continue }
            foreach ($file in [System.IO.Directory]::EnumerateFiles($dir, "*.md", [System.IO.SearchOption]::AllDirectories)) {
                $rels[$file.Substring($base.Length).TrimStart('\')] = $true
            }
        }
    }
    foreach ($file in [System.IO.Directory]::GetFiles($serverFolder, "*.md")) { $rels[[System.IO.Path]::GetFileName($file)] = $true }
    foreach ($rel in @($rels.Keys | Sort-Object)) {
        if ($rel -match '(^|\\)_backup\\') { continue }
        $project = Join-Path $serverFolder $rel
        $test = Join-Path $testFolder $rel
        $inProject = [System.IO.File]::Exists($project)
        $inTest = [System.IO.File]::Exists($test)
        if ($inProject -and $inTest) {
            if ((Get-ContentHash $project) -eq (Get-ContentHash $test)) { continue }
            $state = if ([System.IO.File]::GetLastWriteTimeUtc($project) -gt [System.IO.File]::GetLastWriteTimeUtc($test)) { "ProjectChanged" } else { "TestChanged" }
        }
        elseif ($inProject) { $state = "New" }
        else { $state = "NewInTest" }
        [ordered]@{ rel = $rel; state = $state }
    }
}

function Get-HashOrNull($path) {
    if (Test-Path -LiteralPath $path -PathType Leaf) { return (Get-ContentHash $path) }
    return $null
}

# Whether two files hold the same bytes (two that are not there do).
function Test-SameBytes($one, $other) {
    $there = [System.IO.File]::Exists($one)
    if ($there -ne [System.IO.File]::Exists($other)) { return $false }
    if (-not $there) { return $true }
    return [System.Convert]::ToBase64String([System.IO.File]::ReadAllBytes($one)) -ceq [System.Convert]::ToBase64String([System.IO.File]::ReadAllBytes($other))
}

function Get-Report {
    if (-not (Test-Path -LiteralPath $testFolder)) { return @{ noTestCopy = $true } }
    Initialize-ContentSync $Root $serverFolder $testFolder "" $true
    $found = Find-ContentDifferences
    $items = @(foreach ($item in $found.Items) {
        $conflicts = @(foreach ($c in $item.Conflicts) { [ordered]@{ rel = $c.Rel; code = $c.Code; detail = $c.Detail; id = $c.Id } })
        # The project files a rename or a deletion would leave behind.
        $uses = @()
        if ($item.Previous) {
            $old = Get-ContentInfo $item.Previous (Join-Path $serverFolder $item.Previous)
            if ($old.Id -ne $item.Info.Id) { $uses = @(Find-ReferenceFiles $script:sync.Project $item.Kind $old.Id) }
        }
        elseif ($item.State -eq "DeletedInTest") { $uses = @(Find-ReferenceFiles $script:sync.Project $item.Kind $item.Info.Id) }
        [ordered]@{
            rel = $item.Relative; state = $item.State; kind = $item.Kind; shippable = $item.Shippable
            actions = @($item.Actions); previous = $item.Previous; editedSince = $item.EditedSince; untouched = $item.Untouched
            conflicts = $conflicts; needs = @($item.Needs | ForEach-Object { $_.Relative })
            alsoNew = @($item.AlsoNew | ForEach-Object { $_.Rel }); uses = $uses
        }
    })
    $texts = @(Find-TextDifferences)
    $testOnly = @("world-enemies.json" | Where-Object { Test-Path -LiteralPath (Join-Path $testFolder $_) })
    return @{ unchanged = $found.Unchanged; new = @($found.New); items = $items; texts = $texts; testOnly = $testOnly; log = @($script:log) }
}

function Invoke-Apply($jobFile) {
    $job = [System.IO.File]::ReadAllText($jobFile) | ConvertFrom-Json
    Initialize-ContentSync $Root $serverFolder $testFolder $job.backup $true
    $journalFolder = Split-Path -Parent $job.journal
    New-Item -ItemType Directory -Force -Path $journalFolder | Out-Null
    # The two files the engine writes besides the content, kept for Undo.
    $kept = @(
        @{ path = $script:sync.StatePath; copy = (Join-Path $journalFolder "content-sync.json") },
        @{ path = (Join-Path $Root "docs\notes\pending-notes.md"); copy = (Join-Path $journalFolder "pending-notes.md") }
    )
    foreach ($file in $kept) {
        $file.existed = Test-Path -LiteralPath $file.path
        if ($file.existed) { Copy-Item -LiteralPath $file.path -Destination $file.copy -Force }
    }
    $asked = @{}
    foreach ($decision in @($job.decisions)) { $asked[[string]$decision.rel] = $true }
    $found = Find-ContentDifferences $asked
    $script:sync.Journal = [ordered]@{}
    $byRel = @{}
    foreach ($item in $found.Items) { $byRel[$item.Relative] = $item }
    $chosen = New-Object System.Collections.Generic.List[object]
    $plain = New-Object System.Collections.Generic.List[object]
    $skipped = New-Object System.Collections.Generic.List[string]
    foreach ($decision in @($job.decisions)) {
        # New project files, texts and settings with added keys are written directly; the rest goes through the engine.
        if ($decision.action -eq "copyNew" -or $decision.action -eq "writeTest" -or $decision.rel -like "*.md") { $plain.Add($decision); continue }
        $item = $byRel[$decision.rel]
        if (-not $item -or $item.Actions -notcontains $decision.action) { $skipped.Add($decision.rel); continue }
        $item.Action = $decision.action
        $chosen.Add($item)
    }
    Invoke-ContentActions $chosen.ToArray()
    $why = @{}
    foreach ($rel in @($script:contentFailures.Keys)) { $skipped.Add($rel); $why[$rel] = $script:contentFailures[$rel] }
    foreach ($decision in $plain) {
        $rel = $decision.rel
        try {
            $project = Join-Path $serverFolder $rel
            $test = Join-Path $testFolder $rel
            switch ($decision.action) {
                "toProject" { Set-ContentFile "Project" $rel ([System.IO.File]::ReadAllBytes($test)); Say "  copied into the project: Server\$rel" }
                "removeTest" { Remove-ContentFile "Test" $rel; Say "  deleted from the test copy: $rel" }
                "writeTest" { Set-ContentFile "Test" $rel ([System.IO.File]::ReadAllBytes($decision.from)); Say "  new keys added to the test copy: $rel" }
                default { Set-ContentFile "Test" $rel ([System.IO.File]::ReadAllBytes($project)); Say "  project -> test copy: $rel" }
            }
            if ($rel -notlike "*.md" -and (Get-HashOrNull $project) -and (Get-HashOrNull $project) -eq (Get-HashOrNull $test)) {
                $script:sync.State[$rel] = Get-ContentHash $test
            }
        }
        catch { $skipped.Add($rel); $why[$rel] = Get-FailureReason $_; Say "  WARNING: ${rel}: $($why[$rel])" }
    }
    Write-SyncState $script:sync.StatePath $script:sync.State
    Clear-Known $script:sync.StatePath
    $entries = @(foreach ($entry in @($script:sync.Journal.Values)) {
        $path = Join-Path $script:sync.($entry.side) $entry.rel
        $folder = $job.backup
        if ($entry.side -eq "Project") { $folder = Join-Path $folder "project" }
        [ordered]@{ path = $path; existed = $entry.existed; copy = (Join-Path $folder $entry.rel); after = (Get-HashOrNull $path) }
    })
    # What really changed: a choice that failed leaves its file as it was.
    $changed = @($entries | Where-Object { -not (Test-SameBytes $_.copy $_.path) }).Count
    foreach ($file in $kept) {
        Clear-Known $file.path
        $entries += [ordered]@{ path = $file.path; existed = $file.existed; copy = $file.copy; after = (Get-HashOrNull $file.path) }
    }
    [System.IO.File]::WriteAllText($job.journal, (@{ entries = $entries } | ConvertTo-Json -Depth 5))
    return @{ log = @($script:log); skipped = @($skipped); why = $why; changed = $changed }
}

function Invoke-Undo($journalFile) {
    $journal = [System.IO.File]::ReadAllText($journalFile) | ConvertFrom-Json
    $left = New-Object System.Collections.Generic.List[string]
    $entries = @($journal.entries)
    [array]::Reverse($entries)
    foreach ($entry in $entries) {
        try {
            # Changed again since the apply: left as it is now.
            if ((Get-HashOrNull $entry.path) -ne $entry.after) { $left.Add($entry.path); continue }
            if ($entry.existed) {
                # No copy: the file was never overwritten, since nothing is without one.
                if ((Test-Path -LiteralPath $entry.copy) -and -not (Test-SameBytes $entry.copy $entry.path)) { Copy-Item -LiteralPath $entry.copy -Destination $entry.path -Force -ErrorAction Stop }
            }
            elseif (Test-Path -LiteralPath $entry.path) { Remove-Item -LiteralPath $entry.path -Force -ErrorAction Stop }
            Clear-Known $entry.path
        }
        catch { $left.Add($entry.path); Say "  WARNING: $($entry.path): $(Get-FailureReason $_)" }
    }
    return @{ left = @($left) }
}

function Invoke-Request($asked, $from, $to) {
    $script:log.Clear()
    $script:failed = $false
    try {
        if ($loadError) { throw $loadError }
        if ($asked -eq "report") { Write-Out $to (Get-Report) }
        elseif ($asked -eq "apply") { Write-Out $to (Invoke-Apply $from) }
        elseif ($asked -eq "undo") { Write-Out $to (Invoke-Undo $from) }
        else { throw "Unknown request: $asked" }
    }
    catch {
        $script:failed = $true
        Write-Out $to @{ error = $_.Exception.Message; log = @($script:log) }
    }
}

if (-not $Serve) {
    Invoke-Request $Mode $In $Out
    if ($script:failed) { exit 1 }
    exit 0
}

# The requests are plain ASCII (the program escapes everything else). The input closes when the program does.
$requests = [System.IO.StreamReader]::new([System.Console]::OpenStandardInput())
while ($null -ne ($line = $requests.ReadLine())) {
    $request = $line | ConvertFrom-Json
    Invoke-Request $request.mode $request.in $request.out
    [System.Console]::Out.WriteLine("##done##")
}

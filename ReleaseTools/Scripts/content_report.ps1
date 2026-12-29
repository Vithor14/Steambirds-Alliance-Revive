# Release Tools: what differs between Server\ and the testing copy, and doing the chosen actions. It runs the same engine as
# "Build launcher.ps1" (tools\content_sync.ps1), so the screen and the build cannot disagree. The program runs it; not by hand.
#   -Mode report   writes the differences to -Out; nothing on either side changes
#   -Mode apply    does the decisions of -In and keeps a journal for Undo
#   -Mode undo     puts back what an apply changed (-In is its journal)
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [Parameter(Mandatory = $true)][ValidateSet("report", "apply", "undo")][string]$Mode,
    [string]$In,
    [Parameter(Mandatory = $true)][string]$Out
)

$script:log = New-Object System.Collections.Generic.List[string]
function Say($text, $color) { $script:log.Add([string]$text) }

function Write-Out($object) {
    [System.IO.File]::WriteAllText($Out, ($object | ConvertTo-Json -Depth 8 -Compress))
}

$serverFolder = Join-Path $Root "Server"
$testFolder = Join-Path $Root "Launcher\dist\server"

# The texts (README, LEIA-ME) are not part of the engine: the build copies the newer one over the older. The same rule here.
function Find-TextDifferences {
    $folders = @($script:sync.Folders)
    $rels = @{}
    foreach ($base in $serverFolder, $testFolder) {
        foreach ($folder in $folders) {
            $dir = Join-Path $base $folder
            if (-not (Test-Path -LiteralPath $dir)) { continue }
            Get-ChildItem -LiteralPath $dir -Filter "*.md" -File -Recurse -ErrorAction SilentlyContinue |
                ForEach-Object { $rels[$_.FullName.Substring($base.Length).TrimStart('\')] = $true }
        }
    }
    Get-ChildItem -LiteralPath $serverFolder -Filter "*.md" -File | ForEach-Object { $rels[$_.Name] = $true }
    foreach ($rel in @($rels.Keys | Sort-Object)) {
        if ($rel -match '(^|\\)_backup\\') { continue }
        $project = Join-Path $serverFolder $rel
        $test = Join-Path $testFolder $rel
        $inProject = Test-Path -LiteralPath $project
        $inTest = Test-Path -LiteralPath $test
        if ($inProject -and $inTest) {
            if ((Get-ContentHash $project) -eq (Get-ContentHash $test)) { continue }
            $state = if ((Get-Item -LiteralPath $project).LastWriteTimeUtc -gt (Get-Item -LiteralPath $test).LastWriteTimeUtc) { "ProjectChanged" } else { "TestChanged" }
        }
        elseif ($inProject) { $state = "New" }
        else { $state = "NewInTest" }
        [ordered]@{ rel = $rel; state = $state }
    }
}

function Get-HashOrNull($path) {
    if (Test-Path -LiteralPath $path) { return (Get-ContentHash $path) }
    return $null
}

try {
    . (Join-Path $Root "tools\content_sync.ps1")

    if ($Mode -eq "report") {
        if (-not (Test-Path -LiteralPath $testFolder)) { Write-Out @{ noTestCopy = $true }; exit 0 }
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
        Write-Out @{ unchanged = $found.Unchanged; new = @($found.New); items = $items; texts = $texts; testOnly = $testOnly; log = @($script:log) }
    }

    elseif ($Mode -eq "apply") {
        $job = [System.IO.File]::ReadAllText($In) | ConvertFrom-Json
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
        $found = Find-ContentDifferences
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
            catch { $skipped.Add($rel); Say "  WARNING: ${rel}: $($_.Exception.Message)" }
        }
        Write-SyncState $script:sync.StatePath $script:sync.State
        $entries = @(foreach ($entry in @($script:sync.Journal.Values)) {
            $path = Join-Path $script:sync.($entry.side) $entry.rel
            $folder = $job.backup
            if ($entry.side -eq "Project") { $folder = Join-Path $folder "project" }
            [ordered]@{ path = $path; existed = $entry.existed; copy = (Join-Path $folder $entry.rel); after = (Get-HashOrNull $path) }
        })
        $changed = $entries.Count
        foreach ($file in $kept) { $entries += [ordered]@{ path = $file.path; existed = $file.existed; copy = $file.copy; after = (Get-HashOrNull $file.path) } }
        [System.IO.File]::WriteAllText($job.journal, (@{ entries = $entries } | ConvertTo-Json -Depth 5))
        Write-Out @{ log = @($script:log); skipped = @($skipped); changed = $changed }
    }

    else {
        $journal = [System.IO.File]::ReadAllText($In) | ConvertFrom-Json
        $left = New-Object System.Collections.Generic.List[string]
        $entries = @($journal.entries)
        [array]::Reverse($entries)
        foreach ($entry in $entries) {
            # Changed again since the apply: left as it is now.
            if ((Get-HashOrNull $entry.path) -ne $entry.after) { $left.Add($entry.path); continue }
            if ($entry.existed) { Copy-Item -LiteralPath $entry.copy -Destination $entry.path -Force }
            elseif (Test-Path -LiteralPath $entry.path) { Remove-Item -LiteralPath $entry.path -Force }
        }
        Write-Out @{ left = @($left) }
    }
}
catch {
    Write-Out @{ error = $_.Exception.Message; log = @($script:log) }
    exit 1
}

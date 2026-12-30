# The content sync of "Build launcher.ps1" and "Sync content.ps1", which dot-source this file (Sync content also
# content_window.ps1). It compares Server\ (what the push and the release take) with Launcher\dist\server (what your
# launcher runs and writes). It is not run by itself. The caller provides Say and picks one of three modes:
#   project  (the build) brings into the test copy what the project added, changed or removed, for the files you did not
#            change there. It never writes into Server\ and lists what is left.
#   ask      (Sync content) asks in a window what to do with each difference, does it, and notes what changed in Server\
#            for the next release notes (docs\notes\pending-notes.md).
#   list     (Sync content -ListOnly) only says what differs. Nothing is changed.
#
# What it remembers: dist\server\content-sync.json holds, for each file, the version both sides last agreed on. With it
# (and git's history) it tells who changed a file, and a file you deleted in the launcher from a file the project added.
# Nothing is lost: every file it replaces or removes is copied to dist\server\_backup\<date> first (project files under
# _backup\<date>\project).
# Saved as UTF-8 with BOM: Windows PowerShell reads a file without one in the ANSI code page.

# One byte per character, so that a text edit keeps every other byte of the file as it was.
$script:latin = [System.Text.Encoding]::GetEncoding(28591)
$script:sha1 = [System.Security.Cryptography.SHA1]::Create()

# What was worked out for a file is kept while its size and time stand, and git's history until HEAD moves, so a file is
# read once. A run of the build starts empty; Release Tools keeps one engine loaded between its comparisons.
$script:known = @{ Hash = @{}; Info = @{}; Text = @{}; Ignored = @{}; IgnoreKey = ""; Git = $null; GitKey = "" }

# ---------------------------------------------------------------- reading

# "" for a file that is not there.
function Get-FileStamp($path) {
    $file = [System.IO.FileInfo]::new($path)
    if (-not $file.Exists) { return "" }
    return "$($file.Length)/$($file.LastWriteTimeUtc.Ticks)"
}

# Drops what is kept about a file the engine is about to write or has written.
function Clear-Known($path) {
    $script:known.Hash.Remove($path)
    $script:known.Info.Remove($path)
    $script:known.Text.Remove($path)
    if ($script:sync) { $script:sync.Listed.Clear() }
}

function Get-ContentText($path) {
    $stamp = Get-FileStamp $path
    $kept = $script:known.Text[$path]
    if ($kept -and $kept[0] -eq $stamp) { return $kept[1] }
    $text = $script:latin.GetString([System.IO.File]::ReadAllBytes($path))
    $script:known.Text[$path] = @($stamp, $text)
    return $text
}

# The git blob id of a file with LF line endings: equal to another file, or to a version in git's history, when only the
# line endings differ.
function Get-ContentHash($path) {
    $stamp = Get-FileStamp $path
    $kept = $script:known.Hash[$path]
    if ($kept -and $kept[0] -eq $stamp) { return $kept[1] }
    $body = [System.IO.File]::ReadAllBytes($path)
    $text = $script:latin.GetString($body)
    if ($text.IndexOf("`r`n", [System.StringComparison]::Ordinal) -ge 0) { $body = $script:latin.GetBytes($text.Replace("`r`n", "`n")) }
    $head = $script:latin.GetBytes("blob $($body.Length)`0")
    $blob = [byte[]]::new($head.Length + $body.Length)
    [System.Buffer]::BlockCopy($head, 0, $blob, 0, $head.Length)
    [System.Buffer]::BlockCopy($body, 0, $blob, $head.Length, $body.Length)
    $hash = [System.BitConverter]::ToString($script:sha1.ComputeHash($blob)).Replace("-", "").ToLowerInvariant()
    $script:known.Hash[$path] = @($stamp, $hash)
    return $hash
}

# The content files have comments and may have trailing commas, which Windows PowerShell cannot read: both go, strings stay.
function Read-ContentJson($path) {
    try {
        $text = [System.IO.File]::ReadAllText($path) -replace '("(?>[^"\\]+|\\.)*")|//[^\r\n]*|/\*[\s\S]*?\*/', '$1'
        $text = $text -replace '("(?>[^"\\]+|\\.)*")|,(?=\s*[\]}])', '$1'
        return $text | ConvertFrom-Json
    }
    catch { return $null }
}

# The folders of Server\ whose files are compared: those without code, except what is generated from the game or written
# by the server. A new data folder is picked up by itself.
function Get-ContentFolders($projectFolder) {
    $ignore = @("bin", "obj", "Properties", "client-uploads", "death-clips", ".vs", "_backup", "accounts", "maptest", "data", "catalog", "logs")
    foreach ($folder in [System.IO.Directory]::GetDirectories($projectFolder)) {
        $name = [System.IO.Path]::GetFileName($folder)
        if ($ignore -contains $name) { continue }
        $code = $false
        foreach ($file in [System.IO.Directory]::EnumerateFiles($folder, "*.cs", [System.IO.SearchOption]::AllDirectories)) { $code = $true; break }
        if (-not $code) { $name }
    }
}

# The .json files of the content folders under one side, as paths relative to it.
function Get-ContentPaths($base) {
    foreach ($folder in $script:sync.Folders) {
        $dir = [System.IO.Path]::Combine($base, $folder)
        if (-not [System.IO.Directory]::Exists($dir)) { continue }
        foreach ($file in [System.IO.Directory]::EnumerateFiles($dir, "*.json", [System.IO.SearchOption]::AllDirectories)) {
            $rel = $file.Substring($base.Length).TrimStart('\')
            if ($rel -notmatch '(^|\\)_backup\\') { $rel }
        }
    }
}

# The settings files of the root of Server\ that are compared (never the ones with secrets or written for one PC only).
function Get-SettingNames($projectFolder) {
    $never = @("appsettings.json", "appsettings.Development.json", "flocks.json", "discord.json", "discord-status.json")
    Get-ChildItem -LiteralPath $projectFolder -Filter "*.json" -File |
        Where-Object { $never -notcontains $_.Name } | ForEach-Object { $_.Name }
}

# Runs git in the project. Its answers are UTF-8 whatever the console says.
function Invoke-Git([string[]]$arguments) {
    $before = [System.Console]::OutputEncoding
    try { [System.Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
    try { & git -C $script:sync.Root -c core.quotepath=false @arguments 2>$null }
    finally { try { [System.Console]::OutputEncoding = $before } catch { } }
}

# Every version git knows of the compared files, and the one of HEAD. Empty without git.
function Get-GitContent {
    $git = @{ Past = @{}; Head = @{} }
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { return $git }
    $paths = @($script:sync.Folders | ForEach-Object { "Server/$_" }) + "Server/*.json"
    # The history only changes with HEAD, and reading it takes a second.
    $head = [string](Invoke-Git @("rev-parse", "HEAD"))
    $cacheKey = "$($script:sync.Root)|$head|$($paths -join ',')"
    if ($head -and $script:known.GitKey -eq $cacheKey) { return $script:known.Git }
    $log = @(Invoke-Git (@("log", "--format=", "--raw", "--no-abbrev", "--no-renames", "HEAD", "--") + $paths))
    foreach ($line in $log) {
        if ($line -match '^:\d+ \d+ ([0-9a-f]{40}) ([0-9a-f]{40}) \S+\t(.+)$') {
            $key = $matches[3]
            if (-not $git.Past.ContainsKey($key)) { $git.Past[$key] = New-Object 'System.Collections.Generic.HashSet[string]' }
            [void]$git.Past[$key].Add($matches[1])
            [void]$git.Past[$key].Add($matches[2])
        }
    }
    foreach ($line in @(Invoke-Git @("ls-tree", "-r", "HEAD", "--", "Server"))) {
        if ($line -match '^\d+ blob ([0-9a-f]{40})\t(.+)$') { $git.Head[$matches[2]] = $matches[1] }
    }
    if ($head) { $script:known.Git = $git; $script:known.GitKey = $cacheKey }
    return $git
}

# Asks git which of these files it ignores, many at once: a git process per file took seconds with many differences. The
# answers are kept until a .gitignore changes.
function Find-Ignored($rels) {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { return }
    $key = "$($script:sync.Root)|$(Get-FileStamp (Join-Path $script:sync.Root '.gitignore'))|$(Get-FileStamp (Join-Path $script:sync.Root '.git\info\exclude'))"
    if ($script:known.IgnoreKey -ne $key) { $script:known.Ignored = @{}; $script:known.IgnoreKey = $key }
    $ask = @($rels | Where-Object { -not $script:known.Ignored.ContainsKey($_) })
    for ($i = 0; $i -lt $ask.Count; $i += 100) {
        $batch = @($ask[$i..([System.Math]::Min($i + 99, $ask.Count - 1))])
        $ignored = @{}
        foreach ($line in @(Invoke-Git (@("check-ignore") + @($batch | ForEach-Object { "Server/" + $_.Replace('\', '/') })))) { $ignored[[string]$line] = $true }
        foreach ($rel in $batch) { $script:known.Ignored[$rel] = $ignored.ContainsKey("Server/" + $rel.Replace('\', '/')) }
    }
}

# False for what git ignores (state files the server writes): those never ship.
function Test-Shippable($rel) {
    if (-not $script:known.Ignored.ContainsKey($rel)) { Find-Ignored @($rel) }
    return -not $script:known.Ignored[$rel]
}

function Read-SyncState($path) {
    $state = @{}
    if (Test-Path -LiteralPath $path) {
        try {
            $json = [System.IO.File]::ReadAllText($path) | ConvertFrom-Json
            foreach ($property in $json.files.PSObject.Properties) { $state[$property.Name] = [string]$property.Value }
        }
        catch { Say "  WARNING: $path could not be read; it starts again." Yellow }
    }
    return $state
}

function Write-SyncState($path, $state) {
    $files = [ordered]@{}
    foreach ($key in @($state.Keys | Sort-Object)) { $files[$key] = $state[$key] }
    $json = [pscustomobject]@{ about = "Written by tools\content_sync.ps1: the version of each file that Server\ and dist\server last agreed on."; files = $files }
    [System.IO.File]::WriteAllText($path, ($json | ConvertTo-Json -Depth 3))
}

# ---------------------------------------------------------------- what a file is, and which project files it clashes with

function Get-ContentKind($rel) {
    if ($rel -like 'ai\brains\*') { return "AI" }
    if ($rel -like 'ai\formations\*') { return "formation" }
    if ($rel -like 'ai\behaviors\*') { return "behavior" }
    if ($rel -like 'maps\*') { return "map" }
    if ($rel -like 'procedural_dungeons\*\_dungeon*') { return "dungeon settings" }
    if ($rel -like 'procedural_dungeons\*') { return "room" }
    if ($rel -like 'loot_tables\*') { return "loot table" }
    return "settings file"
}

function Get-ContentInfo($rel, $path) {
    $stamp = Get-FileStamp $path
    $kept = $script:known.Info[$path]
    if ($kept -and $kept[0] -eq $stamp) { return $kept[1] }
    $json = Read-ContentJson $path
    $kind = Get-ContentKind $rel
    $id = [System.IO.Path]::GetFileNameWithoutExtension($rel)
    if (($kind -eq "room" -or $kind -eq "loot table") -and $json.id) { $id = [string]$json.id }
    $units = @()
    if ($kind -eq "AI" -and $json.units) { $units = @($json.units) }
    if ($kind -eq "formation" -and $json.bindToUnit -and $json.leader.unit) { $units = @($json.leader.unit) }
    $info = [pscustomobject]@{
        Rel = $rel; Kind = $kind; Id = $id; Folder = (Split-Path -Parent $rel); Units = $units
        Terrain = [string]$json.terrain; Title = [string]$json.name; Author = [string]$json.author; MadeBy = [string]$json.madeBy
        Valid = ($null -ne $json)
    }
    $script:known.Info[$path] = @($stamp, $info)
    return $info
}

# The project files that could be another copy of one of the new files, so that only those are read: any map (told apart
# by its terrain), any loot table, the rooms of the same dungeon, and the AI files of the same name or naming the same unit.
function Get-ConflictCandidates($fresh) {
    $kinds = @{}
    $names = @{}
    $dungeons = @{}
    $units = @{}
    foreach ($item in $fresh) {
        $kinds[$item.Kind] = $true
        $names[$item.Info.Id] = $true
        if ($item.Kind -eq "room" -or $item.Kind -eq "dungeon settings") { $dungeons[$item.Relative.Split('\')[1]] = $true }
        foreach ($unit in $item.Info.Units) { if ($unit) { $units[[string]$unit] = $true } }
    }
    foreach ($rel in (Get-ContentPaths $script:sync.Project)) {
        $kind = Get-ContentKind $rel
        if (-not $kinds[$kind]) { continue }
        if ($kind -eq "map" -or $kind -eq "loot table") { $rel; continue }
        if ($kind -eq "room" -or $kind -eq "dungeon settings") { if ($dungeons[$rel.Split('\')[1]]) { $rel }; continue }
        if ($names[[System.IO.Path]::GetFileNameWithoutExtension($rel)]) { $rel; continue }
        if ($units.Count -eq 0) { continue }
        $text = Get-ContentText ([System.IO.Path]::Combine($script:sync.Project, $rel))
        foreach ($unit in $units.Keys) {
            if ($text.IndexOf($unit, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) { $rel; break }
        }
    }
}

# The files of $others that are another copy of the same thing as $info, the closest first.
function Find-Conflicts($info, $others) {
    $found = @()
    foreach ($other in $others) {
        if ($other.Kind -ne $info.Kind -or $other.Rel -eq $info.Rel) { continue }
        $why = $null
        $code = $null
        $detail = $null
        $close = $false
        if ($info.Kind -eq "map") {
            if ($info.Terrain -and $other.Terrain -eq $info.Terrain) { $why = "a map of the same place ($($info.Terrain))"; $code = "place"; $detail = $info.Terrain }
        }
        elseif ($info.Kind -eq "room" -or $info.Kind -eq "dungeon settings") {
            if ($other.Rel.Split('\')[1] -eq $info.Rel.Split('\')[1]) {
                if ($other.Id -eq $info.Id) { $why = "the same id"; $code = "id"; $close = $true }
                elseif ($info.Kind -eq "room" -and $info.Title -and $other.Folder -eq $info.Folder -and $other.Title -eq $info.Title) { $why = "a room with the same name"; $code = "roomName" }
            }
        }
        elseif ($other.Id -eq $info.Id) { $why = "the same name, in another folder"; $code = "name"; $close = $true }
        elseif ($info.Units.Count -gt 0 -and ($info.Kind -eq "formation" -or $other.Folder -eq $info.Folder)) {
            $shared = @($other.Units | Where-Object { $info.Units -contains $_ })
            if ($shared.Count -gt 0) { $why = "the same unit ($($shared -join ', '))"; $code = "unit"; $detail = $shared -join ', ' }
        }
        if ($why) { $found += [pscustomobject]@{ Rel = $other.Rel; Id = $other.Id; Why = $why; Code = $code; Detail = $detail; Close = $close } }
    }
    return @($found | Sort-Object @{ Expression = { -not $_.Close } }, Rel)
}

# ---------------------------------------------------------------- references to an AI, formation or map by its id

# The same places the launcher's rename follows (Launcher\EnemyAi\AiReferences.cs).
function Get-ReferencePattern($kind, $id) {
    $name = [regex]::Escape($id)
    switch ($kind) {
        "AI" { return '(?i)("(?:ai|becomesAi|summonAi|leaderAi)"\s*:\s*")' + $name + '(?=")' }
        "formation" { return '(?i)("formation"\s*:\s*"|"point:)' + $name + '(?=["/])' }
        "behavior" { return '(?i)("behavior"\s*:\s*")' + $name + '(?=")' }
        "map" { return '(?i)("(?:map|nexusMap|tutorialMap)"\s*:\s*")' + $name + '(?=")' }
    }
    return $null
}

# The text with every reference to $oldId pointing at $newId.
function Edit-References($text, $rel, $kind, $oldId, $newId) {
    $pattern = Get-ReferencePattern $kind $oldId
    if (-not $pattern) { return $text }
    $text = $text -replace $pattern, ('${1}' + $newId)
    # The open world's lists (dist only) write them as values inside "ai": { unit: id } and "formations": { unit: id }.
    if ($rel -eq "world-enemies.json" -and ($kind -eq "AI" -or $kind -eq "formation")) {
        $block = if ($kind -eq "AI") { '"ai"\s*:\s*\{[^{}]*\}' } else { '"formations"\s*:\s*\{[^{}]*\}' }
        $value = '(?i)([:\[,]\s*")' + [regex]::Escape($oldId) + '(?="(?!\s*:))'
        $text = [regex]::Replace($text, $block, [System.Text.RegularExpressions.MatchEvaluator] { param($m) $m.Value -replace $value, ('${1}' + $newId) })
    }
    return $text
}

# The files of one side that name this id, as relative paths.
function Find-ReferenceFiles($base, $kind, $id) {
    if (-not (Get-ReferencePattern $kind $id)) { return @() }
    # Every text of one side, read once for all the ids asked about (until a file is written).
    $texts = $script:sync.Listed[$base]
    if (-not $texts) {
        $rels = @(Get-ContentPaths $base) + @([System.IO.Directory]::GetFiles($base, "*.json") | ForEach-Object { [System.IO.Path]::GetFileName($_) })
        $texts = [System.Collections.Generic.List[object]]::new()
        foreach ($rel in $rels) { $texts.Add(@($rel, (Get-ContentText ([System.IO.Path]::Combine($base, $rel))))) }
        $script:sync.Listed[$base] = $texts
    }
    foreach ($pair in $texts) {
        $rel = $pair[0]
        $text = $pair[1]
        if ($text.IndexOf($id, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
        if ((Edit-References $text $rel $kind $id ($id + "_x")) -cne $text) { $rel }
    }
}

# ---------------------------------------------------------------- finding the differences

function New-ContentItem($rel, $state, $git) {
    $item = [pscustomobject]@{
        Relative = $rel; Project = (Join-Path $script:sync.Project $rel); Test = (Join-Path $script:sync.Test $rel)
        Kind = (Get-ContentKind $rel); State = $state; Shippable = (Test-Shippable $rel); Info = $null
        Actions = @("keep"); Suggested = "keep"; Action = "keep"; Conflicts = @(); Previous = $null
        EditedSince = $false; Untouched = $false; AlsoNew = @(); Needs = @()
    }
    $from = if (Test-Path -LiteralPath $item.Test) { $item.Test } else { $item.Project }
    $item.Info = Get-ContentInfo $rel $from
    if ($state -eq "RemovedInProject") {
        $key = "Server/" + $rel.Replace('\', '/')
        $hash = Get-ContentHash $item.Test
        $known = $git.Past.ContainsKey($key) -and $git.Past[$key].Contains($hash)
        $item.Untouched = $known -or ($script:sync.State[$rel] -eq $hash)
        # not "edited since" when it is still the version both sides last agreed on, even one that was never committed
        $item.EditedSince = $git.Past.ContainsKey($key) -and -not $item.Untouched
    }
    return $item
}

# Copies the files the project added into dist (only counts them in list mode), and returns what needs an answer. With
# $only (file -> $true), the clashes are worked out for those files alone: enough to do the choices made for them, and
# looking them up for every new file takes most of the time when there are many.
function Find-ContentDifferences($only) {
    $sync = $script:sync
    $git = Get-GitContent
    $state = $sync.State
    $settings = @(Get-SettingNames $sync.Project)
    $paths = @{}
    foreach ($rel in @(Get-ContentPaths $sync.Project)) { $paths[$rel] = $true }
    foreach ($rel in @(Get-ContentPaths $sync.Test)) { $paths[$rel] = $true }
    foreach ($name in $settings) { $paths[$name] = $true }
    foreach ($known in @($state.Keys)) { if (-not $paths.ContainsKey($known)) { $state.Remove($known) } }

    $found = New-Object System.Collections.Generic.List[object]    # (file, state) of each difference
    $new = New-Object System.Collections.Generic.List[string]
    $unchanged = 0
    foreach ($rel in @($paths.Keys | Sort-Object)) {
        $project = [System.IO.Path]::Combine($sync.Project, $rel)
        $test = [System.IO.Path]::Combine($sync.Test, $rel)
        $inProject = [System.IO.File]::Exists($project)
        $inTest = [System.IO.File]::Exists($test)
        $key = "Server/" + $rel.Replace('\', '/')
        $base = $state[$rel]
        if ($inProject -and $inTest) {
            $p = Get-ContentHash $project
            $t = Get-ContentHash $test
            if ($p -eq $t) { $state[$rel] = $p; $unchanged++; continue }
            if ($base -eq $p) { $who = "TestChanged" }
            elseif ($base -eq $t -or ($git.Past.ContainsKey($key) -and $git.Past[$key].Contains($t))) { $who = "ProjectChanged"; if (-not $base) { $state[$rel] = $t } }
            elseif ($base) { $who = "BothChanged" }
            elseif ($git.Head[$key] -eq $p) { $who = "TestChanged"; $state[$rel] = $p }
            else { $who = "BothChanged" }
            $found.Add(@($rel, $who))
        }
        elseif ($inProject) {
            # A setting the test copy lost is simply made again; a content file that was there was deleted in the launcher.
            if ($base -and (Get-ContentKind $rel) -ne "settings file") { $found.Add(@($rel, "DeletedInTest")); continue }
            $new.Add($rel)
            if ($sync.ListOnly) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $test) | Out-Null
            Copy-Item -LiteralPath $project -Destination $test -Force
            Clear-Known $test
            $state[$rel] = Get-ContentHash $test
        }
        elseif ($inTest -and (Get-ContentKind $rel) -ne "settings file") {
            $who = if ($base -or $git.Past.ContainsKey($key)) { "RemovedInProject" } else { "NewInTest" }
            $found.Add(@($rel, $who))
        }
    }

    Find-Ignored @($found | ForEach-Object { $_[0] })
    $items = New-Object System.Collections.Generic.List[object]
    foreach ($pair in $found) { $items.Add((New-ContentItem $pair[0] $pair[1] $git)) }
    Set-ContentChoices $items $only
    return [pscustomobject]@{ Items = $items.ToArray(); New = $new.ToArray(); Unchanged = $unchanged }
}

# The clashes of the new files, the actions each item offers and the one "Apply suggested" picks (it only copies, never
# deletes).
function Set-ContentChoices($items, $only) {
    $fresh = @($items | Where-Object { $_.State -eq "NewInTest" -and (-not $only -or $only[$_.Relative]) })
    if ($fresh.Count -gt 0) {
        $others = @(Get-ConflictCandidates $fresh | ForEach-Object { Get-ContentInfo $_ ([System.IO.Path]::Combine($script:sync.Project, $_)) })
        foreach ($item in $fresh) {
            $item.Conflicts = @(Find-Conflicts $item.Info $others)
            if ($item.Conflicts.Count -gt 0) { $item.Previous = $item.Conflicts[0].Rel }
            if ($item.Kind -ne "map" -and -not $only) { $item.AlsoNew = @(Find-Conflicts $item.Info @($fresh | ForEach-Object { $_.Info })) }
        }
        # A file of yours that names a new one: copying it without that one would leave the project pointing at nothing.
        # Only said in a list: with $only nothing is shown.
        foreach ($item in @($items | Where-Object { -not $only -and @("TestChanged", "BothChanged", "NewInTest") -contains $_.State })) {
            $text = [System.IO.File]::ReadAllText($item.Test)
            $item.Needs = @(foreach ($other in $fresh) {
                if ($other.Relative -eq $item.Relative) { continue }
                if ($text.IndexOf($other.Info.Id, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
                $pattern = Get-ReferencePattern $other.Kind $other.Info.Id
                if ($pattern -and $text -match $pattern) { $other }
            })
        }
    }
    foreach ($item in $items) {
        switch ($item.State) {
            "NewInTest" {
                $item.Actions = @("keep", "toProject")
                if ($item.Conflicts.Count -gt 0) { $item.Actions += @("replaceRemove", "replaceInto") }
                else { $item.Suggested = "toProject" }
                $item.Actions += "removeTest"
            }
            "RemovedInProject" { $item.Actions = @("keep", "removeTest", "toProject") }
            "DeletedInTest" { $item.Actions = @("keep", "restore", "removeProject") }
            default {
                $item.Actions = @("keep", "useProject")
                if ($item.Shippable) {
                    $item.Actions += "toProject"
                    if ($item.State -eq "TestChanged" -and $item.Kind -ne "settings file") { $item.Suggested = "toProject" }
                    if ($item.State -eq "ProjectChanged") { $item.Suggested = "useProject" }
                }
            }
        }
    }
}

# What the window says about one item, above its content. A line that starts with "WARNING" stands out.
function Get-ItemNotes($item) {
    switch ($item.State) {
        "TestChanged" { "You changed this in your testing copy. The project still has the older version." }
        "ProjectChanged" { "The project changed since your testing copy got this file." }
        "BothChanged" { "Both copies changed, or there is no record of which did. Read the diff: the side you overwrite goes to _backup." }
        "NewInTest" { "Only your testing copy has this file: the push and the release do not take it yet." }
        "RemovedInProject" { "The project had this file and removed or renamed it. Delete it from the test copy, unless you want it back." }
        "DeletedInTest" { "You deleted or renamed this in your testing copy. The project still has it, so players keep getting it." }
    }
    if ($item.EditedSince) { "You changed it after the project removed it." }
    if (-not $item.Shippable) { "The server writes this file by itself and it never ships." }
    elseif ($item.Kind -eq "settings file") { "A settings file in the project is the default of new installs: check the diff for values that are only yours." }
    if ($item.Kind -ne "settings file" -and -not $item.Info.Valid) { "WARNING: this file could not be read as JSON." }
    if (@("AI", "formation", "behavior") -contains $item.Kind -and $item.Info.Valid -and -not $item.Info.MadeBy -and $item.State -ne "DeletedInTest") {
        'WARNING: no "madeBy". The release build stops on this file until it says how it was made.'
    }
    foreach ($need in $item.Needs) {
        "WARNING: this file uses $($need.Relative), which only your testing copy has. Copy that one too."
    }
    if ($item.AlsoNew.Count -gt 0) {
        "WARNING: another new file of yours is for the same thing:"
        foreach ($other in $item.AlsoNew) { "    $($other.Rel)" }
    }
    if ($item.Conflicts.Count -gt 0) {
        "WARNING: the project already has another copy of this:"
        foreach ($other in $item.Conflicts) { "    $($other.Rel)  -  $($other.Why)" }
        $previous = $item.Conflicts | Where-Object { $_.Rel -eq $item.Previous } | Select-Object -First 1
        if ($previous -and $previous.Id -ne $item.Info.Id) {
            $uses = @(Find-ReferenceFiles $script:sync.Project $item.Kind $previous.Id)
            if ($uses.Count -gt 0) {
                "`"Copy and delete the previous`" also points these at the new name: $($uses -join ', ')"
                if ($uses -contains "dungeons.json") {
                    "WARNING: dungeons.json uses the previous map. Keeping its name is safer: a renamed map needs a RenamedMaps"
                    "entry (Shared\Defaults\DungeonListDefaults.Renames.cs) or old installs lose it."
                }
            }
        }
    }
    if ($item.State -eq "DeletedInTest") {
        $uses = @(Find-ReferenceFiles $script:sync.Project $item.Kind $item.Info.Id)
        if ($uses.Count -gt 0) { "WARNING: the project still uses `"$($item.Info.Id)`" in: $($uses -join ', ')" }
    }
}

# ---------------------------------------------------------------- doing it

# When a journal is asked for (Release Tools, for its Undo), each file is noted before it is first written or removed.
function Add-Journal($side, $rel) {
    $journal = $script:sync.Journal
    if ($null -eq $journal) { return }
    $key = "$side|$rel"
    if ($journal.Contains($key)) { return }
    $journal[$key] = [pscustomobject]@{ side = $side; rel = $rel; existed = (Test-Path -LiteralPath (Join-Path $script:sync.$side $rel)) }
}

# Copies the file a change is about to overwrite or remove. The first copy of a run is the one kept.
function Backup-ContentFile($side, $rel) {
    $path = Join-Path $script:sync.$side $rel
    if (-not (Test-Path -LiteralPath $path)) { return }
    $folder = $script:sync.Backup
    if ($side -eq "Project") { $folder = Join-Path $folder "project" }
    $copy = Join-Path $folder $rel
    if (Test-Path -LiteralPath $copy) { return }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy) | Out-Null
    # Without its copy, nothing is overwritten or removed.
    Copy-Item -LiteralPath $path -Destination $copy -Force -ErrorAction Stop
}

function Set-ContentFile($side, $rel, [byte[]]$bytes) {
    Add-Journal $side $rel
    Backup-ContentFile $side $rel
    $path = Join-Path $script:sync.$side $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    [System.IO.File]::WriteAllBytes($path, $bytes)
    Clear-Known $path
}

function Remove-ContentFile($side, $rel) {
    Add-Journal $side $rel
    Backup-ContentFile $side $rel
    $path = Join-Path $script:sync.$side $rel
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force -ErrorAction Stop }
    Clear-Known $path
}

function Rename-References($side, $kind, $oldId, $newId) {
    $base = $script:sync.$side
    foreach ($rel in @(Find-ReferenceFiles $base $kind $oldId)) {
        $text = $script:latin.GetString([System.IO.File]::ReadAllBytes((Join-Path $base $rel)))
        Set-ContentFile $side $rel $script:latin.GetBytes((Edit-References $text $rel $kind $oldId $newId))
        Say "    $side\${rel}: now points at $newId"
    }
}

# A line of docs\notes\pending-notes.md for a change made in Server\: one line per file, with the net effect of the
# changes since the last release notes.
function Add-ContentNote($verb, $info, $extra) {
    $path = Join-Path $script:sync.Root "docs\notes\pending-notes.md"
    $lines = New-Object System.Collections.Generic.List[string]
    if (Test-Path -LiteralPath $path) { $lines.AddRange([string[]][System.IO.File]::ReadAllLines($path)) }
    else {
        $lines.Add("# Waiting for the notes of the next version")
        $lines.Add("")
        $lines.Add("What changed in the project since the last release notes. ``tools\content_sync.ps1`` adds a line for each file it changes")
        $lines.Add("in ``Server\``. At the start of the next cycle these lines move into that version's update notes and release notes")
        $lines.Add("(``docs/releasing.md``) and leave this file.")
        $lines.Add("")
    }
    $mark = ' <!--(\w+) ' + [regex]::Escape($info.Rel) + '-->$'
    for ($i = $lines.Count - 1; $i -ge 0; $i--) {
        if ($lines[$i] -notmatch $mark) { continue }
        $was = $matches[1]
        $lines.RemoveAt($i)
        # Added and removed again since the last notes: nothing to tell.
        if ($was -eq "added" -and $verb -eq "removed") { [System.IO.File]::WriteAllLines($path, $lines.ToArray()); return }
        if ($was -eq "added") { $verb = "added" }
        elseif ($was -eq "removed" -and $verb -eq "added") { $verb = "changed" }
    }
    $details = @()
    if ($info.Units.Count -gt 0) { $details += "unit " + ($info.Units -join ", ") }
    if (($info.Kind -eq "map" -or $info.Kind -eq "room") -and $info.Title) { $details += "`"$($info.Title)`"" }
    if ($info.Kind -eq "room" -or $info.Kind -eq "dungeon settings") { $details += $info.Rel.Split('\')[1] }
    if ($info.Author) { $details += "by $($info.Author)" + $(if ($info.MadeBy) { ", $($info.MadeBy)" }) }
    if ($extra) { $details += $extra }
    $about = if ($details.Count -gt 0) { " (" + ($details -join "; ") + ")" } else { "" }
    $title = (Get-Culture).TextInfo.ToTitleCase($verb)
    $lines.Add("- $title the $($info.Kind) ``$($info.Id)``$about. <!--$verb $($info.Rel)-->")
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    [System.IO.File]::WriteAllLines($path, $lines.ToArray())
}

function Invoke-ContentAction($item) {
    $sync = $script:sync
    $state = $sync.State
    $rel = $item.Relative
    switch ($item.Action) {
        { $_ -eq "useProject" -or $_ -eq "restore" } {
            Set-ContentFile "Test" $rel ([System.IO.File]::ReadAllBytes($item.Project))
            $state[$rel] = Get-ContentHash $item.Project
            Say "  project -> test copy: $rel"
        }
        "toProject" {
            $verb = if (Test-Path -LiteralPath $item.Project) { "changed" } else { "added" }
            Set-ContentFile "Project" $rel ([System.IO.File]::ReadAllBytes($item.Test))
            $state[$rel] = Get-ContentHash $item.Test
            if ($item.Shippable) { Add-ContentNote $verb $item.Info $null }
            Say "  copied into the project: Server\$rel"
        }
        "removeTest" {
            Remove-ContentFile "Test" $rel
            $state.Remove($rel)
            Say "  deleted from the test copy: $rel"
        }
        "removeProject" {
            Remove-ContentFile "Project" $rel
            $state.Remove($rel)
            Add-ContentNote "removed" $item.Info $null
            Say "  deleted from the project: Server\$rel"
        }
        "replaceRemove" {
            $previous = $item.Previous
            if (-not (Test-Path -LiteralPath (Join-Path $sync.Project $previous))) { Say "  WARNING: skipped $rel, $previous is already gone." Yellow; return }
            $old = Get-ContentInfo $previous (Join-Path $sync.Project $previous)
            Set-ContentFile "Project" $rel ([System.IO.File]::ReadAllBytes($item.Test))
            Remove-ContentFile "Project" $previous
            Remove-ContentFile "Test" $previous
            $state[$rel] = Get-ContentHash $item.Test
            $state.Remove($previous)
            Say "  copied into the project: Server\$rel (deleted the previous, $previous)"
            if ($old.Id -ne $item.Info.Id) {
                Rename-References "Project" $item.Kind $old.Id $item.Info.Id
                Rename-References "Test" $item.Kind $old.Id $item.Info.Id
            }
            Add-ContentNote "removed" $old $null
            $replaces = if ($old.Id -ne $item.Info.Id) { "replaces ``$($old.Id)``" } else { "moved from $($old.Folder)" }
            Add-ContentNote "added" $item.Info $replaces
        }
        "replaceInto" {
            $previous = $item.Previous
            if (-not (Test-Path -LiteralPath (Join-Path $sync.Project $previous))) { Say "  WARNING: skipped $rel, $previous is already gone." Yellow; return }
            $old = Get-ContentInfo $previous (Join-Path $sync.Project $previous)
            $text = $script:latin.GetString([System.IO.File]::ReadAllBytes($item.Test))
            if ($old.Id -ne $item.Info.Id) {
                # The content takes the previous file's name: its own id, its name when that is the id, and its embedded behaviors.
                $new = [regex]::Escape($item.Info.Id)
                $text = $text -replace ('(?i)("(?:id|name)"\s*:\s*")' + $new + '(?=")'), ('${1}' + $old.Id)
                if ($item.Kind -eq "AI") { $text = $text -replace ('(?i)("(?:id|behavior)"\s*:\s*")' + $new + '(?=_)'), ('${1}' + $old.Id) }
            }
            $bytes = $script:latin.GetBytes($text)
            Set-ContentFile "Project" $previous $bytes
            Set-ContentFile "Test" $previous $bytes
            Remove-ContentFile "Test" $rel
            $state[$previous] = Get-ContentHash (Join-Path $sync.Project $previous)
            Say "  put into the previous file: Server\$previous (from $rel)"
            if ($old.Id -ne $item.Info.Id) { Rename-References "Test" $item.Kind $item.Info.Id $old.Id }
            Add-ContentNote "changed" (Get-ContentInfo $previous (Join-Path $sync.Project $previous)) $null
        }
    }
}

# ---------------------------------------------------------------- the whole run

# One line per file. A file changed on both sides is the one to look at.
function Write-Differences($items, $title) {
    if (@($items).Count -eq 0) { return }
    Say $title
    foreach ($item in $items) {
        $color = if ($item.State -eq "BothChanged" -and $item.Shippable) { "Yellow" } else { $null }
        Say ("    {0}  ({1})" -f $item.Relative, (Get-StateLabel $item)) $color
    }
}

# The build's way, without the window: take what the project changed or removed, where you did not change the file.
function Update-TestCopy($items) {
    foreach ($item in $items) {
        if (-not $item.Shippable) { continue }
        if ($item.State -eq "ProjectChanged") { $item.Action = "useProject" }
        elseif ($item.State -eq "RemovedInProject" -and $item.Untouched) { $item.Action = "removeTest" }
        else { continue }
        try { Invoke-ContentAction $item }
        catch { Say "  WARNING: $($item.Relative): $($_.Exception.Message)" Yellow }
    }
    Write-Differences @($items | Where-Object { $_.Action -eq "keep" }) "  Left in your testing copy as they were (""Sync content.ps1"" decides them):"
}

# Does the chosen actions. Replacements first: they rewrite references that a later copy then carries to the other side.
function Invoke-ContentActions($items) {
    $script:contentFailures = [ordered]@{}   # file -> why it could not be done, for Release Tools
    foreach ($action in "replaceInto", "replaceRemove", "removeProject", "removeTest", "restore", "toProject", "useProject") {
        foreach ($item in @($items | Where-Object { $_.Action -eq $action })) {
            # A replacement may already have taken this file away on both sides.
            if (-not (Test-Path -LiteralPath $item.Project) -and -not (Test-Path -LiteralPath $item.Test)) { continue }
            try { Invoke-ContentAction $item }
            catch {
                $script:contentFailures[$item.Relative] = Get-FailureReason $_
                Say "  WARNING: $($item.Relative): $($script:contentFailures[$item.Relative])" Yellow
            }
        }
    }
}

# The message of what really went wrong, without PowerShell's "Exception calling ... with ... argument(s)" around it.
function Get-FailureReason($record) {
    $problem = $record.Exception
    while ($problem.InnerException) { $problem = $problem.InnerException }
    return $problem.Message
}

# The window's way: ask, then apply. Closing the window changes nothing on either side.
function Resolve-WithWindow($items, $continueText) {
    if (Show-ContentWindow $items $continueText) {
        Invoke-ContentActions $items
    }
    else {
        foreach ($item in $items) { $item.Action = "keep" }
        Say "  Content window closed: nothing was changed."
    }
    $left = @($items | Where-Object { $_.Action -eq "keep" -and ((Test-Path -LiteralPath $_.Project) -or (Test-Path -LiteralPath $_.Test)) })
    Write-Differences $left "  Left as they were:"
    $changed = @($items | Where-Object { @("toProject", "replaceRemove", "replaceInto", "removeProject") -contains $_.Action })
    if ($changed.Count -gt 0) { Say "  Server\ changed and is not committed yet. The notes for it are in docs\notes\pending-notes.md." Yellow }
}

# What the other functions work on (also used by Release Tools). With $listOnly, finding the differences changes nothing.
function Initialize-ContentSync($root, $projectFolder, $testFolder, $backupFolder, $listOnly) {
    $statePath = Join-Path $testFolder "content-sync.json"
    New-Item -ItemType Directory -Force -Path $testFolder | Out-Null
    $script:sync = @{
        Root = $root
        Project = $projectFolder.TrimEnd('\')
        Test = $testFolder.TrimEnd('\')
        Backup = $backupFolder
        ListOnly = $listOnly
        # The known folders are compared even when only the testing copy has them yet.
        Folders = @(@(Get-ContentFolders $projectFolder) + @("maps", "ai", "loot_tables", "procedural_dungeons") | Sort-Object -Unique)
        StatePath = $statePath
        State = Read-SyncState $statePath
        Journal = $null
        Listed = @{}    # side -> its files' texts, for Find-ReferenceFiles
    }
}

# Compares the two sides and does what the mode says (top of this file). Except in list mode, the files the project added
# are always copied into dist.
function Sync-ServerContent($root, $projectFolder, $testFolder, $backupFolder, $mode, $continueText) {
    Initialize-ContentSync $root $projectFolder $testFolder $backupFolder ($mode -eq "list")

    $found = Find-ContentDifferences
    $items = @($found.Items)
    $copied = if ($mode -eq "list") { "to copy into dist" } else { "copied into dist" }
    Say ("  content: {0} new file(s) {1}, {2} identical, {3} different" -f $found.New.Count, $copied, $found.Unchanged, $items.Count)
    if ($mode -eq "list") {
        if ($found.New.Count -gt 0) {
            Say "  New in the project:"
            foreach ($rel in $found.New) { Say "    $rel" }
        }
        Write-Differences $items "  Different:"
        Say "  List only: nothing was changed."
        return
    }
    if ($items.Count -gt 0) {
        if ($mode -eq "ask") { Resolve-WithWindow $items $continueText }
        else { Update-TestCopy $items }
    }
    Write-SyncState $script:sync.StatePath $script:sync.State
}

function Get-StateLabel($item) {
    if (-not $item.Shippable) { return "Server state file" }
    switch ($item.State) {
        "TestChanged" { return "Changed in test" }
        "ProjectChanged" { return "Changed in project" }
        "BothChanged" { return "Changed in both" }
        "NewInTest" { if ($item.Conflicts.Count -gt 0) { return "New in test, clashes" } return "New in test" }
        "RemovedInProject" { return "Removed in project" }
        "DeletedInTest" { return "Deleted in test" }
    }
    return $item.State
}

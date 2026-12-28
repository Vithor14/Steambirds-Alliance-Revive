# The window of the content sync (content_sync.ps1): the files that differ between Server\ and dist\server, each with
# what it is, a diff and the actions that fit it. Show-ContentWindow is the entry point. It changes no file: it writes the
# answer in each item (Action, Previous) and content_sync.ps1 applies it. It is not run by itself.
# Saved as UTF-8 with BOM: Windows PowerShell reads a file without one in the ANSI code page.

# ---------------------------------------------------------------- words

function Get-ActionShort($action) {
    switch ($action) {
        "keep" { return "Leave" }
        "useProject" { return "Use project" }
        "toProject" { return "Copy to project" }
        "replaceRemove" { return "Copy, delete previous" }
        "replaceInto" { return "Replace previous" }
        "removeTest" { return "Delete from test" }
        "restore" { return "Restore to test" }
        "removeProject" { return "Delete from project" }
    }
}

function Get-ActionText($action, $item) {
    $differs = @("TestChanged", "ProjectChanged", "BothChanged") -contains $item.State
    switch ($action) {
        "keep" { return "Leave it as it is  ·  nothing changes" }
        "useProject" { return "Use the project copy  ·  replaces your testing copy" }
        "toProject" {
            if ($differs) { return "Copy to the project  ·  your version replaces the project's" }
            return "Copy to the project  ·  goes into the next push and release"
        }
        "replaceRemove" { return "Copy to the project and delete the previous  ·  your name stays, references follow it" }
        "replaceInto" { return "Replace the previous, keeping its name  ·  your content goes into the old file" }
        "removeTest" { return "Delete from the test copy" }
        "restore" { return "Restore to the test copy  ·  takes the project's file again" }
        "removeProject" { return "Delete from the project too  ·  players lose it with the next release" }
    }
}

# Before anything is deleted, or copied without a file it uses. Returns $false to go back to the window.
function Confirm-ContentChanges($items) {
    $removed = @($items | ForEach-Object {
        switch ($_.Action) {
            "removeTest" { "Test copy:  $($_.Relative)" }
            "removeProject" { "Project:  $($_.Relative)" }
            "replaceRemove" { "Project and test copy:  $($_.Previous)" }
        }
    })
    $copies = @("toProject", "replaceRemove", "replaceInto")
    $missing = @(foreach ($item in @($items | Where-Object { $copies -contains $_.Action })) {
        foreach ($need in $item.Needs) {
            if ($copies -notcontains $need.Action) { "$($item.Relative)  uses  $($need.Relative)" }
        }
    })
    if ($removed.Count -eq 0 -and $missing.Count -eq 0) { return $true }
    $text = ""
    if ($removed.Count -gt 0) {
        $text += "These files will be deleted (a copy stays in dist\server\_backup):`n" + (($removed | Select-Object -First 15) -join "`n")
        if ($removed.Count -gt 15) { $text += "`nand $($removed.Count - 15) more" }
        $text += "`n`n"
    }
    if ($missing.Count -gt 0) {
        $text += "WARNING: the project would use files it does not get:`n" + (($missing | Select-Object -First 15) -join "`n") + "`n`n"
    }
    $answer = [System.Windows.Forms.MessageBox]::Show($text + "Apply?", "Check before applying", "OKCancel", "Warning")
    return $answer -eq "OK"
}

# ---------------------------------------------------------------- the diff

# Diff lines: Kind is meta, del (only on the left), add (only on the right) or ctx. Either side may be missing.
function Get-DiffLines($left, $right) {
    $result = New-Object System.Collections.Generic.List[object]
    $hasLeft = $left -and (Test-Path -LiteralPath $left)
    $hasRight = $right -and (Test-Path -LiteralPath $right)
    if (-not ($hasLeft -and $hasRight)) {
        $path = if ($hasRight) { $right } else { $left }
        $kind = if ($hasRight) { "add" } else { "del" }
        $sign = if ($hasRight) { "+ " } else { "- " }
        foreach ($line in @(Get-Content -LiteralPath $path -Encoding UTF8 -TotalCount 4000)) {
            $result.Add([pscustomobject]@{ Kind = $kind; Text = $sign + $line })
        }
        return $result
    }
    $raw = @()
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $raw = @(& git -c core.safecrlf=false diff --no-index --unified=3 -- $left $right 2>&1 | ForEach-Object { "$_" })
    }
    if ($raw.Count -eq 0) {
        $a = @(Get-Content -LiteralPath $left -Encoding UTF8)
        $b = @(Get-Content -LiteralPath $right -Encoding UTF8)
        $raw = @(Compare-Object $a $b -CaseSensitive | ForEach-Object {
            if ($_.SideIndicator -eq "<=") { "-" + $_.InputObject } else { "+" + $_.InputObject }
        })
    }
    foreach ($line in $raw) {
        if ($line -match '^(diff --git |index |--- |\+\+\+ |warning: )') { continue }
        $kind = "ctx"
        if ($line.StartsWith("@@")) { $kind = "meta" }
        elseif ($line.StartsWith("-")) { $kind = "del" }
        elseif ($line.StartsWith("+")) { $kind = "add" }
        $result.Add([pscustomobject]@{ Kind = $kind; Text = $line })
        if ($result.Count -ge 4000) {
            $result.Add([pscustomobject]@{ Kind = "meta"; Text = "Diff cut at 4000 lines." })
            break
        }
    }
    if ($result.Count -eq 0) { $result.Add([pscustomobject]@{ Kind = "meta"; Text = "No line differs (only line endings or encoding)." }) }
    return $result
}

function Write-ContentLines($box, $lines) {
    $colors = @{
        warn = @((New-Color 140 84 16), (New-Color 255 244 222))
        note = @((New-Color 60 56 48), (New-Color 245 242 234))
        meta = @((New-Color 90 84 72), (New-Color 245 242 234))
        del  = @((New-Color 140 32 32), (New-Color 255 236 236))
        add  = @((New-Color 22 96 52), (New-Color 230 245 232))
        ctx  = @((New-Color 40 38 34), (New-Color 255 255 255))
    }
    $box.Clear()
    foreach ($line in $lines) {
        $box.SelectionStart = $box.TextLength
        $box.SelectionLength = 0
        $box.SelectionColor = $colors[$line.Kind][0]
        $box.SelectionBackColor = $colors[$line.Kind][1]
        $box.AppendText($line.Text + "`n")
    }
    $box.SelectionStart = 0
    $box.ScrollToCaret()
}

# ---------------------------------------------------------------- the list and the details

function New-Color($r, $g, $b) { return [System.Drawing.Color]::FromArgb($r, $g, $b) }

function New-FlatButton($text) {
    $button = New-Object System.Windows.Forms.Button
    $button.Text = $text
    $button.AutoSize = $true
    $button.FlatStyle = "Flat"
    $button.FlatAppearance.BorderColor = New-Color 196 188 172
    $button.BackColor = New-Color 255 252 246
    $button.ForeColor = New-Color 40 38 34
    $button.Padding = New-Object System.Windows.Forms.Padding(8, 2, 8, 2)
    $button.Margin = New-Object System.Windows.Forms.Padding(0, 0, 8, 4)
    return $button
}

function Set-RowLook($row, $item) {
    $row.SubItems[3].Text = Get-ActionShort $item.Action
    switch -Wildcard ($item.Action) {
        "keep" { $row.ForeColor = New-Color 40 38 34 }
        "remove*" { $row.ForeColor = New-Color 150 36 36 }
        "replaceRemove" { $row.ForeColor = New-Color 150 36 36 }
        "useProject" { $row.ForeColor = New-Color 28 84 58 }
        "restore" { $row.ForeColor = New-Color 28 84 58 }
        default { $row.ForeColor = New-Color 140 84 16 }
    }
}

function Update-ContentSummary {
    $items = $script:cw.Items
    $toProject = @($items | Where-Object { @("toProject", "replaceRemove", "replaceInto", "removeProject") -contains $_.Action }).Count
    $toTest = @($items | Where-Object { @("useProject", "restore", "removeTest") -contains $_.Action }).Count
    $keep = @($items | Where-Object { $_.Action -eq "keep" }).Count
    $script:cw.Summary.Text = "{0} change the project    ·    {1} change the test copy    ·    {2} left as they are" -f $toProject, $toTest, $keep
}

function Get-SelectedItem {
    if ($script:cw.List.SelectedItems.Count -eq 0) { return $null }
    return $script:cw.List.SelectedItems[0].Tag
}

function Fill-ContentList {
    $selected = Get-SelectedItem
    $filter = $script:cw.Filter.Text.Trim()
    $script:cw.Filling = $true
    $list = $script:cw.List
    $list.BeginUpdate()
    $list.Items.Clear()
    $restore = $null
    foreach ($item in $script:cw.Items) {
        if ($filter -and $item.Relative.IndexOf($filter, [StringComparison]::OrdinalIgnoreCase) -lt 0) { continue }
        $row = New-Object System.Windows.Forms.ListViewItem([System.IO.Path]::GetFileName($item.Relative))
        [void]$row.SubItems.Add([string](Split-Path -Parent $item.Relative))
        [void]$row.SubItems.Add((Get-StateLabel $item))
        [void]$row.SubItems.Add("")
        $row.Tag = $item
        Set-RowLook $row $item
        [void]$list.Items.Add($row)
        if ($selected -and $item.Relative -eq $selected.Relative) { $restore = $row }
    }
    $list.EndUpdate()
    if (-not $restore -and $list.Items.Count -gt 0) { $restore = $list.Items[0] }
    if ($restore) { $restore.Selected = $true }
    $script:cw.Filling = $false
    Update-ContentSummary
    Show-ContentDetails
}

function Get-FileStampText($path) {
    if (-not (Test-Path -LiteralPath $path)) { return "not there" }
    $file = Get-Item -LiteralPath $path
    $size = if ($file.Length -ge 1KB) { "{0:N0} KB" -f ($file.Length / 1KB) } else { "$($file.Length) bytes" }
    return "{0}, {1}" -f $file.LastWriteTime.ToString("dd/MM/yyyy HH:mm"), $size
}

# The notes of the item and the diff against what it would replace.
function Show-ContentDiff($item) {
    $key = "$($item.Relative)|$($item.Previous)"
    if (-not $script:cw.Notes.ContainsKey($key)) { $script:cw.Notes[$key] = @(Get-ItemNotes $item) }
    $warning = $false
    $lines = @($script:cw.Notes[$key] | ForEach-Object {
        if ($_.StartsWith("WARNING")) { $warning = $true } elseif (-not $_.StartsWith("    ")) { $warning = $false }
        [pscustomobject]@{ Kind = $(if ($warning) { "warn" } else { "note" }); Text = $_ }
    })

    $left = $item.Project
    $legend = "Red lines are only in the project. Green lines are only in your testing copy."
    if ($item.State -eq "NewInTest" -and $item.Previous) {
        $left = Join-Path $script:sync.Project $item.Previous
        $legend = "Red lines are only in the previous file. Green lines are only in your new file."
    }
    elseif ($item.State -eq "NewInTest" -or $item.State -eq "RemovedInProject") { $legend = "Your file." }
    elseif ($item.State -eq "DeletedInTest") { $legend = "The project's file." }
    $script:cw.Legend.Text = $legend
    Write-ContentLines $script:cw.Box ($lines + @(Get-DiffLines $left $item.Test))
}

function Show-ContentDetails {
    $item = Get-SelectedItem
    $script:cw.Filling = $true
    $script:cw.Actions.SuspendLayout()
    $script:cw.Actions.Controls.Clear()
    if (-not $item) {
        $script:cw.Title.Text = "Pick a file"
        $script:cw.Stamps.Text = ""
        $script:cw.PreviousRow.Visible = $false
        $script:cw.Box.Clear()
    }
    else {
        $script:cw.Title.Text = "$($item.Relative)   ·   $($item.Kind)"
        $script:cw.Stamps.Text = "Testing copy: $(Get-FileStampText $item.Test)      Project: $(Get-FileStampText $item.Project)"
        foreach ($action in $item.Actions) {
            $radio = New-Object System.Windows.Forms.RadioButton
            $radio.Text = Get-ActionText $action $item
            $radio.Tag = $action
            $radio.AutoSize = $true
            $radio.Margin = New-Object System.Windows.Forms.Padding(8, 1, 8, 1)
            $radio.Checked = ($item.Action -eq $action)
            $radio.Add_CheckedChanged({
                param($sender, $e)
                if ($script:cw.Filling -or -not $sender.Checked) { return }
                $current = Get-SelectedItem
                if (-not $current) { return }
                $current.Action = [string]$sender.Tag
                Set-RowLook $script:cw.List.SelectedItems[0] $current
                Update-ContentSummary
            })
            $script:cw.Actions.Controls.Add($radio)
        }
        $script:cw.PreviousRow.Visible = ($item.Conflicts.Count -gt 0)
        $script:cw.Previous.Items.Clear()
        if ($item.Conflicts.Count -gt 0) {
            foreach ($other in $item.Conflicts) { [void]$script:cw.Previous.Items.Add($other.Rel) }
            $script:cw.Previous.SelectedItem = $item.Previous
        }
        Show-ContentDiff $item
    }
    $script:cw.Actions.ResumeLayout()
    $script:cw.Filling = $false
}

# "suggested" copies what has one safe answer, "keep" leaves everything, "useProject" takes the project's copy of every
# file that differs.
function Set-AllActions($what) {
    foreach ($item in $script:cw.Items) {
        if ($what -eq "suggested") { if ($item.Suggested -ne "keep") { $item.Action = $item.Suggested } }
        elseif ($item.Actions -contains $what) { $item.Action = $what }
    }
    Fill-ContentList
}

# ---------------------------------------------------------------- the window

# Returns $true when the answers are to be applied, $false when the window was closed (or cannot open).
function Show-ContentWindow($items, $continueText) {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        Add-Type -AssemblyName System.Drawing
    }
    catch {
        Say "  WARNING: the content window could not open. Nothing was changed." Yellow
        return $false
    }
    [System.Windows.Forms.Application]::EnableVisualStyles()
    $cream = New-Color 245 242 234
    $ink = New-Color 40 38 34
    $muted = New-Color 110 104 94
    $white = [System.Drawing.Color]::White

    $form = New-Object System.Windows.Forms.Form
    $form.Text = "Content: project and testing copy"
    $form.StartPosition = "CenterScreen"
    $form.Width = 1240
    $form.Height = 800
    $form.MinimumSize = New-Object System.Drawing.Size(960, 600)
    $form.MinimizeBox = $false
    $form.BackColor = $cream
    $form.Font = New-Object System.Drawing.Font("Segoe UI", 9)

    $header = New-Object System.Windows.Forms.Panel
    $header.Dock = "Top"
    $header.Height = 72
    $header.BackColor = New-Color 30 31 37
    $title = New-Object System.Windows.Forms.Label
    $title.AutoSize = $true
    $title.ForeColor = $white
    $title.Font = New-Object System.Drawing.Font("Segoe UI", 14, [System.Drawing.FontStyle]::Bold)
    $title.Text = "What to do with the files that differ?"
    $title.Location = New-Object System.Drawing.Point(18, 10)
    $subtitle = New-Object System.Windows.Forms.Label
    $subtitle.AutoSize = $true
    $subtitle.ForeColor = New-Color 210 206 196
    $subtitle.Location = New-Object System.Drawing.Point(20, 42)
    $subtitle.Text = "Server\ goes into the push and the release. Launcher\dist\server is what your launcher runs and writes."
    $header.Controls.Add($title)
    $header.Controls.Add($subtitle)

    $footer = New-Object System.Windows.Forms.Panel
    $footer.Dock = "Bottom"
    $footer.Height = 56
    $footer.BackColor = New-Color 236 231 220
    $summary = New-Object System.Windows.Forms.Label
    $summary.AutoSize = $true
    $summary.ForeColor = $ink
    $summary.Location = New-Object System.Drawing.Point(16, 19)
    $buttons = New-Object System.Windows.Forms.FlowLayoutPanel
    $buttons.Dock = "Right"
    $buttons.FlowDirection = "RightToLeft"
    $buttons.Width = 420
    $buttons.Padding = New-Object System.Windows.Forms.Padding(0, 11, 12, 0)
    $apply = New-FlatButton $continueText
    $apply.BackColor = New-Color 232 184 74
    $apply.FlatAppearance.BorderColor = New-Color 196 148 42
    $apply.Font = New-Object System.Drawing.Font("Segoe UI", 9, [System.Drawing.FontStyle]::Bold)
    $cancel = New-FlatButton "Change nothing"
    $cancel.DialogResult = [System.Windows.Forms.DialogResult]::Cancel
    $buttons.Controls.Add($apply)
    $buttons.Controls.Add($cancel)
    $footer.Controls.Add($summary)
    $footer.Controls.Add($buttons)

    $split = New-Object System.Windows.Forms.SplitContainer
    $split.Dock = "Fill"
    $split.BackColor = $cream
    # A new SplitContainer is 150 x 100 px: the real minimums are set once the window has its size.
    $split.Panel1MinSize = 25
    $split.Panel2MinSize = 25
    $split.Panel1.Padding = New-Object System.Windows.Forms.Padding(12, 10, 6, 10)
    $split.Panel2.Padding = New-Object System.Windows.Forms.Padding(6, 10, 12, 10)

    $leftTop = New-Object System.Windows.Forms.FlowLayoutPanel
    $leftTop.Dock = "Top"
    $leftTop.AutoSize = $true
    $leftTop.WrapContents = $true
    $filterLabel = New-Object System.Windows.Forms.Label
    $filterLabel.AutoSize = $true
    $filterLabel.ForeColor = $muted
    $filterLabel.Text = "Filter"
    $filterLabel.Margin = New-Object System.Windows.Forms.Padding(0, 6, 8, 0)
    $filter = New-Object System.Windows.Forms.TextBox
    $filter.Width = 260
    $filter.Margin = New-Object System.Windows.Forms.Padding(0, 2, 0, 8)
    $leftTop.Controls.Add($filterLabel)
    $leftTop.Controls.Add($filter)
    $leftTop.SetFlowBreak($filter, $true)
    $suggested = New-FlatButton "Apply suggested"
    $leave = New-FlatButton "Leave all"
    $useProject = New-FlatButton "Use project for all changed"
    $leftTop.Controls.Add($suggested)
    $leftTop.Controls.Add($leave)
    $leftTop.Controls.Add($useProject)

    $list = New-Object System.Windows.Forms.ListView
    $list.Dock = "Fill"
    $list.View = "Details"
    $list.FullRowSelect = $true
    $list.HideSelection = $false
    $list.MultiSelect = $false
    $list.BorderStyle = "FixedSingle"
    $list.BackColor = $white
    [void]$list.Columns.Add("File", 170)
    [void]$list.Columns.Add("Folder", 90)
    [void]$list.Columns.Add("Status", 135)
    [void]$list.Columns.Add("Action", 135)
    $split.Panel1.Controls.Add($list)
    $split.Panel1.Controls.Add($leftTop)

    $fileTitle = New-Object System.Windows.Forms.Label
    $fileTitle.Dock = "Top"
    $fileTitle.Height = 22
    $fileTitle.AutoEllipsis = $true
    $fileTitle.Font = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Bold)
    $fileTitle.ForeColor = $ink
    $stamps = New-Object System.Windows.Forms.Label
    $stamps.Dock = "Top"
    $stamps.Height = 20
    $stamps.ForeColor = $muted
    $actions = New-Object System.Windows.Forms.FlowLayoutPanel
    $actions.Dock = "Top"
    $actions.FlowDirection = "TopDown"
    $actions.WrapContents = $false
    $actions.AutoSize = $true
    $actions.AutoSizeMode = "GrowAndShrink"
    $actions.BackColor = $white
    $actions.BorderStyle = "FixedSingle"
    $actions.Padding = New-Object System.Windows.Forms.Padding(0, 4, 0, 4)
    $previousRow = New-Object System.Windows.Forms.Panel
    $previousRow.Dock = "Top"
    $previousRow.Height = 34
    $previousLabel = New-Object System.Windows.Forms.Label
    $previousLabel.AutoSize = $true
    $previousLabel.Text = "Previous file:"
    $previousLabel.Location = New-Object System.Drawing.Point(0, 10)
    $previous = New-Object System.Windows.Forms.ComboBox
    $previous.DropDownStyle = "DropDownList"
    $previous.Location = New-Object System.Drawing.Point(86, 6)
    $previous.Width = 480
    $previousRow.Controls.Add($previousLabel)
    $previousRow.Controls.Add($previous)
    $legend = New-Object System.Windows.Forms.Label
    $legend.Dock = "Top"
    $legend.Height = 24
    $legend.TextAlign = "BottomLeft"
    $legend.ForeColor = $muted
    $box = New-Object System.Windows.Forms.RichTextBox
    $box.Dock = "Fill"
    $box.ReadOnly = $true
    $box.ScrollBars = "Vertical"
    $box.WordWrap = $true
    $box.DetectUrls = $false
    $box.Font = New-Object System.Drawing.Font("Consolas", 9)
    $box.BackColor = $white
    $box.BorderStyle = "FixedSingle"
    # Docked controls stack in the reverse order they are added.
    foreach ($control in $box, $legend, $previousRow, $actions, $stamps, $fileTitle) { $split.Panel2.Controls.Add($control) }

    $form.Controls.Add($split)
    $form.Controls.Add($footer)
    $form.Controls.Add($header)
    $form.CancelButton = $cancel

    # WinForms calls the handlers later, outside this function, so the controls live in script scope.
    $script:cw = @{
        Form = $form; Items = $items; List = $list; Filter = $filter; Summary = $summary; Title = $fileTitle; Stamps = $stamps
        Actions = $actions; PreviousRow = $previousRow; Previous = $previous; Legend = $legend; Box = $box
        Split = $split; Notes = @{}; Filling = $false
    }

    $list.Add_SelectedIndexChanged({ if (-not $script:cw.Filling -and $script:cw.List.SelectedItems.Count -gt 0) { Show-ContentDetails } })
    $filter.Add_TextChanged({ Fill-ContentList })
    $previous.Add_SelectedIndexChanged({
        if ($script:cw.Filling) { return }
        $current = Get-SelectedItem
        if (-not $current) { return }
        $current.Previous = [string]$script:cw.Previous.SelectedItem
        Show-ContentDiff $current
    })
    $suggested.Add_Click({ Set-AllActions "suggested" })
    $leave.Add_Click({ Set-AllActions "keep" })
    $useProject.Add_Click({ Set-AllActions "useProject" })
    $apply.Add_Click({
        if (Confirm-ContentChanges $script:cw.Items) { $script:cw.Form.DialogResult = [System.Windows.Forms.DialogResult]::OK }
    })
    $form.Add_Shown({
        $width = $script:cw.Split.Width
        if ($width -gt 700) {
            $script:cw.Split.Panel1MinSize = 300
            $script:cw.Split.Panel2MinSize = 380
            $script:cw.Split.SplitterDistance = [Math]::Max(340, [int]($width * 0.47))
        }
        Fill-ContentList
    })

    $result = $form.ShowDialog()
    $form.Dispose()
    return $result -eq [System.Windows.Forms.DialogResult]::OK
}

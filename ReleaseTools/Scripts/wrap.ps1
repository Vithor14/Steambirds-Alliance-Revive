# Runs one of the project's scripts for Release Tools: what the script writes keeps its colour, and what it asks is shown
# as a question in the window (the answer comes back on standard input). The script's arguments come in RT_ARGS (JSON).
param([Parameter(Mandatory = $true)][string]$Script)

[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try { [Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }
if (Get-Variable -Name PSStyle -ErrorAction SilentlyContinue) { $PSStyle.OutputRendering = 'PlainText' }

# \x01<colour>\x01 before a coloured line, \x01?\x01<question> for a question.
function global:Write-Host {
    param(
        [Parameter(Position = 0, ValueFromPipeline = $true, ValueFromRemainingArguments = $true)]$Object,
        [switch]$NoNewline, $Separator = ' ', $ForegroundColor, $BackgroundColor)
    process {
        $text = (@($Object) | ForEach-Object { "$_" }) -join $Separator
        if ($ForegroundColor) {
            $mark = "$([char]1)$ForegroundColor$([char]1)"   # on every line of a text with several
            $text = $mark + ($text -replace "`n", "`n$mark")
        }
        if ($NoNewline) { [Console]::Out.Write($text) } else { [Console]::Out.WriteLine($text) }
    }
}

function global:Read-Host {
    param([Parameter(Position = 0, ValueFromRemainingArguments = $true)]$Prompt, [switch]$AsSecureString)
    [Console]::Out.WriteLine("$([char]1)?$([char]1)$Prompt")
    [Console]::Out.Flush()
    return [Console]::In.ReadLine()
}

$arguments = @{}
if ($env:RT_ARGS) { ($env:RT_ARGS | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $arguments[$_.Name] = $_.Value } }
Remove-Item Env:RT_ARGS -ErrorAction SilentlyContinue

$global:LASTEXITCODE = 0
$succeeded = $false
try {
    & $Script @arguments
    $succeeded = $?
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    if ($_.InvocationInfo) { Write-Host $_.InvocationInfo.PositionMessage -ForegroundColor DarkGray }
    exit 1
}
# A script that ends on its own may leave the code of a tolerated command behind: only "exit" or a failure counts.
if ($succeeded) { exit 0 }
if ($LASTEXITCODE) { exit $LASTEXITCODE }
exit 1

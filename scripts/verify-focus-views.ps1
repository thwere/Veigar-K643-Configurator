# Fails when the Focus views in src/ diverge from design-preview/wpf/.
#
#   verify-focus-views.ps1                       # working tree
#   verify-focus-views.ps1 -Ref origin/branch    # that branch's src/ contents
#
# Exit 0 = intact. Exit 1 = MISSING / CHANGED / EXTRA / BADCLASS listed.
# This is the loop a visual PR has to pass: if it prints "CHANGED", the design
# was rewritten instead of copied.

[CmdletBinding()]
param(
    [string]$Source,
    [string]$Destination,
    [string]$Ref
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot is empty inside param() defaults when run with -File on PS 5.1.
$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }

if (-not $Source) { $Source = Join-Path $root '..\design-preview\wpf' }
if (-not $Destination) { $Destination = Join-Path $root '..\src\VeigarK643.Shell\Presentation\Views' }

$repoRoot = (Resolve-Path (Join-Path $root '..')).Path
$Source = (Resolve-Path $Source).Path
$Destination = [IO.Path]::GetFullPath($Destination)
if (-not (Test-Path $Destination)) { New-Item -ItemType Directory -Path $Destination | Out-Null }
$destRel = $Destination.Substring($repoRoot.Length).TrimStart('\', '/') -replace '\\', '/'

$expected = @(
    'Theme.Tokens.xaml', 'Theme.Controls.xaml', 'Components.xaml',
    'AppShell.xaml', 'AppShell.xaml.cs',
    'Inspector.xaml', 'Inspector.xaml.cs',
    'ProfilesFlyout.xaml', 'ProfilesFlyout.xaml.cs',
    'ProfileEditor.xaml', 'ProfileEditor.xaml.cs',
    'GroupsManager.xaml', 'GroupsManager.xaml.cs',
    'GroupEditor.xaml', 'GroupEditor.xaml.cs',
    'ConfirmDialog.xaml', 'ConfirmDialog.xaml.cs'
)

function Get-TargetText([string]$name) {
    if ($Ref) {
        # The blob is materialised with "git show > file" so the bytes arrive as
        # UTF-8 inside the file (piping git output through PowerShell destroys
        # the encoding of Cyrillic and of box-drawing glyphs).
        $relSpec = "{0}:{1}/{2}" -f $Ref, $destRel, $name
        & git -C $repoRoot cat-file -e $relSpec 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        $temp = Join-Path ([IO.Path]::GetTempPath()) ("focus-verify-" + [guid]::NewGuid().ToString('N') + ".xaml")
        try {
            & git -C $repoRoot show $relSpec > $temp 2>$null
            return [IO.File]::ReadAllText($temp, [Text.Encoding]::UTF8)
        }
        finally { Remove-Item $temp -ErrorAction SilentlyContinue }
    }
    $path = Join-Path $Destination $name
    if (-not (Test-Path $path)) { return $null }
    return [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
}

function Get-SourceText([string]$name) {
    # Source folder names views Views.AppShell.xaml; three shared dictionaries
    # keep their names; the copy drops the prefix.
    $srcName = if ($name -like '*.xaml' -or $name -like '*.xaml.cs') {
        if (Test-Path (Join-Path $Source "Views.$name")) { "Views.$name" } else { $name }
    } else { $name }
    $path = Join-Path $Source $srcName
    if (-not (Test-Path $path)) { return $null }
    return [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
}

# Normalise for comparison: drop a BOM a Windows editor may add, unify line
# endings, and forget the file-name prefix inside x:Class / CodeBehind.
function ConvertTo-Comparable([string]$text, [string]$name) {
    $text = $text.TrimStart([char]0xFEFF) -replace "`r`n", "`n"
    $bare = [IO.Path]::GetFileNameWithoutExtension($name)
    return $text -replace "Views\.$([regex]::Escape($bare))", $bare
}

function Get-XamlClass([string]$text) {
    $match = [regex]::Match($text, 'x:Class="([^"]+)"')
    if ($match.Success) { return $match.Groups[1].Value }
    return ''
}

function Get-AsciiSkeleton([string]$text) {
    ($text -split "`n" | ForEach-Object { ($_ -replace '[^\x20-\x7E]', '') }) -join "`n"
}

$problems = New-Object System.Collections.Generic.List[string]
$rows = New-Object System.Collections.Generic.List[object]

foreach ($name in $expected) {
    $want = Get-SourceText $name
    $got = Get-TargetText $name

    if (-not $want) {
        $status = 'NOSOURCE'; $detail = 'source file is missing'
    }
    elseif (-not $got) {
        $status = 'MISSING'; $detail = 'not copied into src/'
    }
    else {
        $wantC = ConvertTo-Comparable $want $name
        $gotC = ConvertTo-Comparable $got $name
        # A glob of text was never meant to survive a round-trip through
        # PowerShell, an editor, or another tool's output stream. If the ASCII
        # skeleton still matches, the design is the same - only encoding died.
        # Mojibake shows up as box-drawing fragments or as Cyrillic letters
        # attached to Latin-1 punctuation. Those characters do appear in the
        # source (section rules, the ⋯ glyph), so only blame the copy when the
        # count of them jumped.
        $garbage = [string]::Concat([char]0x0422, [char]0x0410, [char]0x0424)   # "ТАФ" = mis-decoded em dash
        $em = [string][char]0x2014
        $weird = '[\u2550-\u256C\u256E-\u257F\uFFD0-\uFFFD]'
        $isMojibake = ($gotC.Contains($garbage)) -or
                      (([regex]::Matches($gotC, $weird).Count) -gt ([regex]::Matches($wantC, $weird).Count)) -or
                      ($wantC.Contains($em) -and -not $gotC.Contains($em))
        if ($isMojibake -and (Get-AsciiSkeleton $gotC) -eq (Get-AsciiSkeleton $wantC)) {
            $status = 'MOJIBAKE'
            $detail = 'ASCII matches, but Cyrillic/glyphs were mangled - re-copy the file, do not retype it'
        }
        elseif ($gotC -ne $wantC) {
            $wantLines = $wantC -split "`n"
            $gotLines = $gotC -split "`n"
            # Say how many lines differ, and which ones on each side, so the
            # corrective diff is obvious without opening a diff tool.
            $report = New-Object System.Collections.Generic.List[string]
            $max = [Math]::Max($wantLines.Count, $gotLines.Count)
            for ($i = 0; $i -lt $max; $i++) {
                $w = if ($i -lt $wantLines.Count) { $wantLines[$i] } else { '<missing>' }
                $g = if ($i -lt $gotLines.Count) { $gotLines[$i] } else { '<missing>' }
                if ($w -ne $g) { $report.Add("line $($i + 1): $($g.Trim())") }
            }
            $status = 'CHANGED'
            $detail = "{0} lines differ (first: {1})" -f $report.Count, ($report[0] -replace '^line \d+: ', '')
            $report | ForEach-Object { $rows.Add([pscustomobject]@{ File = ''; Status = "  -"; Detail = $_ }) }
        }
        elseif ($name -like '*.xaml') {
            $wantClass = Get-XamlClass $wantC
            $gotClass = Get-XamlClass $gotC
            if ($wantClass -and $gotClass -ne $wantClass) {
                $status = 'BADCLASS'; $detail = "x:Class is $gotClass, expected $wantClass"
            }
            else { $status = 'OK'; $detail = '' }
        }
        else { $status = 'OK'; $detail = '' }
    }

    $rows.Add([pscustomobject]@{ File = $name; Status = $status; Detail = $detail })
    if ($status -ne 'OK') { $problems.Add("$status  $name - $detail") }
}

# Anything in src/ that is not part of the set is a parallel UI.
$present = @()
if ($Ref) {
    $present = @(& git -C $repoRoot ls-tree -r --name-only $Ref -- "$destRel") |
        ForEach-Object { $_ -replace "^$([regex]::Escape($destRel))/", '' }
}
elseif (Test-Path $Destination) {
    $present = @(Get-ChildItem $Destination -File | Select-Object -ExpandProperty Name)
}
foreach ($name in $present) {
    if ($name -notin $expected) {
        $rows.Add([pscustomobject]@{ File = $name; Status = 'EXTRA'; Detail = 'not part of the Focus set' })
        $problems.Add("EXTRA  $name - not part of the Focus set (parallel UI / WorkspaceView?)")
    }
}

$rows | Format-Table -AutoSize File, Status, Detail | Out-String -Width 160 | Write-Host

if ($problems.Count -eq 0) {
    Write-Host 'Design assets are intact.'
    exit 0
}

Write-Host 'DESIGN DIVERGED:'
$problems | ForEach-Object { Write-Host "  $_" }
Write-Host ''
Write-Host 'Revert those files to the copies in design-preview/wpf/, or run'
Write-Host 'scripts/sync-focus-views.ps1 after the designer updates the source.'
exit 1

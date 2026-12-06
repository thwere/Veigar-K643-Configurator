# Copies design-preview/wpf/* into src/VeigarK643.Shell/Presentation/Views/,
# renaming Views.AppShell.* -> AppShell.* exactly as described in CONTRACT.md.
# The source folder stays authoritative; run this instead of hand-copying.

[CmdletBinding()]
param(
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot is empty inside param() defaults when run with -File on PS 5.1.
$root = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }

$source = Join-Path $root '..\design-preview\wpf'
$source = (Resolve-Path $source).Path
if (-not $Destination) { $Destination = Join-Path $root '..\src\VeigarK643.Shell\Presentation\Views' }
$Destination = [IO.Path]::GetFullPath($Destination)

if (-not (Test-Path $Destination)) { New-Item -ItemType Directory -Path $Destination | Out-Null }

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$copied = 0

foreach ($file in Get-ChildItem $source -Filter '*.xaml*' -File) {
    $targetName = $file.Name -replace '^Views\.', ''
    $target = Join-Path $Destination $targetName

    # Read as UTF-8 explicitly: the files carry a BOM and Cyrillic text.
    $text = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($target, $text, $utf8Bom)
    Write-Host ("copied  {0,-24} -> {1}" -f $file.Name, $targetName)
    $copied++
}

Write-Host ""
Write-Host "Copied $copied files to $Destination"
Write-Host "Run scripts/verify-focus-views.ps1 to prove the copy."
exit 0

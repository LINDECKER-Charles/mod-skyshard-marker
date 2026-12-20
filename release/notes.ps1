<#
.SYNOPSIS
    Writes the .github/CHANGELOG.md section of a version (its body, without the heading nor the link definitions) to
    a file, the notes of its GitHub release, and returns 'true' when the section is dated, 'false' while it is
    Unreleased.

.DESCRIPTION
    Fails when the changelog has no section for the version, an empty one, or a heading that is neither
    '## [<version>] - YYYY-MM-DD' nor '## [<version>] - Unreleased': no version is published without notes, and a typo
    in the date is caught on its pull request rather than silently holding the release. CI runs it on every build and
    publishes the version only once its section is dated.

.PARAMETER Version
    The version, as in PatchSettings.Version.

.PARAMETER Path
    The file to write.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Path
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$changelogPath = Join-Path (Split-Path -Parent $PSScriptRoot) '.github/CHANGELOG.md'
$changelog = [System.IO.File]::ReadAllText($changelogPath)
# The body stops at the next section or at the link definitions that close the file ('[1.0.0]: https://...').
$section = [regex]::Match($changelog,
    "(?m)^## \[$([regex]::Escape($Version))\](?<suffix>[^\r\n]*)\r?\n(?<body>(?s:.*?))(?=^## |^\[[^\]\r\n]+\]: |\z)")
$notes = if ($section.Success) { $section.Groups['body'].Value.Trim() } else { '' }
if (-not $notes) {
    throw "CHANGELOG.md n'a pas de section [$Version] : l'ajouter avant de publier cette version."
}

$suffix = $section.Groups['suffix'].Value.TrimEnd()
$released = switch -Regex -CaseSensitive ($suffix) {
    '^ - Unreleased$' { $false; break }
    '^ - (?<date>\d{4}-\d{2}-\d{2})$' {
        $date = [datetime]::MinValue
        if (-not [datetime]::TryParseExact($Matches['date'], 'yyyy-MM-dd', [cultureinfo]::InvariantCulture,
                [System.Globalization.DateTimeStyles]::None, [ref] $date)) {
            throw "CHANGELOG.md : date invalide dans '## [$Version]$suffix'."
        }
        $true
        break
    }
    default { throw "CHANGELOG.md : '## [$Version]$suffix' attend '- YYYY-MM-DD' ou '- Unreleased'." }
}

# UTF-8 without BOM and LF, whatever the PowerShell edition: the file becomes the body of the GitHub release. .NET
# resolves a relative path against the process directory, not PowerShell's current location.
$Path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
[System.IO.File]::WriteAllText($Path, ($notes -replace "`r`n", "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
if ($released) { 'true' } else { 'false' }

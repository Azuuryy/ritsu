#Requires -Version 7.0
# Creates a DRAFT GitHub release from artifacts/release-<version>/. Nothing is
# published: the draft must be reviewed and published by hand.
# Refuses if any update signature is missing or does not verify.
#
# Usage:
#   pwsh -NoProfile -File .\Publish-Release.ps1
param(
    [string] $Version = (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'VERSION')).Trim(),
    [string] $PublicKeyPath = (Join-Path $PSScriptRoot 'client/osu.Desktop/ritsu-update.pub.pem')
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'A stable major.minor.patch version is required.' }

$releaseDirectory = Join-Path $PSScriptRoot "artifacts/release-$Version"
if (-not (Test-Path -LiteralPath $releaseDirectory -PathType Container)) { throw "Release directory not found: $releaseDirectory" }
if (Test-Path -LiteralPath (Join-Path $releaseDirectory 'TRIAL-BUILD.txt') -PathType Leaf) { throw 'Trial build directories cannot be published.' }

$gh = Get-Command gh -CommandType Application -ErrorAction Stop

foreach ($archive in @("Ritsu-$Version-win-x64.zip", "Ritsu-$Version-linux-x64.tar.gz", "Ritsu-$Version-osx-x64.zip", "Ritsu-$Version-osx-arm64.zip")) {
    if (-not (Test-Path -LiteralPath (Join-Path $releaseDirectory $archive) -PathType Leaf)) { throw "Missing archive: $archive" }
}

# Throws when a signature is missing or does not match its package.
& (Join-Path $PSScriptRoot 'Sign-Release.ps1') -VerifyOnly -Version $Version -ReleaseDirectory $releaseDirectory -PublicKeyPath $PublicKeyPath

$changelog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'CHANGELOG.md') -Raw -Encoding UTF8
$section = [regex]::Match($changelog, '(?ms)^## \[' + [regex]::Escape($Version) + '\][^\r\n]*\r?\n(.*?)(?=^## |\z)')
if (-not $section.Success -or [string]::IsNullOrWhiteSpace($section.Groups[1].Value)) { throw "No CHANGELOG section for $Version." }
$notes = "## What's new`n`n" + $section.Groups[1].Value.Trim() + "`n`nUpdates have not been tried on Linux or macOS yet: feedback is welcome.`n"
$cache = Join-Path $PSScriptRoot '.cache'
New-Item -ItemType Directory -Force $cache | Out-Null
$notesPath = Join-Path $cache "release-notes-$Version.md"
[IO.File]::WriteAllText($notesPath, $notes, [Text.UTF8Encoding]::new($false))

$assets = @(Get-ChildItem -LiteralPath $releaseDirectory -Recurse -File | ForEach-Object { $_.FullName })
$duplicates = @($assets | ForEach-Object { Split-Path -Leaf $_ } | Group-Object | Where-Object Count -gt 1)
if ($duplicates.Count -gt 0) { throw "Duplicate asset names would collide on GitHub: $($duplicates.Name -join ', ')" }

Write-Host "Creating draft release v$Version with $($assets.Count) assets..."
& $gh.Source release create "v$Version" --draft --title "Ritsu $Version" --notes-file $notesPath @assets
if ($LASTEXITCODE -ne 0) { throw 'gh release create failed.' }
Write-Host "Draft release v$Version created. Review and publish it on GitHub."

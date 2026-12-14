#Requires -Version 7.0
# Builds every release package into artifacts/release-<version>/:
#   archives and macOS ZIPs from Package.ps1 at the root,
#   win-x64/ (Setup.exe, full package, releases.win-x64.json) and
#   linux-x64/ (AppImage, full package, releases.linux-x64.json) from vpk.
# Signing is a separate step: Sign-Release.ps1. Nothing is uploaded.
#
# Usage:
#   pwsh -NoProfile -File .\Build-Release.ps1 -Vpk C:\tools\vpk\vpk.exe
#   pwsh -NoProfile -File .\Build-Release.ps1 -WindowsSignTemplate 'AzureSignTool sign ... "{{file}}"'
param(
    [string] $Version = (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'VERSION')).Trim(),
    [string] $WindowsSignTemplate,
    [string] $PublicKeyPath = (Join-Path $PSScriptRoot 'client/osu.Desktop/ritsu-update.pub.pem'),
    [string] $Vpk = 'vpk',
    [switch] $SkipBootstrap
)

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Release builds run on Windows.' }
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'A stable major.minor.patch version is required.' }
if ($WindowsSignTemplate -and -not $WindowsSignTemplate.Contains('{{file}}')) {
    throw 'The Windows signing template must contain {{file}}.'
}

if (-not (Test-Path -LiteralPath $PublicKeyPath -PathType Leaf)) {
    throw "The update public key is missing: $PublicKeyPath. Run New-RitsuUpdateKey.ps1 first."
}
$publicPem = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $PublicKeyPath).Path)
if ($publicPem -match 'PRIVATE KEY') { throw 'The public key path points to a private key.' }

$vpkCommand = Get-Command $Vpk -CommandType Application -ErrorAction Stop
$vpkVersion = (& $vpkCommand.Source --version 2>&1 | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $vpkVersion -notmatch '(?<![\d.])0\.0\.1298(?![\d.])') {
    throw "vpk 0.0.1298 is required; $($vpkCommand.Source) reports: $vpkVersion"
}

$icon = Join-Path $PSScriptRoot 'client/assets/ritsu-512.png'
if (-not (Test-Path -LiteralPath $icon -PathType Leaf)) { throw "Missing icon: $icon" }

$releaseRelative = "artifacts/release-$Version"
$releaseDirectory = Join-Path $PSScriptRoot $releaseRelative
$cache = Join-Path $PSScriptRoot '.cache'

# Remove the previous vpk output and signatures so stale files cannot be published.
foreach ($stale in @('win-x64', 'linux-x64')) {
    $path = Join-Path $releaseDirectory $stale
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
}
if (Test-Path -LiteralPath $releaseDirectory) {
    Get-ChildItem -LiteralPath $releaseDirectory -Filter '*.update.sig' -File | Remove-Item -Force
}

& (Join-Path $PSScriptRoot 'Package.ps1') -OutputDirectory $releaseRelative -SkipBootstrap:$SkipBootstrap
if ($LASTEXITCODE -ne 0) { throw 'Package.ps1 failed.' }

$winPublish = Join-Path $cache "Ritsu-$Version-win-x64"
$linuxPublish = Join-Path $cache "Ritsu-$Version-linux-x64"
if (-not (Test-Path -LiteralPath (Join-Path $winPublish 'ritsu.exe'))) { throw "Missing Windows publish output: $winPublish" }
if (-not (Test-Path -LiteralPath (Join-Path $linuxPublish 'ritsu'))) { throw "Missing Linux publish output: $linuxPublish" }

# Release notes for the in-game update dialog, taken from CHANGELOG.md.
$changelog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'CHANGELOG.md') -Raw -Encoding UTF8
$section = [regex]::Match($changelog, '(?ms)^## \[' + [regex]::Escape($Version) + '\][^\r\n]*\r?\n(.*?)(?=^## |\z)')
if (-not $section.Success -or [string]::IsNullOrWhiteSpace($section.Groups[1].Value)) { throw "No CHANGELOG section for $Version." }
$notesPath = Join-Path $cache "release-notes-$Version.md"
New-Item -ItemType Directory -Force $cache | Out-Null
[IO.File]::WriteAllText($notesPath, $section.Groups[1].Value.Trim() + "`n", [Text.UTF8Encoding]::new($false))

$winOutput = Join-Path $releaseDirectory 'win-x64'
$linuxOutput = Join-Path $releaseDirectory 'linux-x64'
New-Item -ItemType Directory -Force $winOutput, $linuxOutput | Out-Null

$winArguments = @(
    'pack', '--packId', 'Ritsu.Desktop', '--packVersion', $Version, '--packTitle', 'Ritsu',
    '--packDir', $winPublish, '--mainExe', 'ritsu.exe', '--channel', 'win-x64',
    '--outputDir', $winOutput, '--releaseNotes', $notesPath
)
if ($WindowsSignTemplate) { $winArguments += @('--signTemplate', $WindowsSignTemplate) }
Write-Host 'Packing win-x64...'
& $vpkCommand.Source @winArguments
if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed for win-x64.' }

$linuxArguments = @(
    '[linux]', 'pack', '--packId', 'Ritsu.Desktop', '--packVersion', $Version, '--packTitle', 'Ritsu',
    '--packDir', $linuxPublish, '--mainExe', 'ritsu', '--channel', 'linux-x64', '--icon', $icon,
    '--outputDir', $linuxOutput, '--releaseNotes', $notesPath
)
Write-Host 'Packing linux-x64...'
& $vpkCommand.Source @linuxArguments
if ($LASTEXITCODE -ne 0) { throw 'vpk [linux] pack failed for linux-x64.' }

Write-Host "Release built in $releaseDirectory"
Write-Host "Next: pwsh -NoProfile -File .\Sign-Release.ps1 -PrivateKeyPath <path outside the repository> -Version $Version"

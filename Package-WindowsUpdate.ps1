#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string] $PublicKeyPath,
    [Parameter(Mandatory)][string] $PrivateKeyPath,
    [Parameter(Mandatory)][string] $SignTemplate,
    [string] $Version = (Get-Content -Raw (Join-Path $PSScriptRoot 'VERSION')).Trim(),
    [string] $ReleaseNotesPath,
    [string] $Vpk = 'vpk'
)

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Windows packaging requires Windows.' }
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'A stable major.minor.patch version is required.' }
if (-not $SignTemplate.Contains('{{file}}')) { throw 'Provide a Velopack signing template containing {{file}}.' }
$vpkCommand = Get-Command $Vpk -CommandType Application -ErrorAction Stop
$publicKey = (Resolve-Path -LiteralPath $PublicKeyPath).Path
$privateKey = (Resolve-Path -LiteralPath $PrivateKeyPath).Path

$signer = [Security.Cryptography.RSA]::Create()
$verifier = [Security.Cryptography.RSA]::Create()
try {
    $signer.ImportFromPem([IO.File]::ReadAllText($privateKey))
    $verifier.ImportFromPem([IO.File]::ReadAllText($publicKey))
    if ($signer.KeySize -lt 2048 -or $signer.ExportRSAPublicKeyPem() -ne $verifier.ExportRSAPublicKeyPem()) {
        throw 'The release signing keys must match and use RSA with at least 2048 bits.'
    }

    & (Join-Path $PSScriptRoot 'Bootstrap.ps1')
    $cache = Join-Path $PSScriptRoot '.cache'
    $work = Join-Path $cache ('windows-update-' + [guid]::NewGuid().ToString('N'))
    $payload = Join-Path $work 'payload'
    $releases = Join-Path $work 'releases'
    $project = Join-Path $PSScriptRoot 'client/osu.Desktop/osu.Desktop.csproj'
    if ($ReleaseNotesPath) {
        $notes = (Resolve-Path -LiteralPath $ReleaseNotesPath).Path
    }
    else {
        New-Item -ItemType Directory -Path $work | Out-Null
        $notes = Join-Path $work 'release-notes.md'
        $log = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'CHANGELOG.md') -Raw
        $heading = '(?ms)^## \[' + [regex]::Escape($Version) + '\][^\r\n]*\r?\n(.*?)(?=^## |\z)'
        $entry = [regex]::Match($log, $heading)
        if (-not $entry.Success) { $entry = [regex]::Match($log, '(?ms)^## Unreleased\r?\n(.*?)(?=^## |\z)') }
        $entry.Groups[1].Value.Trim() | Set-Content -LiteralPath $notes -Encoding utf8
    }

    & dotnet publish $project -c Release -r win-x64 --self-contained true -o $payload `
        "-p:NuGetPackages=$(Join-Path $cache 'nuget')" "-p:Version=$Version" "-p:InformationalVersion=$Version" `
        "-p:FileVersion=$Version" "-p:RitsuUpdatePublicKey=$publicKey" -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw 'Could not publish the Windows payload.' }

    & $vpkCommand.Source pack --packId Ritsu.Desktop --packVersion $Version --packTitle Ritsu --packDir $payload `
        --mainExe torii.exe --channel win-x64 --outputDir $releases --releaseNotes $notes --signTemplate $SignTemplate
    if ($LASTEXITCODE -ne 0) { throw 'Velopack packaging or executable signing failed.' }

    $packages = @(Get-ChildItem -LiteralPath $releases -Filter '*-full.nupkg' -File)
    if ($packages.Count -ne 1) { throw 'Expected one full update package.' }
    $hash = (Get-FileHash -LiteralPath $packages[0].FullName -Algorithm SHA256).Hash
    $data = [Text.Encoding]::UTF8.GetBytes("Ritsu.Desktop`nwin-x64`n$Version`n$hash`n")
    $signature = $signer.SignData($data, [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllBytes((Join-Path $releases 'Ritsu-win-x64.update.sig'), $signature)
    Write-Host "Signed release artifacts in $releases"
}
finally {
    $verifier.Dispose()
    $signer.Dispose()
}

#Requires -Version 7.0
# Signs the update packages of a release directory (or verifies existing
# signatures with -VerifyOnly). One Ritsu-<channel>.update.sig is written at the
# root of the release directory per channel:
#   win-x64, linux-x64: the *-full.nupkg in the channel subfolder
#   osx-x64, osx-arm64: the Ritsu-<version>-<channel>.zip at the root
#
# Signed bytes (UTF-8): "Ritsu.Desktop\n<channel>\n<version>\n<SHA-256 uppercase hex>\n"
# Algorithm: RSA PKCS#1 v1.5 with SHA-256.
#
# Usage:
#   pwsh -NoProfile -File .\Sign-Release.ps1 -PrivateKeyPath D:\keys\ritsu-update.key.pem
#   pwsh -NoProfile -File .\Sign-Release.ps1 -VerifyOnly
param(
    [string] $PrivateKeyPath,
    [switch] $VerifyOnly,
    [string] $PublicKeyPath = (Join-Path $PSScriptRoot 'client/osu.Desktop/ritsu-update.pub.pem'),
    [string] $Version = (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'VERSION')).Trim(),
    [string] $ReleaseDirectory,
    [ValidateSet('win-x64', 'linux-x64', 'osx-x64', 'osx-arm64')][string[]] $Channel = @('win-x64', 'linux-x64', 'osx-x64', 'osx-arm64')
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'A stable major.minor.patch version is required.' }
if (-not $ReleaseDirectory) { $ReleaseDirectory = Join-Path $PSScriptRoot "artifacts/release-$Version" }
$releaseRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReleaseDirectory)
if (-not (Test-Path -LiteralPath $releaseRoot -PathType Container)) { throw "Release directory not found: $releaseRoot" }

$publicKey = (Resolve-Path -LiteralPath $PublicKeyPath -ErrorAction Stop).Path
$publicPem = [IO.File]::ReadAllText($publicKey)
if ($publicPem -match 'PRIVATE KEY') { throw 'The public key path points to a private key.' }

$targets = @(
    [pscustomobject]@{ Channel = 'win-x64'; Folder = 'win-x64'; Filter = '*-full.nupkg' }
    [pscustomobject]@{ Channel = 'linux-x64'; Folder = 'linux-x64'; Filter = '*-full.nupkg' }
    [pscustomobject]@{ Channel = 'osx-x64'; Folder = '.'; Filter = "Ritsu-$Version-osx-x64.zip" }
    [pscustomobject]@{ Channel = 'osx-arm64'; Folder = '.'; Filter = "Ritsu-$Version-osx-arm64.zip" }
)

$targets = @($targets | Where-Object { $Channel -contains $_.Channel })

$signer = $null
$verifier = [System.Security.Cryptography.RSA]::Create()
try {
    $verifier.ImportFromPem($publicPem)
    if (-not $VerifyOnly) {
        if ([string]::IsNullOrWhiteSpace($PrivateKeyPath)) { throw 'Provide -PrivateKeyPath to sign the release, or use -VerifyOnly.' }
        $privatePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PrivateKeyPath)
        $repository = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if ($privatePath.StartsWith($repository, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'The private key must be stored outside the repository.'
        }
        if (-not (Test-Path -LiteralPath $privatePath -PathType Leaf)) { throw "Private key not found: $privatePath" }

        $signer = [System.Security.Cryptography.RSA]::Create()
        $signer.ImportFromPem([IO.File]::ReadAllText($privatePath))
        if ($signer.KeySize -lt 2048) { throw 'The release signing key must use RSA with at least 2048 bits.' }
        $signerPublic = [Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo())
        $verifierPublic = [Convert]::ToBase64String($verifier.ExportSubjectPublicKeyInfo())
        if ($signerPublic -ne $verifierPublic) { throw 'The private key does not match the public key.' }
    }

    foreach ($target in $targets) {
        $folder = Join-Path $releaseRoot $target.Folder
        $packages = @(Get-ChildItem -LiteralPath $folder -Filter $target.Filter -File -ErrorAction SilentlyContinue)
        if ($packages.Count -ne 1) {
            throw "Expected one $($target.Filter) for $($target.Channel) in $folder, found $($packages.Count)."
        }

        $hash = (Get-FileHash -LiteralPath $packages[0].FullName -Algorithm SHA256).Hash
        $data = [Text.UTF8Encoding]::new($false).GetBytes("Ritsu.Desktop`n$($target.Channel)`n$Version`n$hash`n")
        $signaturePath = Join-Path $releaseRoot "Ritsu-$($target.Channel).update.sig"

        if (-not $VerifyOnly) {
            $signature = $signer.SignData($data, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
            [IO.File]::WriteAllBytes($signaturePath, $signature)
        }

        if (-not (Test-Path -LiteralPath $signaturePath -PathType Leaf)) { throw "Missing signature: $signaturePath" }
        $stored = [IO.File]::ReadAllBytes($signaturePath)
        $valid = $verifier.VerifyData($data, $stored, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        if (-not $valid) { throw "Signature $signaturePath does not verify against the public key for $($packages[0].Name)." }
        Write-Host "$($target.Channel): $(if ($VerifyOnly) { 'verified' } else { 'signed and verified' }) $($packages[0].Name)"
    }
}
finally {
    $verifier.Dispose()
    if ($signer) { $signer.Dispose() }
}

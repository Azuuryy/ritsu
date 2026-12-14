#Requires -Version 7.0
# Creates the RSA key pair that signs Ritsu update feeds. The private key is
# written outside the repository; the public key goes where the client embeds it.
# Refuses to overwrite either file.
#
# Usage:
#   pwsh -NoProfile -File .\New-RitsuUpdateKey.ps1 -PrivateKeyPath D:\keys\ritsu-update.key.pem
param(
    [Parameter(Mandatory)][string] $PrivateKeyPath,
    [string] $PublicKeyPath = (Join-Path $PSScriptRoot 'client/osu.Desktop/ritsu-update.pub.pem')
)

$ErrorActionPreference = 'Stop'

$privatePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PrivateKeyPath)
$publicPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublicKeyPath)
$repository = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if ($privatePath.StartsWith($repository, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The private key must be stored outside the repository.'
}
if (Test-Path -LiteralPath $privatePath) { throw "Refusing to overwrite $privatePath." }
if (Test-Path -LiteralPath $publicPath) { throw "Refusing to overwrite $publicPath." }

$privateDirectory = Split-Path -Parent $privatePath
$publicDirectory = Split-Path -Parent $publicPath
New-Item -ItemType Directory -Force $privateDirectory | Out-Null
New-Item -ItemType Directory -Force $publicDirectory | Out-Null

$rsa = [System.Security.Cryptography.RSA]::Create(3072)
try {
    $privatePem = $rsa.ExportPkcs8PrivateKeyPem()
    $publicPem = $rsa.ExportSubjectPublicKeyInfoPem()
}
finally {
    $rsa.Dispose()
}

# CreateNew fails if a file appeared in the meantime, so nothing is overwritten.
function Write-NewFile {
    param([string] $Path, [string] $Content)
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes($Content)
    $stream = [IO.File]::Open($Path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try { $stream.Write($bytes, 0, $bytes.Length) }
    finally { $stream.Dispose() }
}

Write-NewFile -Path $privatePath -Content $privatePem
Write-NewFile -Path $publicPath -Content $publicPem

Write-Host "Private key written outside the repository: $privatePath"
Write-Host "Public key written: $publicPath"
Write-Host 'Keep the private key out of Git and GitHub. Commit only the public key.'

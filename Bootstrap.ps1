param()
$ErrorActionPreference = 'Stop'
$ritsuRoot = $PSScriptRoot
$ritsuManifest = Get-Content -LiteralPath (Join-Path $ritsuRoot 'dependencies.json') -Raw | ConvertFrom-Json

function Invoke-RitsuGit {
    param([string[]]$GitArguments)
    & git @GitArguments
    if ($LASTEXITCODE -ne 0) { throw "Git failed: $($GitArguments -join ' ')" }
}

# True when the patch is already applied to the checkout.
function Test-RitsuPatchApplied {
    param([string]$Repository, [string]$Patch)
    $ritsuSavedErrorPolicy = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & git -C $Repository apply --reverse --check -- $Patch 2>$null
        return $LASTEXITCODE -eq 0
    }
    finally {
        $ErrorActionPreference = $ritsuSavedErrorPolicy
    }
}

# client/ is Ritsu's own fork of the Torii client, tracked in this repository. dependencies.json records the
# Torii revision it is based on; it is not cloned or patched here.
$ritsuClient = Join-Path $ritsuRoot $ritsuManifest.client.directory
if (-not (Test-Path -LiteralPath (Join-Path $ritsuClient 'osu.Desktop/osu.Desktop.csproj'))) { throw 'The client source is incomplete.' }
Write-Host "client: based on Torii $($ritsuManifest.client.commit)"

foreach ($ritsuDependency in @($ritsuManifest.framework, $ritsuManifest.resources)) {
    $ritsuCheckout = Join-Path $ritsuRoot $ritsuDependency.directory
    if (-not (Test-Path -LiteralPath (Join-Path $ritsuCheckout '.git'))) {
        if (Test-Path -LiteralPath $ritsuCheckout) { throw "Existing non-repository directory: $ritsuCheckout" }
        Invoke-RitsuGit -GitArguments @('-c','core.longpaths=true','clone','--no-checkout','--single-branch',$ritsuDependency.repository,$ritsuCheckout)
        Invoke-RitsuGit -GitArguments @('-C',$ritsuCheckout,'config','core.longpaths','true')
        Invoke-RitsuGit -GitArguments @('-C',$ritsuCheckout,'fetch','origin',$ritsuDependency.commit)
        Invoke-RitsuGit -GitArguments @('-C',$ritsuCheckout,'checkout','--detach',$ritsuDependency.commit)
    }
    $ritsuHead = (& git -C $ritsuCheckout rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $ritsuHead -ne $ritsuDependency.commit) { throw "Unexpected revision in $ritsuCheckout" }
    if ($ritsuDependency.patch) {
        $ritsuPatch = Join-Path $ritsuRoot $ritsuDependency.patch
        if (-not (Test-RitsuPatchApplied -Repository $ritsuCheckout -Patch $ritsuPatch)) {
            Invoke-RitsuGit -GitArguments @('-C',$ritsuCheckout,'apply','--check','--',$ritsuPatch)
            Invoke-RitsuGit -GitArguments @('-C',$ritsuCheckout,'apply','--',$ritsuPatch)
        }
    }
    Write-Host "$($ritsuDependency.directory): $ritsuHead"
}

param(
    [switch]$IncludeGameScenarios, [switch]$LinkedLibrary, [switch]$FrameBenchmark, [string]$NuGetPackages,
    [ValidateSet('Automatic','Direct3D11','Deferred_Direct3D11')][string]$FrameRenderer = 'Automatic',
    [ValidateRange(1, 10)][int]$FrameBenchmarkRuns = 1,
    [ValidateSet('Limit2x','Limit4x')][string]$FramePacing,
    [switch]$FrameFullscreen
)
$ErrorActionPreference = 'Stop'
$ritsuCache = Join-Path $PSScriptRoot '.cache'
if (-not $NuGetPackages) { $NuGetPackages = Join-Path $ritsuCache 'nuget' }
$ritsuEvidence = Join-Path $ritsuCache ('verification-' + [guid]::NewGuid().ToString('N'))
$ritsuFixtures = Join-Path $PSScriptRoot 'tools/fixtures'
New-Item -ItemType Directory -Force $ritsuCache | Out-Null
& dotnet build (Join-Path $PSScriptRoot 'tools/Ritsu.Validation/Ritsu.Validation.csproj') -c Release "-p:NuGetPackages=$NuGetPackages" -m:1 -p:UseSharedCompilation=false -v:quiet
if ($LASTEXITCODE -ne 0) { throw 'Verification build failed.' }
$ritsuExecutable = Join-Path $PSScriptRoot 'tools/Ritsu.Validation/bin/Release/net11.0/Ritsu.Validation.exe'
$ritsuTestDirectory = Split-Path -Parent $ritsuExecutable
foreach ($ritsuCheck in @('--checks','--audit-control')) {
    & $ritsuExecutable $ritsuCheck
    if ($LASTEXITCODE -ne 0) { throw "Failed: $ritsuCheck" }
}
if (-not $IncludeGameScenarios -and -not $FrameBenchmark) {
    Write-Host 'Verified: build and offline checks. No game window launched.'
    return
}
New-Item -ItemType Directory -Force $ritsuEvidence | Out-Null
& python (Join-Path $PSScriptRoot 'tools/Create-Fixtures.py')
if ($LASTEXITCODE -ne 0) { throw 'Fixture generation failed. Python 3 is required for graphical verification.' }
$ritsuMode = if ($FrameFullscreen -and $FrameBenchmark) { 'Fullscreen' } else { 'Windowed' }
$ritsuFrameworkConfig = @("WindowMode = $ritsuMode", 'WindowedSize = 1280x720', 'VolumeUniversal = 0', 'InactiveVolume = 0', "Renderer = $FrameRenderer")
if ($FramePacing) { $ritsuFrameworkConfig += "FrameSync = $FramePacing" }
$ritsuFrameworkConfig | Set-Content -LiteralPath (Join-Path $ritsuTestDirectory 'framework.ini')
$ritsuScenarioPrefix = if ($LinkedLibrary) { '--linked-' } else { '--' }
function Invoke-RitsuScenario([string]$ritsuScenarioName, [string]$ritsuLogDirectory) {
    $ritsuScenario = $ritsuScenarioPrefix + $ritsuScenarioName
    $ritsuLabel = $ritsuScenario.TrimStart('-')
    $ritsuArguments = @($ritsuScenario, ('"' + $ritsuFixtures + '"'), ('"' + $ritsuEvidence + '"'))
    $ritsuWindowStyle = if ($ritsuScenarioName.StartsWith('frame-')) { 'Normal' } else { 'Hidden' }
    $ritsuProcess = Start-Process -FilePath $ritsuExecutable -ArgumentList $ritsuArguments -WorkingDirectory $ritsuTestDirectory -WindowStyle $ritsuWindowStyle -PassThru -RedirectStandardOutput (Join-Path $ritsuLogDirectory "$ritsuLabel.log") -RedirectStandardError (Join-Path $ritsuLogDirectory "$ritsuLabel-errors.log")
    # Retain the native handle so Windows PowerShell can read ExitCode after exit.
    $null = $ritsuProcess.Handle
    $ritsuTimer = [Diagnostics.Stopwatch]::StartNew()
    while (-not $ritsuProcess.WaitForExit(1000)) {
        if ($ritsuTimer.Elapsed.TotalSeconds -gt 175) {
            $ritsuProcess.Kill()
            throw "Timed out: $ritsuScenario"
        }
    }
    if ($ritsuProcess.ExitCode -ne 0) { throw "Failed: $ritsuScenario; see $ritsuEvidence" }
}
Invoke-RitsuScenario 'smoke' $ritsuEvidence
Invoke-RitsuScenario 'reopen' $ritsuEvidence
foreach ($ritsuReport in @('result.json','reopen-result.json')) {
    $ritsuResult = Get-Content -LiteralPath (Join-Path $ritsuEvidence $ritsuReport) -Raw | ConvertFrom-Json
    if (-not $ritsuResult.success) { throw "Failed: $ritsuReport" }
}
if ($FrameBenchmark) {
    for ($ritsuRun = 1; $ritsuRun -le $FrameBenchmarkRuns; $ritsuRun++) {
        $ritsuRunDirectory = Join-Path $ritsuEvidence ('run-{0:d2}' -f $ritsuRun)
        New-Item -ItemType Directory -Path $ritsuRunDirectory | Out-Null
        $ritsuModes = @('frame-baseline','frame-instrumented','frame-spikes')
        if ($ritsuRun % 2 -eq 0) { [array]::Reverse($ritsuModes) }
        foreach ($ritsuMode in $ritsuModes) {
            Invoke-RitsuScenario $ritsuMode $ritsuRunDirectory
            Move-Item -LiteralPath (Join-Path $ritsuEvidence "$ritsuMode.json") -Destination $ritsuRunDirectory
        }
        $ritsuBaseline = Get-Content -LiteralPath (Join-Path $ritsuRunDirectory 'frame-baseline.json') -Raw | ConvertFrom-Json
        if ($FrameRenderer -ne 'Automatic' -and $ritsuBaseline.Renderer -ne $FrameRenderer) {
            throw "Renderer $FrameRenderer was requested but $($ritsuBaseline.Renderer) was resolved: $ritsuRunDirectory"
        }
        $ritsuGameplay = $ritsuBaseline.Phases | Where-Object { $_.Name -eq 'Gameplay' }
        if (-not ($ritsuGameplay.Focused | Where-Object { $_.Thread -eq 'Draw' })) {
            Write-Warning "No focused gameplay in the baseline: $ritsuRunDirectory"
        }
        foreach ($ritsuMode in @('frame-instrumented','frame-spikes')) {
            $ritsuProfiled = Get-Content -LiteralPath (Join-Path $ritsuRunDirectory "$ritsuMode.json") -Raw | ConvertFrom-Json
            if ($ritsuProfiled.Renderer -ne $ritsuBaseline.Renderer -or $ritsuProfiled.ReplayHash -ne $ritsuBaseline.ReplayHash -or
                $ritsuProfiled.Metadata.ClientBuildId -ne $ritsuBaseline.Metadata.ClientBuildId -or
                $ritsuProfiled.Metadata.FrameworkBuildId -ne $ritsuBaseline.Metadata.FrameworkBuildId) {
                throw "Incompatible benchmark runs: $ritsuRunDirectory"
            }
            foreach ($ritsuPhase in $ritsuProfiled.Phases) {
                $ritsuReference = $ritsuBaseline.Phases | Where-Object { $_.Name -eq $ritsuPhase.Name }
                foreach ($ritsuThread in $ritsuPhase.Focused) {
                    $ritsuControl = $ritsuReference.Focused | Where-Object { $_.Thread -eq $ritsuThread.Thread }
                    if ($ritsuControl) {
                        Write-Host ('{0} {1} {2}/{3} p95 delta: {4:F3} ms' -f $ritsuRun, $ritsuMode, $ritsuPhase.Name, $ritsuThread.Thread, ($ritsuThread.P95 - $ritsuControl.P95))
                    }
                }
            }
        }
    }
}
Write-Host "Verified: $ritsuEvidence"

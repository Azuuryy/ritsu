param(
    [Parameter(Mandatory)][string]$ClientPath,
    [ValidateRange(1, 65535)][int]$Port = 15125
)

$ErrorActionPreference = 'Stop'
$executable = (Resolve-Path -LiteralPath $ClientPath).Path
$origin = "http://127.0.0.1:$Port"
$api = "$origin/api/v1"
$login = Invoke-RestMethod -Uri "$api/auth/osu/start" -Method Post -ContentType 'application/json' -Body '{}' -MaximumRedirection 0
$browserUrl = [uri]$login.browser_url
if ($browserUrl.GetLeftPart([System.UriPartial]::Authority) -ne $origin -or
    $browserUrl.AbsolutePath -ne "/api/v1/auth/osu/browser/$($login.state)") {
    throw 'The OAuth callback must use this local tunnel and port.'
}

$claim = @{ state = $login.state; verifier = $login.verifier } | ConvertTo-Json -Compress
$deadline = [DateTime]::UtcNow.AddMinutes(5)
$session = $null
Start-Process $browserUrl.AbsoluteUri
while ([DateTime]::UtcNow -lt $deadline) {
    $result = Invoke-WebRequest -Uri "$api/auth/osu/claim" -Method Post -ContentType 'application/json' -Body $claim -UseBasicParsing -MaximumRedirection 0
    if ($result.StatusCode -eq 200) {
        $session = $result.Content | ConvertFrom-Json
        break
    }
    Start-Sleep -Seconds 2
}
if ($null -eq $session) { throw 'osu! sign-in expired.' }

$previousUrl = $env:RITSU_SCORE_SERVER_URL
$previousToken = $env:RITSU_SCORE_SERVER_TOKEN
try {
    $env:RITSU_SCORE_SERVER_URL = $origin
    $env:RITSU_SCORE_SERVER_TOKEN = $session.token
    Write-Host "Connected to the ranked test server as $($session.account.username)."
    Start-Process -FilePath $executable -WorkingDirectory (Split-Path -Parent $executable) -Wait
}
finally {
    $env:RITSU_SCORE_SERVER_URL = $previousUrl
    $env:RITSU_SCORE_SERVER_TOKEN = $previousToken
    try {
        Invoke-RestMethod -Uri "$api/auth/session/logout" -Method Post -MaximumRedirection 0 -Headers @{
            Authorization = "Bearer $($session.token)"
        } | Out-Null
    }
    catch {
        Write-Warning 'The server did not confirm sign-out.'
    }
}

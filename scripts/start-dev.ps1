# Starts the whole local stack, each service in its own PowerShell window:
#   Identity Provider https://localhost:5001, Events API https://localhost:5101,
#   Event Management http://localhost:4200, SSO Test Site http://localhost:4300
# Prerequisite (once): connection strings in user-secrets, see docs/LOCAL_DEVELOPMENT.md.
# Close a window (or press Ctrl+C in it) to stop that service.
param([switch]$NoBrowser)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Start-Service-Window([string]$Title, [string]$Dir, [string]$Command) {
    $script = "`$Host.UI.RawUI.WindowTitle = '$Title'; Set-Location '$Dir'; $Command"
    Start-Process powershell -ArgumentList '-NoExit', '-Command', $script | Out-Null
    Write-Host "Started $Title"
}

Start-Service-Window 'IdP :5001' $root 'dotnet run --project src/identity/EventManagement.Identity --launch-profile https'
Start-Service-Window 'API :5101' $root 'dotnet run --project src/api/EventManagement.Api --launch-profile https'
Start-Service-Window 'Event Management :4200' (Join-Path $root 'src/web') 'npm start'
Start-Service-Window 'SSO Test Site :4300' (Join-Path $root 'src/sso-test-web') 'npm start'

$urls = @{
    'IdP'              = 'https://localhost:5001/.well-known/openid-configuration'
    'API'              = 'https://localhost:5101/health/live'
    'Event Management' = 'http://localhost:4200/'
    'SSO Test Site'    = 'http://localhost:4300/'
}
Write-Host 'Waiting for services (up to 3 minutes)...'
$deadline = (Get-Date).AddMinutes(3)
$pending = [System.Collections.ArrayList]@($urls.Keys)
while ($pending.Count -gt 0 -and (Get-Date) -lt $deadline) {
    foreach ($name in @($pending)) {
        try {
            $r = Invoke-WebRequest -Uri $urls[$name] -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -eq 200) { Write-Host "  $name is up"; $pending.Remove($name) }
        } catch { }
    }
    if ($pending.Count -gt 0) { Start-Sleep -Seconds 3 }
}
if ($pending.Count -gt 0) { Write-Warning "Not up yet: $($pending -join ', '). Check their windows for errors." }
elseif (-not $NoBrowser) { Start-Process 'http://localhost:4300/' }

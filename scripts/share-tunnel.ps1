<#
.SYNOPSIS  Temporary public HTTPS link to the stack running on this computer (Cloudflare quick tunnel: no account, domain
           or open port needed). The link changes every time the tunnel starts and works only while this computer is on.
.EXAMPLE   scripts/share-tunnel.ps1          start the tunnel (or reuse the running one) and point the platform at its link
.EXAMPLE   scripts/share-tunnel.ps1 -Stop    stop the tunnel and return to the local address
.NOTES     .env is not modified: the tunnel settings live in .env.tunnel (git-ignored) until -Stop.
           Guide: docs/evaluation/PUBLIC_DEPLOYMENT.md
#>
param([switch]$Stop)
. "$PSScriptRoot/common.ps1"
Assert-Docker
$tunnelFiles = @('-f', 'docker-compose.yml', '-f', 'docker-compose.tunnel.yml')
$envFiles = @(); if (Test-Path '.env') { $envFiles = @('--env-file', '.env') }
$local = Get-BaseUrl

if ($Stop) {
    Write-Step 'Stopping the tunnel'
    $ErrorActionPreference = 'Continue'
    docker compose @tunnelFiles rm -sf tunnel 2>&1 | Out-Null
    $ErrorActionPreference = 'Stop'
    Remove-Item '.env.tunnel' -ErrorAction SilentlyContinue
    Write-Step "Pointing the platform back at $local"
    docker compose @envFiles up -d migrator api worker
    if ($LASTEXITCODE -ne 0) { Write-Bad 'docker compose up failed'; exit 1 }
    if (Wait-Http "$local/health/ready" 240) { Write-Ok "Local again: $local" } else { Write-Bad "$local is not ready yet: docker compose logs api"; exit 1 }
    exit 0
}

Write-Step "Checking the local stack ($local)"
if (-not (Wait-Http "$local/health/live" 20)) { Write-Bad 'The stack is not running. Start it first: scripts/start.ps1'; exit 1 }
Write-Ok 'running'

Write-Step 'Starting the tunnel'
docker compose @envFiles @tunnelFiles up -d --no-deps tunnel
if ($LASTEXITCODE -ne 0) { Write-Bad 'Could not start the tunnel container'; exit 1 }
$url = $null
for ($i = 0; $i -lt 40 -and -not $url; $i++) {
    # The last link in the log is the current one (logs survive container restarts, the link does not).
    $ErrorActionPreference = 'Continue'
    $log = (docker compose @tunnelFiles logs --no-log-prefix tunnel 2>&1 | Out-String)
    $ErrorActionPreference = 'Stop'
    $found = [regex]::Matches($log, 'https://[a-z0-9-]+\.trycloudflare\.com')
    if ($found.Count -gt 0) { $url = $found[$found.Count - 1].Value } else { Start-Sleep -Seconds 2 }
}
if (-not $url) { Write-Bad 'No tunnel link after 80 s'; docker compose @tunnelFiles logs --tail 30 tunnel; exit 1 }
Write-Ok $url

Write-Step "Pointing the platform at $url (sign-in issuer, redirect addresses, links)"
$show = if ($env:MAAKOM_SHOW_DEMO_PASSWORD) { $env:MAAKOM_SHOW_DEMO_PASSWORD } else { 'false' }
$lines = @(
    '# Written by scripts/share-tunnel.ps1; removed by scripts/share-tunnel.ps1 -Stop.',
    "MAAKOM_PUBLIC_URL=$url",
    'MAAKOM_FORWARD_LIMIT=2',
    "MAAKOM_SHOW_DEMO_PASSWORD=$show"
)
# UTF-8 without BOM and LF line endings, so that docker compose reads the first key correctly.
[System.IO.File]::WriteAllText((Join-Path $RepoRoot '.env.tunnel'), (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
docker compose @envFiles --env-file .env.tunnel up -d migrator api worker
if ($LASTEXITCODE -ne 0) { Write-Bad 'docker compose up failed'; exit 1 }

Write-Step "Waiting for $url (the new name can take up to a minute to resolve)"
if (-not (Wait-Http "$url/health/ready" 240)) { Write-Bad "$url is not answering yet. Run this script again in a minute."; exit 1 }
$discovery = Invoke-RestMethod -Uri "$url/.well-known/openid-configuration" -TimeoutSec 15
if ($discovery.issuer -eq "$url/") { Write-Ok "Sign-in issuer: $url/" } else { Write-Bad "Unexpected issuer: $($discovery.issuer)"; exit 1 }

Write-Host ''
Write-Host "Shared until you run scripts/share-tunnel.ps1 -Stop (or this computer sleeps or restarts):"
Write-Host "  $url/            landing page (accounts; the demo password is not shown - send it separately)"
Write-Host "  $url/citizen/    citizen app       $url/portal/    portals"
Write-Host 'While the link is active, use it on this computer as well (the local address signs in again after -Stop).'
Write-Host 'After a restart of Docker or this computer, run this script again: the link will be different.'

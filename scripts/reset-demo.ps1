<#
.SYNOPSIS  Resets all demonstration data to the initial scenarios. Refused unless MAAKOM_DEMO_MODE=true.
#>
param([switch]$Yes)
. "$PSScriptRoot/common.ps1"
Assert-Docker
if ((Get-EnvValue 'MAAKOM_DEMO_MODE' 'true') -ne 'true') { Write-Bad 'Demo reset is disabled outside the demonstration environment.'; exit 2 }
if (-not $Yes) {
    $answer = Read-Host 'This deletes all cases, messages, notifications and travel/coverage records and re-seeds the demo scenarios. Continue? (yes/no)'
    if ($answer -ne 'yes') { Write-Host 'Cancelled.'; exit 0 }
}
Write-Step 'Resetting demonstration data'
docker compose run --rm migrator reset-demo
if ($LASTEXITCODE -ne 0) { Write-Bad 'Reset failed'; exit 1 }
Write-Ok 'Demonstration data reset. Signed-in users may need to refresh their browser.'

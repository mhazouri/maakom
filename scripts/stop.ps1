<#
.SYNOPSIS  Stops the MA'AKOM containers. Data volumes are preserved (use cleanup.ps1 to remove them).
#>
. "$PSScriptRoot/common.ps1"
Assert-Docker
Write-Step 'Stopping MA''AKOM'
docker compose stop
Write-Ok 'Stopped (data preserved). Start again with scripts/start.ps1 -NoBuild'

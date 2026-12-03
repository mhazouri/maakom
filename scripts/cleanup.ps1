<#
.SYNOPSIS  Removes the MA'AKOM containers, networks and (with -Volumes) all data volumes. Only touches the 'maakom' compose project.
#>
param([switch]$Volumes, [switch]$Images, [switch]$Yes)
. "$PSScriptRoot/common.ps1"
Assert-Docker
if ($Volumes -and -not $Yes) {
    $answer = Read-Host 'Remove ALL MA''AKOM data volumes (database, documents, keys)? (yes/no)'
    if ($answer -ne 'yes') { Write-Host 'Cancelled.'; exit 0 }
}
$dockerArgs = @('compose', 'down', '--remove-orphans')
if ($Volumes) { $dockerArgs += '-v' }
if ($Images) { $dockerArgs += @('--rmi', 'local') }
Write-Step ("docker " + ($dockerArgs -join ' '))
& docker @dockerArgs
Write-Ok 'Cleanup complete'

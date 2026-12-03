<#
.SYNOPSIS  Builds and starts the whole MA'AKOM stack (docker compose up --build -d) and waits until it is healthy.
#>
param([switch]$NoBuild)
. "$PSScriptRoot/common.ps1"
Assert-Docker
if (-not (Test-Path (Join-Path $RepoRoot '.env'))) { & "$PSScriptRoot/setup.ps1" }

Write-Step 'Starting containers (first build can take 10-20 minutes)'
if ($NoBuild) { docker compose up -d } else { docker compose up --build -d }
if ($LASTEXITCODE -ne 0) { throw 'docker compose up failed' }

$base = Get-BaseUrl
Write-Step "Waiting for $base"
if (-not (Wait-Http "$base/health/ready" 600)) { Write-Bad 'API did not become ready – see: docker compose logs api migrator'; exit 1 }
& "$PSScriptRoot/health-check.ps1"

Write-Host ''
Write-Host "MA'AKOM is running:" -ForegroundColor Green
Write-Host "  Evaluation landing page : $base/"
Write-Host "  Citizen app (Flutter)   : $base/citizen/"
Write-Host "  Portals (Angular)       : $base/portal/"
Write-Host "  Integration simulator   : $base/simulator"
Write-Host "  API documentation       : $base/swagger"
Write-Host "  Demo password           : $(Get-EnvValue 'MAAKOM_DEMO_PASSWORD' 'Maakom#Demo2026')"

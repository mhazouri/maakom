<#
.SYNOPSIS  Runs the MA'AKOM automated test suites and writes results to ./test-results.
.DESCRIPTION
  -Backend    xUnit unit + integration tests (integration tests start a disposable PostGIS container via Testcontainers)
  -Portal     Angular unit tests (vitest, Node container)
  -Flutter    Flutter analyze + unit/widget tests + headless integration test (Flutter container)
  -Scenarios  mandatory evaluation scenarios S1–S10 + PKCE checks against the running stack (HTTP API, Python container)
  -E2E        Playwright browser tests against the running stack (Playwright container)
  No switch = all suites. The stack must be running for -Scenarios and -E2E (scripts/start.ps1).
#>
param([switch]$Backend, [switch]$Portal, [switch]$Flutter, [switch]$Scenarios, [switch]$E2E)
. "$PSScriptRoot/common.ps1"
Assert-Docker
if (-not ($Backend -or $Portal -or $Flutter -or $Scenarios -or $E2E)) { $Backend = $Portal = $Flutter = $Scenarios = $E2E = $true }
$results = Join-Path $RepoRoot 'test-results'
New-Item -ItemType Directory -Force $results | Out-Null
$summary = @()

if ($Backend) {
    Write-Step 'Backend tests (xUnit)'
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        dotnet test backend/Maakom.slnx -c Release --logger "trx;LogFileName=backend.trx" --results-directory $results
    } else {
        docker run --rm -v "${RepoRoot}:/src" -v /var/run/docker.sock:/var/run/docker.sock -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal `
            -w /src mcr.microsoft.com/dotnet/sdk:10.0.302-noble dotnet test backend/Maakom.slnx -c Release --logger "trx;LogFileName=backend.trx" --results-directory /src/test-results
    }
    $summary += "Backend: exit $LASTEXITCODE"
}

if ($Portal) {
    Write-Step 'Portal unit tests (Angular / vitest)'
    # node_modules lives in a named volume so that Linux binaries never mix with a host installation.
    docker run --rm -v "${RepoRoot}/web/maakom_portal:/app" -v maakom_portal_node:/app/node_modules -v maakom_npm_cache:/root/.npm -w /app `
        -e CI=true -e NG_CLI_ANALYTICS=false node:24.20.0-bookworm-slim sh -c "npm ci --no-audit --no-fund && npx ng test --watch=false"
    $summary += "Portal: exit $LASTEXITCODE"
}

if ($Flutter) {
    Write-Step 'Flutter analyze + tests'
    docker run --rm -v "${RepoRoot}/mobile/maakom_flutter:/app" -v "${results}:/r" -v maakom_pub_cache:/root/.pub-cache -w /app instrumentisto/flutter:3.41.6-androidsdk36-r0 `
        sh -c "flutter pub get && flutter analyze --no-fatal-infos && flutter test --file-reporter json:/r/flutter-tests.json && flutter test -d flutter-tester integration_test/sos_queue_flow_test.dart"
    $summary += "Flutter: exit $LASTEXITCODE"
}

$proxy = (docker compose ps -q proxy 2>$null)
if (($Scenarios -or $E2E) -and -not $proxy) { Write-Bad 'Stack is not running – start it with scripts/start.ps1 to run -Scenarios/-E2E'; $Scenarios = $E2E = $false; $summary += 'Scenarios/E2E: skipped (stack not running)' }
$demoPw = Get-EnvValue 'MAAKOM_DEMO_PASSWORD' 'Maakom#Demo2026'
$testClient = Get-EnvValue 'MAAKOM_TEST_CLIENT_SECRET' 'maakom-demo-tests'

if ($Scenarios) {
    Write-Step 'Evaluation scenarios (API)'
    docker run --rm --network "container:$proxy" -v "${RepoRoot}/tests/end-to-end/api-scenarios:/t" -v "${results}:/r" -w /t `
        -e MAAKOM_BASE_URL=http://localhost:8080 -e PYTHONIOENCODING=utf-8 -e MAAKOM_DEMO_PASSWORD="$demoPw" -e MAAKOM_TEST_CLIENT_SECRET="$testClient" `
        python:3.13-alpine sh -c "python run_scenarios.py --json /r/scenarios.json && python pkce_flow_check.py ops.officer && python pkce_flow_check.py citizen.france && python pkce_flow_check.py citizen.france --mobile"
    $summary += "Scenarios: exit $LASTEXITCODE"
}

if ($E2E) {
    Write-Step 'Playwright E2E'
    docker run --rm --network "container:$proxy" --ipc=host -v "${RepoRoot}/tests/end-to-end/playwright:/e2e" -v maakom_pw_node:/e2e/node_modules `
        -v "${results}:/r" -w /e2e -e MAAKOM_BASE_URL=http://localhost:8080 -e CI=1 -e MAAKOM_JUNIT_FILE=/r/playwright-junit.xml `
        -e MAAKOM_DEMO_PASSWORD="$demoPw" -e MAAKOM_TEST_CLIENT_SECRET="$testClient" `
        mcr.microsoft.com/playwright:v1.64.0-noble sh -c "npm ci --no-audit --no-fund && npx playwright test"
    $summary += "Playwright: exit $LASTEXITCODE"
}

Write-Host "`nSummary:" -ForegroundColor Cyan
$summary | ForEach-Object { Write-Host "  $_" }

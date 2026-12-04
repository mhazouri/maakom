<#
.SYNOPSIS  Arabic screenshots of the citizen app (phone) and the platform portals for presentations.
.DESCRIPTION
  Captures from the running local stack (synthetic data) into release/screenshots/<brand>-screenshots-ar/
  (raw + framed PNGs, overview sheets, captions.csv, README.txt) and the same as a .zip. Takes about 6 minutes.
  The demo data is reset before and after; the sign-in pages hide the demo password while capturing.
  Details: tools/screenshots/README.md
#>
. "$PSScriptRoot/common.ps1"
Assert-Docker
$base = Get-BaseUrl
$work = Join-Path $RepoRoot 'release/screenshots-work-ar'
$proxy = (docker compose ps -q proxy) | Select-Object -First 1
if (-not $proxy) { Write-Bad 'Stack not running - start it with scripts/start.ps1'; exit 1 }
$env:MAAKOM_DEMO_PASSWORD = Get-EnvValue 'MAAKOM_DEMO_PASSWORD' 'Maakom#Demo2026'
$env:MAAKOM_TEST_CLIENT_SECRET = Get-EnvValue 'MAAKOM_TEST_CLIENT_SECRET' 'maakom-demo-tests'

try {
    Write-Step 'Preparing: demo password hidden on the sign-in pages, demo data reset'
    $env:MAAKOM_SHOW_DEMO_PASSWORD = 'false'
    docker compose up -d migrator api worker | Out-Null
    Remove-Item Env:MAAKOM_SHOW_DEMO_PASSWORD
    if (-not (Wait-Http "$base/health/ready" 240)) { Write-Bad 'API not ready'; exit 1 }
    & "$PSScriptRoot/reset-demo.ps1" -Yes | Out-Null
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    New-Item -ItemType Directory -Force $work | Out-Null

    $pw = @('run', '--rm', '--network', "container:$proxy", '--ipc=host', '-v', "${RepoRoot}/tools:/w", '-v', 'maakom_pw_node:/w/node_modules',
        '-v', "${work}:/out", '-v', "${RepoRoot}/mobile/maakom_flutter/assets/fonts:/fonts:ro", '-v', "${RepoRoot}/branding:/branding:ro",
        '-w', '/w/screenshots', '-e', 'MAAKOM_BASE_URL=http://localhost:8080', '-e', 'MAAKOM_DEMO_PASSWORD', '-e', 'MAAKOM_TEST_CLIENT_SECRET',
        '-e', 'OUT=/out', 'mcr.microsoft.com/playwright:v1.64.0-noble')
    Write-Step 'Capturing (citizen app and portals in Arabic)'
    docker @pw node capture-ar.mjs
    if ($LASTEXITCODE -ne 0) { Write-Bad 'Capture failed - see the output above'; exit 1 }
    Write-Step 'Framing and overview sheets'
    docker @pw node frame.mjs
    if ($LASTEXITCODE -ne 0) { Write-Bad 'Framing failed'; exit 1 }
    Write-Step 'Packaging'
    docker build -q -t maakom/demo-video-tools tools/demo-video | Out-Null
    $dest = Join-Path $RepoRoot 'release/screenshots'
    New-Item -ItemType Directory -Force $dest | Out-Null
    docker run --rm -v "${RepoRoot}/tools:/w" -v "${work}:/out" -v "${dest}:/dest-root" -e OUT=/out maakom/demo-video-tools python /w/screenshots/package.py
    if ($LASTEXITCODE -ne 0) { Write-Bad 'Packaging failed'; exit 1 }
    Write-Ok "release/screenshots/ (folder + .zip). Working files: $work (can be deleted)"
} finally {
    Write-Step 'Restoring the normal sign-in page and the demo data'
    Remove-Item Env:MAAKOM_SHOW_DEMO_PASSWORD -ErrorAction SilentlyContinue
    docker compose up -d migrator api worker | Out-Null
    Wait-Http "$base/health/ready" 240 | Out-Null
    & "$PSScriptRoot/reset-demo.ps1" -Yes | Out-Null
}

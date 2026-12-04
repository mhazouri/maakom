<#
.SYNOPSIS  Records the product demonstration video from the running local stack (synthetic data).
.DESCRIPTION
  Writes release/video/<brand>-product-demo.mp4 (1920x1080, about 3.5 minutes, no audio - plays in PowerPoint),
  release/video/chapters/*.mp4 (one clip per chapter) and a poster image. Takes about 10 minutes.
  The demo data is reset before and after; the sign-in page hides the demo password while recording.
  Details: tools/demo-video/README.md
.PARAMETER Variant  en (default): full English/bilingual video.
                    ar: short Arabic version - apps in Arabic, essential actions only, at most 90 s
                        (release/video/<brand>-product-demo-ar-90s.mp4).
#>
param([ValidateSet('en', 'ar')][string]$Variant = 'en')
. "$PSScriptRoot/common.ps1"
Assert-Docker
$base = Get-BaseUrl
$recorder = 'record.mjs'; $env:SHOTS = 'shots.json'; $work = Join-Path $RepoRoot 'release/video-work'
if ($Variant -eq 'ar') { $recorder = 'record-ar.mjs'; $env:SHOTS = 'shots-ar.json'; $work = Join-Path $RepoRoot 'release/video-work-ar' }
$proxy = (docker compose ps -q proxy) | Select-Object -First 1
if (-not $proxy) { Write-Bad 'Stack not running - start it with scripts/start.ps1'; exit 1 }
$env:MAAKOM_DEMO_PASSWORD = Get-EnvValue 'MAAKOM_DEMO_PASSWORD' 'Maakom#Demo2026'
$env:MAAKOM_TEST_CLIENT_SECRET = Get-EnvValue 'MAAKOM_TEST_CLIENT_SECRET' 'maakom-demo-tests'

function Restore-Stack {
    Write-Step 'Restoring the normal sign-in page and the demo data'
    Remove-Item Env:MAAKOM_SHOW_DEMO_PASSWORD -ErrorAction SilentlyContinue
    docker compose up -d migrator api worker | Out-Null
    Wait-Http "$base/health/ready" 240 | Out-Null
    & "$PSScriptRoot/reset-demo.ps1" -Yes | Out-Null
}

try {
    Write-Step 'Preparing: demo password hidden on the sign-in page, demo data reset'
    $env:MAAKOM_SHOW_DEMO_PASSWORD = 'false'
    docker compose up -d migrator api worker | Out-Null
    Remove-Item Env:MAAKOM_SHOW_DEMO_PASSWORD
    if (-not (Wait-Http "$base/health/ready" 240)) { Write-Bad 'API not ready'; exit 1 }
    & "$PSScriptRoot/reset-demo.ps1" -Yes | Out-Null
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    New-Item -ItemType Directory -Force $work | Out-Null

    $pw = @('run', '--rm', '--network', "container:$proxy", '--ipc=host', '-v', "${RepoRoot}/tools/demo-video:/w", '-v', 'maakom_pw_node:/w/node_modules',
        '-v', "${work}:/out", '-v', "${RepoRoot}/mobile/maakom_flutter/assets/fonts:/fonts:ro", '-v', "${RepoRoot}/branding:/branding:ro", '-w', '/w',
        '-e', 'MAAKOM_BASE_URL=http://localhost:8080', '-e', 'MAAKOM_DEMO_PASSWORD', '-e', 'MAAKOM_TEST_CLIENT_SECRET', '-e', 'OUT=/out', '-e', 'SHOTS',
        'mcr.microsoft.com/playwright:v1.64.0-noble')
    Write-Step 'Recording (about 4 minutes of scripted use)'
    docker @pw sh -c "[ -d node_modules/@playwright/test ] || npm install --no-save --no-audit --no-fund @playwright/test@1.64.0 >/dev/null; node $recorder"
    if ($LASTEXITCODE -ne 0) { Write-Bad "Recording failed - see $work/failure-*.png"; exit 1 }
    Write-Step 'Rendering captions and cards'
    docker @pw node render-overlays.mjs
    if ($LASTEXITCODE -ne 0) { Write-Bad 'Rendering failed'; exit 1 }
    Write-Step 'Composing the video'
    docker build -q -t maakom/demo-video-tools tools/demo-video | Out-Null
    docker run --rm -v "${RepoRoot}/tools/demo-video:/w" -v "${work}:/out" -e OUT=/out -e SHOTS maakom/demo-video-tools python compose.py | Select-Object -Last 1
    if ($LASTEXITCODE -ne 0) { Write-Bad 'Composing failed'; exit 1 }
    $out = Join-Path $RepoRoot 'release/video'
    New-Item -ItemType Directory -Force $out | Out-Null
    Copy-Item -Recurse -Force (Join-Path $work 'video/*') $out
    Write-Ok "release/video/ (full video, chapters, poster). Working files: $work (can be deleted)"
} finally {
    Restore-Stack
}

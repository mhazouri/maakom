<#
.SYNOPSIS  Builds the Android APK of the citizen app inside the Flutter Docker image (no local Flutter/Android SDK needed).
.PARAMETER ApiUrl  Backend URL as seen from the device. Default http://10.0.2.2:8080 works on the Android EMULATOR only;
                   for a physical phone (same Wi-Fi) use http://<this computer's LAN IP>:8080 (ipconfig → IPv4 address).
.PARAMETER Brand   maakum | classic – launcher icon and first-start default (default: MAAKOM_BRAND from .env, else maakum).
                   Inside the app the API's brand (MAAKOM_BRAND) applies at start-up.
#>
param([string]$ApiUrl = 'http://10.0.2.2:8080', [string]$Brand = '')
. "$PSScriptRoot/common.ps1"
Assert-Docker
if (-not $Brand) { $Brand = Get-EnvValue 'MAAKOM_BRAND' 'maakum' }
if ($Brand -notin @('maakum', 'classic')) { Write-Bad "Unknown brand '$Brand' (maakum or classic)"; exit 2 }
$out = Join-Path $RepoRoot 'release/android'
New-Item -ItemType Directory -Force $out | Out-Null
Write-Step "Building release APK (API: $ApiUrl, brand: $Brand)"
# For this build only: the brand's launcher icons and (plain-HTTP API) a cleartext exception for the API host;
# the checked-in files are restored afterwards.
docker run --rm -v "${RepoRoot}/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -v maakom_gradle_cache:/root/.gradle -w /app `
    instrumentisto/flutter:3.41.6-androidsdk36-r0 sh -c "sh tool/apply_brand.sh $Brand && sh tool/allow_cleartext_host.sh '$ApiUrl' && flutter pub get && flutter build apk --release --dart-define=MAAKOM_API=$ApiUrl --dart-define=MAAKOM_BRAND=$Brand; rc=`$?; sh tool/apply_brand.sh maakum >/dev/null; sh tool/allow_cleartext_host.sh --restore; exit `$rc"
if ($LASTEXITCODE -ne 0) { Write-Bad 'APK build failed'; exit 1 }
Copy-Item "mobile/maakom_flutter/build/app/outputs/flutter-apk/app-release.apk" (Join-Path $out 'maakom-citizen-demo.apk') -Force
Write-Ok "APK: $(Join-Path $out 'maakom-citizen-demo.apk')"
if ($ApiUrl -eq 'http://10.0.2.2:8080') { Write-Host "Emulator build. For a phone: scripts/build-apk.ps1 -ApiUrl http://<this computer's LAN IP>:8080 (same Wi-Fi)." }
elseif ($ApiUrl -like 'https://*') { Write-Host "Built for $ApiUrl - phones need only internet access (docs/evaluation/PUBLIC_DEPLOYMENT.md)." }
else { Write-Host "Built for $ApiUrl - the phone must be on the same network and able to open $ApiUrl/health/live in its browser." }

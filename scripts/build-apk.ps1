<#
.SYNOPSIS  Builds the Android APK of the citizen app inside the Flutter Docker image (no local Flutter/Android SDK needed).
.PARAMETER ApiUrl  Backend URL as seen from the device. Emulator default: http://10.0.2.2:8080 ; physical device: http://<your-LAN-IP>:8080
#>
param([string]$ApiUrl = 'http://10.0.2.2:8080')
. "$PSScriptRoot/common.ps1"
Assert-Docker
$out = Join-Path $RepoRoot 'release/android'
New-Item -ItemType Directory -Force $out | Out-Null
Write-Step "Building release APK (API: $ApiUrl)"
docker run --rm -v "${RepoRoot}/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -v maakom_gradle_cache:/root/.gradle -w /app `
    instrumentisto/flutter:3.41.6-androidsdk36-r0 sh -c "flutter pub get && flutter build apk --release --dart-define=MAAKOM_API=$ApiUrl"
if ($LASTEXITCODE -ne 0) { Write-Bad 'APK build failed'; exit 1 }
Copy-Item "mobile/maakom_flutter/build/app/outputs/flutter-apk/app-release.apk" (Join-Path $out 'maakom-citizen-demo.apk') -Force
Write-Ok "APK: $(Join-Path $out 'maakom-citizen-demo.apk')"
Write-Host 'For a physical device also add its origin to MAAKOM_EXTRA_ORIGINS in .env (see docs/evaluation/MOBILE_BUILD_GUIDE.md).'

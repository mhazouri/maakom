#!/usr/bin/env bash
# Builds the Android APK in the Flutter Docker image.
#   ./scripts/build-apk.sh [API_URL] [BRAND]   API_URL default http://10.0.2.2:8080 (Android emulator only) –
#                                              for a physical phone use http://<this computer's LAN IP>:8080;
#                                              BRAND maakum|classic, default MAAKOM_BRAND from .env (else maakum).
# The brand selects the launcher icon and the first-start default; inside the app the API's brand applies at start-up.
source "$(dirname "$0")/common.sh"
assert_docker
API="${1:-http://10.0.2.2:8080}"; BRAND="${2:-$(env_value MAAKOM_BRAND maakum)}"; mkdir -p release/android
case "$BRAND" in maakum|classic) ;; *) bad "Unknown brand '$BRAND' (maakum or classic)"; exit 2;; esac
step "Building release APK (API: $API, brand: $BRAND)"
# For this build only: the brand's launcher icons and (plain-HTTP API) a cleartext exception for the API host;
# the checked-in files are restored afterwards.
docker run --rm -v "$REPO_ROOT/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -v maakom_gradle_cache:/root/.gradle -w /app \
  instrumentisto/flutter:3.41.6-androidsdk36-r0 sh -c "sh tool/apply_brand.sh $BRAND && sh tool/allow_cleartext_host.sh '$API' && flutter pub get && flutter build apk --release --dart-define=MAAKOM_API=$API --dart-define=MAAKOM_BRAND=$BRAND; rc=\$?; sh tool/apply_brand.sh maakum >/dev/null; sh tool/allow_cleartext_host.sh --restore; exit \$rc" \
  || { bad "APK build failed"; exit 1; }
cp mobile/maakom_flutter/build/app/outputs/flutter-apk/app-release.apk release/android/maakom-citizen-demo.apk && ok "release/android/maakom-citizen-demo.apk (API $API)"
if [[ "$API" == "http://10.0.2.2:8080" ]]; then echo "  Emulator build. For a phone: ./scripts/build-apk.sh http://<this computer's LAN IP>:8080 (same Wi-Fi)."
elif [[ "$API" == https://* ]]; then echo "  Built for $API - phones need only internet access (docs/evaluation/PUBLIC_DEPLOYMENT.md)."
else echo "  Built for $API - the phone must be on the same network and able to open $API/health/live in its browser."; fi

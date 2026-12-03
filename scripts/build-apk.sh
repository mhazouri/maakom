#!/usr/bin/env bash
# Builds the Android APK in the Flutter Docker image.
#   ./scripts/build-apk.sh [API_URL] [BRAND]   API_URL default http://10.0.2.2:8080 (emulator);
#                                              BRAND maakum|classic, default MAAKOM_BRAND from .env (else maakum).
# The brand selects the launcher icon and the first-start default; inside the app the API's brand applies at start-up.
source "$(dirname "$0")/common.sh"
assert_docker
API="${1:-http://10.0.2.2:8080}"; BRAND="${2:-$(env_value MAAKOM_BRAND maakum)}"; mkdir -p release/android
case "$BRAND" in maakum|classic) ;; *) bad "Unknown brand '$BRAND' (maakum or classic)"; exit 2;; esac
step "Building release APK (API: $API, brand: $BRAND)"
# The launcher icons of the chosen brand are applied for the build and the checked-in default (maakum) restored after.
docker run --rm -v "$REPO_ROOT/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -v maakom_gradle_cache:/root/.gradle -w /app \
  instrumentisto/flutter:3.41.6-androidsdk36-r0 sh -c "sh tool/apply_brand.sh $BRAND && flutter pub get && flutter build apk --release --dart-define=MAAKOM_API=$API --dart-define=MAAKOM_BRAND=$BRAND; rc=\$?; sh tool/apply_brand.sh maakum >/dev/null; exit \$rc" \
  || { bad "APK build failed"; exit 1; }
cp mobile/maakom_flutter/build/app/outputs/flutter-apk/app-release.apk release/android/maakom-citizen-demo.apk && ok "release/android/maakom-citizen-demo.apk"

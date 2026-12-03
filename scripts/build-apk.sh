#!/usr/bin/env bash
# Builds the Android APK in the Flutter Docker image.  Usage: ./scripts/build-apk.sh [API_URL]  (default http://10.0.2.2:8080 for the emulator)
source "$(dirname "$0")/common.sh"
assert_docker
API="${1:-http://10.0.2.2:8080}"; mkdir -p release/android
step "Building release APK (API: $API)"
docker run --rm -v "$REPO_ROOT/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -v maakom_gradle_cache:/root/.gradle -w /app \
  instrumentisto/flutter:3.41.6-androidsdk36-r0 sh -c "flutter pub get && flutter build apk --release --dart-define=MAAKOM_API=$API"
cp mobile/maakom_flutter/build/app/outputs/flutter-apk/app-release.apk release/android/maakom-citizen-demo.apk && ok "release/android/maakom-citizen-demo.apk"

#!/bin/sh
# Builds the web app (inside the Flutter container) and serves it at http://localhost:5300/citizen/ with nginx,
# pointing at the dev API on http://localhost:5080 (CORS and redirect URIs are registered for this origin).
# Usage (from mobile/maakom_flutter, Git Bash / Linux / macOS):  sh tool/serve_web_local.sh [api-base-url]
set -eu
API="${1:-http://localhost:5080}"
HERE="$(cd "$(dirname "$0")/.." && pwd)"
IMAGE=instrumentisto/flutter:3.41.6-androidsdk36-r0

MSYS_NO_PATHCONV=1 docker run --rm -v "$HERE:/app" -v maakom_pub_cache:/root/.pub-cache -w /app "$IMAGE" \
  sh -c 'flutter config --no-analytics >/dev/null && flutter pub get >/dev/null && flutter build web --release --base-href /citizen/ --no-web-resources-cdn'

rm -rf "$HERE/serve" && mkdir -p "$HERE/serve/citizen"
cp -r "$HERE/build/web/." "$HERE/serve/citizen/"
printf '{ "apiBaseUrl": "%s", "demoMode": true }\n' "$API" > "$HERE/serve/citizen/config.json"

docker rm -f maakom_citizen_web5300 >/dev/null 2>&1 || true
MSYS_NO_PATHCONV=1 docker run -d --name maakom_citizen_web5300 -p 5300:8080 \
  -v "$HERE/nginx.conf:/etc/nginx/conf.d/default.conf:ro" \
  -v "$HERE/maakom-headers.inc:/etc/nginx/conf.d/maakom-headers.inc:ro" \
  -v "$HERE/serve/citizen:/usr/share/nginx/html/citizen:ro" \
  nginxinc/nginx-unprivileged:1.29-alpine >/dev/null
echo "Serving http://localhost:5300/citizen/  (API: $API)"

#!/usr/bin/env bash
# Records the product demonstration video from the running local stack (synthetic data) and writes
#   release/video/<brand>-product-demo.mp4  (1920x1080, ~3.5 min, no audio – plays in PowerPoint)
#   release/video/chapters/*.mp4            (one clip per chapter, for separate slides)
#   release/video/<brand>-product-demo-poster.png
# Takes ~10 minutes. The demo data is reset before and after; the sign-in page hides the demo password while recording.
#   ./scripts/make-demo-video.sh --ar   short Arabic version instead: apps in Arabic, essential actions only, at most 90 s
#                                       (release/video/<brand>-product-demo-ar-90s.mp4)
# Details: tools/demo-video/README.md
source "$(dirname "$0")/common.sh"
assert_docker
BASE="$(base_url)"
RECORDER=record.mjs; SHOTS=shots.json; WORK="$REPO_ROOT/release/video-work"
if [[ "${1:-}" == "--ar" ]]; then RECORDER=record-ar.mjs; SHOTS=shots-ar.json; WORK="$REPO_ROOT/release/video-work-ar"; fi
export SHOTS
PROXY="$(docker compose ps -q proxy 2>/dev/null)"
[[ -n "$PROXY" ]] || { bad "Stack not running – start it with ./scripts/start.sh"; exit 1; }
export MAAKOM_DEMO_PASSWORD="$(env_value MAAKOM_DEMO_PASSWORD 'Maakom#Demo2026')"
export MAAKOM_TEST_CLIENT_SECRET="$(env_value MAAKOM_TEST_CLIENT_SECRET maakom-demo-tests)"

restore() {
  step "Restoring the normal sign-in page and the demo data"
  docker compose up -d migrator api worker >/dev/null 2>&1 || true
  wait_http "$BASE/health/ready" 240 || true
  ./scripts/reset-demo.sh --yes >/dev/null 2>&1 || true
}
trap restore EXIT

step "Preparing: demo password hidden on the sign-in page, demo data reset"
MAAKOM_SHOW_DEMO_PASSWORD=false docker compose up -d migrator api worker >/dev/null
wait_http "$BASE/health/ready" 240 || { bad "API not ready"; exit 1; }
./scripts/reset-demo.sh --yes >/dev/null
rm -rf "$WORK"; mkdir -p "$WORK"

PW_RUN=(docker run --rm --network "container:$PROXY" --ipc=host -v "$REPO_ROOT/tools/demo-video:/w" -v maakom_pw_node:/w/node_modules
        -v "$WORK:/out" -v "$REPO_ROOT/mobile/maakom_flutter/assets/fonts:/fonts:ro" -v "$REPO_ROOT/branding:/branding:ro" -w /w
        -e MAAKOM_BASE_URL=http://localhost:8080 -e MAAKOM_DEMO_PASSWORD -e MAAKOM_TEST_CLIENT_SECRET -e OUT=/out -e SHOTS
        mcr.microsoft.com/playwright:v1.64.0-noble)
step "Recording (about 4 minutes of scripted use)"
"${PW_RUN[@]}" sh -c "[ -d node_modules/@playwright/test ] || npm install --no-save --no-audit --no-fund @playwright/test@1.64.0 >/dev/null; node $RECORDER" \
  || { bad "Recording failed – see $WORK/failure-*.png"; exit 1; }
step "Rendering captions and cards"
"${PW_RUN[@]}" node render-overlays.mjs
step "Composing the video"
docker build -q -t maakom/demo-video-tools tools/demo-video >/dev/null
docker run --rm -v "$REPO_ROOT/tools/demo-video:/w" -v "$WORK:/out" -e OUT=/out -e SHOTS maakom/demo-video-tools python compose.py | tail -1
mkdir -p release/video && cp -r "$WORK/video/." release/video/
ok "release/video/ (full video, chapters, poster). Working files: $WORK (can be deleted)"

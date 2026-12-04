#!/usr/bin/env bash
# Arabic screenshots of the citizen app (phone) and the platform portals for presentations, from the running local stack
# (synthetic data). Output: release/screenshots/<brand>-screenshots-ar/ (raw + framed PNGs, overview sheets, captions.csv,
# README.txt) and the same as a .zip. Takes about 6 minutes; the demo data is reset before and after and the sign-in
# pages hide the demo password while capturing. Details: tools/screenshots/README.md
source "$(dirname "$0")/common.sh"
assert_docker
BASE="$(base_url)"
WORK="$REPO_ROOT/release/screenshots-work-ar"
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
step "Preparing: demo password hidden on the sign-in pages, demo data reset"
MAAKOM_SHOW_DEMO_PASSWORD=false docker compose up -d migrator api worker >/dev/null
wait_http "$BASE/health/ready" 240 || { bad "API not ready"; exit 1; }
./scripts/reset-demo.sh --yes >/dev/null
rm -rf "$WORK"; mkdir -p "$WORK"
PW_RUN=(docker run --rm --network "container:$PROXY" --ipc=host -v "$REPO_ROOT/tools:/w" -v maakom_pw_node:/w/node_modules -v "$WORK:/out"
        -v "$REPO_ROOT/mobile/maakom_flutter/assets/fonts:/fonts:ro" -v "$REPO_ROOT/branding:/branding:ro" -w /w/screenshots
        -e MAAKOM_BASE_URL=http://localhost:8080 -e MAAKOM_DEMO_PASSWORD -e MAAKOM_TEST_CLIENT_SECRET -e OUT=/out
        mcr.microsoft.com/playwright:v1.64.0-noble)
step "Capturing (citizen app and portals in Arabic)"
"${PW_RUN[@]}" node capture-ar.mjs || { bad "Capture failed – see the output above"; exit 1; }
step "Framing and overview sheets"
"${PW_RUN[@]}" node frame.mjs
step "Packaging"
docker build -q -t maakom/demo-video-tools tools/demo-video >/dev/null
mkdir -p release/screenshots
docker run --rm -v "$REPO_ROOT/tools:/w" -v "$WORK:/out" -v "$REPO_ROOT/release/screenshots:/dest-root" -e OUT=/out \
  maakom/demo-video-tools python /w/screenshots/package.py
ok "release/screenshots/ (folder + .zip). Working files: $WORK (can be deleted)"

#!/usr/bin/env bash
# Runs the test suites: --backend --scenarios --e2e --flutter (default: all). Results in ./test-results.
source "$(dirname "$0")/common.sh"
set +e
assert_docker
B=0; S=0; E=0; F=0
for a in "$@"; do case "$a" in --backend) B=1;; --scenarios) S=1;; --e2e) E=1;; --flutter) F=1;; esac; done
(( B+S+E+F == 0 )) && { B=1; S=1; E=1; F=1; }
mkdir -p test-results; SUMMARY=()
if (( B )); then
  step "Backend tests (xUnit)"
  if command -v dotnet >/dev/null; then dotnet test backend/Maakom.slnx -c Release --logger "trx;LogFileName=backend.trx" --results-directory test-results
  else docker run --rm -v "$REPO_ROOT:/src" -v /var/run/docker.sock:/var/run/docker.sock -w /src mcr.microsoft.com/dotnet/sdk:10.0.302-noble \
         dotnet test backend/Maakom.slnx -c Release --logger "trx;LogFileName=backend.trx" --results-directory /src/test-results; fi
  SUMMARY+=("Backend: exit $?")
fi
PROXY="$(docker compose ps -q proxy 2>/dev/null)"
if (( S || E )) && [[ -z "$PROXY" ]]; then bad "Stack not running – start it with ./scripts/start.sh"; S=0; E=0; SUMMARY+=("Scenarios/E2E: skipped"); fi
PW="$(env_value MAAKOM_DEMO_PASSWORD 'Maakom#Demo2026')"; TS="$(env_value MAAKOM_TEST_CLIENT_SECRET maakom-demo-tests)"
if (( S )); then
  step "Evaluation scenarios (API)"
  docker run --rm --network "container:$PROXY" -v "$REPO_ROOT/tests/end-to-end/api-scenarios:/t" -v "$REPO_ROOT/test-results:/r" -w /t \
    -e MAAKOM_BASE_URL=http://localhost:8080 -e PYTHONIOENCODING=utf-8 -e MAAKOM_DEMO_PASSWORD="$PW" -e MAAKOM_TEST_CLIENT_SECRET="$TS" \
    python:3.13-alpine sh -c "python run_scenarios.py --json /r/scenarios.json && python pkce_flow_check.py ops.officer && python pkce_flow_check.py citizen.france"
  SUMMARY+=("Scenarios: exit $?")
fi
if (( E )); then
  step "Playwright E2E"
  docker run --rm --network "container:$PROXY" --ipc=host -v "$REPO_ROOT/tests/end-to-end/playwright:/e2e" -w /e2e \
    -e MAAKOM_BASE_URL=http://localhost:8080 -e CI=1 -e MAAKOM_DEMO_PASSWORD="$PW" -e MAAKOM_TEST_CLIENT_SECRET="$TS" \
    mcr.microsoft.com/playwright:v1.64.0-noble sh -c "npm ci && npx playwright test --reporter=list,junit"
  SUMMARY+=("Playwright: exit $?")
fi
if (( F )); then
  step "Flutter analyze + tests"
  docker run --rm -v "$REPO_ROOT/mobile/maakom_flutter:/app" -v maakom_pub_cache:/root/.pub-cache -w /app instrumentisto/flutter:3.41.6-androidsdk36-r0 \
    sh -c "flutter pub get && flutter analyze --no-fatal-infos && flutter test"
  SUMMARY+=("Flutter: exit $?")
fi
echo; echo "Summary:"; printf '  %s\n' "${SUMMARY[@]}"

#!/usr/bin/env bash
# Builds and starts the whole MA'AKOM stack and waits until it is healthy.  Usage: ./scripts/start.sh [--no-build]
source "$(dirname "$0")/common.sh"
assert_docker
[[ -f .env ]] || "$(dirname "$0")/setup.sh"
step "Starting containers (first build can take 10-20 minutes)"
if [[ "${1:-}" == "--no-build" ]]; then docker compose up -d; else docker compose up --build -d; fi
BASE="$(base_url)"
step "Waiting for $BASE"
wait_http "$BASE/health/ready" 600 || { bad "API did not become ready – see: docker compose logs api migrator"; exit 1; }
"$(dirname "$0")/health-check.sh" || true
cat <<MSG

MA'AKOM is running:
  Evaluation landing page : $BASE/
  Citizen app (Flutter)   : $BASE/citizen/
  Portals (Angular)       : $BASE/portal/
  Integration simulator   : $BASE/simulator
  API documentation       : $BASE/swagger
  Demo password           : $(env_value MAAKOM_DEMO_PASSWORD 'Maakom#Demo2026')
MSG

#!/usr/bin/env bash
# Verifies containers and public endpoints. Exit code 0 = healthy.
source "$(dirname "$0")/common.sh"
set +e
BASE="$(base_url)"; FAILED=0
step "Containers"
PS="$(docker compose ps --format '{{.Service}}|{{.State}}|{{.Health}}' 2>/dev/null)"
for svc in postgres redis minio api worker mock-services portal citizen proxy; do
  line="$(echo "$PS" | grep "^$svc|" | head -1)"
  if [[ "$line" =~ \|running\|(healthy)?$ ]]; then ok "$svc running ${line##*|}"; else bad "$svc : $line"; FAILED=$((FAILED+1)); fi
done
MIG="$(docker compose ps -a --format '{{.Service}}|{{.State}}|{{.ExitCode}}' 2>/dev/null | grep '^migrator|')"
if [[ "$MIG" == *"|exited|0" ]]; then ok "migrator completed (migrations + seed)"; else bad "migrator: $MIG"; FAILED=$((FAILED+1)); fi
step "Endpoints"
check() { local code; code="$(http_code "$2")"; if [[ "$code" == "$3" ]]; then ok "$1 ($code)"; else bad "$1: expected $3, got $code ($2)"; FAILED=$((FAILED+1)); fi; }
check "Landing page" "$BASE/" 200
check "API readiness (db, redis, object storage)" "$BASE/health/ready" 200
check "OpenID discovery" "$BASE/.well-known/openid-configuration" 200
check "Swagger UI" "$BASE/swagger/index.html" 200
check "Portal (Angular)" "$BASE/portal/" 200
check "Citizen app (Flutter Web)" "$BASE/citizen/" 200
check "Simulator route" "$BASE/simulator" 302
check "API rejects anonymous calls" "$BASE/api/app/case" 401
if (( FAILED > 0 )); then echo; echo "$FAILED check(s) failed."; exit 1; fi
echo; echo "All health checks passed."

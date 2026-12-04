#!/usr/bin/env bash
# Temporary public HTTPS link to the stack running on this computer (Cloudflare quick tunnel: no account, domain or open
# port needed). The link changes every time the tunnel starts and works only while this computer is on and awake.
#   ./scripts/share-tunnel.sh          start the tunnel (or reuse the running one) and point the platform at its link
#   ./scripts/share-tunnel.sh --stop   stop the tunnel and return to the local address
# .env is not modified: the tunnel settings live in .env.tunnel (git-ignored) until --stop.
# Guide: docs/evaluation/PUBLIC_DEPLOYMENT.md
source "$(dirname "$0")/common.sh"
TUNNEL_FILES=(-f docker-compose.yml -f docker-compose.tunnel.yml)
ENV_FILES=(); [[ -f .env ]] && ENV_FILES+=(--env-file .env)
LOCAL="$(base_url)"
assert_docker

if [[ "${1:-}" == "--stop" ]]; then
  step "Stopping the tunnel"
  docker compose "${TUNNEL_FILES[@]}" rm -sf tunnel >/dev/null 2>&1 || true
  rm -f .env.tunnel
  step "Pointing the platform back at $LOCAL"
  docker compose ${ENV_FILES[@]+"${ENV_FILES[@]}"} up -d migrator api worker
  if wait_http "$LOCAL/health/ready" 240; then ok "Local again: $LOCAL"; else bad "$LOCAL is not ready yet: docker compose logs api"; exit 1; fi
  exit 0
fi

step "Checking the local stack ($LOCAL)"
if ! wait_http "$LOCAL/health/live" 20; then bad "The stack is not running. Start it first: ./scripts/start.sh"; exit 1; fi
ok "running"

step "Starting the tunnel"
docker compose ${ENV_FILES[@]+"${ENV_FILES[@]}"} "${TUNNEL_FILES[@]}" up -d --no-deps tunnel
URL=""
for _ in $(seq 1 40); do
  # The last link in the log is the current one (logs survive container restarts, the link does not).
  URL="$(docker compose "${TUNNEL_FILES[@]}" logs --no-log-prefix tunnel 2>&1 | grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' | tail -1 || true)"
  [[ -n "$URL" ]] && break
  sleep 2
done
if [[ -z "$URL" ]]; then bad "No tunnel link after 80 s"; docker compose "${TUNNEL_FILES[@]}" logs --tail 30 tunnel; exit 1; fi
ok "$URL"

step "Pointing the platform at $URL (sign-in issuer, redirect addresses, links)"
cat > .env.tunnel <<EOF
# Written by scripts/share-tunnel.sh; removed by scripts/share-tunnel.sh --stop.
MAAKOM_PUBLIC_URL=$URL
MAAKOM_FORWARD_LIMIT=2
MAAKOM_SHOW_DEMO_PASSWORD=${MAAKOM_SHOW_DEMO_PASSWORD:-false}
EOF
docker compose ${ENV_FILES[@]+"${ENV_FILES[@]}"} --env-file .env.tunnel up -d migrator api worker

step "Waiting for $URL (the new name can take up to a minute to resolve)"
if ! wait_http "$URL/health/ready" 240; then bad "$URL is not answering yet. Run this script again in a minute."; exit 1; fi
ISSUER="$(curl -fsS --max-time 15 "$URL/.well-known/openid-configuration" | grep -oE '"issuer": *"[^"]+"' || true)"
if [[ "$ISSUER" == *"\"$URL/\""* ]]; then ok "Sign-in issuer: $URL/"; else bad "Unexpected issuer: $ISSUER"; exit 1; fi

cat <<EOF

Shared until you run ./scripts/share-tunnel.sh --stop (or this computer sleeps or restarts):
  $URL/            landing page (accounts; the demo password is not shown – send it separately)
  $URL/citizen/    citizen app       $URL/portal/    portals
While the link is active, use it on this computer as well (the local address signs in again after --stop).
After a restart of Docker or this computer, run this script again: the link will be different.
EOF

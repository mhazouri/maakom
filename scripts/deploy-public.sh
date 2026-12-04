#!/usr/bin/env bash
# Internet-facing evaluation deployment on a Linux server: HTTPS with an automatic certificate (Caddy), demo data.
#   ./scripts/deploy-public.sh maakom.example.org   a DNS name whose A record points at this server
#   ./scripts/deploy-public.sh auto                 no domain: <public-ip>.sslip.io (free wildcard DNS for any IP)
# Prerequisites: Docker Engine + Compose 2.24 or later; ports 80 and 443 of the server open to the internet.
# Re-running is safe (keeps data and secrets). Guide: docs/evaluation/PUBLIC_DEPLOYMENT.md
source "$(dirname "$0")/common.sh"
DOMAIN="${1:-}"
if [[ -z "$DOMAIN" || "$DOMAIN" == -h || "$DOMAIN" == --help ]]; then sed -n '2,6p' "$0" | sed 's/^# \{0,1\}//'; exit 2; fi

step "Checking prerequisites"
assert_docker
COMPOSE_VERSION="$(docker compose version --short | sed 's/^v//')"
IFS=. read -r CMAJ CMIN _ <<<"$COMPOSE_VERSION"
if (( CMAJ < 2 || (CMAJ == 2 && CMIN < 24) )); then bad "Docker Compose $COMPOSE_VERSION is too old (2.24+ needed)"; exit 1; fi
ok "Docker $(docker version --format '{{.Server.Version}}'), Compose $COMPOSE_VERSION"

if [[ "$DOMAIN" == auto ]]; then
  IP="$(curl -fsS --max-time 10 https://api.ipify.org || true)"
  if [[ ! "$IP" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then bad "Could not detect this server's public IPv4 address; pass the domain instead."; exit 1; fi
  DOMAIN="${IP//./-}.sslip.io"
fi
DOMAIN="${DOMAIN#https://}"; DOMAIN="${DOMAIN#http://}"; DOMAIN="${DOMAIN%%/*}"
if [[ ! "$DOMAIN" =~ ^[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$ ]]; then
  bad "'$DOMAIN' is not a DNS name"; exit 1
fi
ok "Public address: https://$DOMAIN"

if [[ ! -f .env ]]; then ./scripts/setup.sh; fi

# MinIO no longer publishes public images: the object-storage image must already be on this server (or be pullable).
MINIO_IMAGE="$(env_value MAAKOM_MINIO_IMAGE quay.io/minio/minio:RELEASE.2025-09-07T16-13-09Z)"
if ! docker image inspect "$MINIO_IMAGE" >/dev/null 2>&1 && ! docker pull -q "$MINIO_IMAGE" >/dev/null 2>&1; then
  bad "Object-storage image $MINIO_IMAGE is not on this server and cannot be pulled."
  cat <<EOF
  Copy it from a computer that runs the stack (docs/evaluation/PUBLIC_DEPLOYMENT.md, step 4):
    docker save $MINIO_IMAGE | gzip > minio-image.tar.gz      (on that computer)
    scp minio-image.tar.gz <user>@<server>:                     then here:  gunzip -c ~/minio-image.tar.gz | docker load
  or set MAAKOM_MINIO_IMAGE in .env to a MinIO image you can pull. Then run this script again.
EOF
  exit 1
fi
ok "Object-storage image present: $MINIO_IMAGE"

step "Configuring .env for an internet-facing deployment"
FIRST_PUBLIC_DEPLOY=1; [[ -n "$(env_value MAAKOM_DOMAIN '')" ]] && FIRST_PUBLIC_DEPLOY=0
set_env_value MAAKOM_DOMAIN "$DOMAIN"
set_env_value MAAKOM_PUBLIC_URL "https://$DOMAIN"
set_env_value MAAKOM_FORWARD_LIMIT 2
# Demo password on the public pages: hidden on the first public deployment (send it to the evaluators separately).
# Later runs keep whatever .env says. MAAKOM_SHOW_DEMO_PASSWORD=true|false ./scripts/deploy-public.sh … sets it explicitly;
# "true" shows it and lets a click on a demo account fill it in – then anyone who opens the site can sign in.
if [[ -n "${MAAKOM_SHOW_DEMO_PASSWORD:-}" ]]; then set_env_value MAAKOM_SHOW_DEMO_PASSWORD "$MAAKOM_SHOW_DEMO_PASSWORD"
elif (( FIRST_PUBLIC_DEPLOY )); then set_env_value MAAKOM_SHOW_DEMO_PASSWORD false; fi
# Every later "docker compose …" (and the other scripts) then includes the HTTPS front.
set_env_value COMPOSE_FILE "docker-compose.yml:docker-compose.public.yml"
if [[ "$(env_value MAAKOM_SHOW_DEMO_PASSWORD true)" == "true" ]]; then PW_NOTE="demo password SHOWN and filled in on the sign-in page"; else PW_NOTE="demo password hidden on public pages"; fi
ok "MAAKOM_PUBLIC_URL=https://$DOMAIN, HTTPS front enabled, $PW_NOTE"

mkdir -p release/android   # served at https://<domain>/downloads/ (put the APK for the evaluators here)
step "Building and starting (the first build takes 10-20 minutes)"
docker compose up --build -d

step "Waiting for https://$DOMAIN (the certificate is requested on first start)"
if ! wait_http "https://$DOMAIN/health/ready" 600; then
  bad "https://$DOMAIN is not answering. Check that the DNS name points at this server and ports 80/443 are open."
  docker compose logs --tail 40 edge
  exit 1
fi
ok "https://$DOMAIN/health/ready"
./scripts/health-check.sh

cat <<EOF

Public evaluation environment: https://$DOMAIN
  Landing page   https://$DOMAIN/
  Citizen app    https://$DOMAIN/citizen/
  Portals        https://$DOMAIN/portal/
  Simulator      https://$DOMAIN/simulator
Demo password (for the evaluators, send it separately):  grep MAAKOM_DEMO_PASSWORD .env
Android app for the evaluators:  ./scripts/build-apk.sh https://$DOMAIN   (on a machine with Docker; ~10 GB image),
  then copy release/android/maakom-citizen-demo.apk into release/android/ on this server:
  https://$DOMAIN/downloads/maakom-citizen-demo.apk
Reset the demo data:  ./scripts/reset-demo.sh --yes      Stop:  ./scripts/stop.sh
EOF

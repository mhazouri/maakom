#!/usr/bin/env bash
# Prepares the MA'AKOM evaluation environment: checks prerequisites and generates local secrets in .env.
source "$(dirname "$0")/common.sh"
FORCE="${1:-}"
step "Checking prerequisites"; assert_docker
ok "Docker $(docker version --format '{{.Server.Version}}')"; ok "$(docker compose version)"
if [[ -f .env && "$FORCE" != "--force" ]]; then
  ok ".env already exists (use --force to regenerate secrets; this invalidates existing data volumes)"
else
  step "Generating local secrets in .env"
  DEMO_PASSWORD="Mk-$(random_secret 10)!9a"
  sed -e "s|^MAAKOM_DEMO_PASSWORD=.*|MAAKOM_DEMO_PASSWORD=${DEMO_PASSWORD}|" \
      -e "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(random_secret 28)|" \
      -e "s|^REDIS_PASSWORD=.*|REDIS_PASSWORD=$(random_secret 28)|" \
      -e "s|^MINIO_ROOT_PASSWORD=.*|MINIO_ROOT_PASSWORD=$(random_secret 28)|" \
      -e "s|^MAAKOM_WEBHOOK_SECRET=.*|MAAKOM_WEBHOOK_SECRET=$(random_secret 40)|" \
      -e "s|^MOCK_SERVICES_API_KEY=.*|MOCK_SERVICES_API_KEY=$(random_secret 32)|" \
      -e "s|^MAAKOM_CERT_PASSPHRASE=.*|MAAKOM_CERT_PASSPHRASE=$(random_secret 32)|" \
      -e "s|^MAAKOM_TEST_CLIENT_SECRET=.*|MAAKOM_TEST_CLIENT_SECRET=$(random_secret 32)|" \
      .env.example > .env
  chmod 600 .env
  ok ".env created. Demo password for all accounts: ${DEMO_PASSWORD}"
fi
step "Next step"; echo "  ./scripts/start.sh"

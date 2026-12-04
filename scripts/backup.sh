#!/usr/bin/env bash
# Backs up PostgreSQL and the object-storage volume into ./backups.
source "$(dirname "$0")/common.sh"
assert_docker
STAMP="$(date +%Y%m%d-%H%M%S)"; mkdir -p backups
step "Database dump"; docker compose exec -T postgres pg_dump -U maakom -d maakom --no-owner > "backups/maakom-db-$STAMP.sql" && ok "backups/maakom-db-$STAMP.sql"
step "Object storage"; docker run --rm -v maakom_miniodata:/data:ro -v "$REPO_ROOT/backups:/backup" alpine:latest tar czf "/backup/maakom-objects-$STAMP.tar.gz" -C /data . && ok "backups/maakom-objects-$STAMP.tar.gz"

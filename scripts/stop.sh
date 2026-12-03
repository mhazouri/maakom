#!/usr/bin/env bash
# Stops the MA'AKOM containers (data volumes are preserved).
source "$(dirname "$0")/common.sh"
assert_docker; step "Stopping MA'AKOM"; docker compose stop; ok "Stopped (data preserved). Start again with ./scripts/start.sh --no-build"

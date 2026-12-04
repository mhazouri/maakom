#!/usr/bin/env bash
# Resets all demonstration data (refused unless MAAKOM_DEMO_MODE=true).  Usage: ./scripts/reset-demo.sh [--yes]
source "$(dirname "$0")/common.sh"
assert_docker
[[ "$(env_value MAAKOM_DEMO_MODE true)" == "true" ]] || { bad "Demo reset is disabled outside the demonstration environment."; exit 2; }
if [[ "${1:-}" != "--yes" ]]; then
  read -r -p "This deletes all cases, messages, notifications and travel/coverage records and re-seeds the demo. Continue? (yes/no) " a
  [[ "$a" == "yes" ]] || { echo "Cancelled."; exit 0; }
fi
step "Resetting demonstration data"; docker compose run --rm migrator reset-demo && ok "Demonstration data reset."

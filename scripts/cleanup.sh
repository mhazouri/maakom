#!/usr/bin/env bash
# Removes MA'AKOM containers/networks; --volumes also removes all data; --images removes locally built images.
source "$(dirname "$0")/common.sh"
assert_docker
ARGS=(compose down --remove-orphans); VOL=0; YES=0
for a in "$@"; do case "$a" in --volumes) ARGS+=(-v); VOL=1;; --images) ARGS+=(--rmi local);; --yes) YES=1;; esac; done
if (( VOL == 1 && YES == 0 )); then read -r -p "Remove ALL MA'AKOM data volumes? (yes/no) " a; [[ "$a" == "yes" ]] || { echo "Cancelled."; exit 0; }; fi
step "docker ${ARGS[*]}"; docker "${ARGS[@]}"; ok "Cleanup complete"

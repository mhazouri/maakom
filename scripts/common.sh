#!/usr/bin/env bash
# Shared helpers for the MA'AKOM shell scripts (Linux/macOS/WSL/Git Bash).
set -euo pipefail
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*)
    # Git Bash on Windows: stop MSYS from rewriting container paths such as "-w /app" into "C:/Program Files/Git/app" –
    # for docker only (other native tools such as curl still need "/dev/null" translated) – and give Docker Desktop a
    # Windows-form path (C:/...) for bind mounts.
    docker() { MSYS_NO_PATHCONV=1 command docker "$@"; }
    REPO_ROOT="$(cd "$REPO_ROOT" && pwd -W)" ;;
esac
cd "$REPO_ROOT"
step() { printf '\033[36m==> %s\033[0m\n' "$*"; }
ok()   { printf '  \033[32m[OK]\033[0m %s\n' "$*"; }
bad()  { printf '  \033[31m[FAIL]\033[0m %s\n' "$*"; }
env_value() { # env_value NAME DEFAULT
  local v=""
  if [[ -f .env ]]; then v="$(grep -E "^\s*$1\s*=" .env | tail -1 | cut -d= -f2- | sed -e 's/^"//' -e 's/"$//' || true)"; fi
  echo "${v:-$2}"
}
set_env_value() { # set_env_value NAME VALUE – replaces NAME=… in .env (first occurrence) or appends it
  local name="$1" value="$2" tmp; tmp="$(mktemp)"
  if [[ -f .env ]] && grep -qE "^\s*$name\s*=" .env; then
    awk -v n="$name" -v v="$value" '$0 ~ "^[[:space:]]*" n "[[:space:]]*=" { if (!done) { print n "=" v; done = 1 }; next } { print }' .env > "$tmp"
  else
    { if [[ -f .env ]]; then cat .env; [[ -s .env && -n "$(tail -c1 .env)" ]] && echo; fi; printf '%s=%s\n' "$name" "$value"; } > "$tmp"
  fi
  cat "$tmp" > .env; rm -f "$tmp"
}
base_url() { local u; u="$(env_value MAAKOM_PUBLIC_URL http://localhost:8080)"; echo "${u%/}"; }
assert_docker() { docker version --format '{{.Server.Version}}' >/dev/null 2>&1 || { echo "Docker is not running."; exit 1; }; docker compose version >/dev/null; }
random_secret() { # bounded reads only (no SIGPIPE under 'set -o pipefail')
  local n="${1:-24}" s=""
  while (( ${#s} < n )); do s="$s$(head -c 96 /dev/urandom | LC_ALL=C tr -dc 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789')"; done
  printf '%s' "${s:0:$n}"
}
wait_http() { # wait_http URL TIMEOUT
  local deadline=$(( $(date +%s) + ${2:-300} ))
  while (( $(date +%s) < deadline )); do
    local code; code="$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 "$1" || true)"
    if [[ "$code" =~ ^[234] ]]; then return 0; fi
    sleep 3
  done
  return 1
}
http_code() { curl -s -o /dev/null -w '%{http_code}' --max-time 15 "$1" || echo 000; }

#!/usr/bin/env sh
# Lets this Android build reach a plain-HTTP API host, e.g. a laptop on the LAN for testing on a physical phone.
#   sh tool/allow_cleartext_host.sh http://192.168.1.20:8080   adds the host to network_security_config.xml (backup kept)
#   sh tool/allow_cleartext_host.sh --restore                  puts the checked-in file back
# HTTPS URLs and hosts that are already listed need nothing. Never ship such an exception in a production build.
set -eu
here="$(cd "$(dirname "$0")/.." && pwd)"
f="$here/android/app/src/main/res/xml/network_security_config.xml"
# The backup must live outside android/…/res: Gradle rejects any file there that is not *.xml.
bak="$here/.dart_tool/maakom/network_security_config.xml.orig"
if [ "${1:-}" = "--restore" ]; then
  if [ -f "$bak" ]; then mv "$bak" "$f"; fi
  exit 0
fi
url="${1:?usage: allow_cleartext_host.sh <api-url> | --restore}"
case "$url" in
  http://*) ;;
  *) echo "API uses HTTPS: no cleartext exception needed."; exit 0 ;;
esac
host="$(printf '%s' "$url" | sed -E 's#^http://([^/:]+).*#\1#')"
case "$host" in
  ''|*[!A-Za-z0-9.-]*) echo "Unexpected API host '$host'" >&2; exit 2 ;;
esac
if grep -q ">$host</domain>" "$f"; then exit 0; fi
mkdir -p "$(dirname "$bak")"
cp "$f" "$bak"
sed -i "s#^\( *\)<domain includeSubdomains=\"false\">127.0.0.1</domain>#&\n\1<!-- added for this build by tool/allow_cleartext_host.sh -->\n\1<domain includeSubdomains=\"false\">$host</domain>#" "$f"
grep -q ">$host</domain>" "$f" || { mv "$bak" "$f"; echo "Could not add $host to $f" >&2; exit 1; }
echo "Plain HTTP allowed to $host for this build."

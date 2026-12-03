#!/usr/bin/env sh
# Installs the launcher / PWA icons and the web manifest of a brand into the Flutter project.
#   sh tool/apply_brand.sh maakum|classic
# These assets are fixed at build time (launcher icons cannot follow a runtime switch). Everything inside the app –
# colours, logo, name – follows the API's brand at start-up (MAAKOM_BRAND → GET /api/app/branding).
set -eu
brand="${1:-maakum}"
here="$(cd "$(dirname "$0")/.." && pwd)"
src="$here/branding/$brand"
[ -d "$src" ] || { echo "Unknown brand '$brand' (expected: maakum, classic)" >&2; exit 2; }
for d in mdpi hdpi xhdpi xxhdpi xxxhdpi; do
  cp "$src/android/mipmap-$d/ic_launcher.png" "$here/android/app/src/main/res/mipmap-$d/ic_launcher.png"
done
cp "$src"/ios/AppIcon.appiconset/*.png "$here/ios/Runner/Assets.xcassets/AppIcon.appiconset/"
cp "$src/web/favicon.png" "$here/web/favicon.png"
cp "$src"/web/icons/*.png "$here/web/icons/"
cp "$src/web/manifest.json" "$here/web/manifest.json"
echo "Applied the '$brand' launcher icons, favicon and web manifest."

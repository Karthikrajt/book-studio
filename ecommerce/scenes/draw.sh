#!/usr/bin/env bash
# Draws the shop's pictures in Blender and packs them for the page. About 15 minutes on four processor cores.
set -euo pipefail
cd "$(dirname "$0")"
out="${1:-/tmp/gift-shop-scenes}"
public=../web/public
mkdir -p "$out"
python -c "from PIL import Image; Image.open('$public/pictures/kaanum-pongal.webp').convert('RGB').save('$out/cover.png')"
python things.py 1000 48 "$out/things" "$out/cover.png"
python shopfront.py 48 "$out/shop" "$out/cover.png"
python pictures.py "$out/things" "$out/shop" $public

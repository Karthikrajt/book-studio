#!/usr/bin/env bash
# Draws the three doors and the cut-out pictures, and packs them for the page. The doors go on where they stopped.
set -euo pipefail
cd "$(dirname "$0")"
out="${1:-/tmp/gift-shop-scenes}"
public=../web/public
mkdir -p "$out"
python -c "from PIL import Image; Image.open('$public/pictures/kaanum-pongal.webp').convert('RGB').save('$out/cover.png')"
python things.py 640 40 "$out/things" "$out/cover.png"
python pictures.py "$out/things" $public
# One picture for every step, and two while a door swings (the same list is in web/src/walk.js).
times=$(python -c "print(','.join(str(t / 2) for t in range(261) if t % 2 == 0 or any(s <= t / 2 < s + 12 for s in (28, 60, 92))))")
python doors.py 540 960 14 "$times" "$out/phone" "$out/cover.png"
python doors.py 1120 630 12 "$times" "$out/wide" "$out/cover.png"
python pack.py "$out/phone" $public/doors/phone 62
python pack.py "$out/wide" $public/doors/wide 64
python flow.py $public/doors/phone
python flow.py $public/doors/wide

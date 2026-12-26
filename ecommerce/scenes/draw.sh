#!/usr/bin/env bash
# Draws the walk and the sample product pictures, and packs them for the page. It goes on where it stopped.
set -euo pipefail
cd "$(dirname "$0")"
out="${1:-/tmp/gift-shop-scenes}"
public=../web/public
mkdir -p "$out"
python -c "from PIL import Image; Image.open('$public/pictures/kaanum-pongal.webp').convert('RGB').save('$out/cover.png')"
cover="$out/cover.png"
# The gift opens fast, so from picture 3 on it is drawn at three times the pictures.
gift=$(python -c "print(','.join(['1','2'] + [f'{3 + k / 3:.4f}' for k in range(109)]))")
python walk.py 1 480 854 24 "$gift" "$out/phone1" "$cover"
python walk.py 2 480 854 14 0:111:0.8 "$out/phone2" "$cover"
python walk.py 1 1120 630 20 "$gift" "$out/wide1" "$cover"
python walk.py 2 1120 630 12 0:111:1 "$out/wide2" "$cover"
python pack.py "$out/phone1" "$out/phone2" $public/walk/phone 52
python pack.py "$out/wide1" "$out/wide2" $public/walk/wide 62
python flow.py $public/walk/phone
python flow.py $public/walk/wide
for what in potli book teddy; do
  python product.py $what 720 48 "$out/$what.jpg" "$cover"
  python -c "from PIL import Image; Image.open('$out/$what.jpg').save('$public/pictures/$what.webp', quality=78)"
done

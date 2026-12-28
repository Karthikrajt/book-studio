#!/usr/bin/env bash
# Draws the shop's pictures in Blender and packs them for the page. About 15 minutes on four processor cores.
set -euo pipefail
cd "$(dirname "$0")"
# First: the folder of the owner's pictures (gift-shop in the project files). Second: a folder for the drawings.
owner="${1:?folder with blue-door/ and source/cover.png}"
out="${2:-/tmp/gift-shop-scenes}"
public=../web/public
mkdir -p "$out"
cp "$owner/source/cover.png" "$out/cover.png"
python hero.py "$owner/blue-door" $public
python things.py 1000 48 "$out/things" "$out/cover.png"
python cards.py 40 "$out/shop" "$out/cover.png"
python party.py 40 "$out/shop"
python promo.py 56 "$out/shop"
python pictures.py "$out/things" "$out/shop" $public
python new_year.py 56 "$out/new-year"
python new_year_people.py "$out/new-year" $public

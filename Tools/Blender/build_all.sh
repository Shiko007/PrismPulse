#!/bin/bash
# Builds every model, the contact sheets, the icon and the hero picture.
#   build_all.sh            everything
#   build_all.sh models     models only (a few seconds)
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"
blender="${BLENDER:-/opt/homebrew/bin/blender}"
run() { "$blender" -b --factory-startup --python-exit-code 1 --python "$here/$1" -- "${@:2}"; }

run build_models.py | grep -E "^MODEL|PROBLEM"
[ "${1:-}" = models ] && exit 0

tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
mkdir -p "$root/docs/art"
for sheet in pieces mounts scene monuments_a monuments_b; do
  run preview.py "$sheet" "$tmp/$sheet.png" > /dev/null
  python3 "$here/sheet.py" "$tmp/$sheet.png" "$root/docs/art/$sheet.jpg" 0.3334 "$tmp/${sheet}_small.png"
done
cp "$tmp/pieces_small.png" "$root/docs/art/pieces_60px.png"
mkdir -p "$root/Assets/_Game/Art/Icon" "$root/Assets/_Game/Art/Hero"
run icon.py "$tmp/icon.png" > /dev/null
python3 "$here/icon_finish.py" "$tmp/icon.png" "$root/Assets/_Game/Art/Icon/AppIcon.png" "$root/Assets/_Game/Art/Hero/Hero.png"

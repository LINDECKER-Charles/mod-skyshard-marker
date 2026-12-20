#!/usr/bin/env bash
# Rasterize the SVG diagrams of docs/images/ to PNG with headless Edge (falls back to Chrome).
# banner.png and nexus-cover.png are not SVG renders: they come from compose.py.
# Usage: rasterize.sh [name...]   (default: every image; e.g. rasterize.sh how-it-works)
set -euo pipefail
cd "$(dirname "$0")/../.."

declare -A SIZES=(
  [skyshards-map]=1600x1200
  [how-it-works]=1600x900
  [pipeline]=1600x500
)

BROWSER="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
[ -x "$BROWSER" ] || BROWSER="/c/Program Files/Google/Chrome/Application/chrome.exe"
[ -x "$BROWSER" ] || { echo "Neither Edge nor Chrome found." >&2; exit 1; }

DIR="$(pwd -W)"
names=("$@")
[ ${#names[@]} -gt 0 ] || names=(skyshards-map how-it-works pipeline)
for n in "${names[@]}"; do
  s="${SIZES[$n]:-}"
  [ -n "$s" ] || { echo "Unknown image: $n (known: ${!SIZES[*]})" >&2; exit 1; }
  "$BROWSER" --headless=new --disable-gpu --hide-scrollbars --default-background-color=00000000 \
    --window-size="${s%x*},${s#*x}" --screenshot="$DIR/docs/images/$n.png" "file:///${DIR}/docs/images/$n.svg"
done

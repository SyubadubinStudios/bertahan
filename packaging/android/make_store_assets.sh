#!/usr/bin/env bash
# Renders the Google Play store graphics with the desktop build's screenshot mode
# (touch controls on, 3D supersampled to 1920x1080) and composes the feature graphic.
#
#   dotnet build src/Bertahan/Bertahan.csproj
#   packaging/android/make_store_assets.sh
#
# Output: packaging/android/playstore/screenshots/*.png and feature-graphic.png
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/packaging/android/playstore"
EXE="$ROOT/src/Bertahan/bin/Debug/net10.0/Bertahan.exe"
[[ -x "$EXE" ]] || EXE="$ROOT/src/Bertahan/bin/Debug/net10.0/Bertahan"
TMP="$(mktemp -d)"
export BERTAHAN_SETTINGS="$TMP/settings.json" BERTAHAN_TOUCH=1
mkdir -p "$OUT/screenshots"

shot() { # name, args...
    local name="$1"; shift
    "$EXE" --shot "$OUT/screenshots/$name.png" --render-scale 1.5 "$@"
    rm -f "$OUT/screenshots/$name.png.txt"
    echo "  $name"
}

echo "== screenshot"
shot 01-gelombang   --scene level --level 1 --autoplay --warp 9 --wave 2
shot 02-bos         --scene level --level 4 --autoplay --wave 4 --warp 14 --char ibu
shot 03-kutukan     --scene level --level 9 --autoplay --warp 12 --wave 2 --char kakak
shot 04-sawah       --scene level --level 2 --autoplay --warp 16 --wave 3 --char ade
shot 05-keluarga    --scene chars
shot 06-peta        --scene map --level 6
shot 07-judul       --scene title --warp 8
shot 08-zona        --scene level --level 7 --autoplay --warp 12 --wave 3 --char kake

echo "== feature graphic"
BERTAHAN_TOUCH=0 "$EXE" --shot "$TMP/fg.png" --scene village --warp 6 --render-scale 1.5
python "$ROOT/packaging/android/make_feature_graphic.py" "$TMP/fg.png" "$OUT/feature-graphic.png"
rm -rf "${TMP:?}"

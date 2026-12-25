#!/bin/bash
# Build and package CamDisplay for release.
#   ./release.sh            check + package the current version
#   ./release.sh <ver>      also stamp <ver> into AssemblyInfo, MelonInfo and Info.json
# Produces CamDisplay.zip (MelonLoader) and CamDisplayUmm.zip (UMM).
# CAMDISPLAY_ADDON=1 also builds CamDisplayAddon.qaddon (Quartz). Off until a published Quartz has addon overlays:
# v3.0.8-alpha-14 does not. It compiles against ../Quartz/Quartz/sdk; QUARTZ_SDK=<an sdk folder> picks another.
# Ships the latest PUBLISHED PrismLib (lib/update-prismlib.sh): release PrismLib first. For a
# packaging check against the local PrismLib build, run with CAMDISPLAY_LOCAL_PRISMLIB=1.
# The bridge check runs from the PrismLib checkout beside this one; PRISMLIB=<dir> picks another.
set -euo pipefail
cd "$(dirname "$0")"
G=${ADOFAI_ROOT:-"$HOME/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice"}
VER=${1:-}

[ "${CAMDISPLAY_LOCAL_PRISMLIB:-0}" = 1 ] || lib/update-prismlib.sh
# Checked before anything is bumped: both zips ship Facet beside PrismLib.UI, and the feed may not carry it yet.
[ -f lib/Facet.0.2.dll ] || { echo "lib/Facet.0.2.dll is missing: the PrismLib feed has no Facet yet (on a dev machine PrismLib's ./dev.sh puts one here). Nothing was bumped." >&2; exit 1; }

if [ -n "$VER" ]; then
    NUM=$(sed -E 's/^([0-9]+(\.[0-9]+)*).*/\1/' <<<"$VER")
    while [ "$(tr -cd . <<<"$NUM" | wc -c | tr -d ' ')" -lt 3 ]; do NUM="$NUM.0"; done
    sed -i '' -E "s/Assembly(File)?Version\(\"[^\"]*\"\)/Assembly\1Version(\"$NUM\")/" CamDisplay/Properties/AssemblyInfo.cs
    sed -i '' -E "s/(MelonInfo\(typeof\(CamDisplay.LoaderMl\), \"CamDisplay\", )\"[^\"]*\"/\1\"$VER\"/" CamDisplay/LoaderMl.cs
    jq --arg v "$VER" '.Version = $v' Info.json > Info.json.tmp && mv Info.json.tmp Info.json
    echo "stamped $VER"
fi

bash native/launch/build.sh
bash native/launch/test.sh
bash tools/test.sh
bash tools/test-mac-camera-patch.sh

for T in ML UMM; do
    dotnet build CamDisplay/CamDisplay.csproj -c Release -v quiet -p:LoaderTarget=$T -p:GameRoot="$G"
done
ML=CamDisplay/bin/Release/CamDisplay.dll
UMM=CamDisplay/bin/umm/Release/CamDisplayUmm.dll
for d in "$ML" "$UMM"; do
    if strings "$d" | grep -q 'SELFTEST'; then echo "ERROR: $d contains the DEBUG self-test" >&2; exit 1; fi
done

rm -rf build/stage CamDisplay.zip CamDisplayUmm.zip CamDisplayAddon.qaddon
if [ "${CAMDISPLAY_ADDON:-0}" = 1 ]; then
    dotnet build Addon/CamDisplayAddon.csproj -c Release -v quiet -p:QuartzSdk="${QUARTZ_SDK:-$PWD/../Quartz/Quartz/sdk}" -p:GamePath="$G"
    cp Addon/bin/Release/CamDisplayAddon.qaddon .
fi
mkdir -p build/stage/ml/Mods build/stage/ml/UserLibs build/stage/ml/UserData/CamDisplay build/stage/umm/CamDisplay
cp "$ML" build/stage/ml/Mods/CamDisplay.dll
cp lib/PrismLib.UI.dll lib/Facet.0.2.dll build/stage/ml/UserLibs/
cp lib/PrismLib.dll build/stage/ml/UserData/CamDisplay/PrismLib.bundle   # never a .dll (PrismLib/CLAUDE.md)
cp "$UMM" Info.json lib/PrismLib.UI.dll lib/Facet.0.2.dll build/stage/umm/CamDisplay/
cp lib/PrismLib.dll build/stage/umm/CamDisplay/PrismLib.bundle
# On the staged folder, where PrismLib.UI.dll sits beside the mod as it ships: dotnet build leaves it out of bin/.
"${PRISMLIB:-../PrismLib}"/tools/check-bridge.sh "$PWD/build/stage/umm/CamDisplay/CamDisplayUmm.dll" CamDisplay.PrismBridge Init Tick TickAnim OpenLayoutEditor Shutdown CamTarget ToggleSettings RefreshSettings
# Celestine Client sets the camera up with these before the game first runs.
for d in build/stage/ml/UserData/CamDisplay build/stage/umm/CamDisplay; do
    cp native/launch/CamDisplayLaunch tools/mac-camera-patch.sh "$d/"
done
(cd build/stage/ml && zip -qr ../../../CamDisplay.zip .)
(cd build/stage/umm && zip -qr ../../../CamDisplayUmm.zip .)
echo "built CamDisplay.zip and CamDisplayUmm.zip ($(jq -r .Version Info.json))"
[ ! -f CamDisplayAddon.qaddon ] || echo "built CamDisplayAddon.qaddon"

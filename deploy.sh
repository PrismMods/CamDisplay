#!/bin/bash
# Build (Debug) and install CamDisplay into the local game for testing.
#   ./deploy.sh [ML|UMM]   default: ML when MelonLoader is installed, else UMM
# Never leaves both installed: the other loader's copy is removed.
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p build
G=${ADOFAI_ROOT:-"$HOME/Library/Application Support/Steam/steamapps/common/A Dance of Fire and Ice"}
T=${1:-}
[ -z "$T" ] && { [ -f "$G/MelonLoader/net35/MelonLoader.dll" ] && T=ML || T=UMM; }
[ -f lib/PrismLib.dll ] && [ -f lib/PrismLib.UI.dll ] && [ -f lib/Facet.0.2.dll ] || lib/update-prismlib.sh
[ -f lib/Facet.0.2.dll ] || { echo "lib/Facet.0.2.dll is missing. On a dev machine PrismLib's ./dev.sh puts it here (its tools/update-facet.sh refreshes only PrismLib's lib/); otherwise it comes with the next PrismLib release, through lib/update-prismlib.sh." >&2; exit 1; }
[ -f native/launch/CamDisplayLaunch ] || native/launch/build.sh   # embedded into the mod
# Quiet on success; on failure, show the compiler errors instead of exiting silently.
dotnet build CamDisplay/CamDisplay.csproj -c Debug -p:LoaderTarget="$T" -p:GameRoot="$G" > build/deploy-build.log 2>&1 \
    || { grep -E ': error ' build/deploy-build.log >&2; echo "build failed; nothing deployed" >&2; exit 1; }

if [ "$T" = ML ]; then
    rm -rf "$G/UMMMods/CamDisplay"
    mkdir -p "$G/Mods" "$G/UserLibs" "$G/UserData/CamDisplay"
    cp CamDisplay/bin/Debug/CamDisplay.dll "$G/Mods/CamDisplay.dll"
    cp lib/PrismLib.UI.dll lib/Facet.0.2.dll "$G/UserLibs/"
    cp lib/PrismLib.dll "$G/UserData/CamDisplay/PrismLib.bundle"   # never a .dll: see PrismLib/CLAUDE.md
    cmp -s CamDisplay/bin/Debug/CamDisplay.dll "$G/Mods/CamDisplay.dll"
    echo "Deployed ML build to $G/Mods/CamDisplay.dll"
else
    rm -f "$G/Mods/CamDisplay.dll"
    # MelonLoader's UMM support reads UMMMods/, native UMM and Celestine read Mods/. The one that holds mods wins.
    if ls "$G"/UMMMods/*/Info.json > /dev/null 2>&1; then D="$G/UMMMods/CamDisplay"; else D="$G/Mods/CamDisplay"; fi
    mkdir -p "$D"
    cp CamDisplay/bin/umm/Debug/CamDisplayUmm.dll Info.json lib/PrismLib.UI.dll lib/Facet.0.2.dll "$D/"
    cp lib/PrismLib.dll "$D/PrismLib.bundle"
    cp native/launch/CamDisplayLaunch tools/mac-camera-patch.sh "$D/"   # as release.sh: Celestine Client sets the camera up with these
    cmp -s CamDisplay/bin/umm/Debug/CamDisplayUmm.dll "$D/CamDisplayUmm.dll"
    echo "Deployed UMM build to $D"
fi

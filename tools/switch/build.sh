#!/bin/bash
# Builds the single-file Nintendo Switch .nro from this repository, with open-source tools only.
# Needs: docker, git, python3, tar, and network access for the two pinned repositories and the two images.
# Set SWITCH_QA=1 to build the QA .nro (all maps open, Debug and Ajustes) instead of the release one.
# Set BUILD_DIAGNOSTIC=1 to also build out/diag/monstro-de-dados-2-diag.nro.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
WORK="${SWITCH_BUILD_DIR:-$HOME/switch-build}"
JOBS="${JOBS:-3}"
BUILD_DIAGNOSTIC="${BUILD_DIAGNOSTIC:-0}"
SWITCH_QA="${SWITCH_QA:-0}"
if [ "$SWITCH_QA" = "1" ]; then
    PUB_NAME="pub-qa"
    OUT_NAME="qa"
    PROFILE="game-qa.nroforge.json"
    PUBLISH_QA="-p:SwitchQa=true"
    NRO_NAME="monstro-de-dados-2-qa.nro"
    NROFORGE_LOG="nroforge-qa.log"
else
    PUB_NAME="pub"
    OUT_NAME="nro"
    PROFILE="game.nroforge.json"
    PUBLISH_QA=""
    NRO_NAME="monstro-de-dados-2.nro"
    NROFORGE_LOG="nroforge.log"
fi
VERSION_MODE="release"
[ "$SWITCH_QA" = "1" ] && VERSION_MODE="qa"
BUILD_VERSION="$("$ROOT/tools/version.sh" "$VERSION_MODE")"
BUILD_NUMBER="${BUILD_VERSION#v}"
BUILD_NUMBER="${BUILD_NUMBER%%-*}"
NACP_VERSION="${BUILD_VERSION#v}"
if [ "${#NACP_VERSION}" -gt 15 ]; then
    echo "NACP version too long (max 15): $NACP_VERSION" >&2
    exit 1
fi
IMAGE=switch-nro-builder
RAYLIB_SHA=9978e718cc92c4cf2548c3c20cb5ebb62a7e9b5e
NROFORGE_SHA=e41f2e68b212737da81ddc97fe5c7b881bb125e8
mkdir -p "$WORK/repos" "$WORK/logs" "$WORK/out"

clone_at() {
    local dir=$1 url=$2 sha=$3
    if [ ! -d "$dir/.git" ]; then
        mkdir -p "$dir"
        git -C "$dir" init -q
        git -C "$dir" remote add origin "$url"
    fi
    git -C "$dir" fetch -q --depth 1 origin "$sha"
    git -C "$dir" checkout -q --force FETCH_HEAD
    git -C "$dir" clean -qfdx
}

echo "== image"
docker build -t "$IMAGE" "$ROOT/tools/switch" > "$WORK/logs/image.log" 2>&1
# Build outputs are owned by root inside the container; remove them there too.
docker run --rm -v "$WORK:/work" "$IMAGE" bash -lc 'rm -rf /work/source /work/pub /work/pub-qa /work/pub-diag /work/out/nro /work/out/qa /work/out/diag /work/repos'
echo "== raylib-nx ($RAYLIB_SHA)"
clone_at "$WORK/repos/raylib-nx" https://github.com/luizpestana/raylib-nx.git "$RAYLIB_SHA"
git -C "$WORK/repos/raylib-nx" apply "$ROOT/tools/switch/patches/raylib-nx.patch"
docker run --rm -v "$WORK:/work" -w /work/repos/raylib-nx/src "$IMAGE" \
    bash -lc 'export DEVKITPRO=/opt/devkitpro; export PATH=$DEVKITPRO/devkitA64/bin:$DEVKITPRO/tools/bin:$PATH; make TARGET_PLATFORM=PLATFORM_NX -j$(nproc)' \
    > "$WORK/logs/raylib.log" 2>&1

echo "== NroForge ($NROFORGE_SHA)"
clone_at "$WORK/repos/NroForge" https://github.com/BennettNotFound/NroForge.git "$NROFORGE_SHA"
git -C "$WORK/repos/NroForge" apply "$ROOT/tools/switch/patches/nroforge.patch"

echo "== publish managed .NET 9 ($BUILD_VERSION)"
mkdir -p "$WORK/source" "$WORK/$PUB_NAME"
(tar -C "$ROOT" --exclude=.git --exclude=bin --exclude=obj --exclude=global.json --exclude=artifacts --exclude=save.json -cf - .) | tar -C "$WORK/source" -xf -
python3 - "$WORK/source/tools/switch" "$NACP_VERSION" <<'PY'
import json, sys
from pathlib import Path
folder, version = Path(sys.argv[1]), sys.argv[2]
for path in folder.glob('*.nroforge.json'):
    profile = json.loads(path.read_text())
    profile['version'] = version
    path.write_text(json.dumps(profile, indent=2) + '\n')
PY
cat > "$WORK/source/src/Game.Switch/BuildVersion.cs" <<EOF
namespace Game.Switch;

internal static class BuildVersion
{
    public const string Value = "$BUILD_VERSION";
}
EOF
docker run --rm -v "$WORK:/work" "$IMAGE" \
    dotnet publish /work/source/src/Game.Switch/Game.Switch.csproj -c Release -o /work/$PUB_NAME \
    --no-self-contained -p:SatelliteResourceLanguages=en -p:SwitchBuild=true $PUBLISH_QA \
    -p:Version=$BUILD_NUMBER -p:InformationalVersion=$BUILD_VERSION -p:IncludeSourceRevisionInInformationalVersion=false > "$WORK/logs/publish.log" 2>&1

echo "== imports and symbols"
docker run --rm -v "$WORK:/work" "$IMAGE" \
    bash -lc "cd /work && dotnet run --project source/tools/switch/RaylibImports -c Release -- /work/$PUB_NAME/Raylib-cs.dll" \
    > "$WORK/raylib-cs-imports.txt" 2> "$WORK/logs/imports.log"
docker run --rm -v "$WORK:/work" "$IMAGE" \
    bash -lc 'export PATH=/opt/devkitpro/devkitA64/bin:/opt/devkitpro/tools/bin:$PATH; aarch64-none-elf-nm -g --defined-only /work/repos/raylib-nx/src/libraylib.a' \
    > "$WORK/libraylib-nm.txt"
python3 "$ROOT/tools/switch/generate_raylib_shim.py" --imports "$WORK/raylib-cs-imports.txt" --nm "$WORK/libraylib-nm.txt" \
    --out "$WORK/repos/NroForge/runner/shared/dl_shim_raylib.c"

echo "== NroForge build (see $WORK/logs/$NROFORGE_LOG)"
docker run --rm -v "$WORK:/work" -w /work/repos/NroForge "$IMAGE" \
    bash -lc "python3 nroforge.py verify-sdk --sdk-cache /work/nroforge-sdk-cache"
docker run --rm -v "$WORK:/work" -w /work/repos/NroForge "$IMAGE" \
    bash -lc "python3 nroforge.py build --managed /work/$PUB_NAME --profile /work/source/tools/switch/$PROFILE --output /work/out/$OUT_NAME --sdk-cache /work/nroforge-sdk-cache --link --jobs $JOBS --raylib-nx /work/repos/raylib-nx --game-root /work/source" \
    2>&1 | tee "$WORK/logs/$NROFORGE_LOG"
echo "NRO: $WORK/out/$OUT_NAME/$NRO_NAME"

if [ "$BUILD_DIAGNOSTIC" = 1 ]; then
    echo "== diagnostic NRO"
    mkdir -p "$WORK/pub-diag"
    docker run --rm -v "$WORK:/work" "$IMAGE" \
        dotnet publish /work/source/tools/switch/Diagnostic/Diagnostic.csproj -c Release -o /work/pub-diag \
        --no-self-contained -p:SatelliteResourceLanguages=en -p:SwitchBuild=true > "$WORK/logs/publish-diag.log" 2>&1
    docker run --rm -v "$WORK:/work" -w /work/repos/NroForge "$IMAGE" \
        bash -lc "python3 nroforge.py build --managed /work/pub-diag --profile /work/source/tools/switch/diagnostic.nroforge.json --output /work/out/diag --sdk-cache /work/nroforge-sdk-cache --link --jobs $JOBS --raylib-nx /work/repos/raylib-nx" \
        2>&1 | tee "$WORK/logs/nroforge-diag.log"
    echo "DIAG: $WORK/out/diag/monstro-de-dados-2-diag.nro"
fi

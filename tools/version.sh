#!/bin/bash
# Prints the version of this source, matching tools/publish-pages.sh:
# vX.Y.Z for a release, or vX.Y.Z-qa when "qa" is passed.
set -euo pipefail
repo=$(cd "$(dirname "$0")/.." && pwd)
mode=${1:-release}
if [ -n "${BUILD_VERSION:-}" ]; then
    printf '%s\n' "$BUILD_VERSION"
    exit 0
fi
series=$(tr -d '[:space:]' < "$repo/VERSION")
[[ $series =~ ^[0-9]+\.[0-9]+$ ]] || { echo "VERSION must hold X.Y" >&2; exit 1; }
source=$(git -C "$repo" ls-tree HEAD src assets content VERSION global.json Directory.Build.props Directory.Packages.props | sha256sum | cut -c1-16)
list=""
for ref in origin/gh-pages gh-pages; do
    if git -C "$repo" rev-parse --verify -q "$ref" >/dev/null 2>&1; then
        path=$(git -C "$repo" ls-tree -r --name-only "$ref" | grep '/versions.txt$' | head -1 || true)
        if [ -n "$path" ]; then
            list=$(git -C "$repo" show "$ref:$path")
            break
        fi
    fi
done
version=$(printf '%s\n' "$list" | awk -v s="$source" '$1 == s { print $2; exit }')
if [ -z "$version" ]; then
    z=$(printf '%s\n' "$list" | awk -v p="v$series." 'index($2, p) == 1 { n = substr($2, length(p) + 1) + 0; if (n > z) z = n } END { print z + 0 }')
    version="v$series.$((z + 1))"
fi
if [ "$mode" = qa ]; then
    printf '%s-qa\n' "$version"
else
    printf '%s\n' "$version"
fi

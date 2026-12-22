#!/bin/bash
# Copies the Release web build into a checkout of the gh-pages branch and pushes it.
# Usage: tools/publish-pages.sh <folder with gh-pages checked out>
# The game keeps the folder it already has there, so its address never changes, and stays out of search engines.
set -euo pipefail
site=$1
app="$(dirname "$0")/../src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle"
page=$(find "$site" -mindepth 2 -maxdepth 2 -name index.html -not -path '*/.git/*')
[ "$(printf '%s\n' "$page" | grep -c .)" = 1 ] || { echo "expected exactly one game folder in $site"; exit 1; }
folder=$(dirname "$page")
rm -rf "$folder"
mkdir "$folder"
cp -r "$app"/{index.html,main.js,net.js,content,framework} "$folder/"
sed -i 's|<meta name="claude:search".*|<meta name="robots" content="noindex, nofollow, noarchive, nosnippet, noimageindex">\n<meta name="googlebot" content="noindex, nofollow, noarchive">\n<meta name="referrer" content="no-referrer">|' "$folder/index.html"
grep -q 'name="robots" content="noindex' "$folder/index.html" || { echo "the page would be indexed"; exit 1; }
cd "$site"
git add -A
git diff --cached --quiet && { echo "nothing changed"; exit 0; }
git -c user.name="github-actions[bot]" -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
  commit -qm "Update the game to ${GITHUB_SHA:-a local build}"
git push origin HEAD:gh-pages

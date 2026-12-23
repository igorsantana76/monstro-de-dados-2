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
# Browsers keep files for 10 minutes without asking again. Each build therefore gets a folder of its own, named after
# its contents, and only index.html changes: a browser never mixes two builds. The last builds stay for pages still open.
build="build-$(cd "$app" && find main.js clock.js sound.js net.js relay.js content framework -type f | LC_ALL=C sort | xargs sha256sum | sha256sum | cut -c1-12)"
old=$(sed -n 's|.*src="\./\(build-[0-9a-f]*\)/main.js".*|\1|p' "$folder/index.html")
# The first layout had one build next to index.html. It goes away once no browser can still have a page that uses it.
[ -z "$old" ] || rm -rf "$folder"/{main.js,clock.js,sound.js,net.js,relay.js,content,framework}
if [ ! -d "$folder/$build" ]; then
  mkdir "$folder/$build"
  cp -r "$app"/{main.js,clock.js,sound.js,net.js,relay.js,content,framework} "$folder/$build/"
fi
# builds.txt lists them, oldest first.
touch "$folder/builds.txt"
{ grep -vx "$build" "$folder/builds.txt" || true; echo "$build"; } | tail -n 10 > "$folder/builds.new"
mv "$folder/builds.new" "$folder/builds.txt"
for kept in "$folder"/build-*/; do grep -qx "$(basename "$kept")" "$folder/builds.txt" || rm -rf "$kept"; done
sed "s|src=\"\./main.js\"|src=\"./$build/main.js\"|" "$app/index.html" > "$folder/index.html"
grep -q "$build/main.js" "$folder/index.html" || { echo "index.html does not start the build"; exit 1; }
sed -i 's|<meta name="claude:search".*|<meta name="robots" content="noindex, nofollow, noarchive, nosnippet, noimageindex">\n<meta name="googlebot" content="noindex, nofollow, noarchive">\n<meta name="referrer" content="no-referrer">|' "$folder/index.html"
grep -q 'name="robots" content="noindex' "$folder/index.html" || { echo "the page would be indexed"; exit 1; }
cd "$site"
git add -A
git diff --cached --quiet && { echo "nothing changed"; exit 0; }
git -c user.name="github-actions[bot]" -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
  commit -qm "Update the game to ${GITHUB_SHA:-a local build}"
git push origin HEAD:gh-pages

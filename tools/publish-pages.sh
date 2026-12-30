#!/bin/bash
# Publishes the game in a checkout of the gh-pages branch and pushes it.
# Usage: tools/publish-pages.sh <folder with gh-pages checked out> main|qa|release
#   main, qa   publishes the Release web build at the address of that branch
#   release    publishes at the address of main the build that qa already has of this same source; does nothing when there is none
# Each game keeps the folder it already has there, so its address never changes, and stays out of search engines.
set -euo pipefail
repo=$(cd "$(dirname "$0")/.." && pwd)
site=$(cd "$1" && pwd)
mode=$2
app="$repo/src/Game.Web/bin/Release/net10.0/browser-wasm/AppBundle"
parts=(main.js clock.js sound.js net.js relay.js content framework)
# What the build is made of: the documents, tests and tools may change without a new one.
source=$(git -C "$repo" ls-tree HEAD src assets content VERSION global.json Directory.Build.props Directory.Packages.props | sha256sum | cut -c1-16)

fail() { echo "$1" >&2; exit 1; }

# The folder of a branch: qa's starts with "qa-", main's is the other one.
folder_of() {
  local found
  if [ "$1" = qa ]; then found=$(find "$site" -mindepth 1 -maxdepth 1 -type d -name 'qa-*')
  else found=$(find "$site" -mindepth 1 -maxdepth 1 -type d -not -name 'qa-*' -not -name .git); fi
  if [ -z "$found" ] && [ "$1" = qa ]; then found="$site/qa-$(openssl rand -hex 12)"; mkdir "$found"; fi
  [ "$(printf '%s\n' "$found" | grep -c .)" = 1 ] || fail "expected exactly one folder for $1 in $site"
  echo "$found"
}

# Puts a build at the end of builds.txt, oldest first, and deletes those that no longer fit. The whole site may have 1 GB.
keep_last() {
  local folder=$1 build=$2 count=$3 kept
  touch "$folder/builds.txt"
  { grep -vx "$build" "$folder/builds.txt" || true; echo "$build"; } | tail -n "$count" > "$folder/builds.new"
  mv "$folder/builds.new" "$folder/builds.txt"
  for kept in "$folder"/build-*/; do grep -qx "$(basename "$kept")" "$folder/builds.txt" || rm -rf "$kept"; done
}

# The version of this source: vX.Y.Z (with -<commit5> added when stamped). X.Y is written by hand in VERSION; Z is one more for each new source that reaches qa.
# qa's folder keeps the list ("source version commit"), so a release takes the very number that was tested.
version_of() {
  local list series
  list="$(folder_of qa)/versions.txt"
  series=$(tr -d '[:space:]' < "$repo/VERSION")
  [[ $series =~ ^[0-9]+\.[0-9]+$ ]] || fail "VERSION must hold X.Y"
  touch "$list"
  if ! grep -q "^$source " "$list"; then
    [ "$1" = qa ] || return 0
    echo "$source v$series.$(awk -v p="v$series." -v z="$([ "$series" = 0.0 ] && echo 1 || echo 0)" 'index($2, p) == 1 { n = substr($2, length(p) + 1) + 1; if (n > z) z = n } END { print z + 0 }' "$list") $(git -C "$repo" rev-parse --short=5 HEAD)" >> "$list"
  fi
  awk -v s="$source" '$1 == s { print $2; exit }' "$list"
}

commit_of() {
  local list
  list="$(folder_of qa)/versions.txt"
  touch "$list"
  awk -v s="$source" '$1 == s { print substr($3, 1, 5); exit }' "$list"
}

# Writes the version on a page, which shows it at its bottom edge.
stamp() {
  [ -z "$2" ] || sed -i "s|<body>|<body data-version=\"$2\">|" "$1"
}

publish() {
  local branch=$1 folder build old version commit
  folder=$(folder_of "$branch")
  version=$(version_of "$branch")
  commit=$(commit_of)
  [ -n "$commit" ] || fail "no commit recorded for this source"
  # Browsers keep files for 10 minutes without asking again. Each build therefore gets a folder of its own, named after
  # its contents, and only index.html changes: a browser never mixes two builds. The last builds stay for pages still open.
  build="build-$(cd "$app" && find "${parts[@]}" -type f | LC_ALL=C sort | xargs sha256sum | sha256sum | cut -c1-12)"
  if [ -f "$folder/index.html" ]; then
    old=$(sed -n 's|.*src="\./\(build-[0-9a-f]*\)/main.js".*|\1|p' "$folder/index.html")
    # The first layout had one build next to index.html. It goes away once no browser can still have a page that uses it.
    [ -z "$old" ] || (cd "$folder" && rm -rf "${parts[@]}")
  fi
  if [ ! -d "$folder/$build" ]; then
    mkdir "$folder/$build"
    (cd "$app" && cp -r "${parts[@]}" "$folder/$build/")
  fi
  keep_last "$folder" "$build" "$([ "$branch" = main ] && echo 10 || echo 4)"
  sed "s|src=\"\./main.js\"|src=\"./$build/main.js\"|" "$app/index.html" > "$folder/index.html"
  grep -q "$build/main.js" "$folder/index.html" || fail "index.html does not start the build"
  sed -i 's|<meta name="claude:search".*|<meta name="robots" content="noindex, nofollow, noarchive, nosnippet, noimageindex">\n<meta name="googlebot" content="noindex, nofollow, noarchive">\n<meta name="referrer" content="no-referrer">|' "$folder/index.html"
  grep -q 'name="robots" content="noindex' "$folder/index.html" || fail "the page would be indexed"
  if [ "$branch" = qa ]; then
    # The page as it goes to main, kept inside the build under the name of its source: a release looks for it there.
    cp "$folder/index.html" "$folder/$build/release-$source.html"
    stamp "$folder/$build/release-$source.html" "$version-$commit"
    # Only the page differs between the two addresses: the game reads from it where it is.
    sed -i "s|<body>|<body data-channel=\"qa\">|; s|<title>|<title>QA - |" "$folder/index.html"
    sed -i "s|data-channel=\"qa\"|data-channel=\"qa\" data-version=\"$version-qa-$commit\"|" "$folder/index.html"
    grep -q 'data-channel="qa"' "$folder/index.html" || fail "the page would not know it is qa"
    printf '{"version":"v%s-qa-%s"}\n' "$version" "$commit" > "$folder/version.json"
  else
    stamp "$folder/index.html" "$version-$commit"
    printf '{"version":"v%s-%s"}\n' "$version" "$commit" > "$folder/version.json"
  fi
}

release() {
  local page=$1 folder build
  build=$(basename "$(dirname "$page")")
  folder=$(folder_of main)
  if [ ! -d "$folder/$build" ]; then
    cp -r "$(dirname "$page")" "$folder/$build"
    rm "$folder/$build"/release-*.html
  fi
  cp "$page" "$folder/index.html"
  sed -n 's|.*data-version="\([^"]*\)".*|{"version":"\1"}|p' "$folder/index.html" > "$folder/version.json"
  keep_last "$folder" "$build" 10
}

case $mode in main|qa|release) ;; *) fail "unknown mode: $mode" ;; esac
# The other branch may publish at the same time, so always start from what is there now, and again if the push loses the race.
for _ in 1 2 3 4 5; do
  git -C "$site" fetch -q origin gh-pages
  git -C "$site" reset -q --hard FETCH_HEAD
  git -C "$site" clean -qfd
  if [ "$mode" = release ]; then
    page=$(find "$site" -mindepth 3 -maxdepth 3 -path "$site/qa-*/build-*/release-$source.html" | head -n 1)
    [ -n "$page" ] || { echo "qa has no build of this source"; exit 0; }
    release "$page"
  else publish "$mode"; fi
  git -C "$site" add -A
  if git -C "$site" diff --cached --quiet; then echo "nothing changed"
  else
    git -C "$site" -c user.name="github-actions[bot]" -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
      commit -qm "Update the game ($mode) to ${GITHUB_SHA:-a local build}"
    git -C "$site" push origin HEAD:gh-pages || { sleep 5; continue; }
  fi
  [ "$mode" != release ] || echo "done=yes" >> "${GITHUB_OUTPUT:-/dev/stdout}"
  exit 0
done
fail "could not push to gh-pages"

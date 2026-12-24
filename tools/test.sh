#!/bin/bash
# Runs the tests in Release, the way the game is published. Exits with an error when anything fails.
# Usage: tools/test.sh [group...]     rules, menus, run, graphics, rest; without a name, all of them at the same time
#   AT_ONCE=2 tools/test.sh           how many run at a time (all by default); less for a machine with few cores or little memory
# menus, run and graphics are the tests of Game.Screen.Tests marked [Trait("Group", ...)]; rest is every other one, so
# none is ever left out. The screen tests need a screen: where there is none, each group gets a virtual one (xvfb).
set -uo pipefail
cd "$(dirname "$0")/.."
all=(rules menus run graphics rest)
groups=("$@")
[ $# -gt 0 ] || groups=("${all[@]}")
logs=$(mktemp -d)
trap 'rm -rf "$logs"' EXIT

projects=()
for group in "${groups[@]}"; do
  case $group in
    rules) projects+=(tests/Game.Core.Tests) ;;
    menus|run|graphics|rest) projects+=(tests/Game.Screen.Tests) ;;
    *) echo "unknown group: $group (there are: ${all[*]})" >&2; exit 2 ;;
  esac
done
# One build for all, before they start: two at once would write the same files.
for project in $(printf '%s\n' "${projects[@]}" | sort -u); do dotnet build "$project" -c Release -v q --nologo || exit 1; done

run() {
  local group=$1 number=$2 filter screen=()
  if [ "$group" = rules ]; then dotnet test tests/Game.Core.Tests -c Release --no-build --nologo; return; fi
  if [ "$group" = rest ]; then filter='Group!=menus&Group!=run&Group!=graphics'; else filter="Group=$group"; fi
  # Far apart numbers, or two that start together could pick the same screen.
  [ -n "${DISPLAY:-}" ] || ! command -v xvfb-run > /dev/null || screen=(xvfb-run -a -n $((100 + 20 * number)))
  "${screen[@]}" dotnet test tests/Game.Screen.Tests -c Release --no-build --nologo --filter "$filter"
}

number=0
for group in "${groups[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge "${AT_ONCE:-${#groups[@]}}" ]; do sleep 0.5; done
  number=$((number + 1))
  (
    start=$SECONDS
    run "$group" "$number" > "$logs/$group" 2>&1
    result=$?
    grep -q '^Passed!' "$logs/$group" || result=1 # a filter that finds no test is not a success
    echo "$result" > "$logs/$group.result"
    if [ $result = 0 ]; then echo "$group: $((SECONDS - start)) s. $(grep '^Passed!' "$logs/$group")"
    else echo "$group: FAILED"; fi
  ) &
done
wait
failed=0
for group in "${groups[@]}"; do
  [ "$(cat "$logs/$group.result" 2> /dev/null)" = 0 ] && continue
  failed=1
  echo "===== $group"
  cat "$logs/$group"
done
exit $failed

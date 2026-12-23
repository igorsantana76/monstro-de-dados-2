#!/usr/bin/env bash
# Takes the four pictures of the first questions (assets/setup) from the game itself. Run it again when the look of the game changes.
# On a server: xvfb-run -a -s "-screen 0 1280x1280x24" tools/setup-pictures.sh
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build -v q src/Game.Desktop
picture() { dotnet run --no-build --project src/Game.Desktop -- --run 0 --ahead 9 --place 512,530 --frames 24 --scene "assets/setup/$1.png" "${@:2}"; }
picture tall_top --size 360x640 --above
picture tall_chase --size 360x640 --chase 180
picture wide_top --size 640x360 --above
picture wide_chase --size 640x360 --chase 180

#!/usr/bin/env bash
# Builds the web game and publishes it through the private Tailscale tunnel,
# reusing the running server/link when one already serves artifacts/tunnel-web.
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd -- "$script_dir/../../../.." && pwd)"
cd "$root"

# Ends old public tunnels: the rule of the project is always private Tailscale.
mapfile -t public_pids < <(ps -eo pid=,comm=,args= | awk '
    $2 == "ssh" && $0 ~ /localhost\.run/ { print $1; next }
    $2 == "cloudflared" || $2 == "ngrok" { print $1; next }
')
for pid in "${public_pids[@]:-}"; do
    [ -n "$pid" ] && kill "$pid" 2>/dev/null || true
done

echo "Making the web build..."
make web

mkdir -p artifacts/tunnel-web
cp -a artifacts/web/app/. artifacts/tunnel-web/

line="$(ps -eo args= | grep '[s]erve.py' | grep "$root/artifacts/tunnel-web" | head -1 || true)"
if [ -n "$line" ]; then
    port="$(awk '{for(i=1;i<=NF;i++) if($i ~ /serve\.py$/) {print $(i+1); exit}}' <<<"$line")"
    ip="$(awk '{for(i=1;i<=NF;i++) if($i ~ /serve\.py$/) {print $(i+2); exit}}' <<<"$line")"
    url="http://$ip:$port/"
    echo "Reusing the active Tailscale tunnel."
else
    echo "Starting the Tailscale tunnel..."
    out="$("$root/.claude/skills/tunnel/scripts/tunnel.sh" --via tailscale --path artifacts/tunnel-web --minutes 5256000)"
    printf '%s\n' "$out"
    url="$(printf '%s\n' "$out" | awk '/^URL: / {print $2; exit}')"
fi

[ -n "${url:-}" ] || { echo "Error: could not find the URL of the tunnel." >&2; exit 1; }

if curl -sS -I --max-time 10 "$url" | head -1 | grep -q '200'; then
    echo "OK: $url"
else
    echo "Warning: the tunnel answered without HTTP 200 at $url" >&2
    exit 1
fi
echo "URL: $url"

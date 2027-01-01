#!/usr/bin/env bash
# Exposes a local folder/file privately on Tailscale by default.
# A public localhost.run SSH tunnel is only used when explicitly requested with --via tunnel.
# Usage: tunnel.sh [--path PATH] [--minutes N] [--interactive] [--via tailscale|tunnel|auto]
set -euo pipefail
script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)

DEFAULT_MINUTES=10
DEFAULT_PROVIDER_HOST="${TUNNEL_PROVIDER_HOST:-localhost.run}"
DEFAULT_URL_PATTERN='https://[a-z0-9][a-z0-9.-]*\.(app\.lhr\.life|lhr\.life)'

usage() {
    cat <<'USAGE'
Usage: tunnel.sh [options] [PATH]

Temporarily exposes a folder or file on the private Tailscale network.
By default it NEVER opens a public tunnel: without Tailscale the script fails
and asks for an explicit --via tunnel. The server ends by itself when the time
is over.

Options:
  -p, --path PATH       Folder or file to expose
  -t, --minutes N       Minutes until it expires (default: 10; takes decimals)
      --via MODE        tailscale (default), tunnel (public, explicit) or auto
  -i, --interactive     Asks what to expose and for how long
      --force           Allows a folder with .git, HOME or the root
  -h, --help            Shows this help

Public tunnel only with --via tunnel (or --via auto, which tries Tailscale first).
USAGE
}

die() { echo "Error: $*" >&2; exit 1; }

path=""
minutes=""
via="tailscale"
interactive=0
force=0
while [ $# -gt 0 ]; do
    case "$1" in
        -p|--path)
            [ $# -ge 2 ] || die "--path needs a value"
            path="$2"; shift 2 ;;
        -t|--minutes|--time)
            [ $# -ge 2 ] || die "--minutes needs a value"
            minutes="$2"; shift 2 ;;
        --via)
            [ $# -ge 2 ] || die "--via needs auto, tailscale or tunnel"
            via="$2"; shift 2 ;;
        --tailscale)
            via="tailscale"; shift ;;
        --tunnel)
            via="tunnel"; shift ;;
        -i|--interactive)
            interactive=1; shift ;;
        --force)
            force=1; shift ;;
        -h|--help)
            usage; exit 0 ;;
        --)
            shift; break ;;
        -*)
            echo "Unknown option: $1" >&2; usage >&2; exit 2 ;;
        *)
            if [ -z "$path" ]; then path="$1"; else die "extra argument: $1"; fi
            shift ;;
    esac
done
if [ $# -gt 0 ]; then
    if [ -z "$path" ] && [ $# -eq 1 ]; then path="$1"; else die "extra arguments: $*"; fi
fi

case "$via" in
    auto|tailscale|tunnel) ;;
    *) die "bad --via: $via (use auto, tailscale or tunnel)" ;;
esac

if [ "$interactive" = 1 ]; then
    if [ -z "$path" ]; then
        printf 'Examples: artifacts/switch/test-web, artifacts/switch/monstro-de-dados-2-web.zip\n'
        read -r -p 'What do you want to expose? (path of a folder or file): ' path || true
    fi
    if [ -z "$minutes" ]; then
        read -r -p "Minutes until it expires [${DEFAULT_MINUTES}]: " minutes || true
    fi
fi

[ -n "$path" ] || die "say what to expose with --path PATH (or use --interactive)"
path="${path%$'\r'}"
[ -n "$minutes" ] || minutes="$DEFAULT_MINUTES"
minutes="${minutes%$'\r'}"
minutes="${minutes:-$DEFAULT_MINUTES}"

[ -e "$path" ] || die "path not found: $path"
command -v python3 >/dev/null 2>&1 || die "python3 not found"
command -v timeout >/dev/null 2>&1 || die "timeout not found"

seconds=$(python3 - "$minutes" <<'PY'
import sys
try:
    m = float(sys.argv[1])
except ValueError:
    raise SystemExit(1)
if not (m > 0):
    raise SystemExit(1)
print(max(1, int(round(m * 60))))
PY
) || die "bad time in minutes: $minutes"

if [ -d "$path" ]; then
    serve_dir=$(cd "$path" && pwd)
    single_file=""
else
    serve_dir=$(cd "$(dirname "$path")" && pwd)
    single_file=$(basename "$path")
fi

if [ "$force" != 1 ]; then
    if [ "$serve_dir" = "/" ] || [ "$serve_dir" = "${HOME:-/nonexistent}" ]; then
        die "refusing to expose $serve_dir without --force"
    fi
    if [ -z "$single_file" ] && [ -d "$serve_dir/.git" ]; then
        die "refusing to expose the root of a repository (.git) without --force: $serve_dir"
    fi
fi

detect_tailscale_ip() {
    local ip=""
    if command -v tailscale >/dev/null 2>&1; then
        ip=$(timeout 3s tailscale ip -4 2>/dev/null | head -1 || true)
        if [ -n "$ip" ]; then printf '%s\n' "$ip"; return 0; fi
    fi
    command -v ip >/dev/null 2>&1 || return 0
    ip -4 -o addr show scope global 2>/dev/null | awk '{print $4}' | cut -d/ -f1 | python3 -c '
import sys, ipaddress
nets = ipaddress.ip_network("100.64.0.0/10")
for line in sys.stdin:
    try:
        a = ipaddress.ip_address(line.strip())
    except ValueError:
        continue
    if a in nets:
        print(a)
        break
' 2>/dev/null || true
}

tailscale_ip=""
if [ "$via" != "tunnel" ]; then
    tailscale_ip=$(detect_tailscale_ip)
    if [ "$via" = "tailscale" ] && [ -z "$tailscale_ip" ]; then
        die "Tailscale not found: no active IP in 100.64.0.0/10 (use --via tunnel only for a public link)"
    fi
fi
if [ -z "$tailscale_ip" ]; then via="tunnel"; fi
if [ "$via" = "tailscale" ] && [ -z "$tailscale_ip" ]; then
    die "Tailscale not found: no active IP in 100.64.0.0/10 (use --via tunnel only for a public link)"
fi

log_dir=$(mktemp -d "${TMPDIR:-/tmp}/tunnel.XXXXXX")
cleanup_on_fail() {
    [ -n "${server_pid:-}" ] && kill "$server_pid" 2>/dev/null || true
    [ -n "${tunnel_pid:-}" ] && kill "$tunnel_pid" 2>/dev/null || true
}
trap cleanup_on_fail EXIT

if [ -n "$single_file" ]; then
    staged="$log_dir/serve"
    mkdir -p "$staged"
    cp -p "$serve_dir/$single_file" "$staged/$single_file"
    serve_dir="$staged"
fi

port=$(python3 - <<'PY'
import socket
s = socket.socket()
s.bind(("127.0.0.1", 0))
print(s.getsockname()[1])
s.close()
PY
)

wait_port() {
    local host=$1
    for _ in $(seq 1 50); do
        if (exec 3<>"/dev/tcp/$host/$port") 2>/dev/null; then
            exec 3>&- 3<&-
            return 0
        fi
        sleep 0.1
    done
    return 1
}

if [ -n "$tailscale_ip" ]; then
    mode="tailscale"
    url="http://$tailscale_ip:$port/"
    setsid timeout --kill-after=3s "${seconds}s" \
        python3 "$script_dir/serve.py" "$port" "$tailscale_ip" "$serve_dir" \
        </dev/null >"$log_dir/server.log" 2>&1 &
    server_pid=$!
    wait_port "$tailscale_ip" || { cat "$log_dir/server.log" >&2 || true; die "the local server did not start"; }
    magic=""
    if command -v getent >/dev/null 2>&1; then
        magic=$(getent hosts "$tailscale_ip" 2>/dev/null | awk '{print $2}' | grep -E '\.' | head -1 || true)
    fi
    trap - EXIT
    exp_local=$(date -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S %z')
    exp_utc=$(date -u -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S UTC')
    printf 'Mode: Tailscale (private)\n'
    printf 'URL: %s\n' "$url"
    [ -n "$magic" ] && printf 'URL MagicDNS: http://%s:%s/\n' "$magic" "$port"
    printf 'Exposed: %s\n' "$serve_dir"
    printf 'Expires in: %s s (%s / %s)\n' "$seconds" "$exp_local" "$exp_utc"
    printf 'Logs: %s\n' "$log_dir"
    exit 0
fi

command -v ssh >/dev/null 2>&1 || die "ssh not found (needed in tunnel mode)"
mode="tunnel"
# Local HTTP server: only loopback; dies shortly after the tunnel timeout as a safety net.
setsid timeout --kill-after=5s "$((seconds + 5))s" \
    python3 "$script_dir/serve.py" "$port" 127.0.0.1 "$serve_dir" \
    </dev/null >"$log_dir/server.log" 2>&1 &
server_pid=$!
wait_port 127.0.0.1 || { cat "$log_dir/server.log" >&2 || true; die "the local server did not start"; }

# Public SSH tunnel; timeout ends it automatically after the chosen time.
setsid timeout --kill-after=5s "${seconds}s" \
    ssh -o StrictHostKeyChecking=accept-new -o ServerAliveInterval=15 -o ExitOnForwardFailure=yes \
    -R "80:127.0.0.1:$port" "nokey@$DEFAULT_PROVIDER_HOST" \
    </dev/null >"$log_dir/tunnel.log" 2>&1 &
tunnel_pid=$!

url=""
for _ in $(seq 1 300); do
    url=$(grep -Eo "$DEFAULT_URL_PATTERN" "$log_dir/tunnel.log" 2>/dev/null | tail -1 || true)
    [ -n "$url" ] && break
    if ! kill -0 "$tunnel_pid" 2>/dev/null; then break; fi
    sleep 0.1
done

if [ -z "$url" ]; then
    echo "Could not create the tunnel. Log:" >&2
    cat "$log_dir/tunnel.log" >&2 || true
    exit 1
fi

trap - EXIT
exp_local=$(date -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S %z')
exp_utc=$(date -u -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S UTC')
printf 'Mode: public tunnel (localhost.run)\n'
printf 'URL: %s\n' "$url"
printf 'Exposed: %s\n' "$serve_dir"
printf 'Expires in: %s s (%s / %s)\n' "$seconds" "$exp_local" "$exp_utc"
printf 'Logs: %s\n' "$log_dir"

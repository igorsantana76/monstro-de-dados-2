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
Uso: tunnel.sh [opções] [CAMINHO]

Expoe uma pasta ou arquivo temporariamente na rede privada Tailscale.
Por padrao NUNCA abre tunel publico: se o Tailscale nao existir, o script
falha e pede --via tunnel explicitamente. O servidor e encerrado sozinho na
expiracao.

Opcoes:
  -p, --path CAMINHO    Pasta ou arquivo a expor
  -t, --minutes N       Minutos ate expirar (padrao: 10; aceita decimal)
      --via MODO        tailscale (padrao), tunnel (publico, explicito) ou auto
  -i, --interactive     Pergunta o que expor e por quanto tempo
      --force           Permite expor pasta com .git, HOME ou raiz
  -h, --help            Mostra esta ajuda

Tunel publico so com --via tunnel (ou --via auto para tentar Tailscale e cair no publico).
USAGE
}

die() { echo "Erro: $*" >&2; exit 1; }

path=""
minutes=""
via="tailscale"
interactive=0
force=0
while [ $# -gt 0 ]; do
    case "$1" in
        -p|--path)
            [ $# -ge 2 ] || die "--path precisa de um valor"
            path="$2"; shift 2 ;;
        -t|--minutes|--time)
            [ $# -ge 2 ] || die "--minutes precisa de um valor"
            minutes="$2"; shift 2 ;;
        --via)
            [ $# -ge 2 ] || die "--via precisa de auto, tailscale ou tunnel"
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
            echo "Opcao desconhecida: $1" >&2; usage >&2; exit 2 ;;
        *)
            if [ -z "$path" ]; then path="$1"; else die "argumento extra: $1"; fi
            shift ;;
    esac
done
if [ $# -gt 0 ]; then
    if [ -z "$path" ] && [ $# -eq 1 ]; then path="$1"; else die "argumentos extras: $*"; fi
fi

case "$via" in
    auto|tailscale|tunnel) ;;
    *) die "--via invalido: $via (use auto, tailscale ou tunnel)" ;;
esac

if [ "$interactive" = 1 ]; then
    if [ -z "$path" ]; then
        printf 'Exemplos: artifacts/switch/test-web, artifacts/switch/monstro-de-dados-2-web.zip\n'
        read -r -p 'O que voce quer expor? (caminho de pasta ou arquivo): ' path || true
    fi
    if [ -z "$minutes" ]; then
        read -r -p "Tempo de expiracao em minutos [${DEFAULT_MINUTES}]: " minutes || true
    fi
fi

[ -n "$path" ] || die "informe o que expor com --path CAMINHO (ou use --interactive)"
path="${path%$'\r'}"
[ -n "$minutes" ] || minutes="$DEFAULT_MINUTES"
minutes="${minutes%$'\r'}"
minutes="${minutes:-$DEFAULT_MINUTES}"

[ -e "$path" ] || die "caminho nao encontrado: $path"
command -v python3 >/dev/null 2>&1 || die "python3 nao encontrado"
command -v timeout >/dev/null 2>&1 || die "timeout nao encontrado"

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
) || die "tempo invalido em minutos: $minutes"

if [ -d "$path" ]; then
    serve_dir=$(cd "$path" && pwd)
    single_file=""
else
    serve_dir=$(cd "$(dirname "$path")" && pwd)
    single_file=$(basename "$path")
fi

if [ "$force" != 1 ]; then
    if [ "$serve_dir" = "/" ] || [ "$serve_dir" = "${HOME:-/nonexistent}" ]; then
        die "recusando expor $serve_dir sem --force"
    fi
    if [ -z "$single_file" ] && [ -d "$serve_dir/.git" ]; then
        die "recusando expor a raiz de um repositorio (.git) sem --force: $serve_dir"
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
        die "Tailscale nao encontrado: nenhum IP 100.64.0.0/10 ativo (use --via tunnel somente se quiser link publico)"
    fi
fi
if [ -z "$tailscale_ip" ]; then via="tunnel"; fi
if [ "$via" = "tailscale" ] && [ -z "$tailscale_ip" ]; then
    die "Tailscale nao encontrado: nenhum IP 100.64.0.0/10 ativo (use --via tunnel somente se quiser link publico)"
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
    wait_port "$tailscale_ip" || { cat "$log_dir/server.log" >&2 || true; die "servidor local nao subiu"; }
    magic=""
    if command -v getent >/dev/null 2>&1; then
        magic=$(getent hosts "$tailscale_ip" 2>/dev/null | awk '{print $2}' | grep -E '\.' | head -1 || true)
    fi
    trap - EXIT
    exp_local=$(date -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S %z')
    exp_utc=$(date -u -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S UTC')
    printf 'Modo: Tailscale (privado)\n'
    printf 'URL: %s\n' "$url"
    [ -n "$magic" ] && printf 'URL MagicDNS: http://%s:%s/\n' "$magic" "$port"
    printf 'Exposto: %s\n' "$serve_dir"
    printf 'Expira em: %s s (%s / %s)\n' "$seconds" "$exp_local" "$exp_utc"
    printf 'Logs: %s\n' "$log_dir"
    exit 0
fi

command -v ssh >/dev/null 2>&1 || die "ssh nao encontrado (necessario no modo tunnel)"
mode="tunnel"
# Local HTTP server: only loopback; dies shortly after the tunnel timeout as a safety net.
setsid timeout --kill-after=5s "$((seconds + 5))s" \
    python3 "$script_dir/serve.py" "$port" 127.0.0.1 "$serve_dir" \
    </dev/null >"$log_dir/server.log" 2>&1 &
server_pid=$!
wait_port 127.0.0.1 || { cat "$log_dir/server.log" >&2 || true; die "servidor local nao subiu"; }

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
    echo "Falha ao criar o tunel. Log:" >&2
    cat "$log_dir/tunnel.log" >&2 || true
    exit 1
fi

trap - EXIT
exp_local=$(date -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S %z')
exp_utc=$(date -u -d "+${seconds} seconds" '+%Y-%m-%d %H:%M:%S UTC')
printf 'Modo: tunel publico (localhost.run)\n'
printf 'URL: %s\n' "$url"
printf 'Exposto: %s\n' "$serve_dir"
printf 'Expira em: %s s (%s / %s)\n' "$seconds" "$exp_local" "$exp_utc"
printf 'Logs: %s\n' "$log_dir"

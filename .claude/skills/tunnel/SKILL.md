---
name: tunnel
description: Temporarily exposes a folder or file on the private Tailscale network (default), ending by itself after 10 minutes; a public localhost.run tunnel only with an explicit --via tunnel. Use whenever the user asks for a temporary link, to expose a web build or a file to test on a phone or another device, when localhost cannot be reached, or mentions túnel, tunnel, link público, Cloudflare, localhost.run or Tailscale to expose something local. Has an interactive mode (-i/--interactive) that asks what to expose and for how long.
---

# Temporary tunnel

Use the bundled script to expose **only** what the user asked for, temporarily, with automatic expiry. The default is **private Tailscale**: the script does not open a public tunnel by itself. A public tunnel (`localhost.run`) only with `--via tunnel` and when the user explicitly asks.

Before exposing, check that no old public tunnel is running (`cloudflared`, `ssh ... localhost.run`, `ngrok`) and end it. When changing from a public link to Tailscale, take the old public tunnel/server down first, so that the old address stops answering.

## When to use

- The user wants to open a web build on the phone or on another device.
- `localhost` does not work because the machine is isolated (WSL, container, sandbox).
- The user asks for a temporary public link to a page, folder or file.
- The user mentions a tunnel, Cloudflare, localhost.run or Tailscale, but only needs a quick link.

Do not use it to expose secrets, `.env`, keys, user folders, the root of the system or the whole repository without explicit confirmation. Prefer to expose only the folder of the build, for example `artifacts/switch/test-web`, or a single zip.

## How to call

Script: `.claude/skills/tunnel/scripts/tunnel.sh`

```bash
# Direct mode on Tailscale (default), 10 minutes
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/switch/test-web

# Choosing the time in minutes
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/switch/test-web --minutes 5

# Explicitly forcing a public tunnel (only if asked for)
.claude/skills/tunnel/scripts/tunnel.sh --via tunnel --path artifacts/switch/test-web

# Auto: tries Tailscale and falls back to public only if there is no Tailscale
.claude/skills/tunnel/scripts/tunnel.sh --via auto --path artifacts/switch/test-web

# Interactive mode: asks for the path and the time
.claude/skills/tunnel/scripts/tunnel.sh -i
# or
.claude/skills/tunnel/scripts/tunnel.sh --interactive
```

Options:
- `-p`, `--path PATH`: folder or file to expose (can also be a positional argument).
- `-t`, `--minutes N`: minutes until it expires; default **10**. Takes decimals (e.g. `0.5` = 30 s).
- `--via tailscale|tunnel|auto`: `tailscale` (default) uses only the private network and fails if there is no Tailscale; `tunnel` explicitly forces the public link; `auto` tries Tailscale and falls back to public only if there is none.
- `-i`, `--interactive`: asks what to expose and for how long (10 minutes if the answer is empty).
- `--force`: allows exposing a folder that has `.git`, the root of the system or the home folder.
- `-h`, `--help`: help.

## Behaviour

1. Finds a Tailscale IP (`tailscale ip -4` or an interface in `100.64.0.0/10`). In the default (`--via tailscale`), without Tailscale the script fails instead of opening a public link. Picks a free port and starts the Python HTTP server **only on that Tailscale IP**, serving the chosen folder (for a file, it makes a temporary folder and serves only that file). The bundled server (`serve.py`) compresses wasm, js, json, html, css, text and fonts with gzip and sends `Cache-Control: no-store`, so that a phone does not take an old build from the cache. The link is `http://<tailscale-ip>:<port>/`.
2. Only with `--via tunnel` (or `--via auto` without Tailscale), starts the server only on `127.0.0.1` and an SSH tunnel to `localhost.run`, which gives a public URL `https://<id>.app.lhr.life`.
3. The script prints the URL, the time of expiry and the path of the logs, and ends; the server (and the tunnel, if any) stay in the background with `timeout`.
4. When the time is over, server and tunnel end by themselves. Nothing stays exposed after that.
5. In Tailscale mode the link is private (only devices of your tailnet). In tunnel mode it is public and has no password; warn the user, say when it expires and do not use it without an explicit request. At the end of the test, confirm that no public process is left (`ssh ... localhost.run`, `cloudflared`, etc.).

## Interactive mode and agents

- In a TTY terminal, `-i` asks directly for the path and the minutes.
- If the agent has no interactive terminal and the user asks for `-i`, ask in the conversation which path to expose and for how many minutes (default 10), then run the script with `--path` and `--minutes`.
- Before exposing, confirm that the path is really only what should be reachable. For a web build, point to the folder of the build; do not expose the whole artifacts folder if it has zips/secrets that should not leave.
- If the script fails, show the message and the content of the tunnel log named in the output.

## Expected output

On Tailscale:

```
Mode: Tailscale (private)
URL: http://<tailscale-ip>:<port>/
URL MagicDNS: http://<host>.<tailnet>.ts.net:<port>/
Exposed: /absolute/path
Expires in: 600 s (2026-01-01 12:00:00 -03 / 15:00:00 UTC)
Logs: /tmp/tunnel.xxxxx
```

With `--via tunnel`, the URL is `https://<id>.app.lhr.life` and is public. Give the URL to the user, in Portuguese, and say that access expires at the time shown.

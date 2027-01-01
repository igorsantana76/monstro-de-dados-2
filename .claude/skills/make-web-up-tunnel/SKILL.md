---
name: make-web-up-tunnel
description: Makes the web build of the game (`make web`), syncs it to `artifacts/tunnel-web` and opens or updates the private Tailscale tunnel, reusing the active link and with no automatic end. Use whenever the user says `/make-web-up-tunnel`, "sobe o build web no túnel", "atualiza o jogo no túnel", "coloca pra jogar via Tailscale" or asks to share the current web build. Never opens a public tunnel (`--via tunnel`, localhost.run, cloudflared, ngrok) without an explicit request in the conversation.
---

# make-web-up-tunnel

Publishes the web build of the current branch/worktree on the **private Tailscale** tunnel, keeping the same link when a tunnel is already active.

## Rules

- **Tailscale only (private).** Never use `--via tunnel`, `--via auto`, localhost.run, cloudflared or ngrok unless the user explicitly asks for a public link in the conversation. If there is no Tailscale, show the error and stop.
- The served folder is `artifacts/tunnel-web`. Later updates copy the new build into that same folder, without stopping the server, so that the link stays valid.
- Igor prefers the link by IP (`http://100.x.x.x:port/`); show that one, MagicDNS is not needed.
- Do not use a short expiry: use `--minutes 5256000` (about 10 years) when starting a new tunnel.

## Flow

Run the ready script from the root of the current project/worktree:

```bash
.claude/skills/make-web-up-tunnel/scripts/share.sh
```

The script:

1. ends the old public tunnels it finds (`localhost.run`, `cloudflared`, `ngrok`);
2. runs `make web` and copies `artifacts/web/app` to `artifacts/tunnel-web`;
3. if a `serve.py` server already serves `artifacts/tunnel-web`, reuses its IP and port;
4. otherwise calls `.claude/skills/tunnel/scripts/tunnel.sh --via tailscale --path artifacts/tunnel-web --minutes 5256000`;
5. checks with `curl` that the page answers and prints the URL.

## Answer to the user

Answer in Portuguese, short, with:

- the IP link printed by the script;
- that the tunnel is private to Tailscale (it opens only on devices of the tailnet);
- if the link already existed, that it is the same link, updated with the new build;
- that it has no end date;
- if the build failed, show the error and do not say that it went up.

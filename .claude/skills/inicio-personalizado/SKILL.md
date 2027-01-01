---
name: inicio-personalizado
description: Makes a web test build that starts the game in a chosen state (clock, number and level of weapons and improvements), from the preset catalogue in presets/*.mk, the make preset-web target and the tunnel skill. Use when the user asks to start the game at a given time or state, for a start preset ("início personalizado", "preset de início"), or for a test version to play on phone or PC.
---

# Custom start of the game

Flow to make a web test version that starts in a chosen state. Presets live in the catalogue `presets/*.mk` and are reusable. Write to the user in Portuguese.

## 1. Show the catalogue and ask

Run `make preset-list` and show the options to the user. **Ask** (with the agent's question tool):

1. Use an existing preset of the catalogue (list name + description);
2. Create a new one and **save** it in the catalogue for later;
3. Create a new one **without saving** (only for this build).

For a new one, ask:
- a short name and a description;
- the clock as `m:ss` (e.g. `7:15`);
- number and level of weapons (default `3` and `10`);
- number and level of improvements (default `3` and `10`).

Format of the query (`PRESET_QUERY`): `clock,weapons,weaponLevel,improvements,improvementLevel`, for example `7:15,3,10,3,10`. The shortcut `1` in place of the query means exactly `7:15,3,10,3,10`.

## 2. Save the preset (only if the user asked)

Create `presets/<slug>.mk` with an ASCII kebab-case slug (e.g. `rapido-5-00-2-drones-8.mk`). The name and description are shown to the user, so they are in Portuguese:

```make
# Preset ...
PRESET_NAME := Nome curto mostrado
PRESET_DESC := O que esse começo tem de diferente.
PRESET_QUERY := 7:15,3,10,3,10
```

Do not create a file if the user chose "without saving".

## 3. Make the web build

- Saved preset: `make preset-web PRESET=<slug>`
- New preset without saving: `make preset-web QUERY='<query>' PRESET_NAME='<name>'`
- The result is in `artifacts/preview-web` and Make prints `Query: ?teste=<query>`.

## 4. Open the tunnel and deliver

Use the existing tunnel skill/script, always by IP (Igor prefers the IP; do not use MagicDNS):

```bash
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/preview-web --minutes 15
```

The default is private Tailscale; only use `--via tunnel` (public) if the user explicitly asks. Take the printed IP URL and build the link:

`<ip-url>index.html?teste=<PRESET_QUERY>`

Answer, in Portuguese, with:
- the IP link with `?teste=...`;
- the name/description of the preset and what it does (time, weapons, improvements);
- that the link expires in 15 minutes and is private to Tailscale;
- if a new preset was saved, the file created in `presets/`.

Do not touch `main`, `qa` nor the published site; this skill only makes a local build in `artifacts/preview-web`.

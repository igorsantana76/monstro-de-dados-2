---
name: inicio-personalizado
description: Cria uma build web de teste com um início de jogo personalizado (relógio, quantidade e nível de poderes e protocolos), usando o catálogo de presets em presets/*.mk, o alvo make preset-web e a skill de túnel. Use quando o usuário pedir para começar o jogo em um tempo/estado específico, um preset de início, ou uma versão de teste para jogar no celular/PC.
---

# Início de jogo personalizado

Fluxo para gerar uma versão web de teste que já começa em um estado escolhido. Os presets ficam no catálogo `presets/*.mk` e são reutilizáveis.

## 1. Ver o catálogo e perguntar

Rode `make preset-list` e mostre as opções ao usuário. **Pergunte** (use a ferramenta de pergunta/opções do agente):

1. Usar um preset existente do catálogo (liste nome + descrição);
2. Criar um novo e **salvar** no catálogo para reutilizar depois;
3. Criar um novo **sem salvar** (só para esta build).

Se for criar um novo, pergunte:
- nome curto e descrição;
- relógio no formato `m:ss` (ex.: `7:15`);
- quantidade e nível dos poderes (padrão `3` e `10`);
- quantidade e nível dos protocolos (padrão `3` e `10`).

Formato da consulta (`PRESET_QUERY`): `relógio,poderes,nívelPoderes,protocolos,nívelProtocolos`, por exemplo `7:15,3,10,3,10`. O atalho `1` no lugar da consulta usa exatamente `7:15,3,10,3,10`.

## 2. Salvar o preset (somente se o usuário pediu)

Crie `presets/<slug>.mk` com slug ASCII em kebab-case (ex.: `rapido-5-00-2-drones-8.mk`):

```make
# Preset ...
PRESET_NAME := Nome curto mostrado
PRESET_DESC := O que esse começo tem de diferente.
PRESET_QUERY := 7:15,3,10,3,10
```

Não crie arquivo se o usuário escolheu "criar sem salvar".

## 3. Montar a build web

- Preset salvo: `make preset-web PRESET=<slug>`
- Preset novo sem salvar: `make preset-web QUERY='<consulta>' PRESET_NAME='<nome>'`
- O resultado fica em `artifacts/preview-web` e o Make imprime `Consulta: ?teste=<query>`.

## 4. Subir o túnel e entregar

Use a skill/script de túnel existente, sempre pelo IP (o Igor prefere IP; não use MagicDNS):

```bash
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/preview-web --minutes 15
```

Padrão é Tailscale privado; só use `--via tunnel` (público) se o usuário pedir explicitamente. Pegue a URL de IP impressa e monte o link:

`<url-de-ip>index.html?teste=<PRESET_QUERY>`

Responda com:
- o link de IP com `?teste=...`;
- o nome/descrição do preset e o que ele faz (tempo, poderes, protocolos);
- que o link expira em 15 minutos e é privado no Tailscale;
- se salvou um preset novo, diga o arquivo criado em `presets/`.

Não mexa em `main`, `qa` nem no site publicado; esta skill só gera build local em `artifacts/preview-web`.

---
name: tunnel
description: Expõe temporariamente uma pasta ou arquivo na rede privada Tailscale (padrão) com expiração automática de 10 minutos; túnel público localhost.run só com --via tunnel explícito. Use sempre que o usuário pedir para disponibilizar um link temporário, expor um build web ou arquivo para testar no celular/outro dispositivo, quando localhost não for acessível, ou mencionar túnel, link público, Cloudflare, localhost.run ou Tailscale para expor algo local. Suporta modo interativo (-i/--interactive) para perguntar o que expor e por quanto tempo.
---

# Túnel temporário

Use o script empacotado para expor **somente** o que o usuário pediu, de forma temporária, com expiração automática. O padrão é **Tailscale privado**: o script não abre túnel público sozinho. Túnel público (`localhost.run`) só com `--via tunnel` e quando o usuário pedir explicitamente.

Antes de expor, verifique se não há túnel público antigo rodando (`cloudflared`, `ssh ... localhost.run`, `ngrok`) e encerre-o. Se estiver mudando de um link público para Tailscale, derrube o túnel/servidor público antigo primeiro para o endereço antigo deixar de responder.

## Quando usar

- O usuário quer abrir um build web no celular ou em outro aparelho.
- `localhost` não funciona porque a máquina está isolada (WSL, container, sandbox).
- O usuário pede um link público temporário para uma página, pasta ou arquivo.
- O usuário menciona túnel, Cloudflare, localhost.run ou Tailscale, mas só precisa de um link rápido.

Não use para expor segredos, `.env`, chaves, pastas de usuário, a raiz do sistema ou o repositório inteiro sem confirmação explícita. Prefira expor apenas o diretório do build, por exemplo `artifacts/switch/test-web`, ou um único zip.

## Como chamar

Script: `.claude/skills/tunnel/scripts/tunnel.sh`

```bash
# Modo direto no Tailscale (padrão), expiração de 10 minutos
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/switch/test-web

# Escolhendo o tempo em minutos
.claude/skills/tunnel/scripts/tunnel.sh --path artifacts/switch/test-web --minutes 5

# Forçando explicitamente um túnel público (somente se pedido)
.claude/skills/tunnel/scripts/tunnel.sh --via tunnel --path artifacts/switch/test-web

# Auto: tenta Tailscale e só cai no público se não houver Tailscale
.claude/skills/tunnel/scripts/tunnel.sh --via auto --path artifacts/switch/test-web

# Modo interativo: pergunta o caminho e o tempo
.claude/skills/tunnel/scripts/tunnel.sh -i
# ou
.claude/skills/tunnel/scripts/tunnel.sh --interactive
```

Opções:
- `-p`, `--path PATH` — pasta ou arquivo a expor (também pode ser passado como argumento posicional).
- `-t`, `--minutes N` — minutos até expirar; padrão **10**. Aceita decimal (ex.: `0.5` = 30 s).
- `--via tailscale|tunnel|auto` — `tailscale` (padrão) usa só a rede privada e falha se não houver Tailscale; `tunnel` força o link público explicitamente; `auto` tenta Tailscale e cai no público só se não houver.
- `-i`, `--interactive` — pergunta o que expor e por quanto tempo (padrão 10 minutos se a resposta de tempo ficar vazia).
- `--force` — permite expor pasta que contém `.git`, a raiz do sistema ou a pasta pessoal.
- `-h`, `--help` — ajuda.

## Comportamento

1. Detecta um IP Tailscale (`tailscale ip -4` ou uma interface em `100.64.0.0/10`). No padrão (`--via tailscale`), se não houver Tailscale o script falha em vez de abrir um link público. Escolhe uma porta livre e sobe o servidor HTTP Python **somente nesse IP Tailscale**, servindo a pasta escolhida (para um arquivo, cria uma pasta temporária e serve apenas ele). O servidor embutido (`serve.py`) compacta wasm, js, json, html, css, texto e fontes com gzip e manda `Cache-Control: no-store`, para o celular não pegar um build antigo do cache. O link fica `http://<ip-tailscale>:<porta>/`.
2. Somente com `--via tunnel` (ou `--via auto` sem Tailscale), sobe o servidor somente em `127.0.0.1` e um túnel SSH para `localhost.run`, que devolve uma URL pública `https://<id>.app.lhr.life`.
3. O script imprime a URL, o horário de expiração e o caminho dos logs e termina; servidor (e túnel, se houver) ficam em segundo plano com `timeout`.
4. Ao fim do tempo, servidor e túnel são encerrados automaticamente. Nada fica exposto depois disso.
5. No modo Tailscale o link é privado (só aparelhos do seu tailnet). No modo túnel ele é público e sem senha; avise o usuário, diga o horário de expiração e não use sem pedido explícito. Ao terminar o teste, confirme que não ficou nenhum processo público (`ssh ... localhost.run`, `cloudflared`, etc.).

## Modo interativo e agentes

- Em um terminal TTY, `-i` pergunta diretamente o caminho e os minutos.
- Se o agente estiver em um ambiente sem terminal interativo e o usuário pedir `-i`, pergunte na conversa qual caminho/pasta expor e quantos minutos (padrão 10), depois rode o script com `--path` e `--minutes`.
- Antes de expor, confirme que o caminho é realmente só o que deve ficar público. Para build web, aponte para a pasta do build (`artifacts/switch/test-web` ou equivalente); não exponha a pasta de artefatos inteira se houver zips/segredos que não devem sair.
- Se o script falhar, mostre a mensagem e o conteúdo do log do túnel indicado na saída.

## Saída esperada

No Tailscale:

```
Modo: Tailscale (privado)
URL: http://<ip-tailscale>:<porta>/
URL MagicDNS: http://<host>.<tailnet>.ts.net:<porta>/
Exposto: /caminho/absoluto
Expira em: 600 s (2026-01-01 12:00:00 -03 / 15:00:00 UTC)
Logs: /tmp/tunnel.xxxxx
```

Com `--via tunnel`, a URL é `https://<id>.app.lhr.life` e é pública. Passe a URL ao usuário e diga que o acesso expira no horário mostrado.

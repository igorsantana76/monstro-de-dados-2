---
name: make-web-up-tunnel
description: Gera o build web do jogo (`make web`), sincroniza para `artifacts/tunnel-web` e sobe ou atualiza o túnel Tailscale privado, reaproveitando o link ativo e sem encerramento automático. Use sempre que o usuário disser `/make-web-up-tunnel`, "sobe o build web no túnel", "atualiza o jogo no túnel", "coloca pra jogar via Tailscale" ou pedir para compartilhar o build web atual. Nunca abre túnel público (`--via tunnel`, localhost.run, cloudflared, ngrok) sem pedido explícito na conversa.
---

# make-web-up-tunnel

Publica o build web da branch/worktree atual no túnel **privado do Tailscale**, mantendo o mesmo link quando já existe um túnel ativo.

## Regras

- **Somente Tailscale (privado).** Nunca use `--via tunnel`, `--via auto`, localhost.run, cloudflared ou ngrok sem o usuário pedir explicitamente um link público na conversa. Se não houver Tailscale, mostre o erro e pare.
- A pasta servida é `artifacts/tunnel-web`. Atualizações futuras devem copiar o novo build para essa mesma pasta, sem derrubar o servidor, para o link continuar valendo.
- O Igor prefere o link por IP (`http://100.x.x.x:porta/`); mostre esse, não precisa mostrar o MagicDNS.
- Não use expiração curta: use `--minutes 5256000` (cerca de 10 anos) ao iniciar um túnel novo.

## Fluxo

Rode o script pronto de dentro da raiz do projeto/worktree atual:

```bash
.claude/skills/make-web-up-tunnel/scripts/share.sh
```

O script:

1. encerra túneis públicos antigos que encontrar (`localhost.run`, `cloudflared`, `ngrok`);
2. roda `make web` e copia `artifacts/web/app` para `artifacts/tunnel-web`;
3. se já existir um servidor `serve.py` servindo `artifacts/tunnel-web`, reaproveita o IP e a porta atuais;
4. senão, chama `.claude/skills/tunnel/scripts/tunnel.sh --via tailscale --path artifacts/tunnel-web --minutes 5256000`;
5. confere com `curl` que a página responde e imprime a URL.

## Resposta ao usuário

Responda em português, curto, com:

- o link por IP impresso pelo script;
- que o túnel é privado no Tailscale (só abre em aparelhos do tailnet);
- se o link já existia, diga que é o mesmo link, atualizado com o build novo;
- que não tem data de encerramento;
- se o build falhou, mostre o erro e não diga que subiu.

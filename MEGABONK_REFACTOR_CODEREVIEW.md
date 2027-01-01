# Revisão de código: megabonk-refactor

Last reviewed commit: a2c250d
Current branch checked: megabonk-refactor
Review window: 2026-12-31 19:33 a 21:33 (America/Sao_Paulo)

## Rodada 4 (e3de62e a a2c250d) e avaliação de UX/UI, 2027-01-01 (America/Sao_Paulo)

Testes em `a2c250d`: `rules` 593/593, `menus` 101/101, `graphics` 50/50, `run` 101/101, `rest` 171/171 (1016, sem falhas).

### Os 12 commits

Arquivos: `content/*.json`, `Game.Core` (dano, armas, ofertas, roubo de vida, assassino na derrota), `Game.Engine`,
testes, `docs/` e a skill `make-web-up-tunnel`. Veredito: **OK with notes**.

- `43c77c7` fecha o R2-4.
- **R4-1, Important** (`.claude/skills/make-web-up-tunnel/scripts/share.sh`): o script encerra qualquer `ssh` para
  localhost.run, `cloudflared` e `ngrok` da máquina, mesmo de outro projeto, e cria o link com validade de 5256000
  minutos (10 anos), contra a expiração de 10 minutos da skill `tunnel`. O acesso continua restrito ao Tailscale.
- R4-2, Nit: a revisão desta rodada foi por leitura do diff e testes. Os números de equilíbrio não foram medidos.

### UX/UI dos níveis de conta e desbloqueios

Base: capturas do desktop em 390x844 e 844x390 com conta nova e conta nível 3, e leitura do código. Não vi em celular real.

| # | Severidade | O que o jogador encontra |
|---|---|---|
| U1 | Important | A tela de resultado mostra o Ouro, mas não o nível da conta, o progresso nem o que foi liberado (`DrawResult` não consulta a conta). O desbloqueio passa sem aviso. |
| U2 | Important | Missões ainda dizem "(libera Glub)", "(libera Zunzo)" e "(libera Marombyte)" (`missions.json:13,34,41`). Não libera mais: `MonsterOpen` ignora missões. |
| U3 | Important | Armas e melhorias bloqueadas somem das telas. Não há onde ver o que existe, o que falta e em que nível vem. |
| U4 | Important | Só aparece "Nv 1" no canto da Loja e das Missões. Sem Ouro para o próximo nível, sem próxima recompensa, e "Nv" se confunde com o nível da partida. |
| U5 | Important | Na escolha de monstro, bloqueado e liberado quase não se distinguem: não há cadeado e todos os retratos não escolhidos ficam escurecidos. O nível exigido só aparece ao tocar. Nas salas local e online os bloqueados nem aparecem. |
| U6 | Minor | Na Loja, "Slot de Poder: Libera o 3º espaço no nível 2" está no cartão que vende o 4º. Com o 3º liberado, o cartão mostra "0/1" e não diz quantos espaços a pessoa tem. |
| U7 | Minor | Conta antiga tem tudo liberado, mas vê "Nv 1" e níveis que não significam nada para ela. |
| U8 | Minor | Na partida, a pausa mostra 2/2 sem dizer que existem 3º e 4º espaços. |

Ritmo: são 26 recompensas (nível 27), 1.885 de Ouro no total. Uma derrota paga até 3 antes da dificuldade e uma partida
paga no máximo 20, ou seja, pelo menos 95 partidas no teto. Vale decidir se é o ritmo desejado.

### Proposta de ordem (nada foi construído)

1. Resultado da partida: barra de Ouro até o próximo nível e um cartão "Liberado" com ícone e nome.
2. Corrigir os textos das missões.
3. Uma tela "Conta": nível, barra, próxima recompensa e a trilha completa com cadeados. A loja e o cabeçalho levam a ela.
4. Cadeado e nível exigido nos monstros, e armas e melhorias bloqueadas visíveis com cadeado nas telas de build.
5. Loja: mostrar "Espaços: 2 de 4" e de onde vem cada um.
6. Conta antiga: mostrar "tudo liberado" no lugar do nível.

## Rodada 3 (ee80d4c), 2026-12-31 por volta de 21:50 (America/Sao_Paulo), encerramento

### ee80d4c: Corrige achados da rodada 2

- Arquivos: `docs/{DECISIONS,MEGABONK_REFACTOR}.md`, `Backup.cs`, `Profile.cs`, `Simulation.cs`, `State.cs`,
  `BuildScreens.cs`, `RefactorFixTests.cs`, `ScreenTests.cs`.
- Resumo: migração de save antigo unificada entre `Profile.Parse` e `Backup.Read`, save zerado não vira legado,
  bônus condicional calculado em `RecomputeStats`, contagem de build sem itens bloqueados.
- Achados da rodada 2: R2-1, R2-2, R2-3 e R2-6 corrigidos; R2-5 registrado como limite na especificação.
  - R2-4, Minor, parcial: o editor solo foi corrigido, mas a página da sala local (`BuildScreens.cs:136-139`) ainda
    conta armas bloqueadas que a grade não mostra.
  - Nit: o save padrão dos testes de tela não tem `accountVersion`, então a maioria das telas é testada como conta
    antiga (tudo liberado). Vale um teste de tela com conta nova.
- Testes em `ee80d4c`: `rules` 584/584, `menus` 101/101, `graphics` 50/50, `run` 101/101, `rest` 171/171 (1007, sem falhas).
- Veredito: **OK with notes**. Nenhum Blocker ou Important aberto desta revisão.

Não verificado nesta revisão: build web e Switch, jogo na mão, co-op contra os serviços reais
(`tools/net-check`, pedido pelo `CLAUDE.md` em mudança de conexão). A calibração de equilíbrio segue adiada e os
números registrados estão fora dos alvos.

## Rodada 2 (4d2e1a9 e 6e5b19f), 2026-12-31 por volta de 20:50 (America/Sao_Paulo)

Testes em `6e5b19f` (`tools/test.sh`): `rules` 582/582, `menus` 101/101, `graphics` 50/50, `rest` 171/171,
**`run` 95/101, 6 falhas**. Veredito da rodada: **Needs changes**.

Situação dos achados da rodada 1:

| # | Achado | Situação |
|---|---|---|
| 1 | Saves perdem heróis | Corrigido para save lido por `Profile.Parse`; ver R2-2 e R2-3 |
| 2 | Espaço comprado perdido | Corrigido (mesma ressalva) |
| 3 | `Protocol` do co-op | Corrigido (6) |
| 4 | Bloqueados escolhíveis | Corrigido: agora ficam escondidos; ver R2-4 |
| 5 | Armas na sala local | Corrigido |
| 6 | Campos dos itens e passivas sem uso | Parcial: ver R2-5 |
| 7 | Falta de testes | Corrigido em parte (`RefactorFixTests`, `MarombyteTests`) |

### 4d2e1a9: Corrige achados do code review

- Arquivos: `modules.json`, `strings.json`, `docs/{BALANCE,DECISIONS}.md`, `Account.cs`, `Builds.cs`, `Content.cs`,
  `CoopSession.cs`, `Profile.cs`, `Simulation.cs`, `State.cs`, `DamageSystem.cs`, `BuildScreens.cs`, `LocalRoom.cs`,
  `Screens.cs`, testes.
- Achados:
  - **R2-1, Blocker**: `ThePauseShowsEachKindAndTheSlots` falha nos 6 tamanhos (`ScreenTests.cs:277`): espera "1/2" e
    vem "1/3". O save do teste não tem `accountVersion`, vira `LegacyUnlocked` e ganha o 3º espaço. O workflow de
    publicação roda esse grupo, então não publicaria.
  - **R2-2, Important**: `Profile.Parse` marca como legado um save que acabou de ser zerado. `Usable()` chama
    `StartOver()` para versão antiga e põe `Version = CurrentVersion`; logo depois `p.Version == CurrentVersion` é
    verdadeiro e o perfil zerado ganha tudo liberado. Guardar a versão original antes de `Usable()`. `StartOver()`
    também deveria limpar `LegacyUnlocked`.
  - **R2-3, Important**: importar um backup antigo passa por `Backup.Read`, que desserializa e chama só `Usable()`,
    sem a migração. Sem `accountVersion`, o campo fica 1 por padrão e `LegacyUnlocked` fica falso: perde heróis e
    espaços. A migração deveria ficar em um lugar usado pelos dois caminhos, com teste.
  - R2-4, Minor: uma build salva com arma ou melhoria bloqueada ainda ocupa vaga na contagem, mas o item não aparece na
    grade para ser retirado (`BuildScreens.cs`).
  - R2-6, Minor: `ConditionalBonus` percorre todos os itens a cada golpe (`Simulation.cs`), e agora não há teto de
    cópias. O total pode ser calculado em `RecomputeStats`.

### 6e5b19f: Gatilho dos itens confere com o efeito

- Arquivos: `Content.cs`, `Simulation.cs`.
- Achados:
  - R2-5, Minor: `trigger` e o `effect` das passivas agora são validados na carga, mas o comportamento continua saindo
    do atributo. Trocar o gatilho no JSON dá erro de carga em vez de mudar o jogo. Vale registrar isso como limite na
    especificação, que pede despacho genérico.
- Veredito: **OK with notes**.

## Resumo da rodada 1 (8 commits, b8eaaf6 a 0118973)

Testes no estado de `0118973`, em clone na nuvem (.NET 10.0.116, Linux): `rules` 577/577, `menus` 101/101,
`graphics` 50/50, `run` 101/101, `rest` 171/171. Total 1000, nenhuma falha. Build web/Switch não foi feito.

Corrigir antes do merge:

| # | Severidade | Problema | Commit |
|---|---|---|---|
| 1 | Blocker | Saves existentes perdem os heróis já liberados | 35236ef |
| 2 | Important | Quem comprou espaço na loja antiga perde um espaço | 35236ef |
| 3 | Important | Formato do co-op mudou sem subir `Protocol` | 35236ef |
| 4 | Important | Armas e melhorias bloqueadas continuam escolhíveis nas telas | 35236ef |
| 5 | Important | Sala local em cartão baixo não deixa mais escolher armas | 0118973 |
| 6 | Important | `kind/trigger/effect/condition` dos itens e passivas não são usados pelo código | fd035fc, cce0231 |
| 7 | Important | Sem testes para empilhamento de itens, passivas, correção da ult e migrações | fd035fc, cce0231 |

Revisado em 2026-12-31, por volta de 19:50 (America/Sao_Paulo).

## b8eaaf6: Especificacao da refatorada estilo Megabonk

- Arquivos: `CLAUDE.md`, `docs/MEGABONK_REFACTOR.md`.
- Resumo: especificação e regra de worktree por tarefa.
- Achados:
  - Nit: a especificação cita caminhos locais (`/home/igor-dev/...`) que não valem em outras máquinas.
- Testes: não se aplica.
- Veredito: **OK**.

## a58e3bd: sorte pela tabela, sem piedade, Tigrinho, teto de itens removido

- Arquivos: `content/{balance,cards,drops,protocols}.json`, `Offers.cs`, `Builds.cs`, `Content.cs`, `Profile.cs`,
  `Simulation.cs`, `State.cs`, `Tuning.cs`, ícones e testes de regras.
- Resumo: tabela de Sorte interpolada, raridade sorteada depois da carta, pesos iguais, fim da piedade e dos pisos de baú,
  `malware`/`algorithm` viram `tigrinho`.
- Achados:
  - Minor: quantidade fracionada. `RecomputeStats` usa arredondamento (`Simulation.cs` ~466), não "acumula até fechar um
    inteiro" como a especificação prefere. A carta mostra o ganho e o "antes > depois" arredondados, que podem não bater
    com o resultado. A especificação pede teste e não há.
  - Minor: o +1 de quantidade das cartas de arma (`Offers.Improve`) não é multiplicado pela raridade. Se for intencional,
    registrar na especificação.
  - Minor: `docs/BALANCE.md` linhas 72 e 100 ainda descrevem `rarityChances`, `moduleChances`, `powerUpWeight` e piedade.
  - Minor: `docs/DECISIONS.md` não foi atualizado em nenhum commit da branch (a especificação, seção 5, pede).
- Conferido sem problema: interpolação e limite em 1000%, sorteio só com `CardRng`, divisão 2/3 e 1/3 da faixa Rara,
  migração das builds salvas.
- Testes: `LuckTests`, `LevelRuleTests` e `UpgradeRuleTests` atualizados.
- Veredito: **OK with notes**.

## fd035fc: itens com efeitos variados

- Arquivos: `content/modules.json`, `Content.cs`, `Simulation.cs`.
- Resumo: campos novos nos itens e `ApplyItem` com empilhamento linear, hiperbólico e único.
- Achados:
  - Important: `Kind`, `Trigger`, `Effect` e `Condition` só são validados na carga (`Content.cs`), nenhum sistema os lê.
    Mudar `trigger` ou `condition` no JSON não muda o jogo. A especificação (seção 2, "Effect model") pede despacho
    genérico por esses campos. Na prática só `stat` e `stack` têm efeito. O `docs` marca a conversão como concluída.
  - Minor: `ApplyItem` usa `GroupBy/OrderBy` dentro de `RecomputeStats`, que roda no meio da partida (moeda, nível,
    reviver). Aloca memória a cada chamada.
- Testes: nenhum teste novo para hiperbólico, único ou cópias acima de 15.
- Veredito: **Needs changes**.

## cce0231: passivas inatas, ult do Marombyte e sobrevivência

- Arquivos: `content/{monsters,survival,ults}.json`, `Content.cs`, `UltSystem.cs`.
- Resumo: um objeto `passive` por herói; ult com recarga 60 s, 0,05 s por abate, invulnerabilidade de 0,15 s; curva de
  dano da sobrevivência de 12 para 6.
- Achados:
  - Important: a passiva é o mesmo par de atributos por nível com outro formato. `Passive.Effect` e `Passive.Trigger` não
    são lidos, e não vi `Passive.Name/Text` em nenhuma tela. A especificação (seção 3) pede mecânica real.
  - Minor: `damageCurve` afeta todos os heróis, não só o caso Marombyte/Tank. A medição do conserto tem 5 sementes.
- Testes: nenhum teste para a invulnerabilidade do salto nem para as passivas.
- Veredito: **Needs changes**.

## 35236ef: progressão da conta, espaços 2 a 4, co-op com 4

- Arquivos: `content/{account,balance,coop,shop,strings}.json`, `Account.cs`, `Profile.cs`, `CoopSession.cs`,
  `Screens.cs`, testes.
- Achados:
  - **Blocker**: saves existentes perdem heróis. Em `main`, `unlockContent` é 1, então todos os heróis estavam liberados.
    Aqui passa a 0 (`content/balance.json:77`) e `MonsterOpen` (`Profile.cs:319`) ignora `Missions` e o que já foi jogado.
    Um save com pouco Ouro guardado volta a ter só Brasito e Voltik. A especificação (seção 4) manda preservar o
    conteúdo liberado.
  - Important: `Profile.cs:231` converte só o Ouro em caixa. O Ouro já gasto na loja não conta para o nível da conta.
    A especificação fala em "Ouro acumulado"; vale somar o preço das compras salvas em `Bought`.
  - Important: espaço comprado perde valor. Antes: 3 base + 1 comprado = 4. Agora: 2 base + 1 comprado = 3 enquanto o
    nível da conta não der o 3º (`Profile.cs:328`).
  - Important: `WriteGuest/ReadGuest` ganharam `LockedIds` (`CoopSession.cs:1327`), mas `Protocol` continua 5
    (linha 27). O host lê os convidados antes de comparar o hash das regras; um convidado antigo gera erro de leitura,
    que é engolido, e fica sem o aviso de "atualize o jogo". Subir para 6.
  - Important: nada em `src/Game.Engine` consulta `WeaponUnlocked/UpgradeUnlocked`. A tela de build deixa escolher arma
    ou melhoria bloqueada, que depois nunca é oferecida. A especificação pede mostrar liberado e bloqueado.
  - Minor: `unlockMonster` em `strings.json` e o campo `unlock` de `monsters.json` ficaram sem uso na tela de heróis.
  - Minor: `Account.LevelOfSlot` usa `MaxLevel + 1` e `UnlockLevel` usa `MaxLevel` quando não acham (`Account.cs`).
- Testes: `AccountTests` cobre ciclo, nível e bloqueios. Falta migração de save antigo com heróis e espaços comprados.
- Veredito: **Needs changes**.

## 399bb5c: documentação e laboratório

- Arquivos: `docs/BALANCE*.md`, `docs/MEGABONK_REFACTOR.md`, `tools/Balance/*`.
- Achados:
  - Minor: os números registrados estão longe dos alvos (parado 60 s: 10 a 97 sobreviventes em 100, alvo 0; Normal até
    88,7%, teto 80%). A calibração está marcada como adiada; não liberar antes dela sem o Igor saber.
  - Minor: o status diz que itens e passivas foram convertidos, o que só vale para os dados (ver fd035fc e cce0231).
- Testes: o laboratório compila junto com a solução; os cenários não foram rodados nesta revisão.
- Veredito: **OK with notes**.

## 04ba56a: testes de tela para as novas regras

- Arquivos: `strings.json`, `Screens.cs`, `ControllerTests.cs`, `ScreenTests.cs`.
- Achados:
  - Minor: o teste de co-op local deixou de trocar a opção de 3 para 4 armas, já que só existe 4. Coerente com a regra.
- Testes: os grupos de tela passam.
- Veredito: **OK**.

## 0118973: layout do cartão local com 4 espaços

- Arquivos: `LocalRoom.cs`.
- Achados:
  - Important: quando a build é personalizada e o cartão não comporta três linhas (`custom && !all`), a linha de armas
    não é mais desenhada (`LocalRoom.cs`, `return rows == 3 && Weapons(at)`). Antes as armas entravam no lugar do
    personagem. Nesses tamanhos não há como escolher as armas na sala local.
- Testes: passam, mas nenhum cobre a escolha de armas em cartão baixo.
- Veredito: **Needs changes**.

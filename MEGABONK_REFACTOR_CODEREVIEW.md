# Revisão de código: megabonk-refactor

Last reviewed commit: 0118973
Current branch checked: megabonk-refactor
Review window: 2026-12-31 19:33 a 21:33 (America/Sao_Paulo)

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

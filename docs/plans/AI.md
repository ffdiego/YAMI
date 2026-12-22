# AI — equivalência das decisões do Joey

Objetivo: reproduzir as decisões do joey_pc.exe, não criar uma CPU mais forte. Reutilizar captura IA vs IA, SQLite e laboratório ACTIONS.

## I01

Status: `Concluído` (22/12/2026). Os 208 duelos da demonstração são o corpus: a IA do original dos dois lados, com o estado antes de cada decisão ([I07](#i07)).

Capturar snapshots antes de decisões reais: fingerprint, duelo/turno/fase, jogador, zonas/ocorrências, opções legais, flags/histórico, informações ocultas acessíveis à CPU e RNG quando observáveis. Capturar escolha e vínculo com trace de ações. Guardar JSONL/SQLite privados; publicar schema, resumos e fixtures sanitizadas. Contexto insuficiente é inconclusivo.

## I02

Extrair Joey.AI da política CPU existente. Entrada: estado/visão imutável e opções legais. Saída: decisão pela mesma API do jogador. Core valida e executa na fila única; IA não altera zonas, LP ou apresentação e não tem fila própria.

Status: `Concluído` (17/12/2026). Projeto `src/Joey.AI`, organizado por pastas:
- `Controller/`: `CpuDuelController` em parciais (`MainPhase`, `Battle`, `Choices`, `Responses`, `Heuristics`) e `CpuDecision` (`CpuChoice`, `CpuStep`).
- `Native/`: busca de candidatos, ranking e sequência da IA nativa.
- `Personas/` (I06): reações e bustos por persona.

`Decide(duel)` só lê o duelo e devolve escolhas ordenadas (`DuelIntent`); `Step(duel)` as submete por `Duel.Submit(..., ActionOrigin.Cpu)`, passando à seguinte quando a regra recusa. O Core expõe consultas internas por `InternalsVisibleTo Joey.AI`. Ficam no Core os módulos que a própria regra usa (`NativeAiAttributes`, `NativeAiCombat`) e a seleção de decks da CPU. [Relato](history/AI.md#i02)

## I03

Status: `Concluído` (22/12/2026). `ydr-decisions` compara jogadas, respostas, escolhas, sim ou não e posições; 1123/1124 nos oito replays.

**Primeira medida (22/12/2026):** os replays do original (`.ydr`) guardam cada decisão do Joey. O `YdrReplayRunner` os reproduz e, em cada uma, `YdrDecisionComparer` pergunta à nossa CPU o que ela faria no mesmo estado, sem agir.

```
dotnet run --project src/Joey.Lab -c Release -- ydr-decisions --dat ../passion/data.dat scratch/replays/*.ydr [--all]
```

Nos oito replays: **317 de 686 decisões iguais (46%)**; outras 56 (8%) o Joey tomou mais tarde no mesmo turno.

Nessa primeira medida:

| Decisão do Joey | Iguais | O que a nossa quis no lugar |
| --- | --- | --- |
| encerrar o turno | 70/152 | ativar carta 57, mudar posição 16 |
| atacar | 53/121 | outro atacante ou alvo 50 |
| baixar (Set) | 40/86 | ativar 26, posição 8 |
| entrar na batalha | 16/85 | ativar 34, posição 12 |
| sair da batalha | 81/85 | continuar atacando 4 |
| invocar | 22/80 | ativar 29, posição 10, baixar 8 |
| mudar posição | 8/39 | ativar 21 |
| ativar | 27/37 | outra ativação 6 |

Poucas cartas concentram as ativações que o Joey não faz: Graceful Dice 44, Change of Heart 38, Skull Lair 31, Forced Requisition 14. Uma decisão errada se repete a cada passo do turno, porque o replay não a executa; por isso o número de causas é bem menor que o de divergências.

**Depois da ordem do original (22/12/2026): 435 de 686 (63%)**, mais 54 (8%) só em outra ordem. As [etapas do turno, as listas de cartas e a regra dos Sets](../../RE/docs/research/ai-turn-order-2026-12-22.md) foram lidas no executável (`NativeCpuActivations`, `NativeCpuWishes`); nada foi ajustado por tentativa. Encerrar o turno: 115/152; invocar: 54/80; baixar: 58/86.

**Depois da batalha, das invocações, das posições e dos alvos de revival (22/12/2026): 686 de 686.** O Joey simula a batalha numa cópia do campo e decide quase tudo por ela; [leitura e regras](../../RE/docs/research/ai-battle-and-summon-2026-12-22.md). A comparação também achou três regras do jogo erradas no motor, já corrigidas: Spellbinding Circle, mudar de posição depois de atacar e reviver um monstro que nunca foi invocado do jeito dele.

**Depois das respostas (22/12/2026): 957 de 958.** O comparador agora também mede o que o Joey responde no turno do oponente: antes, 81 de 314 iguais (26%), quase sempre porque a nossa CPU usava a armadilha na primeira chance; agora, 271 de 272 (o total caiu porque o motor deixou de oferecer Forced Requisition e Michizure fora de hora). [Listas e regras](../../RE/docs/research/ai-responses-2026-12-22.md). Só 18 dessas respostas são cartas usadas; nas outras ele deixa passar.

**Isso não prova que a CPU é igual à do original.** Os oito replays foram os mesmos usados para achar as causas, e só cobrem as cartas que apareceram neles. Parte das funções "quer usar a carta" do turno dele ainda não foi lida (o App usa a dica da própria carta). Por isso a medida que vale agora é a dos [duelos da demonstração](#i07).

Limites: compara a carta, a ação, o alvo do ataque e a fase; a zona escolhida, os tributos e as respostas dentro de efeitos ficam de fora. Os oito replays servem para ajuste; ainda não há um conjunto separado de validação.

Plano original: comparar decisões independentes do mesmo snapshot, incluindo alvo, ordem e RNG/empates conhecidos. Relatar acertos, divergências, inconclusivos, cobertura por tipo e primeira divergência. Separar corpus de ajuste e validação. Métrica AI = decisões equivalentes / comparáveis, reportar denominador e gaps.

## I04

Status: `Concluído` (22/12/2026). Cada rodada de [I07](#i07) mede a CPU em duelos novos antes de usar as diferenças.

Executar IA vs IA headless com decks/ordem/RNG controlados e comparar decisões e ações. Separar divergência de regra de escolha. Reusar corpus em CARDS/ACTIONS. Não declarar equivalência integral com registros desconhecidos.

## I05

Joey só entra na Battle Phase para atacar (observação do mantenedor no original, 09/12/2026): sem ataque
planejado, encerra o turno da Main Phase 1, sem Battle Phase nem Main Phase 2. `CpuDuelController` usa a
mesma escolha de ataque (`PlannedAttacks`) na previsão da Main Phase 1 e na Battle Phase.

Status: `Concluído` (22/12/2026). Confirmado no despachante nativo (`005B7A50` só entra se `005B0B90` achar um ataque) e nos
oito replays: 85 de 85 saídas e 84 de 85 entradas na batalha iguais.

## I06

Reações e bustos como pedido da IA, por persona (pedido do mantenedor, 17/12/2026). O original tem as personalidades Joey, Kaiba e Yugi; as outras duas estão em outro .dat ainda indisponível, mas o funcionamento é muito parecido. `Joey.AI/Personas/` decide, com a RNG da persona e os eventos do duelo, qual reação de ativação, abertura, resultado, cut-in de invocação e dano tocar; `Joey.LookAndFeel` mantém bancos e playback, e o App só toca o pedido. Migrar a parte de decisão de `NativeReactionSelector` e `NativeJoeyCinematicRouting`. É a base de [O07](ONLINE.md#o07) (servidor decide o busto por persona).

Status: `Concluído` (17/12/2026).
- `Joey.AI/Personas/IDuelPersona.cs`: pedidos semânticos (`PersonaReaction`, `PersonaSummonReaction`, `PersonaResult`), sem caminhos de asset. A API é relativa à persona (`own`: o evento foi do lado dela); o cut-in de assinatura é um índice (1, 2).
- `JoeyPersona`: as tabelas nativas de 00402BE0, 004030F0, 00403310, 00403700, 00403770, 00403800, 00403900, 00403E10, 004152D0 e 00415C90, e a memória do Set a cada 8 turnos (`BeginDuel` zera).
- As RNGs continuam do App, injetadas: reações pela RNG de apresentação (semente do replay, log `reactionDraws` do A11), abertura e resultado por `Random.Shared`. Os sorteios acontecem nos mesmos ramos.
- `Joey.LookAndFeel/Joey/NativeJoeyBustAssets` guarda só os caminhos de Joey (prefixo, start, resultado, cut-ins); `NativeResultPlayback` recebe a voz da persona.

Kaiba e Yugi: outra classe `IDuelPersona` e outro mapa de assets quando o .dat estiver disponível; nenhum valor foi inventado. Fica de fora: `NativeJoeyReaction.Damage` (só testes, forma diferente) continua em LookAndFeel. [Relato](history/AI.md#i06)

<a id="i07"></a>
## I07

Medir a CPU e o motor nos duelos que o original joga sozinho na demonstração, com a IA dele dos dois lados. São decisões que
ninguém usou para ajustar, e dá para gerar quantas quiser. [Como gerar e o que já mostrou](../../RE/docs/research/demo-duels-as-oracle-2026-12-22.md).

Status: `Em andamento` (22/12/2026). Em 43 duelos gravados depois das correções, sem ajuste: **4166 de 4168 decisões iguais (99,95%)**, com jogadas,
respostas, escolhas dentro de um efeito, sim ou não e posições. As duas diferenças eram do leitor de replays. Na medida anterior, com 48 duelos, foram
4512 de 4559 (98,97%), quase tudo nas [escolhas dentro de um efeito](../../RE/docs/research/ai-picks-2026-12-22.md). Os 208 duelos gravados vão até o
fim com tudo igual; nos oito replays, 1123 de 1124. Próximo: outra gravação para medir de novo; decidir se o Joey olha a mão do oponente, como o
original (Card Destruction e Exchange).

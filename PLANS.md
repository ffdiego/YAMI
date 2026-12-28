# PLANS.md — YAMI jogável primeiro

> **Meta:** completar a experiência de *Joey the Passion* em C# com regras reutilizáveis e apresentação clássica, usando o original como **oráculo sob demanda**. O código e a evidência já obtidos permanecem úteis.
>
> **Decisão 26/11/2026:** CARDS implementa rapidamente pelo DAT em YAMI.Cards; ACTIONS/VISUALS mantêm rigor nativo; AI reproduz decisões em YAMI.AI. Validação principal por duelos diferenciais e snapshots de decisões, sem exigir testes por carta.

## Foco atual

**Telas e jogo completo (desde 21/12/2026).** Com o A11 encerrado pelo mantenedor, a trilha UI foi concluída, salvo as reações dinâmicas ([E7](docs/plans/ENHANCEMENTS.md#e7)) nas Options. Próximo foco: a fidelidade das decisões do Joey (trilha AI, I01–I05). Validação do dia a dia: build, testes, `RE/scripts/duel_smoke.sh`, `RE/scripts/replay_regression.sh` e o harness de replay (`app_replay_timing.sh`) quando a apresentação do duelo mudar.

<a id="trilhas-de-trabalho-como-despachar-um-agente"></a>

## Como despachar um agente

Quatro trilhas com IDs estáveis: ACTIONS (fila/scheduler, console, traces), CARDS (regras e cobertura), VISUALS (fidelidade visual), AI (decisões CPU). As trilhas ONLINE (modo online, 04/12/2026) e ENHANCEMENTS (look and feel Enhanced opt-in, 11/12/2026) também têm IDs estáveis, mas não têm badge. Comandos: `continue o trabalho`, `continue o trabalho em <TRILHA>`, `faça <ID>` ou `/goal <objetivo>`. **Preferência (25/11/2026): um agente único, uma fatia ativa por vez, com objetivo explícito e execução autônoma.** As quatro trilhas são uma organização do backlog, não uma obrigação de paralelizar.

1. Ler Foco atual, Contrato da fila e a trilha pedida, se houver. Respeitar objetivo/ID explícito, gates e dependências; conferir PRs/branches ativos. Na dúvida, escolher a frente e o item Pronto ou Parcial com maior ganho funcional provável por esforço (desbloqueios, cobertura jogável, fidelidade, evidência disponível, risco e custo de validação). Executar dependências mínimas de outras trilhas sem delegação por padrão. CARDS começa por A08/C12 e pode implementar novas famílias imediatamente pela fila; C18 é consulta opcional.
2. Entregar uma fatia vertical pequena (regra → fila → integração jogável → manifesto; sem teste por carta).
3. Atualizar **apenas checkbox ao concluir, Status e Próximo passo** do item no PLANS.md. Estado detalhado do item em `docs/plans/<TRILHA>.md`; relato de fatia (PR, CI, evidência e limites) em `docs/plans/history/<TRILHA>.md`, sob o ID. Nunca acrescentar relatos a PLANS.md.
4. Achados novos viram IDs no fim da trilha; nunca renumerar ou reutilizar. Revisar bloqueios quando dependências fecharem.
5. Relatório curto: comportamento, testes, limitações, próximo ID sugerido. C12 exige inventário do legado restante e lacunas de cobertura, sem meta de linhas. Em `/goal`, continuar autonomamente após cada checkpoint até alcançar o objetivo ou um limite real; se bloqueado, registrar a pendência e escolher outra fatia útil compatível com o objetivo.

Status: `Pronto`, `Em andamento`, `Bloqueado por X`, `Aguardando evidência`, `Parcial`, `Concluído`. Uma sessão escritora por vez na main; ver [Colaboração](docs/agents/autonomy-and-git.md#colaboração).

## Badges das quatro frentes

ACTIONS: marcos A concluídos / marcos A numerados (não porcentagem de opcodes); regenerar `python RE/scripts/publish_actions_progress.py` após mudança na trilha. CARDS: Done+Verified / 771 cartas e contagem de Partial separada, `python RE/scripts/publish_playability.py`. VISUALS: Draw implementadas inclusive Partial / Draw identificadas, `python RE/scripts/publish_visual_coverage.py`. Cada métrica tem seu próprio denominador e não é estimativa de esforço restante. O workflow publica os JSONs automaticamente; commitar os gerados atualizados, nunca ajustar percentuais manualmente.

AI: decisões equivalentes / comparáveis, com cobertura e inconclusivos separados; publicar badge somente quando houver corpus e comparador. Duelos equivalentes / comparáveis é métrica global.

## Regras de priorização

1. Priorizar o que o jogador consegue fazer de verdade; fatias verticais pequenas, não número de callbacks. Na ausência de prioridade explícita, maximizar ganho funcional provável por esforço e franquia, privilegiando desbloqueios reutilizáveis e trabalho validável; não alternar frentes só por equilíbrio de badges.
2. CARDS: descrição do DAT local e regras da edição Joey; efeitos por família em YAMI.Cards. Sem teste, callback, pesquisa ou documento individual obrigatório. Ghidra sob demanda para divergências. Atualizar manifesto com cobertura e limitações.
3. Done significa implementada e integrada no escopo jogável anunciado, não verificada; Verified exige comparação nativa. Testes por carta e comparadores legados são históricos, fora da execução padrão; não manter por obrigação. CI mantém build, infraestrutura, scheduler, visual e duelos diferenciais. Não apagar evidência.
4. Core independente de Frida e tempo de animação, mas ordem e granularidade seguem a fila nativa. Preservar laboratório de RE.
5. Visual: pixels, dimensões, orientação, recursos, composição, contadores e duração originais ([meta](docs/architecture/visual-fidelity-goal.md)); assets DAT em runtime, caches permitidos, sem placeholders finais, preservar quadros intermediários.
6. Debug só com `--dev`; F3/botão/menu; controles essenciais não somem. Revisar 800×600 com e sem debug.
7. VISUALS assembly-first: priorizar efeitos ainda Pending no duelo. Confirmar gatilhos, sprites, geometria, sequência e gates pelo assembly; aceitar blending e cores aproximados no Raylib quando visualmente adequados. Refinar pixels depois da cobertura, sem bloquear novas famílias por precisão de cor. [Backlog](RE/docs/research/visual-assembly-first-backlog-2026-11-22.md).
8. **Melhorias ficam para depois da validação.** Evitar generalizações e arquitetura além da fatia necessária.

<a id="espinha-dorsal-a-fila-de-ações-scheduler"></a>

## Contrato da fila de ações

Contrato e evidência: [action-queue.md](docs/architecture/action-queue.md); contexto integral em [ACTIONS](docs/plans/ACTIONS.md#contexto-espinha-dorsal-da-fila).

Estes pontos são o contrato de ACTIONS. Itens que dependem de hipótese estão marcados para confirmação em `A01`.

1. Toda mudança de estado **observável** (comprar, invocar, setar, destruir, mão/campo → cemitério, dano/cura, virar, mudar posição) é um **comando tipado** na fila. Regras não movem cartas entre zonas fora da execução de um comando.
2. **Um comando ativo por vez.** O próximo só é retirado depois que o ativo termina (incluindo o gate visual).
3. **Efeito com vários eventos enfileira um comando por evento**, cada um executado isoladamente (ex.: destruir 3 monstros = 3 comandos de destruição em sequência, cada um visível).
4. **Nenhuma ação é invisível.** Não existe "teletransporte" de estado só para economizar animação; perfis Fast/Instant (`YAMI.LookAndFeel`) encurtam a duração, mas **não** mudam a ordem nem a quantidade de comandos.
5. **Continuações:** efeitos que dependem do resultado de um comando, ou de uma escolha do jogador, retomam depois, via nova passagem — sem recursão e sem resolver tudo em um passo.
6. **O gate de apresentação é injetável.** O `YAMI.Core` define comandos e espera uma liberação; o `YAMI.App` libera quando a animação termina; modo headless/IA vs IA libera na hora. **A mesma sequência de comandos nos dois casos.**
7. **Log de comandos comparável com o trace nativo** (opcode, lado, argumentos), para comparar duelos entre C# e Joey.
8. O estado de jogo muda **na execução** do comando, não no enfileiramento (confirmado para CE/CF/8E; LP pode mudar durante o Update nativo, com comando ainda ativo). A generalização é contrato C#, não prova de todos os handlers; granularidade maior exige justificar que nenhum intermediário observável desaparece. Ver [A01](docs/architecture/action-queue.md).

**Fronteira VISUALS/ACTIONS:** ACTIONS liga a fila e o gate; VISUALS entrega LookAndFeel independente e Draws sem segunda fila. Nem toda Draw corresponde a comando: HUD, hover e persistentes podem atualizar independentemente. Visível não significa bloqueante; CanComplete é consulta; capturar snapshot de remoção antes da execução; evitar emissão dupla. [Detalhes](docs/plans/ACTIONS.md#fronteira-visuals--actions-a03-decisão-do-mantenedor).

## Trilha ACTIONS

### Itens da trilha ACTIONS

- [x] **A01 — Consolidar o contrato do scheduler.** Status: `Concluído`. Contrato publicado em [action-queue.md](docs/architecture/action-queue.md). [Detalhes](docs/plans/ACTIONS.md#a01)
- [x] **A02 — `ActionQueue` e comandos tipados no `YAMI.Core`.** Status: `Concluído`. ActionQueue, dez comandos tipados e identidade por ocorrência; migração restante A06/C12. [Detalhes](docs/plans/ACTIONS.md#a02)
- [x] **A03 — Eventos de apresentação tipados ligados à fila.** Status: `Concluído`. Gate por comando e prévia de ativação/invocação; [contrato](docs/architecture/action-presentation.md). [Detalhes](docs/plans/ACTIONS.md#a03)
- [x] **A04 — Console de duelo no `YAMI.App`.** Status: `Concluído`. Console App/Lab compartilhado; [contrato](docs/architecture/duel-console.md). [Detalhes](docs/plans/ACTIONS.md#a04)
- [x] **A05 — Trace de comandos comparável.** Status: `Concluído`. Trace comparável compra → invocação → ataque → dano; [contrato](docs/architecture/native-replay-scenarios.md). [Detalhes](docs/plans/ACTIONS.md#a05)
- [x] **A06 — Quebrar `Duel` em motor + fila.** Status: `Concluído` (22/12/2026). Toda mudança de estado de um duelo passa pela fila; uma pausa é só a escolha de uma carta ou de uma Fusão em aberto (`Duel.Halted`). [Detalhes](docs/plans/ACTIONS.md#a06)
- [x] **A07 — Turno e fases como comandos/estágios da fila.** Status: `Concluído` (22/12/2026). Todas as fases passam pela fila; opcodes `50`..`55` ligados às fases pelos bytes do executável, e o ciclo confere em 8 replays e 454 duelos. [Detalhes](docs/plans/ACTIONS.md#a07)
- [x] **A08 — Extrair `YAMI.Cards` e definir `EffectContext`.** Status: `Concluído` (22/12/2026). `YAMI.Cards` guarda as cartas e o `EffectContext`; as famílias por ID viraram classes no A10. [Detalhes](docs/plans/ACTIONS.md#a08)
- [x] **A10 — API de cartas por classes e passos genéricos.** Status: `Concluído` (22/12/2026). Toda carta com efeito é uma classe; guia em card-api.md. No Core ficam as tabelas do original: receitas de Fusão, pares de Ritual, Exodia, Destiny Board. [Detalhes](docs/plans/ACTIONS.md#a10)
- [x] **A11 — Replays `.ydr` do original como gabarito.** Status: `Concluído` (21/12/2026, encerrado pelo mantenedor). Os 8 replays fecham em Match no Lab e no App; a diferença de tempo média por intervalo fica em torno de 1 atualização (1/60 s). Fica registrado, sem trabalho previsto: a passada única do scheduler por quadro e três lacunas de amostra única. [Detalhes](docs/plans/ACTIONS.md#a11)
- [x] **A12 — `ydr-replay` cego dentro dos blocos de batalha/efeito.** Status: `Concluído`. Em cada segmento, o `ydr-replay` compara a carta que o ataque revela (`0x35 0x80 0x75`) e o FLIP ativado na batalha (`0xAD`) com o trace do motor (`RevealBattleDefenderCommand` + defensor do cálculo, `RunBattleFlipCommand`). Divergência do tipo `battle-block`. Os 8 replays estão como na baseline. Sem a correção da Magician of Faith, o perdi diverge (`expected (none), got flip 427`). [Detalhes](docs/plans/ACTIONS.md#a12)
- [x] **A09 — Laboratório diferencial de duelos.** Status: `Concluído` (22/12/2026). O `ydr-replay` repete duelos reais do original e compara colocações, dano, LP e batalhas: os 8 replays e os 454 duelos da demonstração fecham até o fim, e o App toca os replays pela mesma fila (A11). Os que param seguem em [I07](docs/plans/AI.md#i07). [Detalhes](docs/plans/ACTIONS.md#a09)

## Trilha CARDS

> Novos efeitos somente pela fila em YAMI.Cards; C12.1 não bloqueia expansão. DAT primeiro, validação diferencial posterior. [Histórico](docs/plans/CARDS.md#histórico-concluído-sem-id)

- [x] **C01 — Taxonomia de efeitos por texto local.** Status: `Concluído`. Taxonomia local concluída: 264 sem efeito, 433 fila/resposta, 72 revisão, duas candidatas triviais. [Detalhes](docs/plans/CARDS.md#c01)
- [x] **C02 — Lotes triviais por família.** Status: `Concluído` (22/12/2026). Todas as cartas do catálogo têm classe (771/771). [Detalhes](docs/plans/CARDS.md#c02)
- [x] **C03 — Monstros de efeito restantes (193 Effect).** Status: `Concluído` (22/12/2026). Todos os monstros de efeito têm classe (771/771). [Detalhes](docs/plans/CARDS.md#c03)
- [x] **C04 — Equipamentos `P025`.** Status: `Concluído` (22/12/2026). Equipamentos completos; o caminho antigo saiu com o C12. [Detalhes](docs/plans/CARDS.md#c04)
- [x] **C05 — Curas/danos adicionais em tabelas de efeitos.** Status: `Concluído` (22/12/2026). Curas e danos são classes (`LifePointSpells.cs`). [Detalhes](docs/plans/CARDS.md#c05)
- [x] **C06 — Demais armadilhas e janelas de resposta/correntes.** Status: `Concluído` (22/12/2026). Armadilhas, respostas e correntes pela API de classes, com as janelas do original; 771/771. Divergências novas entram por [I07](docs/plans/AI.md#i07). [Detalhes](docs/plans/CARDS.md#c06)
- [x] **C07 — Gatilhos de cemitério/batalha e refinamento de FLIP.** Status: `Concluído` (22/12/2026). Gatilhos de Cemitério, de batalha e FLIP pela fila. [Detalhes](docs/plans/CARDS.md#c07)
- [x] **C08 — Ampliar Morphing Jar #2.** Status: `Concluído` (22/12/2026). Fusões voltam ao Fusion Deck, monstros tomados voltam ao Deck do dono e tokens somem sem contar (`0058C4C5`). [Detalhes](docs/plans/CARDS.md#c08)
- [x] **C09 — Rituais (`P269`).** Status: `Concluído` (22/12/2026). Rituais e os efeitos de Relinquished prontos; o ritual da Relinquished foi conferido num replay. [Detalhes](docs/plans/CARDS.md#c09)
- [x] **C10 — Fusões restantes.** Status: `Concluído` (22/12/2026). Fusões completas, com substitutos e Fusion Gate. [Detalhes](docs/plans/CARDS.md#c10)
- [x] **C11 — Casos emblemáticos.** Status: `Concluído` (22/12/2026). Exodia, Relinquished, Destiny Board e Scapegoat prontos. [Detalhes](docs/plans/CARDS.md#c11)
- [x] **C12 — Eliminar toda resolução legada de duelo.** Status: `Concluído` (29/11/2026). Nenhuma resolução legada nem segunda fila de regras. Os produtores por catálogo de ID que restam migram para classes em A10. [Detalhes](docs/plans/CARDS.md#c12)
- [x] **C13 — Conferir os 264 Normal com o DAT real.** Status: `Concluído`. 264 Normal validados com DAT real. [Detalhes](docs/plans/CARDS.md#c13)
- [ ] **C14 — Confirmar Sea Serpent `classCode=5` e testar P036 em duelo real.** Status: `Adiado`. Sea Serpent confirmado no DAT; comparação P036 em duelo nativo preservada, sob demanda. [Detalhes](docs/plans/CARDS.md#c14)
- [ ] **C15 — Fatias `Verified`.** Status: `Adiado`. Comparações por família e interações em duelos dirigidos após massa crítica; antecipar divergências materiais. [Detalhes](docs/plans/CARDS.md#c15)
- [ ] **C16 — Seletor de custo de invocação especial por banimento.** Status: `Parcial`. Comparar o seletor do tabuleiro com o original; efeitos pós-invocação restantes depois. Produtores UI/CPU/console já feitos pertencem a C16, não ao C12. [Detalhes](docs/plans/CARDS.md#c16)
- [x] **C17 — Controle de Dark Necrofear e Prohibition.** Status: `Concluído no sandbox`. Dark Necrofear (C06) e Prohibition (21/12, rotinas `00595F20`/`0059D370`/`0056B440` decodificadas, sem captura) completas; 771/771. [Detalhes](docs/plans/CARDS.md#c17)

- [x] **C19 — Mirror Force sob a Royal Decree do mesmo jogador.** Status: `Concluído`. Royal Decree só nega efeitos de Armadilhas (`00598D70`/`00598C40`); a ativação só é recusada pelo Jinzo (`0057EAC0`). A Armadilha negada resolve sem efeito. perdi-por-cartas em Match 1179/1179. [Detalhes](docs/plans/CARDS.md#c19)
- [x] **C20 — Defensor virado diferente do original no esgota-cartas.** Status: `Concluído`. No esgota-cartas, o problema era o pareamento da régua: `difflib` foi trocado por uma LCS verdadeira (158/158 âncoras). No perdi-por-cartas, a Magician of Faith não ativa o FLIP sem Magia no Cemitério (`00582860`), via o gancho `FlipMonster.FlipActivates`. [Detalhes](docs/plans/CARDS.md#c20)
- [x] **C21 — Sword Hunter sem efeito.** Status: `Concluído`. A Sword Hunter (1327) não tinha classe. Agora equipa, no fim da Battle Phase, o monstro que destruiu em batalha (+200 de ATK por monstro equipado). Achado no caminho: o pedido de vítima procurava o Cemitério por valor e errava com uma cópia no outro Cemitério. perdi −419 → −357. [Detalhes](docs/plans/CARDS.md#c21)
- [x] **C22 — Armadilhas que o jogo não oferecia.** Status: `Concluído` (28/12/2026). Destruction Punch ganhou a janela dela, depois do cálculo de ATK/DEF, com alvo virado ou não; DNA Surgery, Solemn Wishes, Waboku, Mirror Wall e Spellbinding Circle são oferecidas em qualquer janela que aceite uma armadilha. [Detalhes](docs/plans/CARDS.md#c22)
- [x] **C23 — Condições e efeitos relidos carta a carta.** Status: `Concluído` (28/12/2026). Cerca de 30 cartas corrigidas contra as funções do original: Type Zero Magic Crusher, Last Will, Shift, Fairy Box, Bagworm, Ground Collapse, De-Fusion e várias condições de uso. [Detalhes](docs/plans/CARDS.md#c23)
- [ ] **C18 — Triagem de risco por slots de callback e mecânica.** Status: `Parcial`. Aplicar o cruzamento C01 local na revisão semântica por família. [Detalhes](docs/plans/CARDS.md#c18)

## Trilha VISUALS

> Assembly-first; apresentação das ações ligada à fila, sem confundir Draws independentes com comandos. [Histórico](docs/plans/VISUALS.md#histórico-concluído-sem-id). [Cobertura visual](docs/architecture/VISUAL_COVERAGE.md).

- [ ] **V01 — Instrumentação Frida: tabela de cosseno e log de Draw.** Status: `Parcial`. Validar coleta 34 dos blits da espada no Windows e ampliar para as demais famílias. [Detalhes](docs/plans/VISUALS.md#v01)
- [ ] **V02 — Contrato nativo de renderização da carta.** Status: `Parcial`. Fechar lados, rotação, pivô e posição ATK/DEF. [Detalhes](docs/plans/VISUALS.md#v02)
- [ ] **V03 — Sprites originais no lugar de placeholders.** Status: `Parcial`. Validação DAT passa. Investigar os controles transitórios de seleção e descarte. [Detalhes](docs/plans/VISUALS.md#v03)
- [ ] **V04 — Troca de sprite da espada de ataque.** Status: `Parcial`. Comparar pixels e verificar o recorte superior. Correlacionar a sequência inteira com o perfil battle. [Detalhes](docs/plans/VISUALS.md#v04)
- [ ] **V05 — ATK/DEF em monstros no campo.** Status: `Parcial`. Chave e intensidade RGB565 ligadas ao renderer; validar frames pareados e retorno à base. [Detalhes](docs/plans/VISUALS.md#v05)
- [ ] **V06 — LP flutuante por origem do dano/cura.** Status: `Parcial`. Slot do combate comum ligado à fila. Mapear flags do dano especial, integrar hold e comparar gráficos/cadência. [Detalhes](docs/plans/VISUALS.md#v06)
- [ ] **V07 — Aviso de mudança de jogador/turno.** Status: `Parcial`. Texto e giro integrados; alpha do YGA e cor pela perspectiva como no original (V07.3). Próximo: rasterizador `0051EBD0` e compositor. [Detalhes](docs/plans/VISUALS.md#v07)
- [ ] **V08 — Ícones e indicadores sobre cartas (`00419B70`, `0041A070`, `0041A3B0`).** Status: `Parcial`. Banco DAT confirmado; semântica A/B, compositor, integração e validação. [Detalhes](docs/plans/VISUALS.md#v08)
- [ ] **V09 — Cursor `Attack` na Battle Phase.** Status: `Parcial`. Elegibilidade conferida no duelo contra a CPU. Comparar precedência, hotspot e seleção de alvo com o original. [Detalhes](docs/plans/VISUALS.md#v09)
- [ ] **V10 — Cursores `SetAttack`/`SetDefense`.** Status: `Parcial`. Pulso próprio do cliente e hotspots integrados. Validar a escala e as variantes em janela. [Detalhes](docs/plans/VISUALS.md#v10)
- [ ] **V11 — Janela de seleção e fusão (foco de cobertura).** Status: `Parcial`. Chave RGB565 ligada aos fundos; validar capturas pareadas, ambos os lados, scroll e outras famílias. Validar as duas rotas de fusão. [Detalhes](docs/plans/VISUALS.md#v11)
- [ ] **V12 — Indicador de corrente desativada (`004531C0`).** Status: `Parcial`. Jinzo normal/especial ligado à fila; validar captura, demais gatilhos e compositor. [Detalhes](docs/plans/VISUALS.md#v12)
- [x] **V13 — `DebugOverlayEnabled` na UI.** Status: `Concluído`. [Detalhes](docs/plans/VISUALS.md#v13)
- [ ] **V14 — Auditoria visual da Alpha em 800×600.** Status: `Parcial`. Respostas e descarte auditados. Fechar composição da seleção e revisar sobreposição dos controles provisórios. [Detalhes](docs/plans/VISUALS.md#v14)
- [ ] **V15 — Matriz de comparação por elemento visual.** Status: `Parcial`. Comparações pareadas com executável e log V01. [Detalhes](docs/plans/VISUALS.md#v15)
- [ ] **V16 — Demais Draws do inventário.** Status: `Parcial`. Validar a rota de saída após vitória e os gatilhos das demais famílias pendentes. [Detalhes](docs/plans/VISUALS.md#v16)
- [ ] **V17 — Cadência nativa de update/draw e blending.** Status: `Parcial`. Manter como pendências o caminho base 11→4, os recortes lateral e superior e a entrega do buffer no Windows. [Detalhes](docs/plans/VISUALS.md#v17)
- [ ] **V18 — Áudio e vozes.** Status: `Parcial`. Reação local de ativação ligada ao gate de voz. Validar reprodução com Voice.dat e comparar a ordem em execução. [Detalhes](docs/plans/VISUALS.md#v18)
- [ ] **V19 — Fidelidade sistemática das demais telas/efeitos.** Status: `Pronto`. Demais telas e efeitos depois de carta/ATK/DEF. [Detalhes](docs/plans/VISUALS.md#v19)
- [ ] **V20 — Banco coin (00457520).** Status: `Parcial`. Ponte A03 no console lab; ligar produtores reais, verificar reflexão, remap e blend. [Detalhes](docs/plans/VISUALS.md#v20)
- [ ] **V21 — Banco dice (00456B90).** Status: `Parcial`. Graceful Dice aciona o dado em duelo. Coletar comparação do produtor E2 e seguir com Skull Dice e Blind Destruction. [Detalhes](docs/plans/VISUALS.md#v21)
- [ ] **V22 — Remoção break (00450FD0).** Status: `Parcial`. Validar a apresentação do tributo e as exceções, caudas e composição das remoções. [Detalhes](docs/plans/VISUALS.md#v22)
- [ ] **V23 — Corrente (0041F870).** Status: `Parcial`. Indicadores CHAIN LINK seguem a corrente real do Core com o gate nativo; 5 updates por elo confirmados em Proton. Próximo: comparação pixel a pixel. [Detalhes](docs/plans/VISUALS.md#v23)
- [ ] **V24 — Destaque contextual affect (0040E260).** Status: `Parcial`. Affect no duelo para equipamento, campo, aura e restrições modelados; máscara aproximada. Completar contínuos e seletor 58. Viagem Equip em V32. [Detalhes](docs/plans/VISUALS.md#v24)
- [ ] **V25 — Ativação alternativa (00450AD0).** Status: `Parcial`. O aviso `0x73` aparece no duelo (Graverobber, Crush Card, Lightforce Sword). Próximo: comparar com captura nativa. [Detalhes](docs/plans/VISUALS.md#v25)
- [ ] **V26 — Exclusão (0043DBE0).** Status: `Parcial`. Efeito ligado a BanishCommand aplicado; confirmar transferência real à zona `0x0F` e despacho, variantes e som. [Detalhes](docs/plans/VISUALS.md#v26)
- [ ] **V27 — Layerfont A (00455FF0).** Status: `Parcial`. "DEMONSTRATION" pulsa no duelo que o jogo joga sozinho depois de 1800 updates parado no menu. Falta só comparar pixels com o original. [Detalhes](docs/plans/VISUALS.md#v27)
- [ ] **V28 — Layerfont B (00456360).** Status: `Parcial`. "Opponent making move" no duelo online. Próximo: comparar com captura nativa. [Detalhes](docs/plans/VISUALS.md#v28)
- [ ] **V29 — Ajuda (0045E4A0).** Status: `Parcial`. As 24 mensagens vêm do manifesto; o clique sem ação mostra a mensagem do motivo do Core (`RefusalReason`). Sem produtor: 10, 13–16, 21. Próximo: comparar a precedência com captura nativa. [Detalhes](docs/plans/VISUALS.md#v29)
- [ ] **V30 — Vija / Destiny Board (004584C0).** Status: `Parcial`. O espírito aparece a cada Spirit Message e escreve F-I-N-A-L antes do resultado. Próximo: comparar com captura nativa. [Detalhes](docs/plans/VISUALS.md#v30)
- [x] **V31 — Bust-up de reações do Joey.** Status: `Concluído` (22/12/2026). Todas as reações do Joey aparecem com busto e voz, agora também as de dano (`reaction06`, `10`, `12`) e a `08`, que só falavam. [Detalhes](docs/plans/VISUALS.md#v31)
- [ ] **V32 — Viagem de equipamento (00456740).** Status: `Parcial`. Validar gate/despacho de equipamento (57) e comparar em janela a viagem de transferência e retorno de controle. [Detalhes](docs/plans/VISUALS.md#v32)
- [ ] **V33 — Prompt nativo de ativação (sim/não).** Status: `Parcial`. Caixa sim/não nativa no lugar do painel provisório, conferida em Proton, também nas respostas a invocação/ataque. Próximo: avanços de glifo do GDI. [Detalhes](docs/plans/VISUALS.md#v33)
- [ ] **V34 — HUD de LP e carta em destaque.** Status: `Parcial`. Dígitos e barras de LP pelo `lifepoint.txt`; carta em destaque em (2,74). Próximo: placar de partida, efeitos de dano e transparência dos dígitos. [Detalhes](docs/plans/VISUALS.md#v34)
- [ ] **V35 — Ritmo entre ativação e resolução de uma resposta.** Status: `Parcial`. O brilho da ativação clareia a carta (`00450260`) e segura a fila pelos 20 updates do opcode 72. Próximo: mistura exata e comparação quadro a quadro. [Detalhes](docs/plans/VISUALS.md#v35)
- [ ] **V36 — Contagem e altura das pilhas (0043C980).** Status: `Parcial`. Contagem, sombra, degraus, topo deslocado, pilhas giradas do adversário e embaralhamento como no original. Próximo: comparação de pixels. [Detalhes](docs/plans/VISUALS.md#v36)
- [ ] **V37 — Consulta do cemitério e carta do topo no painel.** Status: `Parcial`. O clique na pilha abre a lista nativa do cemitério em modo consulta; o hover leva a carta ao painel. Próximo: rota nativa do hover da pilha e barra de rolagem original. [Detalhes](docs/plans/VISUALS.md#v37)
- [ ] **V38 — Ordem da destruição em batalha.** Status: `Parcial`. Dano e LP antes da explosão, FLIP e efeitos de dano antes dela, moldura do sorteio na mão em todo efeito que sorteia, e reação do Joey ao dano. Falta só a comparação quadro a quadro. [Detalhes](docs/plans/VISUALS.md#v38)
- [x] **V39 — Pergunta de ataque direto (dlg 0xDF).** Status: `Concluído no sandbox`. Pergunta de ataque direto (`005A1580`) com a janela sim/não nativa; a CPU declara direto sem pergunta. Falta comparação com o original. [Detalhes](docs/plans/VISUALS.md#v39)
- [x] **V40 — Pilha de cartas banidas.** Status: `Concluído no sandbox`. Pilha de banidas na região 0F com contagem, piscar, realce, lista `excludelist`, animação e som de exclusão. Falta comparação lado a lado. [Detalhes](docs/plans/VISUALS.md#v40)
- [x] **V41 — Cartas com arte de placeholder fora do pool.** Status: `Concluído`. Cartas com a arte de uma ficha sem serem ficha saem do pool (`CardArtwork.WithoutPlaceholders`): 775 cartas, as 771 dos packs mais 4 fichas.
- [ ] **V42 — Janela nativa de posição da invocação especial (dlg 0xF7).** Status: `Parcial`. Janela tipo 6 de posição (`004404E0`) nas invocações especiais que perguntam; a CPU decide como no original (I07). Setas e Enter como no original. O ponteiro vai sozinho à primeira escolha. Falta: sobreposição branca exata. [Detalhes](docs/plans/VISUALS.md#v42)
- [ ] **V43 — Giro e virada de carta assentada no campo.** Status: `Parcial`. Giro e virada pelo Update `00418B60` (8 updates, `card_open.wav`) em toda mudança de posição. A olhada da Bait Doll vira a carta Setada na zona de Magia/Armadilha e, se for Magia, a desvira depois do `0xF1` 15 (dois `card_open`). Próximo: sprite durante a virada, revelação de defensor em batalha e comparação quadro a quadro. [Detalhes](docs/plans/VISUALS.md#v43)
- [x] **V44 — Janela nativa de cara ou coroa (tipo 7).** Status: `Parcial`. Janela tipo 7 portada (moldura da V33 sem botões, dlg 0x38, duas moedas de `coin_rotate.bmp`, hover/piscar/fecho); Time Wizard já a usa. Próximo: captura Proton para conferir pixels e o lado da cara. [Detalhes](docs/plans/VISUALS.md#v44)
- [ ] **V45 — Escolha pela própria mão e sem destaque de elegíveis.** Status: `Parcial`. Descarte e escolhas da própria mão por clique na carta, sem painel; sem bordas de elegibilidade no campo. Próximo: cursor nativo da escolha e diálogo do prompt. [Detalhes](docs/plans/VISUALS.md#v45)
- [x] **V46 — Pilha do Fusion Deck e consulta.** Status: `Parcial`. Terceira pilha (região 0C, `005DB5D0`) desenhada pelo Draw `0043C980` sem contagem; o clique na própria abre `fusionlist` (modo 1). A do adversário nunca abre, como no original. Falta só comparar pixels. [Detalhes](docs/plans/VISUALS.md#v46)
- [x] **V47 — Janelas nativas arrastáveis.** Status: `Parcial`. `NativeWindowDrag` (0043E140) no sim/não, posição, moeda e listas nativas: clicar e segurar no corpo, fora dos controles, move a janela; limite de ¼ além da tela; cada janela nasce no meio. Próximo: conferir sob Proton se um clique sobre botão/carta também arrasta, e levar os botões provisórios das listas junto (V48). [Detalhes](docs/plans/VISUALS.md#v47)
- [ ] **V48 — Substituir UI simples do raylib no modo fiel.** Status: `Parcial`. Barra de rolagem nativa das listas portada (`NativeListScrollBar`: setas, trilha, caixa arrastável, repetição após 16 updates); listas com até 5 cartas ficam sem navegação, como no original. Confirmação das listas nativas sem botões (0043AD90): termina na última escolha, clique na escolhida desfaz, botão direito encerra listas "até N", posição pela janela tipo 6. Descarte de fim de turno: janela tipo 8 (00441210) com "Discard from your hand." e um verso mini por descarte pendente, escolha direto na mão (legenda e bolha removidas). Janela de OK (tipo 0) antes das listas de efeito do Cemitério, com a lista no modo de seleção (captura 94). Tributo: sim/não (dlg 0x01/0x02) e escolha no campo sem legenda; equipamento: OK (dlg 0x65) e escolha no campo. Textos de alvo por carta (`00592BB0`, 63 cartas de `00593440`) na janela de OK antes da escolha no campo. Botão direito do OK confirmado sem efeito (`0043F4D0`). Polymerization/Fusion Gate pelo fluxo nativo (`005921C0`): OK 0x5B, lista modo 6, OK 0x5C/0x5D, materiais clicados na mão/campo, botão direito recomeça. Materiais escolhidos levam o marcador vinculado de `fusion.txt` (`004874C0`/`004877F0`). Ordem do original: marcadores se soltam, materiais saem e só então a janela de posição (decisão `SummonPosition` do Core). Tributos: aura de `sacrifice.txt` segura em 128 (`004879A0`), clique repetido ignorado, botão direito repergunta o sim/não, liberada pela invocação (`00487B00`); Draw `004870B0` refeito (aura, brilho, estrelas, sem cópia da carta). Fusion Gate pelo cursor Activate (`005A08F0`, opção 8), sem legenda. Ritual pelo fluxo nativo (`005999D0`): magia ao Cemitério, janela tipo 9 com dlg 0xCF e estrelas (`00441B10`), cada clique legal paga na hora (`005995E0`), depois a posição. Cursor Activate sobre cartas baixadas ativáveis (mesmos predicados do clique). Descartes por efeito na janela tipo 8 (`005BCC70`), Cheerful Coffin com OK 0x29 e sim/não 0x28. Pedidos por carta das escolhas da mão (Chosen One, Yado Karu, Flute, Dust Tornado) pelo texto nativo com OK/sim-não, sem legenda. Elegant Egotist pela lista única mão+deck (OK 0x19, modo 6). Sorteio do Chosen One anunciado (dlg 0x108, passo `Announce`). Textos nativos das escolhas no campo de 13 cartas (`ChooseMonster.Prompt`) e sim/não de Penguin Soldier, Beast of Gilfer e Axe of Despair. Tributo por efeito (`005BCF00`, OK 0xEC) e Set do Dust Tornado (`005BCEE0`, OK 0x2E). Escolha na mão do oponente (Confiscation, Forceful Sentry) como no original: OK 0xF4 e a mão de face no lugar (captura Proton). Escolhas sem texto no original sem legenda; Greenkappa/Tornado Bird (0x71/0xA1) e espíritos elementais (sim/não 0xFA) sem o botão Done. Fissure em empate (OK 0x62). Kunai with Chain (equipar o próprio monstro, +500) e Skull Lair (sim/não 0x10E, contagem pela lista 0xA4, alvo 0x6D) na ordem do original. Oferta do início do turno não trava mais com a fase. Rigras Leever como o original (cada jogador descarta da própria mão). Kunai with Chain contra ataque com a janela de 3 opções (tipo 3, `0043FD20`) para humano e CPU, passo `ChooseOption`. Próximo: listas raylib de banimento fora do fluxo nativo; Unfriendly Amazon sem rotina nativa achada (precisa de captura); setas do teclado na janela de opções. [Detalhes](docs/plans/VISUALS.md#v48)
- [x] **V49 — Look and feel Enhanced: cartas em alta definição.** Status: `Movido para ENHANCEMENTS` (11/12/2026). Ver E1–E4. [Detalhes](docs/plans/VISUALS.md#v49)
- [ ] **V50 — Pedra, papel e tesoura antes do duelo.** Status: `Parcial`. Cena nativa (vtable `005DBB80`, Init `0045E670`, Update `00460640`) entre a abertura do Joey e o duelo contra a CPU: esteiras, caixas com o cursor, mãos, WIN, mão perdedora escurecida, empate repete, First/Second escolhido pelo vencedor (CPU sorteia), música `m_jyank.wav`, `cursor.wav`/`decide.wav`. O resultado vai para `Duel.ChooseFirstPlayer`; a CPU começa quando sai Second. Próximo: captura nativa sob Proton para comparar pixels/tempo; ramo de revanche e gate do warp `0047FC80` (saída: V51). [Detalhes](docs/plans/VISUALS.md#v50)
- [ ] **V51 — Transição do janken para o duelo e escurecimento do Duel Start.** Status: `Parcial`. Confirmado sob Proton: a saída offline `00461080` faz a persiana 0x2A do último quadro do janken para o tabuleiro do duelo (cena parada); o Duel Start liga o dim da cena do duelo (`00486290`/`004246F0`, velocidade 0x20): faixa escura cresce do meio até cobrir a tela, o logo roda só no escuro e, no contador 0x140, o dim sai e o deal começa. Portado (`NativeSceneWipe`, `NativeDuelDim`, `JankenScreen`, `DrawDuelOpening`). Quadros do App conferidos contra as capturas nativas (mesma sequência). Próximo: borda inferior exata da faixa (`004246F0`). [Detalhes](docs/plans/VISUALS.md#v51)
- [ ] **V52 — Transições menu → abertura e abertura → janken.** Status: `Parcial`. Tipos vistos sob Proton, passo 0x10: 0x20 (`00555570`, íris circular do centro, diâmetro (W+H)·nível>>8) ao sair do menu e 0x4B (`00557DE0` → `00558880`, faixas de 16 linhas de cima para baixo, escalonadas) da abertura para o janken. Portado (`NativeSceneWipe`, `SceneTransitionScreen`); a cena nova faz um Update/Draw e espera o fader. Conferido sob Proton (capturas privadas em `scratch/v52-proton/`): íris e faixas iguais, e o primeiro quadro do janken na transição já tem as caixas (não é preto). Próximo: o original sai do submenu Duel Mode (V53), não do menu principal. [Detalhes](docs/plans/VISUALS.md#v52)
- [x] **V53 — Submenu Duel Mode.** Status: `Concluído` (22/12/2026). Botões, troca de faixa e estrelas do Duelist Lv. com a animação e os tempos do original (`NativeTitleMenu`). [Detalhes](docs/plans/VISUALS.md#v53)
- [x] **V54 — Cena de invocação do Red-Eyes (`bust_up/summon.txt`).** Status: `Implementado`. `NativeSummonCutIn` + `SummonCutIn` portam Update `00414CF0`/Draw `00414DC0` (manifesto, máscara branca por cosseno, boca, letreiro por `00424E80`), o dim modo 6 (`00486290`, faixa do V51), `m_red.wav` até `0044BA00`, `gofuken.wav` e Joey_09/Joey_64. Silhueta preta, Joey e letreiro conferidos contra `iIfYWW`; 137 atualizações no App (original 121/137). Chainlink −308 → −171 (`oWe014`). Pendente: quadro exato da faixa de saída. [Detalhes](docs/plans/VISUALS.md#v54)
- [x] **V55 — Janelas de Atributo e Tipo (tipos 5 e 4).** Status: `Concluído`. Janelas portadas (`NativeIconChoiceDialog`, decisões `ChooseAttributes`/`ChooseMonsterType`); Earthshaker, DNA Surgery e The Regulation of Tribe completas; captura visual pendente. Pedidos nativos tipo 10 (Atributo, `00442640`, vtable `005DAEF8`) e o de Tipo (`00441C90`, vtable `005DAEC0`) decodificados na coleta 98; o Core já tem `ChooseAttributes` e o gancho `UseAttributeChooser`. Feito; Scroll of Bewitchment ainda depende de um Atributo efetivo no Core. [Detalhes](docs/plans/VISUALS.md#v55)
- [x] **V56 — Música do duelo segue os LP apresentados.** Status: `Concluído`. A troca por diferença de LP espera o fim da contagem na tela (`00408470` estágio 4 → `0044BA00` → `0044C320`). [Detalhes](docs/plans/VISUALS.md#v56)
- [x] **V57 — Sobra do turno anterior travava o aviso de Draw.** Status: `Concluído`. Um comando pendente admitido antes do avanço do turno (FinishFieldRemoval após escolha na End Phase) agora roda em vez de esperar o aviso, que esperava a fila: fim do travamento (App perdia online por tempo). Ordem nativa não investigada. [Detalhes](docs/plans/VISUALS.md#v57)
- [ ] **V58 — Embaralhamento da mão (0xC6).** Status: `Parcial`. O modo 5 dos objetos de carta da mão (`00406060`, `00418B60`, `00418EF0`) desenhado nos 32 updates: as cartas vão ao espelho de x=525 e descem (perto) ou sobem (longe) uma altura pelo cosseno, e trocam para a nova ordem no contador 0x100. Conferido no `chainlink-replay` sob Xvfb. Próximo: comparação de pixels com o original. [Detalhes](docs/plans/VISUALS.md#v58)
- [ ] **V59 — Apontador da carta escolhida no campo (0x08).** Status: `Parcial`. O `00404460` põe o objeto da carta no modo 1 (contador 0x100, 16 updates); o Draw `00418EF0` a acende dois updates sim, dois não, com segundo blit aditivo a 0x40 e a moldura de seleção. Desenhado e conferido no `jam` sob Xvfb (Tribute to the Doomed). As zonas bloqueadas ficaram na V60. Falta a comparação de pixels. [Detalhes](docs/plans/VISUALS.md#v59)
- [ ] **V60 — Ground Collapse no tabuleiro (chinka).** Status: `Parcial`. O objeto do campo (`00449330`, Draw `00449850`) desenha o desabamento nas Zonas de Monstro bloqueadas (chinka1→4, contador de 3 bits até 7, máscara de `00569FC0`/`00569E10`) e o apontador do `0x08` com 0x10000 (chinka_mark2/1 girando −4/−8 por `005F2FB4`, nos updates com `c & 2`). Conferido no `chainlink-replay` sob Xvfb. As marcas surgem depois do apontador, como no original. Falta só a comparação de pixels. [Detalhes](docs/plans/VISUALS.md#v60)
- [ ] **V61 — Interpolação das animações na taxa do monitor.** Status: `Parcial`. Passo fixo de 60 Hz separado do desenho; viagens de carta, espada do ataque, giros e mão interpolados (opção "Card motion"). Próximo: conferir num monitor acima de 60 Hz; depois avisos de fase. Opção futura: modo mais dramático. [Detalhes](docs/plans/VISUALS.md#v61)
- [x] **V62 — Carta da mão sob o mouse caía a cada ação da fila.** Status: `Concluído` (22/12/2026). A altura passou a ser da carta (`HandLift`), não da posição, e a fila não a zera mais. [Detalhes](docs/plans/VISUALS.md#v62)
- [x] **V63 — Cartas do deck para o cemitério (0x62).** Status: `Concluído` (24/12/2026). Cada carta viaja virada para cima, uma por uma, como no Needle Worm. Antes o jogo só esperava o tempo. [Detalhes](docs/plans/VISUALS.md#v63)
- [x] **V64 — Preto das imagens YGA e a sombra do cursor.** Status: `Concluído` (24/12/2026). Sombras e contornos pretos deixavam de ser desenhados: voltou a do Joey na abertura, entre outras. [Detalhes](docs/plans/VISUALS.md#v64)
- [x] **V65 — A carta excluída voa até a borda.** Status: `Concluído` (27/12/2026). Da mão e do Cemitério, como no original; Lightforce Sword com saída, seta e volta. [Detalhes](docs/plans/VISUALS.md#v65)
- [x] **V66 — Janela de opções, cartas que viram no caminho e cor do turno.** Status: `Concluído` (27/12/2026). A opção apontada fica marcada, atrás do próprio texto; o descarte do adversário vira em voo; azul é sempre o turno de quem joga. [Detalhes](docs/plans/VISUALS.md#v66)
- [x] **V67 — Rolagem das listas e cartas que saem da mão.** Status: `Concluído` (27/12/2026). A roda anda uma carta por passo, o Fusion Deck tem a corrente do original, e o motor diz por que cada carta deixa a mão. [Detalhes](docs/plans/VISUALS.md#v67)
- [x] **V68 — Cartas que saem inteiras do campo e virada do monstro atacado.** Status: `Concluído` (27/12/2026). Morphing Jar #2, Penguin Soldier, Nobleman of Crossout e Fusão com monstros do campo viajam; Sangan traz a carta do Deck; o monstro atacado de costas gira. [Detalhes](docs/plans/VISUALS.md#v68)
- [x] **V69 — Marcas das listas, carta mostrada na mão e quebra no Deck.** Status: `Concluído` (28/12/2026). As listas mostram dono, lugar, ATK/DEF e a ordem das escolhas; a carta que um efeito traz para a mão é mostrada de frente; Chain Destruction quebra as cartas no Deck. [Detalhes](docs/plans/VISUALS.md#v69)
- [x] **V70 — Fim do duelo com música, brilho em defesa e cartas guardadas na lista.** Status: `Concluído` (28/12/2026). O Joey reage ao dano antes de os LP caírem; vitória e derrota têm a música do original; o brilho de ativação deita com o monstro em defesa; a lista de fora do jogo mostra as cartas da Lightforce Sword e da Dimensionhole. [Detalhes](docs/plans/VISUALS.md#v70)
- [x] **V71 — Ícones de Tipo e Atributo sobre as cartas.** Status: `Concluído` (28/12/2026). DNA Surgery, The Regulation of Tribe e Scroll of Bewitchment mostram o que foi escolhido, e cada monstro tratado como outro Tipo ou Atributo também. [Detalhes](docs/plans/VISUALS.md#v71)
- [x] **V72 — Os dois movimentos que faltavam.** Status: `Concluído` (28/12/2026). A carta removida do Deck e a magia que volta ao Deck viajam. Todos os movimentos com viagem nos 468 replays têm animação. [Detalhes](docs/plans/VISUALS.md#v72)
- [x] **V73 — Quatro movimentos forçados no original.** Status: `Concluído` (28/12/2026). Mão para o Deck, troca entre mãos, volta da Dimensionhole e magia ou armadilha removida do jogo viajam. Monster Recovery segue as condições do original. [Detalhes](docs/plans/VISUALS.md#v73)
- [x] **V74 — Entrada da tela de título.** Status: `Concluído` (28/12/2026). Uma luz atravessa a placa e as letras do nome do jogo, o nome ganha cor e os botões entram. [Detalhes](docs/plans/VISUALS.md#v74)
- [x] **V75 — Topo do Deck e do Cemitério em movimento.** Status: `Concluído` (28/12/2026). A carta do Deck vira na pilha e fica exposta (Cyber Jar, Morphing Jar #2, Drill Bug). A escolhida no Cemitério vem para o topo e pisca (Soul Release, Monster Reborn). [Detalhes](docs/plans/VISUALS.md#v75)
- [x] **V76 — Seta das cartas banidas sob o Cemitério.** Status: `Concluído` (28/12/2026). [Detalhes](docs/plans/VISUALS.md#v76)

## Trilha AI

- [x] **I01 — Corpus de decisões nativas IA vs IA.** Status: `Concluído` (22/12/2026). Os 454 duelos da demonstração são o corpus: a IA do original dos dois lados, com o estado antes de cada decisão ([I07](docs/plans/AI.md#i07)). [Detalhes](docs/plans/AI.md#i01)
- [x] **I02 — Extrair YAMI.AI.** Status: `Concluído`. Projeto `src/YAMI.AI` (Controller/, Native/); `Decide` só lê e devolve intents, `Step` submete pela API comum. [Detalhes](docs/plans/AI.md#i02)
- [x] **I03 — Comparador de decisões.** Status: `Concluído` (22/12/2026). `ydr-decisions` compara jogadas, respostas, escolhas, sim ou não e posições; 1123/1124 nos oito replays. [Detalhes](docs/plans/AI.md#i03)
- [x] **I04 — Validação IA vs IA ponta a ponta.** Status: `Concluído` (22/12/2026). Cada rodada de [I07](docs/plans/AI.md#i07) mede a CPU em duelos novos antes de usar as diferenças. [Detalhes](docs/plans/AI.md#i04)
- [x] **I05 — Battle Phase só para atacar.** Status: `Concluído`. Sem ataque planejado, a CPU encerra o turno da Main Phase 1; confirmado no despachante nativo. [Detalhes](docs/plans/AI.md#i05)
- [x] **I06 — Personas e reações pedidas pela IA.** Status: `Concluído`. `IDuelPersona`/`JoeyPersona` em `YAMI.AI/Personas` decidem reação, abertura e resultado; o App só toca. Kaiba e Yugi em [I08](docs/plans/AI.md#i08); O07 usa a mesma persona no servidor. [Detalhes](docs/plans/AI.md#i06)
- [ ] **I07 — Duelos da demonstração como oráculo.** Status: `Em andamento`. O original joga sozinho com a IA dos dois lados e cada duelo vira um `.ydr`: 99,89% das decisões iguais em 289 duelos sem ajuste, escolhas dentro dos efeitos incluídas. Corrigido o que mostraram, os 454 gravados vão até o fim, com duas decisões diferentes em 44601. Próximo: outra gravação para medir de novo. [Detalhes](docs/plans/AI.md#i07)
- [x] **I08 — Kaiba e Yugi como adversários.** Status: `Concluído` (24/12/2026). Reações, vozes, abertura, resultado, cenas de cartas e decks dos jogos deles, escolhidos nas Options. [Detalhes](docs/plans/AI.md#i08)

## Trilha ONLINE

> Duelo online com servidor autoritativo (pedido de 04/12/2026), sem informação oculta por ora. WebSocket + JSON, intents tipados e espelho verificado por hash. [Arquitetura](docs/architecture/online-mode.md)

- [x] **O01 — `DuelSnapshot` + `StateHash`.** Status: `Concluído`. Snapshot observável + digest dos campos privados; hash igual entre processos em 30 duelos reais. [Detalhes](docs/plans/ONLINE.md#o01)
- [x] **O02 — Protocolo + `MatchSession` em processo.** Status: `Concluído`. `YAMI.Online`; CPU joga por intents; 60/60 partidas reais pelo protocolo iguais ao duelo direto. [Detalhes](docs/plans/ONLINE.md#o02)
- [x] **O03 — `YAMI.Server` WebSocket + lobby.** Status: `Concluído`. Handshake, salas, W.O. por desconexão; 10 partidas reais entre processos sem divergência. [Detalhes](docs/plans/ONLINE.md#o03)
- [ ] **O04 — Cliente online no App.** Status: `Parcial` (17/12/2026). Menu como no original: DUEL MODE → submenu de Duelo → 2-PLAYER DUEL (tela `j\lan_duel` pelo assembly; HOST abre jogo listado no servidor, GUEST lista e entra). Validado em Xvfb nos dois papéis contra o `online-bot`. Próximo: o mantenedor jogar com cliques humanos, App × App. [Detalhes](docs/plans/ONLINE.md#o04)
- [ ] **O05 — Resync, reconexão e desconexão.** Status: `Parcial`. Tempo de jogada de 5 min no `appsettings.json` (quem estoura perde). Log legível por partida em `match-logs/`. Falta resync e retomada. [Detalhes](docs/plans/ONLINE.md#o05)
- [ ] **O06 — CPU com persona como participante de rede.** Status: `Parcial` (rede feita: `persona` no `join`/assentos, `online-bot --persona`; faltam bustos). Joey, Kaiba e Yugi com a mesma IA; CPU de qualquer lado, CPU × CPU. [Detalhes](docs/plans/ONLINE.md#o06)
- [x] **O07 — Bustos decididos pelo servidor.** Status: `Concluído`. `PersonaDirector` (YAMI.AI) observa a fila do servidor e manda `cues` após cada `applied`; o cliente apresenta a jogada só com eles e toca as reações da persona do assento de lá (`CuedPersona`). Só um jogador da partida tem persona (o primeiro assento). Kaiba e Yugi também ([I08](docs/plans/AI.md#i08)). [Detalhes](docs/plans/ONLINE.md#o07)
- [ ] **O08 — Assistir partidas.** Status: `Parcial` (servidor e espectador headless `online-watch` feitos; falta a tela, após O04). `watch` com log completo da partida; lado de vista livre. [Detalhes](docs/plans/ONLINE.md#o08)
- [x] **O09 — Partidas na rede local, sem servidor.** Status: `Concluído` (24/12/2026). HOST abre a partida no próprio computador e GUEST a encontra na rede; com `MasterServer` no `appsettings.json`, os dois usam aquele servidor. Próximo: o mantenedor jogar entre dois computadores. [Detalhes](docs/plans/ONLINE.md#o09)

## Trilha ENHANCEMENTS

> Melhorias do modo `--enhanced`, o padrão desde 24/12/2026, fora da fidelidade nativa por definição; o Classic não muda. Criada em 11/12/2026 a partir do V49. [Detalhes](docs/plans/ENHANCEMENTS.md)

- [x] **E1 — Assembly Enhanced e canvas escalado.** Status: `Concluído`. `YAMI.LookAndFeel.Enhanced` por herança; canvas 800k×600k com `Camera2D`; Fast por padrão; `--window-scale`. [Detalhes](docs/plans/ENHANCEMENTS.md#e1)
- [x] **E2 — Cartas em alta definição.** Status: `Concluído`. Frame em código com dados do DAT e arte quadrada do ygoprodeck (`hd-art map/fetch`, 1109/1110, arte mais antiga); os efeitos da mesa em [E23](docs/plans/ENHANCEMENTS.md#e23). [Detalhes](docs/plans/ENHANCEMENTS.md#e2)
- [x] **E3 — Sprites de `data/` com precedência sobre o data.dat.** Status: `Concluído`. `ResourceOverlay` no `Archive.Read`, `--data-overlay`. [Detalhes](docs/plans/ENHANCEMENTS.md#e3)
- [x] **E4 — Sprites ampliados e pipeline reproduzível.** Status: `Concluído`. PNG 2×–4× na geometria nativa; `tools/upscale/` (sh/ps1, Real-ESRGAN fixado); YGA e `AffectTexture` fora; ps1 não executado. [Detalhes](docs/plans/ENHANCEMENTS.md#e4)
- [x] **E5 — Faces com template de carta impressa.** Status: `Concluído`. `card-template fetch` (kooriookami/yugioh-card fixado, WOFF→OTF, cache local); layout inglês do card maker; frame procedural sem o cache. [Detalhes](docs/plans/ENHANCEMENTS.md#e5)
- [x] **E6 — F4 alterna Enhanced/clássico.** Status: `Concluído`. Só recursos (overlay pausado, faces, canvas); relógio intacto; cache com variante `#classic`; exige partida com `--enhanced`. [Detalhes](docs/plans/ENHANCEMENTS.md#e6)
- [x] **E7 — Reações ao lado do duelo.** Status: `Concluído` (23/12/2026). No Enhanced, o adversário reage num quadro pequeno e o duelo não para; o lugar é sorteado ([E22](docs/plans/ENHANCEMENTS.md#e22)). [Detalhes](docs/plans/ENHANCEMENTS.md#e7)
- [x] **E8 — Velocidade do duelo configurável.** Status: `Concluído`. 0,5× = normal, 1× = speedy (base), 1,5×; na tela de opções ou `--speed=`. [Detalhes](docs/plans/ENHANCEMENTS.md#e8)
- [x] **E9 — Viradas em 3D.** Status: `Concluído`. A carta tomba apoiada na mesa; o Flip Summon, pela diagonal. [Detalhes](docs/plans/ENHANCEMENTS.md#e9)
- [x] **E10 — Iluminação e partículas leves.** Status: `Concluído` (22/12/2026). Faixa de luz e partículas, sem shader. Custo medido numa GPU integrada Intel: 0,1 ms por quadro no pior caso. [Detalhes](docs/plans/ENHANCEMENTS.md#e10)
- [x] **E11 — Animações extras de ativação e batalha.** Status: `Concluído`. A carta ativada sobe para o jogador; na batalha, a destruída se despedaça. [Detalhes](docs/plans/ENHANCEMENTS.md#e11)
- [x] **E12 — Batalha inteira em 3D.** Status: `Concluído`. Sem o voo da espada: cena com ATK/DEF, virada do monstro oculto e LP perdidos. [Detalhes](docs/plans/ENHANCEMENTS.md#e12)
- [x] **E13 — Layouts do duelo.** Status: `Concluído`. Classic e Tall card (o padrão do Enhanced); F2 ou Options. Os outros três ficam no código, fora da lista. [Detalhes](docs/plans/ENHANCEMENTS.md#e13)
- [x] **E14 — Soco na mesa da Invocação-Tributo.** Status: `Concluído` (refeito em 24/12/2026). Quando o monstro cai, todas as cartas pulam e inclinam um pouco, cada uma para um lado, e assentam no lugar; mais forte com dois tributos. [Detalhes](docs/plans/ENHANCEMENTS.md#e14)
- [x] **E15 — Golpe por tipo de monstro.** Status: `Concluído` (22/12/2026). Quinze golpes para os vinte tipos na cena de batalha, uma classe para cada. [Detalhes](docs/plans/ENHANCEMENTS.md#e15)
- [x] **E16 — Entrada da Invocação-Tributo.** Status: `Concluído` (refeito em 24/12/2026). O monstro fica elevado sobre o slot, à vista, e cai de uma vez; o soco do E14 começa no impacto. [Detalhes](docs/plans/ENHANCEMENTS.md#e16)
- [x] **E17 — Cantos arredondados nas cartas.** Status: `Concluído` (22/12/2026). Na proporção do YGOPRODECK, 12 em 440, só no Enhanced. [Detalhes](docs/plans/ENHANCEMENTS.md#e17)
- [x] **E18 — Texto nítido no Enhanced.** Status: `Concluído` (23/12/2026). Texto no tamanho exato da janela, com a fonte das cartas nos diálogos e nas descrições; números da mesa redesenhados. [Detalhes](docs/plans/ENHANCEMENTS.md#e18)
- [x] **E19 — Cursor vetorial.** Status: `Concluído` (23/12/2026). A mão e os balões do original em formas, em qualquer resolução; ações corretas com a mesa deslocada. [Detalhes](docs/plans/ENHANCEMENTS.md#e19)
- [x] **E20 — Tudo carregado antes do duelo.** Status: `Concluído` (23/12/2026). Fim da travada de meio segundo na distribuição das cartas: modelo HD, faces dos decks e sprites prontos antes. [Detalhes](docs/plans/ENHANCEMENTS.md#e20)
- [x] **E21 — Pacotes de melhorias em `.zip`.** Status: `Concluído` (23/12/2026). Imagens e fontes do Enhanced lidas de pacotes, com lista em Options e `YAMI.Tools pack`. Próximos: sprites ampliados e sons. [Detalhes](docs/plans/ENHANCEMENTS.md#e21)
- [x] **E22 — Lugar sorteado das reações.** Status: `Concluído` (24/12/2026). O quadro aparece num ponto livre do lado de quem reage e muda de lugar se uma carta chega ali. [Detalhes](docs/plans/ENHANCEMENTS.md#e22)
- [x] **E23 — Alta definição também em movimento e no verso.** Status: `Concluído` (24/12/2026). Invocações, viradas, quebra, exclusão e fusão com a carta HD; verso HD no pacote. [Detalhes](docs/plans/ENHANCEMENTS.md#e23)
- [x] **E24 — Textos das cartas em outro idioma, num pacote.** Status: `Concluído` (24/12/2026). Nome e descrição em português (705 de 771 cartas) pela API do YGOPRODeck; o jogo por dentro segue igual. [Detalhes](docs/plans/ENHANCEMENTS.md#e24)
- [x] **E25 — Sons em pacotes.** Status: `Concluído` (27/12/2026). Efeitos e músicas trocados por `sounds/` de um pacote; F4 volta aos originais. Falta montar um pacote. [Detalhes](docs/plans/ENHANCEMENTS.md#e25)
- [x] **E26 — Carta alta na Card List e na Deck Construction.** Status: `Concluído` (28/12/2026). A carta do tamanho do duelo no lugar da carta pequena com texto rolável. [Detalhes](docs/plans/ENHANCEMENTS.md#e26)
- [x] **E27 — Pacote leve de fundos para Full HD.** Status: `Concluído` (28/12/2026). Mesa, painel, fases, LP, título, Deck Construction e Card List em 2x, com o modelo Remacri. [Detalhes](docs/plans/ENHANCEMENTS.md#e27)

## Trilha UI

> Menus, telas fora do duelo e opções. Criada em 21/12/2026. [Detalhes](docs/plans/UI.md)

- [x] **U1 — Remover a UI provisória da raylib.** Status: `Concluído`. Menus, decks, lista de cartas e duelo limpos; console só na tecla. [Detalhes](docs/plans/UI.md#u1)
- [x] **U2 — Submenu Duel Mode completo.** Status: `Concluído`. As quatro opções e as estrelas contra o Joey funcionam. Um Match vale uma estrela. [Detalhes](docs/plans/UI.md#u2)
- [x] **U3 — Layout widescreen.** Status: `Concluído`. Deck Construction e Card List até 16:9; as outras telas seguem em 4:3. [Detalhes](docs/plans/UI.md#u3)
- [x] **U4 — Deck Construction.** Status: `Concluído`. Montar, buscar, salvar e abrir decks em texto, limites, deck dos duelos e giro da carta. [Detalhes](docs/plans/UI.md#u4)
- [x] **U5 — Card List.** Status: `Concluído`. Busca por nome, total de cartas na placa, transparências e carregamento HD em segundo plano. [Detalhes](docs/plans/UI.md#u5)
- [ ] **U6 — Options.** Status: `Parcial`. Velocidade (0,5×, 1×, 1,5×), Joey, movimento suave e tela cheia (F11), salvos na pasta do usuário. Viradas em 3D, luz, cenas extras e gráficos em alta definição também. Falta E7. [Detalhes](docs/plans/UI.md#u6)
- [x] **U7 — Componentes comuns.** Status: `Concluído`. Campo de texto e carregamento de cartas com indicador prontos; botão direito volta nos menus e pula as falas do Joey. [Detalhes](docs/plans/UI.md#u7)
- [x] **U8 — Teclado e controle.** Status: `Concluído` (24/12/2026). As setas do original na mesa, a pergunta de fase, e tudo o que se clica alcançável por teclado ou controle. [Detalhes](docs/plans/UI.md#u8)

## Arquitetura-alvo (propostas, não funcionalidades já existentes)

- **Fila de ações** no `YAMI.Core` (ACTIONS `A02`): comandos tipados, um ativo por vez, gate de apresentação injetável.
- **Cálculo de atributos efetivos** a partir do estado: bases, magia de campo, equipamento, efeitos contínuos e temporários. Evitar aplicar bônus permanentes ao valor base.
- **Efeitos declarativos simples** para dano/cura, compra/descarte, busca, destruição, retorno e mudanças de posição — emitindo comandos.
- **Eventos de duelo/janelas de resposta** (futuros): summon, flip, ataque, dano, destruição, cemitério e transição de fase. Separar gatilho, condição, custo, alvo e resolução.
- **Eventos de apresentação** (A03): `YAMI.Core` emite consequências de estado como comandos; `YAMI.App` anima sem alterar a regra.
- **Console de duelo** (A04): ponto único para spawnar/mover cartas e testar efeitos, usando as mesmas interfaces das cartas.
- **Testes diferenciais por duelo**: decisões legais, decks/ordem inicial, RNG, trace e checkpoints; fixtures sintéticas para infraestrutura.
- **Horizonte de extensão** (pedido do mantenedor em 04/12; refatoração futura, nada implementado):
  - apresentação sobrescrevível por herança, com uma base por pasta do LookAndFeel;
  - Core funcional `Next(estado, comando)`;
  - modo online com participantes local/CPU/replay/remoto que produzem os mesmos comandos.
  [Proposta](docs/architecture/extension-horizon.md); online detalhado em [online-mode.md](docs/architecture/online-mode.md) (trilha ONLINE)

## Como validar com pouco atrito

### Teste local rápido de desenvolvimento

```powershell
dotnet build YAMI.sln
dotnet run --project src/tests/YAMI.Tests
```

### Tocar um replay `.ydr` do original no App

```bash
dotnet run --project src/YAMI.App -- ../passion/data.dat --replay-timing=scratch/replays/jam.ydr --timing-out=scratch/replay-timing.json
```

Visto do lado 1, como o Replay Mode do original; grava o tempo por comando no JSON. Sem janela (Xvfb): `RE/scripts/app_replay_timing.sh X.ydr out.json`; comparação: `RE/scripts/replay_timing_compare.py`.

### Fumaça local de duelos (Linux/Windows, DAT local)

```bash
RE/scripts/duel_smoke.sh 1 60   # CPU vs CPU sem janela; falha se algum duelo abortar
```

A captura nativa usa padrão `deck0_deck1_HHMMSSffffff-YYYYMMDD_v2.jsonl` (horário local, microssegundos para unicidade). `v2` se refere ao `metadata.formatVersion` do envelope JSONL, **não** às versões internas dos schemas de observação. O PID continua em `metadata.processId`. Capturas antigas mantêm seus nomes válidos.

Use `YAMI.Lab summarize` ou ferramentas `yugilab` somente quando houver uma pergunta; não exigir uma campanha de captura antes de implementar uma carta simples.

## Evidência nativa e colaboração

- Captura nativa, SQLite compartilhado e roteiros pendentes: [evidência nativa e roteiros](docs/agents/native-evidence-and-scripts.md#evidência-compartilhada--actions-cards-visuals-e-ai).
- Um escritor por vez na main; paralelismo só excepcional: [autonomia e Git](docs/agents/autonomy-and-git.md#colaboração).

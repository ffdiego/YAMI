# CARDS — detalhes dos itens

Estado atual de cada item, com mais detalhe que o [PLANS.md](../../PLANS.md). Os relatos (PR, CI, evidência, limitações) ficam em [history/CARDS.md](history/CARDS.md), sob o mesmo ID; novos relatos vão para lá, e este arquivo só muda quando o estado do item muda. Compactado em 04/12/2026 sem apagar texto: tudo o que saiu daqui está no histórico.

> **Política vigente (26/11/2026):** Joey.Cards imediatamente, DAT primeiro, sem novos testes por carta, sem documentação/callback individual obrigatório. C12.1 não bloqueia expansão. Duelos diferenciais orientam correções; preservar histórico de testes como consulta. Exigências antigas abaixo são históricas, não gates atuais.

## Histórico concluído (sem ID)

- [x] Manifest por resource ID com status e famílias de efeito, separado do registry legado de RE.
- [x] `RE/scripts/card_playability.py` lê `data.dat` com Joey.Coverage, filtra as 771 cartas dos três packs ou 350 de Joey, separa Monster/Spell/Trap e produz CSV/JSON/Markdown com porcentagens.
- [x] Executado no DAT original local: 771 registros nos packs, 350 apenas Joey. Snapshot de grupos e badges sem texto/arte original versionados.
- [x] Classificação dos 499 monstros por nomes públicos e aliases: 264 Normal, 193 Effect, 34 Fusion, 8 Ritual; 87 nomes antes não classificados resolvidos. Fonte não substitui validação da categoria do DAT.
- [x] Badge da trilogia e do Joey no README e relatório de porcentagens atualizados pelo GitHub Actions após edições do manifest.
- [x] 264 resource IDs Normal cobertos pela regra genérica em C# (invocação, tributos, set, ataque), com cenários sintéticos por ID e teste opcional com registros reais do DAT.
- [x] Magias de dano direto `P045` e cinco de recuperação de LP (338–341, 1315) em fluxo único de ativação da mão/set. Escopo: sandbox C#, sem correntes/negação nativa.
- [x] Zona FIELD, Sogen (Warrior, depois Beast-Warrior), seis magias por atributo e Forest, Wasteland, Mountain, Umi, Yami e Chorus of Sanctuary em `P036` (tabela por tipos, bônus negativos, regra por posição).
- [x] Família `OnFlip`: Man-Eater Bug, Morphing Jar, Penguin Soldier (601), Hane-Hane (540) e Morphing Jar #2 (1163) no sandbox.
- [x] Seletor genérico de cartas pelo efeito (`CardSelectionRules`) com UI raylib: P018 (Magician of Faith 427, Mask of Darkness 101), P006 (Sangan 47, Witch of the Black Forest 573), P164 (Mystic Tomato 1123, Giant Rat 1108, Shining Angel 1117 etc.), P168/P169, P165, P082/P088. **Não rotular P006/P164 como FLIP.**
- [x] Armadilhas e magias de destruição: Trap Hole/Torrential Tribute (P196/P038), Magic Cylinder/Negate Attack (P200/P192), Mirror Force (P201), Dark Hole/Raigeki (P037/P039), destruição por tipo (P092); fusão por receita para 31 resultados dos packs.

- [x] Lotes 6–14 integrados pelo [PR #62](https://github.com/ffdiego/YugiRE/pull/62), commit `97ec005`: Dream Clown, Bubonic Vermin, Greenkappa, Tornado Bird, Lady Assailant of Flames, Fire Sorcerer, The Immortal of Thunder e Dimensional Warrior Done no sandbox; Royal Command e Dark Necrofear Partial; Prohibition Pending. Baseline histórica: 383/771 e 119/350 Done+Verified, 9 Partial e 0 Verified. Consultar [consolidação](../../RE/docs/research/card-rules-consolidation-lotes-6-14.md), manifesto atual e `RE/scripts/completed/README.md` (05–10 ainda não coletados).

## C01 — Taxonomia de efeitos por texto local

<a id="c01"></a>

Status: `Concluído`. Taxonomia local concluída: 264 sem efeito, 433 fila/resposta, 72 revisão, duas candidatas triviais.

[Histórico](history/CARDS.md#c01--taxonomia-de-efeitos-por-texto-local)

## C02 — Lotes triviais por família

<a id="c02"></a>

Status: `Pronto`. Selecionar famílias independentes de risco baixo/médio (C18) com produtor na fila.

[Histórico](history/CARDS.md#c02--lotes-triviais-por-família)

## C03 — Monstros de efeito restantes (193 Effect)

<a id="c03"></a>

Status: `Parcial`. Priorizar gatilhos independentes com comandos disponíveis. Dano de batalha depende de A06/A07.

[Histórico](history/CARDS.md#c03--monstros-de-efeito-restantes-193-effect)

## C04 — Equipamentos `P025`

<a id="c04"></a>

Status: `Parcial`. Equipamentos P025 completos (C04.7, C04.8); resta migrar fluxos legados de mão (C12).

[Histórico](history/CARDS.md#c04--equipamentos-p025)

## C05 — Curas/danos adicionais em tabelas de efeitos

<a id="c05"></a>

Status: `Parcial`. Ampliar efeitos independentes de LP pela triagem C18; dano por armadilha e FLIP depende do gatilho na fila.

[Histórico](history/CARDS.md#c05--curasdanos-adicionais-em-tabelas-de-efeitos)

## C06 — Demais armadilhas e janelas de resposta/correntes

<a id="c06"></a>

Status: `Em andamento`. Armadilhas normais por classe (A10.2) e respostas a ataque (A10.3) janela genérica de eventos (A10.4) e escolhas com pausa (A10.5) eventos de invocação/Set (A10.6), recrutadores (A10.7), Ceasefire/Kunai (A10.8) e armadilhas normais oferecidas no turno do oponente (A10.9). Janela nativa investigada: evento registrado → gate `00597A00` (há carta ativável?) → uma pergunta → rearme para corrente. Unificação, etapas 1 e 2: Trap Hole, Torrential Tribute, Mirror Force, Magic Cylinder e Negate Attack como classes, e as janelas legadas de invocação e de ataque foram removidas. Corrente: perguntas e ordem nativas (`005BAFD0`/`005BAAB0`) e resolução do último elo para o primeiro. Os elos ficam virados no campo até resolver e só então vão ao cemitério. Os números de elo (V23) aparecem. Magias rápidas entram como elos: velocidade e subtipo vêm do DAT; `EventResponseSpell` responde da mão (posta face-up como elo) ou Set; primeira carta, Sebek's Blessing. A ativação na Main Phase de cartas com classe é o primeiro elo: o oponente pode encadear, e a carta vai ao cemitério depois de resolver. O MST e Offerings viraram classes com alvo na ativação (`.OnActivation()`), antes da pergunta de corrente. Efeitos de ignição de monstro viram elos (Hysteric Fairy, Amazon Archer). Respostas à ativação de magia (contra-ataque e Maryokutai) anulam o elo. As magias de alvo e de destruição em massa saíram do caminho legado (Change of Heart, Stop Defense, Block Attack, wipes); novos passos genéricos: controle, destruição na End Phase, efeito uma vez por turno. Cartas contínuas ficam face-up; ganchos de Standby no campo e no Cemitério (curadores, Sinister Serpent, Minor Goblin Official, Unfriendly Amazon). Cartas face-up proíbem ataques (Gravity Bind, Insect Barrier, Messenger of Peace); magias de mão viraram classes (Card Destruction, Graceful Charity, Confiscation, Delinquent Duo, Fusion Sage, The Forceful Sentry); gancho `OnDuelEvent` e evento de ganho de LP (Fire Princess, Mysterious Puppeteer); Toon World, Burning Land, Deal of Phantom; passo de pular a Standby (Solomon's Lawbook); Graceful Dice com passo `RollDie`; turno de invocação por monstro (Vengeful Bog Spirit); bônus contínuo `StatBonus` (Aqua Chorus, Insect Queen parcial). Feitos em 30/11: regras de campo com fonte (Jinzo, Royal Decree, Royal Command), Field Spells como classes, evento de compra (Appropriate, Solemn Wishes), Card of Safe Return e Time Machine (cartas do replay de correntes). Também em 30/11: gatilhos simultâneos formam corrente (LIFO, replay do mantenedor conferido), Mirror Wall, custo de ataque (Panther Warrior, Dark Elf, Toll, tributo da Insect Queen), banir do campo (Noblemen, V40), fichas (DAT 1920-1923) e a ficha de fim de turno da Insect Queen. Trava de invocação genérica (turno e regra de campo `CannotSummon`) com Scapegoat, Dark Magic Curtain, Multiply e Jam Breeding Machine; Toons (invocação especial da mão com Toon World, regras de ataque e destruição quando a Toon World sai); Crimson Sentry, Forgiving Maiden e Lady Panther; Skull Dice, Blind Destruction e Mask of Restrict (regra `CannotTribute`); Bombardment Beetle; Lord of D. (regra `ShieldTypeFromTargeting`), Premature Burial e Call of the Haunted (passo `EquipSelf`), Aqua Spirit e Garuda (gancho `OnEndPhase`), The Flute of Summoning Dragon e Chimera (passo `SpecialSummonAskingPosition`, janela V42). Monster Reborn como classe, escolhendo nos dois cemitérios (`ChooseFromBothGraveyards`). Mask of Brutality (manutenção na Standby) e Sword of Dragon's Soul (destruição no fim da Battle Phase) e Mask of the Accursed (`LinkedMonster` no campo), Ekibyo Drakmord e Nightmare's Steelcage (contagem de turnos `TurnsOf`, `StaysFaceUpAfterResolving`), Gearfried (evento `EquipmentAttached`) Dragonic Attack (parcial: falta tratar como Dragon), Imperial Order, Emperor's Holiday e Infinite Dismissal. Time Wizard (passo `CallCoinToss`), Snatch Steal e Dust Tornado (passo `SetFromHand`). Em 04/12: Eatgaboon e House of Adhesive Tape (base `SummonTrapHole`, com Trap Hole), Seven Tools of the Bandit, Horn of Heaven, Call of the Grave, Anti Raigeki e White Hole (base `NamedSpellAnswer`). Próximo: Fairy Guardian (exige saber quem mandou a carta ao cemitério); Mystic Probe, Metal Detector e World Suppression (precisam de negação de cartas contínuas/de campo pelo turno); pendente de decisão: janela nativa do Fusion Deck (Cyber-Stein).

Estado em 11/12/2026: Jam Defender (Armadilha Contínua oferecida de novo a cada ataque), Tailor of the Fickle e
Collected Power (`MoveEquipment`, `BoardView.EquipFits`, só Equip Spells; a CPU só usa quando ganha), Painful Choice
(`ChooseFromZone.Among`, `SendFromDeckToGraveyard`), Penguin Knight (`FromDeck`, `ReturnGraveyardToDeck`) e a trava de
posição do Spellbinding Circle. Depois, no mesmo dia: Kunai with Chain (janela de 3 opções, passo `ChooseOption`),
7 Completed, Magic-Arm Shield, Dark Spirit of the Silent, Light of Intervention (`FieldRule.MonstersCannotBeFaceDown`),
Chain Energy (`FieldRule.HandPlaysCostLifePoints`), Dimensionhole (`BanishUntilNextStandby`, zona retida), Mask of Dispel
(`LinkSelfToSpellTrap`), Soul Exchange (`AllowTributeOf`, tributo emprestado), Major Riot (evento
`MonsterReturnedToHand`, dlg 0xC7), Chain Destruction completa (qualquer lado; a CPU pesa o evento com
`CpuWantsToRespond`), Big Shield Gardna completa (passo `SpellShield`), a pergunta do Drill Bug (dlg 0x47) e Thunder Dragon
(efeito de monstro ativado da mão, `ActivatesFromHand`, passo `AddFirstFromDeck`) e Destruction Punch (janela de
declaração; a nativa vem no cálculo de dano) e Fairy's Hand Mirror (`ChainLinkView.OtherTargets`, passo
`RedirectPreviousLink`); Dimensional Warrior pela fila de batalha (`BanishesBattlersAfterDamage`). Em 14/12: Trap Master e Armed Ninja (`SetCardBreakerFlip`); The Eye of Truth, Respect Play e Ceremonial Bell (regras `HandRevealed`, nativo 0056D3F0); Ultimate Offering (regra `ExtraNormalSummonForLifePoints`); The Stern Mystic e Seal of the Ancients (`RevealAllFaceDown`, nativo 00589494); Patrol Robo (coleta 96); Weather Report (coleta 97, `GrantExtraBattlePhase`); Earthshaker, DNA Surgery e The Regulation of Tribe (janelas nativas de Atributo e Tipo, V55; coleta 99). 744/771. Pendentes: Spirit Elimination
(consumidores do sinal nativo desconhecidos). Em 20/12: Gust e Driving Snow (base `DestroyedCardAnswer`). Elas usam o evento nativo 0x1C decodificado em `00576B30`/`00581790`. Com elas, a destruição de Magia/Armadilha no campo passou a levantar `CardSentToGraveyard` com `FieldSide` e a abrir a janela (dlg 0x10B). Também em 20/12, De-Spell, Remove Trap e Spiritualism viraram classes (A10.19, A10.20). Ainda em 20/12, Inspection: pergunta na Standby do oponente (hipótese), 500 PV e passo `LookAtRandomHandCard`; Big Eye (`FromTopOfDeck` e passo `ArrangeTopOfDeck`); Armored Glass (o equipamento passou a abrir a janela nativa, evento 0x1A, dlg 0xC4); Scroll of Bewitchment (Atributo escolhido guardado no Equip, `EffectiveAttribute`); Exchange (passo `ExchangeHandCards`; carta descartada ou Magia resolvida vai ao Cemitério do dono original); The Last Warrior from Another Planet (destrói os outros monstros do dono ao ser Invocada por Invocação-Especial e trava invocações). Relinquished e Thousand-Eyes Restrict (base `AbsorbingMonster`: absorve um monstro do oponente como Equip, inclusive virado, troca a destruição em batalha pela do absorvido; a Relinquished espelha o dano; a Thousand-Eyes Restrict trava ataque e posição dos outros). Dark Necrofear (gancho `OnEndPhaseInGraveyard`: destruída em batalha ou por efeito do oponente, equipa um monstro dele na End Phase e toma o controle). Destiny Board como classe de Armadilha comum (ativável em qualquer janela); Spirit Messages nunca ativadas, como no original. Valkyrion the Magna Warrior completa: Alpha, Beta e Gamma podem vir da mão ou do campo, um por vez na ordem nativa com o dlg 0xD3 (`SpecialSummonTributesFromHand`). Ancient Lamp completa: atacada em Defesa (mesmo virada para baixo), passa o ataque para outro monstro do lado do atacante, e o Core resolve a batalha entre monstros do mesmo lado. Parasite Paracide completa: fica virada para cima no Deck e a pilha mostra a carta do topo de face, como no original (replay jam sob Proton). Spirit Elimination completa (21/12): até o fim do turno, Bazoo, Soul Release, Kycoo, Skull Lair e as invocações de Dark Necrofear e dos espíritos de Atributo tiram monstros do próprio campo em vez do Cemitério (registro nativo 0x60F; novo passo `BanishMonster`). Fake Trap completa (21/12): o consumidor da flag 0x10 do elo é o filtro de destruição `00576200`; o elo respondido não destrói as Armadilhas do dono nas zonas de Magia/Armadilha, só a Fake Trap (passo `GuardTrapsFromLink`). Magical Hats capturada sob Proton (21/12, [captura](../../RE/docs/research/c06-magical-hats-capture-2026-12-21.md)): o ataque declarado é repetido pelo mesmo atacante e os chapéus são monstros 0/0 virados em Defesa. Magical Hats completa (21/12): passos `SetAsHats` e `ShuffleHats`, `TurnFaceDown` em Defesa e redirecionamento do ataque pelo atacante; as cartas de menu/revelação ficam por último.

[Histórico](history/CARDS.md#c06--demais-armadilhas-e-janelas-de-respostacorrentes)

## C07 — Gatilhos de cemitério/batalha e refinamento de FLIP

<a id="c07"></a>

Status: `Parcial`. Integrar gatilhos já implementados à fila em C12; novos efeitos depois.

[Histórico](history/CARDS.md#c07--gatilhos-de-cemitériobatalha-e-refinamento-de-flip)

## C08 — Ampliar Morphing Jar #2

<a id="c08"></a>

Status: `Pronto`. Fusion/Extra Deck, tokens, controle e seleção >5; depois de C12.

[Histórico](history/CARDS.md#c08--ampliar-morphing-jar-2)

## C09 — Rituais (`P269`)

<a id="c09"></a>

Status: `Parcial`. Revisar restrições, interações e efeito próprio de Relinquished após o gate C12.1. Produtores UI/CPU de Ritual já feitos pertencem a C09, não ao C12.

[Histórico](history/CARDS.md#c09--rituais-p269)

## C10 — Fusões restantes

<a id="c10"></a>

Status: `Pronto`. Confirmar migração das fusões existentes em C12; novos efeitos depois.

[Histórico](history/CARDS.md#c10--fusões-restantes)

## C11 — Casos emblemáticos

<a id="c11"></a>

Status: `Pronto`. Exodia, Relinquished, Destiny Board, Scapegoat e condições especiais; ampliação após C12.

[Histórico](history/CARDS.md#c11--casos-emblemáticos)

## C12 — Migrar famílias Done para a fila de ações

<a id="c12"></a>

Status: `Concluído` (29/11/2026). Nenhuma entrada direta, mutação legada de FLIP nem segunda fila de regras: `queuedDeckSearches`/`queuedEffectDecisions` apagadas (A10.13–A10.15); Demo.cs 1163 linhas. Caminhos restantes: produtores por catálogo de ID executados pela fila (FLIP, buscas por magia, resposta à invocação, rituais/fusões), a migrar para classes em A10.

[Histórico](history/CARDS.md#c12--migrar-famílias-done-para-a-fila-de-ações)

## C13 — Conferir os 264 Normal com o DAT real

<a id="c13"></a>

Status: `Concluído`. 264 Normal validados com DAT real.

[Histórico](history/CARDS.md#c13--conferir-os-264-normal-com-o-dat-real)

## C14 — Confirmar Sea Serpent `classCode=5` e testar P036 em duelo real

<a id="c14"></a>

Status: `Adiado`. Sea Serpent confirmado no DAT; comparação P036 em duelo nativo preservada, sob demanda.

[Histórico](history/CARDS.md#c14--confirmar-sea-serpent-classcode5-e-testar-p036-em-duelo-real)

## C15 — Fatias `Verified`

<a id="c15"></a>

Status: `Adiado`. Comparações por família e interações em duelos dirigidos após massa crítica; antecipar divergências materiais.

[Histórico](history/CARDS.md#c15--fatias-verified)

## C16 — Seletor de custo de invocação especial por banimento

<a id="c16"></a>

Status: `Parcial`. Comparar o seletor do tabuleiro com o original; efeitos pós-invocação restantes depois. Produtores UI/CPU/console já feitos pertencem a C16, não ao C12.

[Histórico](history/CARDS.md#c16--seletor-de-custo-de-invocação-especial-por-banimento)

## C17 — Controle de Dark Necrofear e Prohibition

<a id="c17"></a>

Status: `Concluído no sandbox`. Dark Necrofear completa em C06 (20/12). Prohibition completa em 21/12 pelas rotinas nativas decodificadas ([evidência](../../RE/docs/evidence/c17-prohibition.txt)): declaração na ativação (`00595F20`), isenções na resolução (`0059D370`) e checagem `0056B440` ligada a invocação, ativação, posição e ataque. Sem captura nativa; os chamadores não ligados ficam nas limitações do manifesto.

[Histórico](history/CARDS.md#c17--controle-de-dark-necrofear-e-prohibition)

## C18 — Triagem de risco por slots de callback e mecânica

<a id="c18"></a>

Status: `Parcial`. Aplicar o cruzamento C01 local na revisão semântica por família.

[Histórico](history/CARDS.md#c18--triagem-de-risco-por-slots-de-callback-e-mecânica)

## C19 — Mirror Force ativada sob a Royal Decree do mesmo jogador

<a id="c19"></a>

Status: `Concluído` (17/12/2026). No replay perdi-por-cartas (registro 1026), o Joey ativa a Mirror Force (1056) em resposta ao ataque da Sword Hunter, com a própria Royal Decree (1033) virada para cima, e ela não destrói nada.
- **Assembly:**
  - `00598D70` liga a flag 3 de `00A577EC` (Trap negada) com o Jinzo (0x2EF) ou a Royal Decree (0x409) no campo.
  - `00598C40` marca negadas as Armadilhas viradas para cima, exceto a própria Royal Decree (sem o Jinzo).
  - Só `00598C40` lê essa flag. A verificação de ativação `0057EAC0` recusa uma Armadilha (mensagem 0x14) apenas com o Jinzo.
- **Correção:**
  - A Royal Decree ficou só com `NegateTrapEffects`; o Jinzo segue com as duas regras.
  - Um elo de Armadilha que resolve com os efeitos de Armadilha negados para o seu controlador não faz nada e vai ao Cemitério. A carta que nega não se nega.
- **Validação:**
  - perdi-por-cartas passou de Mismatch 1062 a Match 1179/1179; a baseline foi atualizada.
  - Os demais replays continuam iguais.
  - `duel_smoke.sh 1 60` igual ao anterior.
  - Suíte: 51832 checks.

## C20 — Defensor virado diferente do original no esgota-cartas

<a id="c20"></a>

Status: `Concluído` (17/12/2026). Eram duas causas diferentes por trás dos dois +106.
- **esgota-cartas: erro da régua, não do jogo.**
  - O App e o `ydr-replay` têm o mesmo tabuleiro que o original. A Giant Rat volta virada para baixo pelo Spear Cretin (`0xDF 1108,7` / `0x70 …,7,0x100`) e é revelada sem FLIP.
  - O `replay_timing_compare.py` pareava com `difflib`, que pega primeiro o maior bloco contíguo. No segundo ataque do turno 9, o `0x3C`/`0x7C` do original fica em linhas vizinhas (226/227). No primeiro, o efeito FLIP fica entre eles. Por isso o primeiro ataque do App (Spear Cretin, FLIP) foi pareado com o segundo do original.
  - Correção: LCS verdadeira só sobre as linhas nativas que o App mapeia. Agora 158/158 âncoras pareadas, em vez de 155. O total ficou −172 sem o +106 falso, contra −82 antes. Os outros 7 replays não mudaram.
- **perdi-por-cartas: Magician of Faith sem Magia no Cemitério.**
  - Registro 233: o original vira a Magician of Faith (427) no ataque e não ativa o FLIP (sem `0xAD`/`0x72`; o `0x7C` vem 4 atualizações depois do `0x3C`). O Cemitério do dono só tinha 1201, 1201.
  - Assembly (P018): o callback de disponibilidade `00582860` consulta `00599E30` e devolve se há candidato.
  - Correção: novo gancho `FlipMonster.FlipActivates(ctx)` (padrão true). `GraveyardRecoverer` (Magician of Faith e Mask of Darkness, ambas em `00582860`) exige candidato no Cemitério.
  - O Core consulta esse gancho no ataque: sem ativação, a batalha é comum. Também consulta na Invocação-Virada, no Stop Defense e na reação `0xAD` (`HasLiveFlipEffect` com a posição).
  - perdi: 226/226 âncoras pareadas (antes 204/205); o +106 sumiu.
- **Validação:**
  - 8 replays como na baseline.
  - Suíte: 51832 checks.
  - `duel_smoke.sh 1 60` igual ao anterior.
  - Régua do perdi refeita no App.


## C21 — Sword Hunter sem efeito

<a id="c21"></a>

Status: `Concluído` (17/12/2026). Achado na régua de tempo do perdi-por-cartas (`0x7C` −62/−59). No fim da Battle Phase, o original roda `0x72` da Sword Hunter (1327), `0x90` (a vítima vai à zona de Magia/Armadilha), `0xB2` e `0x87`, sem pergunta (registros 1042-1045 e 1166-1169). O motor não tinha classe para a carta.
- **Texto (DAT):** "A monster destroyed by this card becomes an Equip Spell Card. Equip "Sword Hunter" with the card to increase the ATK of this monster by 200 points." Não há callback nativo catalogado (P001).
- **Correção:**
  - `SwordHunter` usa o gancho da Red-Moon Baby (`OnBattleVictimAtBattlePhaseEnd`). Com zona livre, ela equipa a vítima do Cemitério (`EquipFromGraveyard`).
  - `StatBonus` dá +200 por monstro equipado (`StatTarget.EquippedMonsters`, novo).
  - Um monstro tratado como Equip Card não muda atributos por si. Antes ele caía na tabela de Equip Spells e o motor falhava ("Unsupported equipment").
  - `NextBattleVictimClaim` procurava o Cemitério da vítima com `Contains`, mas `Card` compara por valor. Com uma Witch of the Black Forest em cada Cemitério, o pedido apontava o Cemitério errado (índice −1). Agora compara por identidade, o que vale também para a Red-Moon Baby.
- **Validação:**
  - perdi-por-cartas em Match, agora com os dois equipamentos.
  - 8 replays como na baseline; 51832 checks; smoke 60/60 igual.
  - Régua do perdi: −419 → −357.
- **Limites:**
  - Um monstro equipado por outro efeito também conta +200 (ex.: Kiseitai na Sword Hunter).
  - Sobram cerca de 30 atualizações por equipamento na apresentação (`0xB2`/`0x87`).


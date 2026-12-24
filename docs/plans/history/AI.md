# AI — histórico dos itens

Relatos de fatia da trilha [AI](../AI.md). O estado atual de cada item fica lá.

## I02

<a id="i02"></a>

**17/12/2026 — Joey.AI extraído.**
- `CpuDuelController` e a IA nativa (`NativeAiCandidateSearch`, `NativeAiRanking`, `NativeAiSequence`) saíram de `Joey.Core/Cpu` para o novo projeto `src/Joey.AI` (`git mv`, histórico preservado), em `Controller/` e `Native/`.
- O controlador virou parciais por responsabilidade. A decisão (`Decide`) é separada da execução (`Step`): devolve uma lista ordenada de `CpuChoice` (intent + metadados para a mensagem); `Step` tenta cada uma em ordem, como antes (ataques e depois encerrar a Battle Phase).
- Ficaram no Core os módulos usados pela própria regra (`NativeAiAttributes`, `NativeAiCombat`) e a seleção/verificação de decks da CPU. O Core abre as consultas internas com `InternalsVisibleTo Joey.AI`; a IA só move cartas por `Duel.Submit`.
- App, Lab, Online, Combat e Tests referenciam Joey.AI.

Validação:
- `RE/scripts/duel_smoke.sh 1 60`: logs dos 60 duelos idênticos byte a byte aos de antes da extração (`diff -rq`).
- Novo `AiDecisionChecks`: num duelo CPU × CPU, um segundo controlador chama `Decide` antes de cada passo; o hash do duelo não muda e sempre há intent proposto.
- `dotnet run --project src/tests/Joey.Tests -- ../passion/data.dat`: 51820 checks passaram.

Limite: equivalência com o original continua fora de escopo (I01/I03).

## I03

<a id="i03"></a>

**22/12/2026 — O Joey olha a mão do oponente, como no original.** Decisão do mantenedor. Card Destruction (`005B58B0`) com duas cartas ou mais na mão do oponente e uma forte entre elas; Exchange (`005B5920`) com uma forte. Dragon Piper e Weather Report ficam na mão enquanto a carta que eles respondem ainda está na mão ou no Cemitério do oponente (`005AE3E0`). Nos 454 duelos nada mudou: nenhum passa por essas quatro decisões. No online funciona igual, porque a CPU recebe o duelo inteiro; quando houver informação oculta, ela precisará rodar no servidor. Suíte com 52051 verificações.

**22/12/2026 — As respostas do Joey.** `NativeCpuResponses` segue as duas listas do original (ataques e eventos; correntes) e as regras de cada carta: 271 de 272 respostas iguais (era 81 de 314), e as 686 decisões do turno continuam iguais. Ele não gasta carta anulada nem repete uma que já está na corrente. Regras do motor corrigidas: Forced Requisition só responde a um descarte do dono, e Michizure não responde a um Tributo. Sobra uma diferença sem explicação (Appropriate, chainlink 107). Suíte com 51948 verificações; 60 de 60 duelos de fumaça terminam (991 ataques); os oito replays continuam `Match`.

**22/12/2026 — As últimas três decisões.** Alvo de Monster Reborn e Premature Burial (`CpuRevival`), Graverobber e a invocação especial na etapa 1: 686 de 686. Regra nova no motor: `InfoInPlace` impede reviver monstro só de Invocação Especial que nunca saiu. Mais 20 condições de cartas do turno dele (`NativeCpuBoardWishes`) lidas e portadas; o placar não mudou. Suíte com 51945 verificações; os oito replays continuam `Match`.

**22/12/2026 — Batalha, invocações e posições do original.** `NativeCpuField`, `NativeCpuSummons` e mais condições em `NativeCpuWishes` substituem as heurísticas do controlador: de 435 para 683 decisões iguais em 686. Regras do motor corrigidas: Spellbinding Circle impede ataques enquanto fica em campo; quem atacou não muda de posição no turno. Os oito replays continuam `Match`; 60 de 60 duelos de fumaça terminam (967 ataques). Suíte com 51896 verificações.

**22/12/2026 — Ordem do turno e listas de ativação do original.** A Main Phase da CPU segue as etapas nativas; de 317 para 435 decisões iguais em 686. 60 de 60 duelos de fumaça terminam (1096 ataques). Os logs de fumaça de antes (`scratch/i02/smoke-base`) deixam de servir de base, porque a CPU joga diferente. Suíte com 51889 verificações; os testes históricos, desligados por padrão, já falhavam antes ("Piercing damage precedes a supported battle FLIP").

**22/12/2026 — Comparador sobre os replays do original.** `YdrDecisionComparer` e o comando `ydr-decisions` do Lab; o executor de replays ganhou o aviso `OnDecision`. Os oito replays continuam em Match. Nenhuma decisão da CPU mudou nesta fatia. Suíte com 51847 verificações.

## I06

<a id="i06"></a>

**17/12/2026 — Reações pedidas pela persona.** O mantenedor pediu que as reações do Joey sejam um pedido do Joey.AI, porque Kaiba e Yugi (em outro .dat, ainda indisponível) funcionam de forma muito parecida.
- Novo `Joey.AI/Personas/` com `IDuelPersona` e `JoeyPersona`. Saíram do App e do LookAndFeel todas as decisões: seletores de ativação (`NativeReactionSelector`), roteamento de invocação/dano/resultado/abertura (`NativeJoeyCinematicRouting`), e os valores fixos do App (Set a cada 8 turnos, efeito de virar, monstro destruído, troca de posição).
- O App guarda só os portões de playback (animações ligadas, LP assentando, flags de espera) e toca o pedido. O LookAndFeel mantém bancos, playback e caminhos (`NativeJoeyBustAssets`).
- Movimento puro: nenhum valor mudou, por isso a regra de assembly primeiro de VISUALS segue atendida.

Validação:
- Paridade antes de apagar o código antigo (teste temporário, descartado): 98.304 casos de ativação, mais invocação, dano, abertura e resultado, com 0 divergências e o mesmo número e ordem de sorteios.
- `JoeyPersonaChecks` (ex-`NativeJoeyCinematicRoutingChecks`) e `NativeReactionBankChecks` com os mesmos valores, mais checks I06 (sorteio único da invocação forte, Set por turno, `BeginDuel`, lados).
- Harness A11 (`RE/scripts/app_replay_timing.sh`) em `chainlink-replay` e `exodia2`, antes (af7b5d1) e depois: JSON idêntico, inclusive os 5 `reactionDraws` de cada.
- `dotnet run --project src/tests/Joey.Tests -- ../passion/data.dat`: 51825 checks passaram.

Correção no mesmo dia: a primeira versão zerava a reação de dano do Joey ainda à espera dos LP quando o jogador também tomava dano (o App antigo saía antes). Agora o dano que a persona ignora não apaga o pedido pendente.

Limite: o App ainda usa uma persona Joey fixa para o lado da CPU; escolher persona por lado depende dos assets de Kaiba/Yugi e de O07.

## I07

<a id="i07"></a>

**22/12/2026 — Mais 53 duelos: 4717 de 4720.** Medidos sem ajuste, 52 até o fim (99,94%); no total, 27105 de 27135 (99,89%). No motor: Mask of Weakness também entra na corrente da Blast Sphere atacada, e Beast of Gilfer descartada não equipa ninguém quando outro descarte veio depois do dela. No Joey: um monstro virado para baixo do oponente vale os números impressos, sem o que contaria depois de virado (Flash Assailant), e depois de começar a virar os atacantes ele não volta à invocação da batalha. Os 454 duelos vão até o fim, com 44599 de 44601; os oito replays continuam `Match`. Suíte com 52046 verificações.

**22/12/2026 — Mais 51 duelos: 4678 de 4688.** Medidos sem ajuste, 48 até o fim (99,79%); no total, 22388 de 22415 (99,88%). Cinco regras do motor: Forced Requisition é oferecida depois de um descarte feito por um efeito (antes nunca era) e não cobra esse descarte; a Magia de Campo do oponente só é destruída quando a nova resolve; Witch e Sangan tributadas juntas são uma corrente; Torrential Tribute entra na corrente da Card of Safe Return, em vez de ter outra pergunta; e o leitor de replays agora vê a resposta a uma Magia Rápida usada da mão. No Joey, Mystical Space Typhoon no fim do turno também mira uma carta que veio virada para cima em qualquer turno (Blast Sphere equipada). Os 401 duelos vão até o fim, com 39840 de 39842; os oito replays continuam `Match`. Suíte com 52045 verificações.

**22/12/2026 — Mais 52 duelos: 4864 de 4870.** Medidos sem ajuste, 51 até o fim (99,88%); com as três levas anteriores, 17710 de 17727 (99,90%). Uma regra do motor explicava a parada e uma decisão: Morphing Jar #2 atacada volta ao Deck quando a batalha não a destrói; antes ficava em campo sempre que era atacada. Outra explicava duas perguntas a mais: só o último evento espera uma janela (`00598590`), e a destruição da Jar pela batalha toma o lugar das invocações que ela fez. No Joey, uma correção: ele vira todos os atacantes antes de usar o próximo efeito (Karate Man). Agora os 350 duelos vão até o fim, com 35000 de 35001. Suíte com 52040 verificações.

**22/12/2026 — Mais 49 duelos: 4600 de 4602.** Medidos sem ajuste, 48 até o fim (99,96%); com as duas levas anteriores, 12846 de 12857 (99,91%). Eles mostraram duas regras do motor: um ataque direto cancelado só pode ser declarado de novo se for o próximo ataque, e o efeito da Blast Sphere (e da Kiseitai) atacada virada para baixo é o primeiro elo de uma corrente. No Joey, duas correções: ele pode encadear sobre o efeito de um monstro dele (Skull Dice sobre a Blast Sphere) e só usa a Fusion Gate dele, nunca a do oponente. Agora os 298 duelos vão até o fim, com 30050 de 30051; resta a 1797961618 #216. Depois, o bônus de um Equipamento passou a entrar só na resolução (`0xB2`), como no original; antes já contava com a corrente aberta. Suíte com 52037 verificações.

**22/12/2026 — Beast of Gilfer.** Uma invocação ou um dano depois da chegada dela ao Cemitério interrompe o efeito, como no original (`005965E0`): tributada para uma invocação, ela é mostrada e não equipa ninguém. Era a última diferença de regra aberta da lista; o leitor de replays não precisa mais adivinhar. 249 duelos até o fim, 25373 de 25374 decisões.

**22/12/2026 — Mais 41 duelos: 4080 de 4087.** Medidos sem ajuste, 40 até o fim. Duas das sete diferenças eram do leitor de replays (um monstro que responde, como a Maryokutai, ao lado de uma carta baixada). Três eram do Joey: com The Last Warrior from Another Planet em campo ninguém pode Invocar, e ele escolhe o monstro para a batalha do mesmo jeito e o baixa. Uma era regra: Card of Safe Return só responde a um monstro do Cemitério de quem a controla. A última, 1797961618 #216, segue sem explicação. Somando com os 43 anteriores, 8246 de 8255 (99,89%).

**22/12/2026 — 99,95% em mais 43 duelos.** Medidos antes de qualquer ajuste, com escolhas, respostas de sim ou não e posições: 4166 de 4168 decisões iguais e 42 de 43 duelos até o fim. O que parou não era do Joey nem do motor: depois de uma resposta à invocação (Chain Destruction), o leitor de replays não percebia que a carta invocada, a Time Wizard, usava o próprio efeito, e as duas diferenças vinham daí. Corrigido o leitor, os 208 duelos gravados vão até o fim, com 21227 de 21227 decisões iguais.

**22/12/2026 — Sim ou não e posições.** O medidor agora conta também as perguntas de sim ou não e a posição de uma Invocação-Especial. Só quatro eram diferentes, todas da Spear Cretin: com a carta podendo ir virada para baixo, o Joey põe os FLIP virados. Portado: 95 de 95 e 78 de 78 nos duelos da demonstração, 7 de 7 e 11 de 11 nos oito replays. No total, 18178 de 18178 e 1123 de 1124.

**22/12/2026 — As escolhas dentro dos efeitos.** O medidor não contava o que o Joey escolhe dentro de um efeito: o que descarta, o alvo, a carta que busca. Contando, só 515 de 666 eram iguais (77%), então os 99,86% publicados valiam só para jogadas e respostas, e a pontuação foi corrigida para 98,97%. Li e portei as funções do original ([regras](../../../RE/docs/research/ai-picks-2026-12-22.md)): agora são 656 de 656 nos duelos da demonstração e 50 de 50 nos oito replays. O Joey passa a descartar o monstro forte quando tem como revivê-lo, a trazer com Sangan e Witch quem aguenta o campo do oponente, a mirar com Mystical Space Typhoon a carta que ainda não pode responder, e Penguin Soldier devolve primeiro a si mesmo. Suíte com 51995 verificações.

**22/12/2026 — 99,86% em duelos nunca vistos.** Gravei mais 48 duelos: 4401 de 4407 decisões iguais e 41 até o fim, sem ajuste. As sete paradas mostraram regras do motor: uma carta devolvida embaralha a mão do **dono**; Goblin Attack Force só vira para defesa se o ataque não foi negado na declaração; o embaralhar do campo do Morphing Jar #2 sorteia as zonas, não as cartas; o dano do Graverobber vale também para uma carta roubada que fica em campo; Mask of Dispel pode ser posta num monstro usado como equipamento; e a Standby Phase segue a ordem de cartas do original (`005DD038`), não a das zonas. Agora os 165 duelos gravados vão até o fim, com 16220 decisões iguais. Suíte com 51994 verificações, oito replays em `Match`.

**22/12/2026 — As funções de escolha que faltavam.** Lidas e portadas todas as que dizem se o Joey quer usar uma carta no próprio turno, menos duas ([tabela](../../../RE/docs/research/ai-turn-order-2026-12-22.md)). O que muda: ele só usa o efeito dos monstros da lista do original, na ordem dela; passa a usar Soul Exchange e Limiter Removal; guarda as cartas que curam para a Fire Princess; e descarta Thunder Dragon antes da Invocação Normal. Jowgen agora exige um monstro Invocado por Invocação-Especial em campo, para os dois jogadores. Os 117 duelos e os oito replays têm as mesmas decisões de antes, então quase nada disso aparece neles: a base é a leitura do código. Card Destruction e Exchange ficam de fora porque o original olha a mão do oponente. Suíte com 51987 verificações.

**22/12/2026 — Os 117 duelos da demonstração vão até o fim.** Dos 45 novos, seis paravam e 17 decisões eram diferentes; agora são 11567 de 11567 iguais nos três conjuntos, e 1055 de 1056 nos oito replays. No motor: uma carta Contínua, de Campo ou de Equipamento destruída enquanto espera na corrente não faz nada (Call Of The Haunted não traz o monstro), Lightforce Sword vale em qualquer momento em que o oponente tenha mão, e Supply embaralha a mão uma vez. Na CPU: ela refaz o ATK dos outros monstros com a invocação planejada já em campo (Nuvia), conta só os atacantes que ainda faltam antes de usar um Dice num ataque direto, e usa Fusion Gate no lugar dela na lista, depois da Polymerization. A regra da Beast of Gilfer foi achada (invocação ou dano logo depois da chegada ao Cemitério impede o efeito), mas não portada: o executor de replays só a respeita. Suíte com 51988 verificações, oito replays em `Match`.

**22/12/2026 — A pergunta do passo de batalha.** O original pergunta duas vezes por ataque: na declaração e, depois de revelar o monstro virado, antes do dano (evento `0x13`). A segunda só abre para 15 cartas (`CardBehavior.OpensBattleStep`), como os Dice e a Mask of Weakness, e o texto diz quem é o alvo. O motor faz as duas, e o Joey usa cada carta na hora certa. Reinforcements, Castle Walls, Rush Recklessly, The Reliable Guardian e Snake Fang só existiam no console: agora são classes de carta, com jogador e CPU usando nos dois momentos. As 6996 decisões dos 72 duelos ficaram iguais; nos oito replays, 1055 de 1056. Conferido na tela, no 3D e no clássico. Suíte com 51982 verificações, 60 de 60 duelos de fumaça (996 ataques).

**22/12/2026 — Os 72 duelos vão até o fim.** Eram 51. Uma escolha de carta agora segura o que vem depois dela na fila: antes, se a Sangan tributada ainda esperava a busca, a Torrential Tribute do oponente era perdida, e a batalha da Panther Warrior passava por cima da busca da Witch. Corrigidos também Call Of The Haunted (fica quando o monstro sai sem ser destruído), Mask of Dispel (dano na Standby Phase do dono dela) e o Tributo de um ataque interrompido, que vale para o segundo ataque do turno. O executor de replays lê fusões, a escolha no Cemitério do oponente e a Magia Rápida jogada da mão. Na CPU: uma zona vazia do oponente conta 1000 de ATK quando ele mede o perigo, Zombyra não ameaça um campo vazio, a batalha não volta depois do Set do fim do turno, e Giant Trunade recolhe uma Call Of The Haunted sem monstro. 7816 de 7818 decisões iguais. Oito replays em `Match`, 60 de 60 duelos de fumaça (974 ataques).

**22/12/2026 — 99% em duelos nunca vistos.** Gravei 27 duelos novos depois das correções: 2017 de 2037 decisões iguais. A CPU passou a respeitar as etapas do turno (a primeira lista acaba quando ele invoca; a segunda não existe no primeiro turno do duelo), a equipar só quem pode atacar, a ler Call Of The Haunted e a contar o custo de ataque da Panther Warrior. No motor: a ordem em que várias cartas voltam para a mão, um monstro equipado devolvido junto com outro e o embaralhar dos Noblemen. Oito replays em `Match`, 60 de 60 duelos de fumaça.

**22/12/2026 — Mais regras achadas pela demonstração.** A CPU também é perguntada no fim do próprio turno (`Duel.UseCpuPlayer`): eu tinha lido o bit ao contrário. Corrigidos ainda o embaralhar da mão depois de devolver várias cartas, Morphing Jar #2, Magic-Arm Shield, Premature Burial em Gearfried, a perda de ATK de Zombyra e o ataque direto interrompido. O executor de replays lê moedas, dados e o efeito de monstro recém-invocado. 31 de 45 duelos vão até o fim; 3415 de 3461 decisões iguais. Suíte com 51961 verificações, 60 de 60 duelos de fumaça (932 ataques), oito replays em `Match`. Um replay gravado pelo App antes desta versão pode divergir e avisa.

**22/12/2026 — A demonstração do original como oráculo.** O probe 96 grava os duelos que o jogo joga sozinho e `demo_replays.py` os transforma em `.ydr`; `ydr-decisions --both` compara os dois lados. Primeira medida sem ajuste: 298 de 303. As diferenças eram quase todas regras do motor, corrigidas aqui: quando a janela de resposta abre, Magia Rápida do defensor, corrente em Cartas de Equipamento, FLIP sem alvo, Rocket Warrior, Blast Sphere, Backup Soldier e Dark-Eyes Illusionist. No App 3D, a Blast Sphere atacada vira na mesa, já que não há cena de batalha. Agora 1590 de 1618 em 21 duelos. Suíte com 51958 verificações, 60 de 60 duelos de fumaça (964 ataques), oito replays em `Match`. Falta: onze duelos ainda param antes do fim, dois deles num embaralhamento sem semente.

## I08

<a id="i08"></a>

**24/12/2026 — Kaiba e Yugi.** Lidos `kaiba_pc.exe` (SHA-256 `d38fe884b7d85def…`) e `yugi_pc.exe` (`f9b87e7b01e70ef7…`); endereços virtuais.
- **Kaiba:** ativação própria 00401C80 e 00401E40, invocação 004021A0, Set 004023A0, efeito de virar 004023E0, destruição 00402460, dano 004028E0. Vozes 0x10000021 (`ka01.wav`) a 0x10000065 (`ka69.wav`). Desenho dos bustos 0040E740; abertura 0040D950/0040DA70; resultado 0040E280/0040E340; decks 00438230.
- **Yugi:** 00404210, 004043D0 e 00404B60 (dano). Vozes 0x1000001E (`yugi_01.wav`) a 0x10000065 (`yugi_72.wav`). Bustos 0040D890; abertura 0040CC50/0040CEB0; resultado 0040D400/0040D580; decks 00434D50.
- **Cenas:** Blue-Eyes 0040DD00/0040DE30; Swords 0040D000/0040D170; invocações do Yugi 0040C6E0/0040C8C0. As duas primeiras são a mesma rotina: a figura cai linha a linha sobre a mesa, pela tabela de cossenos. Numa tela larga, ficam no meio, e a faixa de luz do Yugi vai de lado a lado.
- Os pedidos 0x100000NN são os mesmos números nos três jogos, com arquivos diferentes: `DuelCharacter.Voice` traduz por personagem.
- **Conferido** sob Xvfb: abertura dos dois, "You win" e "You lose" dos dois, as cenas do Blue-Eyes, das Swords e do Dark Magician, os bustos de dano do Kaiba (2, 3, 6, 7 e 10) e o 6 e o 7 do Yugi, recortes dos dezoito rostos, decks do Kaiba no duelo. Suíte (`OpponentChecks`): tabelas, arquivos, todos os quadros das cenas com os jogos reais e os 27 decks.
- **Duelos longos** (demonstração a 1,5×, 9 minutos contra cada um, decks fortes, 13 duelos): 113 reações do Kaiba e 138 do Yugi, com 27 e 34 pedidos diferentes, entre eles o Blue-Eyes, as Swords e as cinco invocações com cena; nenhuma exceção, nenhuma imagem faltando e a mesa nunca parada por mais de 4 s. As 141 vozes estão nos arquivos e têm duração (suíte).
- **Com som**, num dispositivo virtual gravado: nas demonstrações (330 s cada), 33 das 34 vozes do Kaiba e 37 das 38 do Yugi reconhecidas na gravação por correlação com os arquivos (mediana 0,84 e 0,91), no instante pedido. Também partidas de Single Duel jogadas por cliques, da abertura à fala final, duas contra cada um.
- **Quadros lentos** (`--reaction-log`, sem placa de vídeo, 71 reações): nenhum acima de 100 ms com reação na tela, e nenhuma segurou a fila. Os que houve são o primeiro quadro do duelo e o do aviso de fim. O verso da carta saía da memória e voltava a ser lido no meio do segundo duelo: corrigido no `DatResourceManager`.
- **Não conferido:** o empate dos dois em imagem, duelo online com eles e a comparação lado a lado com os originais.

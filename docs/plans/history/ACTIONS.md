# ACTIONS — histórico dos itens

Relatos movidos sem alteração de [ACTIONS.md](../ACTIONS.md) em 04/12/2026. O estado atual de cada item fica lá.

## A01 — Consolidar o contrato do scheduler

<a id="a01"></a>

Transformar `native-action-scheduler.md` em `docs/architecture/action-queue.md`: máquina de estados do comando (estágios 0/1/2), gates, formato do registro, tabela opcode → comando C# (começar por `CE`, `CF`, `72/1E`, `43`, `57`, `8E`, `B1`), lista de invariantes com grau de certeza (`assembly confirmado`/`observado`/`hipótese`). Fechar ou registrar como aberta cada hipótese acima. Sem implementar ainda.
  *Entregue:* [contrato da fila](../../../docs/architecture/action-queue.md), evidência anterior conferida com o SQLite de 22/11, casos de aceitação para A02, mapa inicial de opcodes e lacunas explícitas. Sem implementação; fases seguem em A07 (roteiro 11).

## A02 — `ActionQueue` e comandos tipados no `YAMI.Core`

<a id="a02"></a>

Fila FIFO, comando ativo único, subestados, continuações e gate de conclusão injetável (`IPresentationGate`). Comandos iniciais: `Draw`, `Summon`, `Set`, `SendToGraveyard`, `Discard`, `Destroy`, `Damage`, `Heal`, `Flip`, `ChangePosition`. Reaproveitar `queuedEffectDecisions` como caso de continuação por decisão.
  *Pronto quando:* testes de sequência reproduzem as invariantes 1–6 (ordem, um por vez, destruir 3 = 3 comandos, headless x com gate resultam na **mesma** lista de comandos).
  *Entregue:* PR #67 integrado à main (93846a7), CI integral 45318593622 verde. A02.1–A02.5: FIFO/gates/trace, identidade por ocorrência, dez tipos iniciais com adaptadores experimentais, Raigeki e consequências vinculadas, Summon/Set com tributos, Flip/ChangePosition, Morphing Jar e decisão real Skelengel. Critérios 1–6 cobertos por testes de sequência, alvo obsoleto, gate imediato/retardado e decisão. A02 encerra infraestrutura e pilotos; não significa migração integral de cartas, App/CPU, escolhas concorrentes, fases ou paridade nativa. Ver [handoff A02](../../../docs/architecture/action-queue-implementation.md). Migração restante em A03–A08/C12.

## A03 — Eventos de apresentação tipados ligados à fila

<a id="a03"></a>

O comando ativo expõe a apresentação que precisa terminar; `YAMI.LookAndFeel` consome o comando (não uma lista paralela) e sinaliza o gate. Substituir `PresentationSequence` paralela pela leitura dos comandos. Perfis Classic/Fast/Silent/Instant mantêm ordem e contagem.
  *Pronto quando:* a prévia de ativação e uma invocação normal rodam guiadas pela fila, sem tempo no Core.
  *Entregue:* PR #77, gate por comando, prévia de ativação, invocação e efeitos vinculados. Smoke Windows A04 (eceef63, CI 45328386043) executou 29/29 Applied, compras de ambos lados 265–267 ms, summon 1362 ms, Sparks/Raigeki 832/830 ms, dano 2117 ms, destruições 864/867 ms, fila vazia; operador confirmou animações de compra do Joey. Correção de abertura lab permanece em A04. Fecha piloto, não migração de toda apresentação/CPU nem fidelidade de timing nativo. [Contrato](../../../docs/architecture/action-presentation.md).

## A04 — Console de duelo no `YAMI.App`

<a id="a04"></a>

*Entregue:* PR #72, parser/runner compartilhado App/Lab, comandos legais e setup explicitamente privilegiado, state/diff, move-id, F10, scripts DAT. Smoke Windows: 18 comandos e 106 linhas idênticas entre gráfico e headless; correção de compra automática fff5e6e; eceef63 29/29 Applied, sem wait >=5s, decks 2/2, LP 8000/7800, operador confirmou animações dos dois lados e spawn instantâneo intencional. CI 45328386043 aprovado. Fecha critério de piloto; fase/lado, ataques e trace JSON arbitrário seguem A07/A05, sem alegar cobertura geral. [Contrato](../../../docs/architecture/duel-console.md).
  Modo console que **enfileira os mesmos comandos que as cartas usarão**: spawnar carta (mão/campo/deck/cemitério), mover entre zonas, comprar, invocar/setar, destruir, mudar LP, avançar fase, forçar lado. Os nomes devem espelhar o console nativo de `native_hooks` (`draw N [lado]`, `damage N [lado]`, `state`, `diff`) para rodar o **mesmo roteiro** nos dois lados e comparar. Uso principal: implementar e depurar cartas do zero apenas por essas interfaces, com feedback visual imediato.
  **Contrato do console:** jogador, CPU, cartas, testes, scripts e console são produtores da mesma API de comandos tipados do Core. A origem pode mudar a autorização/admissão (jogadas legais vs. operações privilegiadas de laboratório), nunca o executor, os gatilhos, a ordem ou a apresentação de um comando equivalente. `draw`, `destroy`, `damage`, `heal`, `move` etc. são propostas de interface textual; não presumir que todos já existem no console nativo. Resolver a identidade da ocorrência e revalidar na execução; distinguir destruir, descartar e enviar ao cemitério, mesmo quando o destino coincide. `spawn`/forçar fase/lado são comandos explícitos de laboratório, não mutações ocultas nem jogadas legais. Consultas `state`/`diff` são somente leitura. O parser/runner deve ser reutilizável sem raylib (RE/scripts/testes/headless); o App é um frontend opcional. Nunca contornar a fila nem conceder privilégios de debug ao jogador/CPU.
  *Incremento (28/11):* give por nome/ID, give-to por lado e reset-summon para testes visuais no duelo ativo; LabSpawn existente e LabResetSummonCommand privilegiado, sem alteração das demais regras. CI e validação gráfica pendentes.
  *Pronto quando:* um roteiro de compra, destruição e LP é executável interativamente e headless, gera os mesmos comandos/eventos/estado final sob as mesmas condições, e cada ação é animada no App. `state`/`diff` comparáveis ao nativo para operações suportadas; testar admissões inválidas e gatilhos normais de destruição.

## A05 — Trace de comandos comparável

<a id="a05"></a>

*A05.1–A05.7:* YDR, shuffle, identidade, movimentos, trace, CE/CF e ataque direto; CI 45325522858 aprovado. *A05.8:* batalha com alvo em piloto restrito, snapshots por papel 3C antes do dano e 7C destino final, matriz de combate e identidade, comparação 33/3C/7C parcial. CI 45326231602 aprovado; integração com A04 em curso, App, efeitos/FLIP/respostas e paridade dinâmica pendentes. [Contrato](../../../docs/architecture/native-replay-scenarios.md).
  *A05.9:* consulta `trace` compartilhada pelo console App/Lab e exportação headless de roteiros com `--trace-output=path`. O documento conserva a ordem dos comandos executados e distingue prefixos incompletos.
  *A05.10:* o comparador valida a sequência desde o primeiro evento e confere as contagens do cabeçalho ou do rodapé antes de comparar qualquer janela JSONL.
  *A05.11:* o console admite os ataques direto e com alvo dos pilotos. O Lab gera o trace compra → invocação → ataque → dano pelo mesmo console. A preparação da fase no piloto usa o setup existente até A07; captura dinâmica equivalente e cue de combate ainda pendentes.
  *A05.12:* os traces C# novos declaram a contagem de linhas executadas. O comparador valida a contagem disponível e a sequência desde 1 antes de aceitar qualquer janela, inclusive quando a lacuna fica fora dela.
  *A05.13:* o roteiro headless executa compra, invocação, entrada em batalha, ataque e saída pelo console e pela fila. O comando revalida lado e turno e mantém as regras de fase do sandbox. A projeção preserva essas linhas como `unmapped`. A07 segue aberto para o ciclo completo e a comparação nativa.
  *Aceitação A05.14:* o CI executa o Lab e compara sua saída com a janela arquivada 281–301. Compra, invocação, ataque direto e dano concordam nos quatro registros projetáveis. O relatório mantém 17 registros do arquivo e quatro comandos C# sem mapeamento e classifica a janela como inconclusiva. Outro roteiro produz quatro divergências no relatório. O PR #81 fecha geração e comparação de traces no escopo do piloto. Estado equivalente no executável e apresentação do combate seguem em A09.

## A06 — Quebrar `Duel` em motor + fila

<a id="a06"></a>

Mover as regras de `Demo.cs` para comandos e resolvedores pequenos; eliminar o OU de `Pending*` em favor do estado do comando ativo. Fazer **incremental**, uma família por vez, sem regressão nos testes existentes.
  *Pronto quando:* `Demo.cs` não decide ordem de ação; testes atuais passam.
  *Fatia de isolamento:* durante `Tick`, só o executor emite pelo sink. Continuações devolvem comandos no passo e callbacks de apresentação observam o comando e liberam o gate. `ActionQueueChecks` exercita tentativas nos três callbacks e na continuação, além do caminho autorizado de follow-up. O executor recebe um sink próprio, disponível durante a execução. Callbacks que recebem a fila pública não podem inserir comandos durante o tick. A migração das famílias e dos estados pendentes continua aberta.
  *Fatia de ativação com alvo:* o console App/Lab admite ativações direcionadas já migradas. A localização textual resolve para a ocorrência física antes de entrar na fila, com revalidação na execução. A admissão segue distinta de uma seleção interativa no tabuleiro.
  *Fatia de respostas para a mão:* o console lista e responde as seleções Deck/Cemitério → Mão já migradas. O script espera resposta explícita e sinaliza trace incompleto enquanto a escolha estiver pendente.
  *Fatia de respostas FLIP:* console App/Lab lista alvos de monstros e pares S/T (incluindo FIELD) e responde pelo produtor existente, por ocorrência, sem resolução duplicada. Bloqueia operações alheias enquanto a escolha está pendente; trace incompleto até resposta. Testes ambos lados, gates, duplicatas, recusa e identidade. PR #115, CI 45404987816 aprovado; FLIP em batalha e demais seleções ainda abertas.
  *Fatia de respostas para o campo:* console lista dono, origem, posição e slots livres e admite recrutamento individual, múltiplas cópias e ressurreição por ocorrência pelos produtores C12 existentes. Testes de escolha, gate, shuffle e donos consecutivos; combate legado é pré-condição para pedidos de recrutadores de batalha. PR #115, CI 45405582157 aprovado. A06 permanece parcial.
  *Fatia Damage Step:* ataque contra defesa oculta dos IDs restritos A05 usa revelação e cálculo em comandos distintos, sem Flip Summon. Gates, revalidação da reserva e comparação com legado nos dois lados; novos comandos unmapped. PR #119, CI 45429034187 aprovado antes da reconciliação; paridade nativa e cue gráfico ainda pendentes.
  *Fatia FLIP em batalha:* Skelengel (539/P118) em defesa oculta usa reserva de destruição, dano com gate, decisão opcional da fila, compra e finalização após o efeito (inclusive Exodia). CI 45515196933 aprovado; ambos lados, matriz ATK/DEF, aceitação/recusa, deck vazio, dano letal e trace independente do gate. PR #119. Continua restrito ao campo isolado; FLIPs com alvo e demais gatilhos de batalha seguem abertos.
  *Fatia FLIP com alvos em batalha:* Penguin Soldier (601/P087) reutiliza PendingFlipTarget e retorno por ocorrência; seleção bloqueia trace/roteiro, exclui destruição marcada e retoma combate após FinishFieldRemoval e gate. Testes de ambos lados, zero/um/dois alvos e paridade com legado não terminal. PR #129, CI pendente; campo isolado e ausência de novos opcodes preservadas.
  *Fatia destruição por efeito no Damage Step:* Man-Eater Bug (500/P072) exige alvo único, admite destruir defensor marcado e registra destino da ocorrência; cancela remoção de batalha duplicada quando a mesma carta já chegou ao GY por efeito. Testes espelhados, gates, identidade e contagem de eventos. PR #131, CI pendente. Recrutadores e campo ampliado seguem abertos.
  *Fatia recrutamento elemental P164:* seis IDs em combate isolado, gatilho só após chegada ao GY por batalha, ambas chegadas antes da primeira escolha, invocação/embaralhamento pela fila e próximo dono serializado. CI 45523672687 verde (51.135 checks); PR #132, projeção 7C de P164 unmapped, coleta 31 pendente. P168 e demais gatilhos não ampliados.

  *Consolidação:* PR #98, CI 45393879231 aprovado no head 4419fe2; dois roteiros Lab/DAT relatados no PR. Integrar fatia sem marcar A06 concluído; reconciliada com evidência de fases da main 15b54a0.

  *Resposta após Normal Summon (C12.1):* a janela que `FinishNormalPlacement` abre depois do gate conserva as opções e a prioridade existentes. App, CPU e console admitem o passe ou P196/P038 pelo mesmo comando, com revalidação da ocorrência e do Set. Ativação projeta a origem no gate A03. O gasto e cada destruição/vínculo têm um comando, e as buscas P006/P165 esperam a finalização. Regressões verificam ambos os lados, rejeição de substituição, passe, Trap Hole e a ordem de Torrential. O smoke sem janela usa o produtor normal do App em Classic e Instant. O SQLite v6 identifica P196/P038 e seus slots; decompilação e assembly no snapshot não cobrem os callbacks de ativação. A ordem demonstrada é do sandbox. `Demo.cs` 2618 → 2612 linhas. As respostas após Flip Summon e declaração de ataque continuam legadas.

*Evidência do P164 (PR #138):* o roteiro 31 recuperou o callback e confirmou o opcode de embaralhamento `60`, com seed produzida pelo RNG nativo. O trace C# conserva `ShuffleDeckCommand` como `unmapped`. [Contrato](../../architecture/native-replay-scenarios.md#roteiro-31--callback-p164-e-shuffle-no-trace).

*Produtores de ataque (C12.1):* o App, a CPU e o console admitem ataques diretos ou contra um slot por `TryQueueAttack`, que reusa os dois pilotos existentes. Quando o alvo já foi mirado pelo jogador, o gate preserva a etapa inicial da animação que a interface já aplicava. O executor, as restrições de campo e as regras de combate permanecem as mesmas. Testes do App exercitam ataque com alvo humano e CPU em Classic/Instant, comparando fila e estado final ao headless. Sem carta nova, sem alteração de `Demo.cs` e sem ampliar a cobertura nativa. A admissão fora do piloto conserva o caminho anterior até a migração dos casos restantes.

*Campo ampliado (C12.1):* os monstros normais dos IDs 24 e 1351 também podem ocupar slots fora de um ataque com alvo enfileirado. S/T, FIELD, equipamentos e espectadores de outros IDs continuam fora deste piloto. A finalização de FLIP verifica todas as ocorrências no destino escolhido, incluindo alvos fora do combate. Os testes cobrem retorno de duas cópias de Penguin Soldier em ambos os lados, recrutamento P164 com slots ocupados, rejeição de espectador não suportado e produtores jogador/console/CPU no smoke sem janela em Classic e Instant. O SQLite v6 contém `0057A930`, `005861F0` e `00594200` para P087. A preparação e o primário tratam slots e lados de múltiplos alvos. A ordem dinâmica desta fatia permanece validada no sandbox. `Demo.cs` tem 2618 linhas antes e depois. O ataque direto conserva suas restrições. Próxima lacuna de A06/C12.1: resposta a armadilhas e ampliação da classificação de campo.

*Resposta a ataque direto (C12.1):* o piloto de um atacante admite somente
Magic Cylinder elegível nos slots de S/T adversários. O App, a CPU e
o console compartilham o passe ou a ativação. A janela abre depois
da declaração. A espada usa o gate do passe e o brilho usa o gate
da ativação. A fila gasta a ocorrência Set antes de emitir o dano ao
atacante e mantém a Battle Phase. Os testes exercitam ambos os lados,
cópias do mesmo ID, revalidação e a sequência dos gates. O ramo mantém
o trace da declaração sem projeção nativa. A apresentação reaproveita
os cues existentes e ainda não foi comparada em captura pareada.
Demo.cs 2614 → 2614. Respostas a ataques com alvo, Mirror Force, Negate
Attack, outros S/T e campos fora do piloto continuam no fluxo legado.

*Negate Attack no piloto direto (C12.1):* o Set elegível entra na mesma
janela do App, CPU e console. A fila gasta a ocorrência antes de emitir
a saída da Battle Phase pelo comando de fase existente. A fase não pode
ser reaberta nesse turno. Os testes cobrem os dois lados, passe,
substituição de ocorrência, ausência de dano e a fase final. Ataques com
alvo e Mirror Force continuam legados. Demo.cs 2614 → 2614.

*Mirror Force no piloto direto (C12.1):* o mesmo produtor admite as três
armadilhas de declaração. Com uma resposta elegível, os normais 24 e
1351 também podem ocupar slots aliados. A fila reutiliza o lote de
destruição, gasta a armadilha Set, destrói uma ocorrência por comando e
registra o resultado ao terminar. Regressões dos dois lados verificam
dois monstros em ataque, defesa aberta e oculta, gates e LP intactos.
Ataques com alvo que abrem respostas e campos fora do piloto ficam no
legado. Demo.cs 2614 → 2614, cobertura preservada.

*Respostas a ataques com alvo (C12.1):* os combatentes já admitidos pelo
piloto podem enfrentar as três armadilhas Set elegíveis. O produtor
guarda ocorrência e posição do alvo no momento da declaração. O passe
usa a origem da declaração para a espada e retoma a mesma resolução
antes da revelação. Qualquer das três ativações cancela o ataque sem
revelar o defensor. Os testes cobrem os dois lados, a espera no gate,
passe, dano refletido, fim da fase e destruição. Não há novo
mapeamento de opcode; contexto fora do piloto permanece legado.
Demo.cs 2614 → 2614 e cobertura preservada.

*Respostas a Flip Summon (C12.1):* o App, a CPU e o console reutilizam
o passe e a ativação enfileirados para P196/P038 quando o FLIP não
abre outra seleção simultânea. O gate de revelação precede a resposta.
Skelengel toma a decisão na fila depois do passe ou da finalização da
armadilha, inclusive quando a carta já foi para o cemitério. Os lotes
FLIP já migrados preservam seus comandos antes da abertura da janela.
O recorte preserva a ordem C# do sandbox. A coleta 31 descreve o callback
P118, mas a ordem dinâmica no original ainda precisa de comparação.
Demo.cs preservado em 2614 linhas. Seleções de cartas ou alvos que
coexistem com a resposta permanecem legadas.

*Recuperação P018 após resposta de Flip Summon (C12.1):* Magician of
Faith e Mask of Darkness conservam a seleção original enquanto o
respondente passa ou ativa a armadilha. Após o último gate, a
recuperação volta a ficar disponível mesmo se Torrential destruir a
fonte e resolve antes das buscas de cemitério geradas na destruição.
Os testes cobrem ambos os lados, passe, destruição, escolha entre
cópias do mesmo ID e ordem com Sangan. A supressão é reavaliada antes
de retomar a seleção. Demo.cs 2614 → 2614. Seleções de alvos no campo
ainda usam o fluxo legado. Ordem verificada em C#, sem comparação
nativa equivalente.

*Recrutamento após resposta de Flip Summon (C12.1):* Bubonic Vermin
retoma a seleção opcional Deck → campo após o passe ou o gate final de
Torrential Tribute. Os testes C# cobrem ambos os lados, recusa sem
embaralhamento e escolha da ocorrência exata em defesa oculta depois
que Torrential destrói a fonte. Demo.cs permanece com 2614 linhas.
A ordem ainda aguarda comparação nativa.

*Pares de Magias/Armadilhas após resposta de Flip Summon (C12.1):*
Greenkappa e Tornado Bird guardam a ocorrência da fonte durante a
resposta e reapresentam os alvos originais ainda válidos. Se restar menos
que o par obrigatório, o sandbox encerra a escolha sem efeito. Os testes
C# cobrem os dois lados, passe, ativação de Torrential com e sem par
restante e o gate de destruição. Demo.cs permanece com 2614 linhas.
A precedência entre armadilha e FLIP aguarda comparação nativa.

*Alvo monstro após resposta de Flip Summon (C12.1):* Man-Eater
Bug, Hane-Hane e Penguin Soldier retomam o produtor compartilhado de
seleção com a ocorrência original da fonte. Escolhas obrigatórias
sem candidatos terminam após o último gate de Torrential. Penguin
Soldier pode recusar, inclusive pela CPU com campo vazio. Os testes C#
cobrem ambos os lados, passe, Torrential e Trap Hole em fixture com
ATK suficiente. A ordem dinâmica entre FLIP e armadilha segue pendente
de comparação nativa. Demo.cs permanece com 2614 linhas.

*Combate com Magias e Armadilhas baixadas (C12.1):* o produtor
compartilhado admite ataques diretos e com alvo quando as zonas
comuns contêm apenas Magias/Armadilhas baixadas com ocorrência
rastreável. Somente as armadilhas oponentes já elegíveis abrem resposta.
Os testes C# cobrem os dois lados, conservação das cartas baixadas,
dano e os três tipos de resposta em combate com alvo. Modificadores
ativos e vínculos de equipamento continuam fora deste recorte.
Demo.cs permanece com 2614 linhas.

*Magias de Campo no combate enfileirado (C12.1):* ataques diretos
e com alvo admitem Magias de Campo já suportadas, baixadas ou ativas,
com ocorrência rastreável. Ambos reutilizam os atributos efetivos
do Core. As regressões cobrem os dois lados, o bônus de ATK de Yami
no dano direto e a diferença entre Chorus of Sanctuary ativo e
baixado depois da revelação do defensor. Equipamentos e contínuas
nas zonas comuns seguem fora do piloto. Demo.cs permanece com
2614 linhas. Validação em C#.

*Equipamentos no ataque direto (C12.1):* o produtor admite
equipamentos fixos e dinâmicos que tenham fonte e alvo rastreáveis.
Dano direto e Magic Cylinder usam o ATK efetivo. Mirror Force
remove o equipamento ligado em um comando separado. Os testes C#
cobrem os dois lados e a limpeza no cemitério do dono do
equipamento quando o alvo pertence ao outro jogador. O combate
com alvo ainda requer migração da limpeza por destruição de
batalha. Demo.cs permanece com 2614 linhas.

*Equipamentos no combate com alvo (C12.1):* o combate comum
reserva a limpeza de cada Equip rastreável após o envio do monstro
ao cemitério. O comando de destruição do Equip reservado completa
mesmo após dano letal. As regressões C# cobrem dois lados, empate,
dano letal e equipamentos cruzados, com duas cópias do mesmo ID.
O recorte de FLIP em batalha ainda usa campo sem equipamento.
Demo.cs permanece com 2614 linhas.

*FLIP em batalha com equipamento (C12.1):* o piloto de Skelengel,
Man-Eater Bug e Penguin Soldier usa o ATK efetivo do atacante equipado.
Se o FLIP remove o atacante, a fila limpa o equipamento antes de
finalizar a destruição de batalha do defensor. Os testes C# cobrem
os dois lados, a compra, a destruição e o retorno à mão com um
equipamento controlado pelo defensor. Demo.cs permanece com 2614
linhas. A ordem nativa com equipamento ainda aguarda comparação.

*Normais do catálogo no combate (C12.1):* o Core incorpora o
inventário versionado de subtipos como recurso do assembly. Os
264 normais de C13 entram no combate com alvo e são admitidos
como aliados em ataque direto. O teste, sintético e com DAT
local, compara LP, revelação e movimentação com o legado nos
dois lados. Os IDs históricos do piloto continuam aceitos.
Demo.cs permanece com 2614 linhas. Sem alteração de catálogo ou
validação contra o processo nativo.

*Hane-Hane em batalha (C12.1):* a revelação em defesa usa o
produtor enfileirado de retorno obrigatório de um monstro. O
gate de dano precede a escolha. O defensor marcado não é um
alvo válido, enquanto Hane-Hane não marcado pode retornar a
si mesmo. Os testes cobrem ambos os lados, recusa inválida,
retorno do atacante equipado e retorno do próprio defensor.
Demo.cs permanece com 2614 linhas. Comparação em C#.

*Compra por dano de batalha (C12.1):* Masked Sorcerer e Bistro
Butcher usam a mesma intenção do sandbox legado. A fila aplica
o dano e suas esperas antes das compras individuais e conclui a
remoção de batalha depois do lote. Dano letal ou ataque cancelado
não inicia as compras. Exodia mantém a precedência sobre deck-out,
e o lote obrigatório termina de comprar as cartas disponíveis.
Regressões C# cobrem os dois lados, defesa revelada, passe de
armadilha, dano zero, remoção, deck-out e Exodia. Demo.cs
2614 → 2609 linhas. Ainda falta comparação com o executável.

*P168 em batalha (C12.1):* Nimble Momonga e Giant Germ
chegam ao cemitério pela fila e recebem, respectivamente, cura
de 1000 e dano de 500 ao oponente por comando. Somente após as
remoções, alterações de LP e respectivos gates o produtor oferece
as cópias; os dois donos escolhem na ordem das remoções. Os testes
cobrem os dois lados, empate, dano letal, recusa, duas cópias e
posição de invocação. Dano letal preserva a alteração de LP do
sandbox e impede a oferta. Demo.cs 2609 → 2607 linhas. A ordem
nativa segue pendente de comparação.

*P006 em batalha (C12.1):* Sangan e Witch of the Black
Forest agora podem combater pela fila e abrem buscas obrigatórias
Deck → mão pelo produtor existente quando chegam ao cemitério.
No empate, a busca do atacante precede a do defensor e a segunda
aguarda a transferência, o embaralhamento e o gate da primeira.
Testes C# cobrem os dois lados, filtros distintos, console, CPU
e proteção contra resposta legada. Demo.cs permanece com 2607
linhas. Comparação nativa pendente.

*P169 em batalha (C12):* Spear Cretin (1116) entra na fila de
combate. O snapshot guarda o histórico de revelação antes de limpar
o slot. Após a chegada ao cemitério e o gate, o mesmo produtor de
ressurreição oferece a escolha do controlador e depois a adversária.
A segunda espera a invocação da primeira. Testes espelhados cobrem
revelação em batalha, cópia distinta, ausência de disparo sem FLIP,
gates, console e CPU. Demo.cs 2607 → 2600 linhas pela reutilização
do registro do gatilho. A resolução de combate legada ainda atende
configurações fora do piloto. A comparação de P169 no Joey segue
pendente. [Contrato](../../cards/c12-queued-graveyard-revival.md).
[PR #212](https://github.com/ffdiego/YugiRE/pull/212) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45831426885).

*P018 em batalha (C12):* Magician of Faith e Mask of Darkness
abrem o seletor de recuperação por ocorrência quando reveladas no
combate. O App e a CPU aguardam o mesmo comando de movimento.
Uma carta marcada permanece até o fim do gate da recuperação.
Sem candidato, a fila conclui o combate sem abrir escolha.
Demo.cs 2600 → 2600 linhas. O despacho foi ligado à regra de seleção
e ao executor existentes. A batalha legada fica disponível fora
do piloto. SQLite v7 registra `00593530` para preparação de alvo.
Comparação dinâmica pendente.
[Contrato](../../cards/c12-queued-graveyard-recovery.md).
[PR #217](https://github.com/ffdiego/YugiRE/pull/217) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45874884888).

*P082/P088 em batalha (C12):* Needle Worm e Hiro's Shadow Scout
usam o mesmo lote do Flip Summon manual. Cada carta é movimentada
por comando e o defensor marcado aguarda a conclusão do lote.
A limpeza ocorre mesmo se a compra do Scout encerrar o duelo.
Demo.cs 2600 → 2600 linhas. A fatia liga o produtor de batalha
ao executor existente e preserva os caminhos de revelação fora dele.
Casos C# nos dois lados, incluindo deck insuficiente e gate.
[Contrato](../../cards/c12-queued-flip-deck-flow.md).
[PR #219](https://github.com/ffdiego/YugiRE/pull/219) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45876461293).

*P086 em batalha (C12):* Morphing Jar usa o mesmo lote do Flip
Summon para reservar os descartes e emitir as compras dos dois
lados. A finalização adjudica a insuficiência de deck antes da
remoção do defensor. Exodia e o empate por dois decks insuficientes
mantêm as políticas do sandbox. Testes C# cobrem gates, ambos os
lados, decks vazios e finalização após Exodia. Demo.cs 2608 →
2608 linhas. O produtor passa pelo executor já migrado e os
caminhos de revelação fora do recorte ainda usam o resolvedor
legado. O catálogo aponta `005860E0` para P086, sem corpo nas
tabelas consultadas do SQLite v7. Comparação dinâmica pendente.
[Contrato de FLIPs de deck](../../cards/c12-queued-flip-deck-flow.md).
[PR #225](https://github.com/ffdiego/YugiRE/pull/225) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45880054620).

### A06 — Piloto de batalha: neutralidade por texto e CPU sem travar (28/11/2026)

Relato no Alpha: CPU travava ao entrar na Battle Phase e o jogador não
conseguia atacar. Causa: após a retirada do combate legado (PR #271), o
piloto exige que todo monstro, retaguarda e campo estejam na lista de
suporte; um único monstro fora dela recusava qualquer ataque. A CPU
devolvia `Blocked` em vez de seguir para `EndBattle`, repetindo o mesmo
ataque. Correções:

- CPU pula candidato recusado e encerra a Battle Phase quando nenhum é
  admitido (sem execução de compatibilidade nem consumo do ataque).
- `YAMI.Cards.BattleNeutralEffects` pelo texto do DAT local: Fusão com
  texto só de materiais (30/34) e FLIP de efeito único sem redação
  persistente (28/39) são neutros face-up como atacante, defensor ou
  espectador; os 6 de ataque direto (`DirectAttackRules`) também.
  Monstros face-down fora do combate são espectadores neutros. FLIP
  face-down como defensor continua exigindo `IsBattleFlipPilot`.
- Revalidação da revelação aceita atacante neutro (antes abortava com
  "Reserved battle reveal changed").
- Recusa nomeia o primeiro elemento fora do piloto (`UnsupportedBattleBlocker`).

Validação local: suíte ativa 51587 checks, 0 falhas. Headless Alpha
(`YUGIRE_DUEL_SEED=1..60 YAMI.App --duel-headless`, DAT local): antes,
seed 1979 parava no turno 3; recusas de ataque da CPU 20889 → 106 e
ataques admitidos → 1464, 60/60 duelos concluídos. Restante: 4-Starred
Ladybug of Doom face-down como defensor (FLIP de batalha sem piloto).
Sem comparação nativa; hipótese conservadora pelo texto. CI pendente.

### A06 — Batalha por lista de bloqueio (28/11/2026)

Decisão do mantenedor: todas as cartas atacam e são atacadas. O piloto
por lista de permissões e a regra provisória por texto (`BattleNeutralEffects`)
foram retirados. `IsConsistentBattleField` verifica apenas consistência da
fila (ocorrências rastreadas e equipamentos rastreados). Único bloqueio de
regra: defensor face-down cujo FLIP tem resolvedor de Invocação-Flip mas não
rota de batalha (`HasFlipWithoutBattleRoute`: Morphing Jar #2, Greenkappa,
Tornado Bird, Lady Assailant of Flames, Fire Sorcerer, Immortal of Thunder,
Bubonic Vermin), porque revelar sem o efeito deixaria o histórico de FLIP
inconsistente. Efeito de batalha não implementado simplesmente não ocorre;
conhecidos: efeitos após dano de Drill Bug (1328) e Kycoo (1511).

4-Starred Ladybug of Doom revelada em batalha usa `ResolveBattleLadybugFlipCommand`
após o dano: um `DestroyCommand` por alvo com vínculos planejados, movimentos
esperados e o encerramento normal do FLIP de batalha.

Validação local: suíte ativa 51587 checks, 0 falhas; testes que fixavam a
restrição antiga foram invertidos. Headless Alpha seeds 1..60: 60/60
concluídos, 1479 ataques admitidos, 0 recusas da CPU. CI pendente.

## A07 — Turno e fases como comandos/estágios da fila

<a id="a07"></a>

A05 enfileira entrada e saída de batalha no sandbox. O roteiro 11 já foi recebido e importado no SQLite cumulativo v2, com dez funções e duas tabelas verificadas. Continuam abertos o ciclo completo de turnos na fila e a correlação entre índice do dispatcher, bits de fase e rótulo exibido. [Evidência e lacuna](../../../RE/docs/20-turn-scheduling.md#reprodução-e-evidências).
  *Encerramento no sandbox:* `turn end` admite entrada na End Phase e agenda a troca de jogador em outro comando. Acima do limite, `discard-end INDEX` responde por ocorrência; a troca espera o gate do último descarte. O efeito de encerramento existente também usa um comando por ocorrência após o gate de descarte e pode encerrar o duelo antes da troca. O trace projeta a troca aplicada como `03`, com lado que está encerrando e operandos zero. A entrada em End Phase, o descarte e a limpeza `02` seguem sem projeção. [Evidência](../../../RE/docs/20-turn-scheduling.md#projeção-da-troca-de-turno-em-a07).
  *Compra no sandbox:* `turn draw` reserva a compra legal do jogador ativo e revalida o turno na execução. A compra comum projeta `0x61`. A fila honra o gate da compra antes do processamento dos retornos atrasados de Standby e invoca a ocorrência do cemitério com `SpecialSummonCommand`. O modo experimental `--queued-actions` do App usa essa compra na abertura do turno e liga os botões de Battle, Main2 e End, mais o descarte obrigatório, aos mesmos produtores da fila. A CPU experimental admite as mesmas operações de fase, inclusive o descarte obrigatório. As oportunidades de fase e a correlação de sua cronologia nativa continuam abertas.
  *Reconciliação com A06:* PR #108 integra draw/Standby/end/discard/CPU em fatia incremental, mantendo seleções do console, trace incompleto e admissão isolada. CI anterior 45398551966 verde, novo CI pendente. A07 não concluído: ciclo/cronologia nativa e visual restantes.
  *Curas de Standby (C03.4):* o produtor de compra agenda a continuação de cura após a compra e os gates dos retornos atrasados. A compra pulada também entrega a fase e deck-out encerra antes das curas. Os testes cobrem CPU, ambos os lados, pose, duplicatas e um comando por ocorrência. [Cartas e limites](CARDS.md#c034--ganhos-de-lp-na-standby).
  *Retornos de End Phase (C03.6):* o produtor serializa as ocorrências de The Wicked Worm Beast, deixa a limpeza vinculada passar pelo gate e só então consulta o limite de mão. O descarte obrigatório e a troca de turno continuam tipados. [Cartas e limites](CARDS.md#c036--retorno-de-the-wicked-worm-beast-no-fim-do-turno).

  *A07.1 — correlação estática das fases (28/11):* SQLite v14 (quick_check ok) e replay de 1062 registros. Produtores 50/51/52/54/55 conferidos em assembly, 53 por decompilação; stubs do consumidor recebem 0..5 e o Draw de nomes usa fase + 6 * seletor de lado, coerente com a ordem dos manifestos DAT. Em 38 turnos concluídos, 26 sem Battle, 9 com Battle/Main2, 3 com Battle diretamente para End. Compra 61 é separada de 50; guardas nativas permitem pular etapas. Ainda faltam bytes da tabela comprimida 005B9AEC para validar o vínculo exato opcode/stub e observação pareada dos bits e rótulos; nenhuma mudança C# ou promoção de status. [Evidência](../../../RE/docs/20-turn-scheduling.md#a07--fases-seletores-e-replay-sqlite-v14-28112026).

  *A07.2 — supressão de fases:* assembly v14 confirma flags de Draw (bit 1), Standby (bit 2) e supressão mais ampla (bit 23) no DWORD A56430 + side*D44h. Draw suprimida termina sem compra; Standby suprimida ainda executa subestado 200; End com bit 23 ainda passa pelo trabalho de encerramento. Distinguir estágio e fase publicada. Roteiro 57 de VISUALS já coleta ambas as tabelas necessárias ao dispatcher; reutilizar a saída, sem nova coleta. [Evidência e critérios](../../../RE/docs/20-turn-scheduling.md#a072--supressão-de-fases-não-equivale-a-suprimir-trabalho). Sem mudança no motor; A07 continua parcial.

  *A07.3 — fechamento (22/12):* as tabelas `005B9AEC` e `005B9838`, lidas do executável, ligam `50`..`55` a seis stubs que passam 0 a 5 para `00404920`, e `61` à compra. O ciclo do C# confere com os oito replays e os 208 duelos da demonstração. Não medidos em execução: os bits de supressão de A07.2 em `A56430`. [Evidência](../../../RE/docs/20-turn-scheduling.md).

## A08 — Extrair `YAMI.Cards` e definir `EffectContext`

<a id="a08"></a>

Novo assembly com as definições de cartas por resource ID e as famílias de efeito. Dependências: `YAMI.Cards` → `YAMI.Core`, nunca o contrário; `YAMI.App` monta Core + Cards + LookAndFeel. O Core fica com o que vale para qualquer duelo (fases, batalha, invocação, a fila e `EffectContext`); o catálogo e o console (`A04`) criam cartas por resource ID a partir de `YAMI.Cards`.
  **`EffectContext`** expõe primitivos pequenos e combináveis (`Destroy(filtro)`, `Draw`, `Damage`, `Heal`, `Choose`, `Move`...), cada um **enfileirando comandos**; não muta o estado diretamente (invariante 1).
  **Açúcar para cartas triviais:** helpers como `DestroyMonsters(Side)` são só açúcar sobre `Destroy(filtro)`. Eles tiram uma foto dos alvos na resolução e enfileiram **um comando `Destroy` por monstro**; um comando cujo alvo já saiu do campo quando chega a vez é descartado. Ex.: Raigeki = `DestroyMonsters(Opponent)`; Dark Hole = `DestroyMonsters(Opponent)` + `DestroyMonsters(Own)`. A **ordem** entre lados e zonas é observável e deve ser conferida no original antes de ser fixada (hipótese até medir).
  **Efeitos com continuação** (escolha de alvo, gatilhos após a destruição, janelas de resposta) se expressam como passos esperados (`IEnumerable<Step>`; **sem snapshots por ora** — o replay vem de `seed + log de entradas`) e retomam em nova passagem da fila, sem recursão.
  Migrar para `YAMI.Cards` as regras declarativas existentes (`DirectDamageRules`, equipamentos, campo etc.) junto com `C12`.
  *A08.1–A08.2:* `EffectContext` compõe compra, LP, envio do custo ao cemitério e destruições de ocorrências verificadas. A limpeza vinculada segue imediatamente após a destruição que a dispara. O executor continua dono da admissão, das reservas e dos gatilhos. A extração do assembly e as decisões pendentes seguem abertas no [PR #101](https://github.com/ffdiego/YugiRE/pull/101).
  *A08.3:* a continuação de compra opcional admite primeiro a resposta. O executor revalida supressão, turno e disponibilidade antes de emitir a compra dependente.
  *Pronto quando:* Raigeki, Dark Hole e uma carta com continuação (ex.: escolha + destruição) vivem em `YAMI.Cards`, passam pelo console (`A04`) e produzem a mesma lista de comandos com e sem gate visual.

  *Reconciliação:* PR #101 preserva A06/A07; CI anterior 45392730663 verde, extração de YAMI.Cards ainda pendente.

### A08 — Definições puras de efeitos de fase (28/11)

`YAMI.Cards/TurnPhaseEffects.cs` concentra a tabela ordenada de
curas de Standby, cura de Marie no GY, classificação dos monstros
com cura de Standby, IDs de Dark Zebra/Wicked Worm Beast/Goblin
Attack Force e deslocamento de turnos do bloqueio de posição de
Goblin. Os produtores em Core continuam responsáveis por zonas,
ocorrências, pose, ordem, admissão, comandos, gates e execução.
Conservar a ordem da tabela anterior (1437, 1438, 1441, depois GY)
e a política de retomada atual; nenhum efeito novo nem promoção
de carta. O projeto Core já referencia Cards; esta fatia segue a
direção real do grafo de referências, sem criar dependência circular.

**Limite:** revisão estática, sem SDK .NET neste ambiente; CI obrigatório
antes de integrar. Não é encerramento de A08/C12.

**Inventário C12 (base 08db55c):** o App/CPU/Lab já usam os
produtores de fila; Core ainda tem `ActionQueue?` anexável e
`LegacyActionsBlocked` compartilhado com admissões de respostas
tipadas. Não apagar todos os `Pending*` por nome: alguns são
estado observado pelos produtores da fila. Em Demo.cs permanecem
entradas legadas internas (Draw, Play, Summon, Attack, EndTurn,
DiscardForEndTurn, ResolveEffectDecision e demais respostas).
Separar chamadas de testes históricos das pontes usadas pelo
executor; `AdvanceTurn`, `TakeTurnDraw`, `CommitManualPosition`
e `PlaceEndPhaseMessage` são helpers efetivamente usados por
comandos da fila, não candidatos a remoção indiscriminada.
Próxima fatia: tornar a posse da fila intrínseca sem perder a
configuração de gate/lab, retirar entradas legadas e estados que
não têm produtor atual; verificar cobertura e manter as regras
de supressão A07 separadas. Nenhuma remoção nesta fatia.

### A08 — Modifiers genéricos por instância (28/11/2026)

Diretriz do mantenedor: a engine não compara ID de carta; consulta
propriedades genéricas. O ID aparece só nas tabelas de dados de
`YAMI.Cards`. Primeira fatia: `TargetModifierEffects` (gatilho, tipo,
duração, só-oponente) e `CardModifier(Kind, Source, Lifetime)` no Core,
armazenado por instância. `ClearModifiers` no ponto único de saída de
campo remove o que a carta carrega e o que ela aplicou; uma nova
designação da mesma fonte substitui a anterior; `WhileSourceFaceUp`
fica inativo com a fonte face-down. Dark-Eyes Illusionist e Invitation
to a Dark Sleep viraram dados; `restrictedAttackTargets`,
`AttackRestrictedByMonster` e `BindMonsterAttackCommand` foram retirados
(`ApplyCardModifierCommand`). Sem mudança de comportamento pretendida.

Validação: `CardModifierChecks` (infraestrutura, 10 checks) e suíte ativa
51597 checks, 0 falhas; `RE/scripts/duel_smoke.sh 1 60` (local, DAT
necessário): 60/60 duelos, 1479 ataques, igual ao estado anterior.
Próximo: migrar para modifiers a trava de posição, o retorno de
controle e os bônus temporários/persistentes de ATK/DEF.

Segunda fatia (28/11/2026): `CardModifier` virou tipo base com um subtipo
por mecânica (`CannotAttackModifier`, `StatModifier`, `PositionLockModifier`,
`ControlReturnModifier`). Retirados `temporaryStats`, `persistentMonsterStats`,
`positionLockedThroughTurn` e `controlReturns`; a saída de campo limpa tudo
em `ClearModifiers` e a virada de turno expira só `StatModifier` temporário.
Modifiers acompanham a instância na troca de controle. Validação: suíte
ativa 51602 checks, 0 falhas (CardModifierChecks com estatísticas e trava);
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1479 ataques, sem mudança.

## A09 — Comparar combate em condição equivalente e apresentar o trace no App

<a id="a09"></a>

Obter um cenário nativo com estado inicial e comandos comparáveis ao piloto A05, preservar as lacunas do trace e validar a apresentação dos comandos de combate no gate do App. A05 entrega a projeção e o relatório headless. A07 cobre fases nativas. A reprodução visual do combate permanece na trilha VISUALS.
  *A09.1:* projeção somente leitura da declaração de ataque direto/com alvo; App usa o cue de espada existente no gate da declaração, antes de remoção/dano, sem novo relógio ou fila. Roteiro sem mira manual usa alreadyAimed=false. Regressão App sem DAT/display Classic/Instant, CI 45400089826 aprovado; smoke gráfico e captura nativa equivalente ainda necessários.
  *A09.2:* regressão App Classic/Instant espelhada para ambos os lados, CI 45402454877 aprovado. Roteiro DAT e comparador de trace/state/ordem dos gates com testes negativos; execução real no desktop e captura equivalente do original ainda pendentes. Ver [roteiro](../../../docs/architecture/native-replay-scenarios.md#a092--ambos-os-lados-e-smoke-dat).
  *A09.3 (PR #137):* o clique de ataque direto reutiliza a admissão tipada no campo isolado. A regressão de startup exercita o manipulador nos dois lados em Classic/Instant e exige a origem Player. O smoke gráfico e o cenário nativo continuam pendentes.
  *A09.4 (PR #140):* a CPU admite o ataque direto isolado pela mesma fila. A declaração origina um único cue e antecede o dano. Regressões de App e Core comparam CPU headless, Classic, Instant e o resultado legado.

### C12/A09 — Sandbox headless usa o mesmo executor

O runner de política restrita não resolve mais diretamente ações. JSONL conserva snapshots e acrescenta comandos executados; resultado Unsupported não significa derrota, empate ou validação do original. Para A09 ainda são necessários estados/decisões equivalentes e comparação com o executável. Não confundir esse smoke sintético com duelo diferencial.

### A09.5 — Checkpoints do roteiro headless

O Lab exporta o estado inicial e os estados após as linhas
admitidas, com o número da linha, a decisão pendente e a última
sequência executada. As observações usam o estado do Core no
limite em que o roteiro pode avançar. Uma falha conserva o
prefixo observado e marca a saída como incompleta. A validação
usa roteiro sintético. A correlação com checkpoints nativos
equivalentes, incluindo associação de ocorrências e RNG,
permanece pendente.
[Contrato de checkpoints](../../architecture/duel-differential-policy.md#checkpoints-do-laboratório).

### A09.6 — Comparação explícita de checkpoints

O comparador reaproveita a validação de integridade e a reconstrução do
estado da captura nativa na entrada do produtor. Recebe pares ordenados
de sequência nativa e linha C#, incluindo o estado inicial. Compara LP,
ordem da mão por índice interno e contagens de deck e cemitério por lado.
Relata o prefixo concordante, a primeira diferença observada e as lacunas.
Fixtures sintéticas exercitam concordância, divergência e resultado
inconclusivo. Ainda falta parear uma captura real com decisões e estado
equivalentes. A comparação de campo, fase e ocorrências segue pendente.
[Uso e limites](../../architecture/duel-differential-policy.md#comparação-de-checkpoints-pareados).

### A09.7 — Campo nos checkpoints pareados

O comparador passa a apontar o lado e o slot da primeira diferença de
ocupação, índice interno, face ou posição de defesa. O SQLite cumulativo
v7 foi conferido com o fingerprint do EXE. `0056C537` testa os 12 bits
do índice e zero indica slot vazio. As decompilações de `00568610` e
`005686E0` confirmam o bit 0 de defesa de monstro e o bit 1 de face
aberta em registro +6. `00405CB0` e o decodificador CE/CF documentam
os slots 5–9 de magia/armadilha e 10 de magia de campo. Testes
sintéticos cobrem divergência de postura, remoção e face, além de bit
alto irrelevante e slot vazio com flags residuais. Atributos
efetivos, associações e identidade de ocorrências seguem em aberto.

### A09.8 — Inventário para pareamento de checkpoints

O comparador disponibiliza `--inventory` e uma janela nativa opcional.
Lista argumentos do produtor, sequência, duelo, projeções de estado e
lacunas de leitura, além dos limites C# com contexto e escolha pendente.
Não escolhe pares por igualdade de estado nem atribui causalidade a comandos.
A validação integral do JSONL continua obrigatória. Fixture sintética cobre
lacuna, restauração por baseline, janela, limites C# e rodapé inválido.
CI pendente; primeiro pareamento real e atributos/decisões equivalentes
continuam em aberto. [Uso](../../architecture/duel-differential-policy.md#inspeção-antes-de-parear).

### A09.9 — Identidade dos blocos de atributos de combate

SQLite cumulativo v7, SHA256 a210880f69a0997492d81dd00e405e1e306d6cc4201f4948d7b8855e4236d379,
quick_check ok, fingerprint db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de.
Assembly 005B7C50–005B7CCD escolhe bloco atacante pelo bit 0 do seletor,
lado alvo pelo bit 1 e slots por shifts 8/11 &7. 005B7CFF–005B7D53
codifica lado e slot nos quatro bits baixos do descritor, defesa em bit 5,
e índice em 12 bits. 005B7D7A–005B7D9C zera índice do bloco alvo em ataque
direto (bit 2). 005B81D3–005B8206 grava ATK/DEF com clamp zero.
O inventário A09.8 usa essa projeção para correlacionar cada ator com o slot
físico observado, inclusive cartas de mesmo índice; não inferir ocorrência
quando índice/pose/descritor discordam ou falta sample. O campo occurrenceWord
é uma leitura nativa, não identidade C# mapeada. Testes sintéticos novos;
CI pendente. A captura Sogen anterior comprova utilidade dos valores, não
valida a nova correlação. Atributos de confronto não são necessariamente
atributos gerais do campo; comparação diferencial de atributos aguarda
checkpoint C# no estágio de cálculo equivalente. Nenhuma coleta nova pedida.

### A09.10 — Atributos efetivos na execução C#

Resultados de comando incluem `BattleCalculationObservation`, projetado na
exportação existente App/Lab. Reutiliza os mesmos valores de EquipmentStats
com bônus específico de confronto e guarda ambas as dimensões antes da
remoção; ataque direto reutiliza o cálculo que produz dano. Com resposta
pendente ou defensor oculto, o registro só aparece no comando que calcula
após passe/revelação; cancelamentos não criam amostra. Preserva a ordem e
os mapeamentos existentes, sem adicionar 0x31 hipotético. Testes de
infraestrutura cobrem identidade/slot, gate imediato/atrasado, direto,
alvo revelado e oculto, resposta e cancelamento. CI pendente; falta
comparador de atributos com pareamento explícito e primeiro cenário real.
[Contrato](../../architecture/duel-differential-policy.md#observações-c-no-cálculo-de-batalha).

<a id="a10"></a>

## A10 — API de cartas por classes e passos genéricos

Decisão do mantenedor (28/11/2026): deve ser simples criar uma carta nova,
inclusive pelo próprio mantenedor, sem acrescentar casos em `if` por toda a
engine. Cada carta com efeito é uma classe em `YAMI.Cards/Cards/<Tipo>/`
marcada com `[CardId]`; ganchos virtuais devolvem `EffectStep`s genéricos
(sequência lida como o texto do DAT) que o Core executa como comandos da
fila. Carta sem efeito usa a classe base. Escolhas do jogador pausam no
passo e retomam depois (sem estados `Pending*` novos). Família repetida vira
base com parâmetro. Guia: [card-api.md](../../architecture/card-api.md).

### A10.1 — Piloto: buscadores ao ir para o cemitério (28/11/2026)

`YAMI.Cards` organizado em `Api/`, `Cards/Monsters/` e `Data/`. API mínima:
`CardBehavior`/`MonsterCard`/`EffectMonster`, `EffectContext`, `EffectStep`
(`SearchDeckToHand`), `CardInfo` e `CardRegistry` por `[CardId]`. Sangan e
Witch of the Black Forest viraram classes; `CardSelectionRules.OnFieldToGraveyardFilter`
(switch por ID) foi removido. A seleção pendente recebe o predicado da carta
(`PendingCardSelection.Predicate`/`Accepts`, filtro `CardEffect`) e segue pelo
mesmo produtor de UI/CPU. Passo não suportado falha explicitamente.

Validação: suíte ativa 51606 checks, 0 falhas (busca do Sangan exercitada em
`ActionQueueRemovalChecks`); `RE/scripts/duel_smoke.sh 1 60`: 60/60, 1479 ataques
(o deck do Alpha não contém as duas cartas). Próximo: fechar C12 e iniciar
armadilhas (C06) com ganchos `OnActivate` e passos `Destroy`/`ApplyModifier`.

### A10.2 — Armadilhas normais por classe (28/11/2026)

Ganchos `CanActivate`/`OnActivate`, base `TrapCard`, `BoardView` somente
leitura no contexto e passos `Draw`, `GainLifePoints`, `SkipNextDrawPhase`,
`ChangePosition`. No Core, `ActivateCardCommand` paga a carta (`SendToGraveyard`)
e só depois traduz os passos em comandos (`CommandPlan`, ex-`EffectContext`
do Core, renomeado para não colidir com a API). Jar of Greed e Gift of the
Mystical Elf saíram dos caminhos de magia com ID; Time Seal e Windstorm of
Etaqua são novas. App e CPU usam o produtor de magia fixa existente. As
quatro entraram no deck do Alpha no lugar de quatro cópias de monstros
normais. Manifesto: as quatro Partial (tempo restrito à própria Main Phase).

Validação: `CardActivationChecks` (infraestrutura: turno do Set, pagamento
antes do efeito, um caso por passo); suíte ativa 51612 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1322 ataques (deck mudou), 259
ativações por classe em 58 duelos. Próximo: respostas no turno do oponente
(janela de resposta genérica) e passos `Destroy`/`Damage` com escolha.

### A10.3 — Respostas a ataque por classe (28/11/2026)

Base `AttackResponseTrap` (só em resposta à declaração de ataque do oponente),
`AttackView` com ATK/DEF atuais, `FieldMonster` com valores efetivos e passo
`ChangeStats` (`ApplyStatChangeCommand` → `StatModifier`). A janela de ataque
existente passa a listar armadilhas de classe; a resposta reaproveita o
pagamento das armadilhas de ataque e, em vez de anular, roda os passos e
emite `ContinueAttackCommand`, que replaneja e resolve o combate com os
valores do momento. Enchanted Javelin e Mask of Weakness (Done) entraram no
Alpha no lugar de Hinotama e Sparks.

Validação: `CardActivationChecks` (resposta após pagamento e ataque direto
continua; combate usa o ATK reduzido; passar mantém a armadilha setada);
suíte ativa 51615 checks, 0 falhas; `RE/scripts/duel_smoke.sh 1 60`: 60/60,
1456 ataques. Próximo: respostas a invocação e a dano, e passos com escolha.

### A10.4 — Janela genérica de resposta a eventos (28/11/2026)

Contrato a partir da lista nativa dos 35 eventos do prompt de ativação
([evidência](../../../RE/docs/research/native-activation-prompt-events-2026-11-28.md)).
API: `DuelEventKind` (por ora `DamageTaken`), `DuelEventView`, base
`EventResponseTrap` (`RespondsTo`/`OnEvent`), passo `Damage`, cemitérios no
`BoardView`. Core: `OfferEventResponses` após cada `DamageCommand` (exceto dano
conjunto adiado) pergunta, pela decisão da fila (`EffectDecisionKind.ActivateCard`),
a cada dono de armadilha elegível, em ordem de lado e slot; no sim paga
(`SendToGraveyard`, aceito por `IsRespondingCard`) e roda os passos, e segue para
a próxima. App mostra o texto do dlg 0xCC; CPU aceita. Attack and Receive e
Numinous Healer (Done) entraram no Alpha no lugar de Red Medicine e Dian Keto.

Validação: `CardActivationChecks` (dano pergunta, sim paga e aplica, não mantém
setada, cópia adicional no cemitério soma); suíte ativa 51618 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1442 ataques; log temporário em 20 seeds:
48 respostas, dos dois lados. Limitações: sem correntes; ordem de pergunta e
supressão do prompt não comparadas com o original (próxima coleta: Frida em
`FUN_0040BE00` sob Proton). Próximo: eventos de invocação e cemitério e passos
com escolha.

### A10.5 — Escolhas com pausa e evento monstro → cemitério (28/11/2026)

Passos `ChooseMonster` (pausa) e `Destroy`; evento `MonsterSentToGraveyard`
(0xCB). `RunSteps` executa os passos da carta mantendo o enumerador: uma
escolha abre `PendingCardChoice` (bloqueia outras ações) e a resposta
(`TrySubmitCardChoice` → `ResolveCardChoiceCommand`) retoma o mesmo efeito;
`Destroy` roda isolado para que os vínculos sigam o monstro. Eventos agora são
registrados pelo estado (`RaiseEvent`) e oferecidos pelo executor depois de cada
comando (`OfferRaisedEvents`), incluindo o dano. App: destaque azul e clique da
seleção de alvo existente, legenda com o nome da carta. CPU: maior preferência
dada pela carta. Michizure (Done) entrou no Alpha no lugar de um Mystical Elf.

Validação: `CardActivationChecks` (pausa com opções e bloqueio, só opção listada
admitida, retomada destrói o escolhido); suíte ativa 51621 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1277 ataques; log temporário em 20 seeds:
23 respostas da Michizure, 23 escolhas. Próximo: absorver `queuedDeckSearches`
e `queuedEffectDecisions` pelos passos com pausa; eventos de invocação.

### A10.6 — Eventos de invocação e Set (28/11/2026)

Eventos `MonsterSummoned` (Normal, Flip e Special; 0xA9–0xAE) e `MonsterSet`
(0xAF/0xB0), registrados nos pontos de conclusão já existentes. `DuelEventView`
passou a usar propriedades nomeadas (`Amount`, `ByBattle`, `SpecialSummon`,
`Card`, `Monster`). Passos `FlipFaceUpAttack` (`RevealFaceUpAttackCommand`, sem
FLIP) e `DestroyInHandAndDeck` (envios do maior índice para o menor e
embaralhamento); o envio Deck → cemitério aceita qualquer ocorrência fora das
reservas de moer e de Jar #2. Shadow of Eyes (Done) e Chain Destruction
(Partial: só invocações do oponente) entraram no Alpha no lugar de Upstart
Goblin e um Axe Raider.

Decisão: `queuedDeckSearches`/`queuedEffectDecisions` serão esvaziadas ao migrar
cada monstro com efeito ao ir para o cemitério para classes (política de migrar
ao tocar), em vez de uma refatoração única dos 16 pontos de retomada.

Validação: `CardActivationChecks` (Set e invocação perguntam; revelação em
ataque; cópias vão ao cemitério e a invocada fica); suíte ativa 51625 checks,
0 falhas; `RE/scripts/duel_smoke.sh 1 60`: 60/60, 1159 ataques; log temporário em
20 seeds: 20 Shadow of Eyes, 25 Chain Destruction, além das demais respostas.

### A10.7 — Recrutadores de batalha como classes (28/11/2026)

`CardInfo.Attribute` (`CardAttribute`), passo `RecruitFromDeck` e base
`BattleRecruiter(atributo)` com seis classes de uma linha (Mystic Tomato, Giant
Rat, Shining Angel, UFO Turtle, Mother Grizzly, Flying Kamakiri #1). Removido o
`switch` por ID `CardSelectionRules.BattleRecruitAttribute`; a seleção Deck → campo
recebe o predicado da carta pelo mesmo produtor de UI/CPU. Todas as revalidações
de seleção usam `PendingCardSelection.Accepts` (igual ao filtro antigo quando o
pedido não vem de classe). A fumaça pegou uma revalidação esquecida no produtor
de seleção de campo (17 duelos travados); o caso `A10 recruit` em
`CardActivationChecks` cobre esse caminho no CI. Mystic Tomato entrou no Alpha no
lugar de Hoshiningen.

Validação: suíte ativa 51628 checks, 0 falhas; `RE/scripts/duel_smoke.sh 1 60`:
60/60. As filas auxiliares continuam: esta fatia trocou a origem das regras
(classe em vez de ID), não a coreografia das retomadas.

### A10.8 — Tipo de monstro e revelação no lugar (29/11/2026)

`CardInfo.Kind` (`MonsterKind`) lido de `monster-subtypes.json` por
`MonsterSubtypeCatalog` (o antigo catálogo de Normais virou atalho). Passo
`RevealFaceUp` (face-up mantendo a posição, sem FLIP, com o evento de mudança
de posição para a apresentação). Ceasefire e Kunai with Chain (Partial)
entraram no Alpha no lugar de Pot of Greed e de um Magician of Faith.

Validação: `CardActivationChecks` (revelação no lugar e contagem por tipo; duas
escolhas em sequência); suíte ativa 51632 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 960 ataques, 92 escolhas da CPU admitidas.

### A10.9 — Armadilhas normais no turno do oponente (29/11/2026)

A janela de eventos também oferece `TrapCard` comuns (`OffersOnEvent`): só ao
jogador que não está no turno e quando `CanActivate` é verdadeiro; no sim roda
`OnActivate`. No próprio turno continuam ativadas por clique. Jar of Greed,
Gift of the Mystical Elf, Time Seal, Windstorm of Etaqua e Ceasefire passaram
a Done; Kunai with Chain segue Partial (interpretação do texto).

Validação: `CardActivationChecks` (oferecida no turno do oponente e roda os
passos; não oferecida nas próprias ações); suíte ativa 51634 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60; log temporário em 15 seeds: todas as 11
armadilhas de classe ativadas no turno do oponente. Limitações: sem oferta na
declaração de ataque nem correntes; quem é perguntado primeiro não foi
comparado com o original.

### A10.10 — Armadilhas normais na declaração de ataque (29/11/2026)

A janela de ataque lista também `TrapCard` comuns cujo `CanActivate` vale; no
sim pagam, rodam `OnActivate` e o ataque é replanejado (pode parar, como com o
Windstorm). CPU prefere armadilhas que param o ataque, depois respostas de
ataque, depois as demais. Evidência estática nova: eventos do prompt são
entradas da fila nativa (`FUN_005B9170`); hipóteses de quem é perguntado,
ordem e supressão listadas em [native-activation-prompt-events](../../../RE/docs/research/native-activation-prompt-events-2026-11-28.md).

Validação: `CardActivationChecks` (oferecida na janela de ataque; passos e
replanejamento); suíte ativa 51636 checks, 0 falhas; `RE/scripts/duel_smoke.sh 1 60`: 60/60.

### A10.11 — Armadilhas antes da troca de fase do oponente (29/11/2026)

Textos nativos 0xFB ("Your opponent is about to end his turn.") e 0x110 ("Your
opponent's Battle Phase will soon end."), achados por busca de texto constante
na tabela de diálogos. `OfferPhaseTrapsCommand(lado, comando)` pergunta ao outro
jogador antes de `EndTurnCommand` e do fim da Battle Phase e só então enfileira
a mudança. Os fixtures de turno respondem "não" a esses prompts. Produtor no
assembly ainda não identificado (coleta de memória).

Validação: `CardActivationChecks` (perguntado antes do fim do turno e da Battle
Phase do oponente; efeito antes da troca); suíte ativa 51641 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60.

### A10.12 — Escolha genérica no deck e no cemitério (29/11/2026)

Passo `ChooseFromZone` (mín./máx., preferência da CPU) e passos `AddToHand` e
`Banish` sobre `ZoneCard`. A escolha abre a janela de seleção existente com
destino `Effect`; o App reaproveita cliques múltiplos, Done e Skip e envia por
`TrySubmitZoneChoice` (`ResolveZoneChoiceCommand`), que retoma o efeito da carta.
Antes de uma escolha por índice, comandos já planejados são executados para não
deslocar a zona. Backup Soldier e Skull Lair (Done) entraram no Alpha no lugar
de um Battle Ox e do La Jinn.

Validação: `CardActivationChecks` (filtro da lista, picks à mão, duas escolhas
com banimento e destruição); suíte ativa 51649 checks, 0 falhas;
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1028 ataques; log temporário: 27 escolhas
do Backup Soldier e 63 do Skull Lair pela CPU. Próximo: migrar Spear Cretin,
recrutador de mesmo nome e buscador de ritual para esse passo e retirar as
filas auxiliares do C12.

### A10.13 — Gatilhos de cemitério pelo evento; fila antiga sem buscas/recrutamentos (29/11/2026)

O evento `MonsterSentToGraveyard` agora roda o `OnSentToGraveyard` da própria
carta (antes das respostas de armadilha) pelos passos genéricos. Sangan e Witch
(`DeckSearcher`), os recrutadores por atributo e os de mesmo nome (classes novas
Nimble Momonga e Giant Germ, `SameNameRecruiter`) usam `ChooseFromDeck`,
`AddToHand`, `SpecialSummon` e `ShuffleDeck`. Removidos do Core: os passos
`SearchDeckToHand`/`RecruitFromDeck`, `BattleSameNameRecruiter`/`BattleSameNameLifeChange`
(LP alterado direto na remoção), a abertura de buscas/recrutamentos pela
`queuedDeckSearches`, o efeito de LP planejado no combate e todo o caminho
`TryQueueDeckRecruitment`/`ResolveDeckRecruitmentCommand`. O console responde
escolhas de zona por `select-hand INDEX...|decline`.

Mudança de comportamento: o monstro recrutado vai para o primeiro slot livre (o
fluxo antigo permitia escolher o slot). Validação: suíte ativa 51649 checks,
0 falhas (testes de console e fila adaptados à escolha de zona);
`RE/scripts/duel_smoke.sh 1 60`: 60/60, 1028 ataques (igual ao estado anterior).
Restam na fila antiga: Spear Cretin, busca de ritual, Revival Jam e a compra do
Skelengel com a fila bloqueada.

### A10.14 — Spear Cretin e buscadores de ritual; fila de buscas apagada (29/11/2026)

Gancho `OnSummoned` (evento `MonsterSummoned`), `ctx.WasFlipped`, opções
`ExcludeSource`/`OffersFaceDownDefense` na escolha de zona e `CardInfo`
`IsRitualSpell`/`IsRitualMonster` (catálogo de vínculos do EXE) e
`CanBeSpecialSummoned`. Spear Cretin, Sonic Bird e Senju viraram classes.
Apagados: `queuedDeckSearches` e seu abridor, os produtores
`QueueSpearCretinRevival`/`QueueRitualSummonSearch`, `OnNormalOrFlipSummon`,
o reconhecimento de revivência do Spear Cretin e toda a seleção pós-remoção em
batalha (`OpenBattleRecruitmentCommand` e estados). Console: `select-hand ... set`.

Validação: suíte ativa 51655 checks, 0 falhas (teste de console do Spear Cretin
reescrito; caso novo de gatilho de invocação); `RE/scripts/duel_smoke.sh 1 60`:
60/60, 1028 ataques. Resta `queuedEffectDecisions` (Revival Jam e compra do
Skelengel com a fila bloqueada).

### A10.15 — Revival Jam como classe; fila de decisões apagada; C12 fecha (29/11/2026)

Passos `OfferToPayLifePoints` (pausa com decisão da fila; não oferecido se o
pagamento zera os LP; aceitar paga) e `ReviveAtNextStandby` (agenda a revivência
do Standby existente). Revival Jam (1405) virou classe; a CPU aceita o pagamento.
O pedido antigo era enfileirado sem respondedor (a CPU ficava bloqueada) e foi
apagado com `queuedEffectDecisions`, `PendingEffectDecision`, `BeginNextEffectDecision`
e o abridor `BeginNextQueuedDeckSearch` com todas as chamadas. Skelengel sempre
usa a decisão de compra da fila (o ramo "fila bloqueada" foi removido).

Validação: suíte ativa 51659 checks, 0 falhas (caso novo: pagar agenda a
revivência, recusar não paga); `RE/scripts/duel_smoke.sh 1 60`: 60/60, 1028 ataques.
Limitação: a trava "não muda de posição no turno da revivência" não está modelada.

### A10.16 — Gancho `OnFlip`: 11 FLIPs como classes (29/11/2026)

Base `FlipMonster` (`OnFlip` + dica `CpuWantsToFlip`). Caminho único: na Flip
Summon, a janela de resposta à invocação vem primeiro e depois os passos; no
ataque, `RunBattleFlipCommand` roda os passos depois do dano e só então a
remoção de batalha termina (o defensor movido pelo próprio efeito não é removido
de novo). Passos novos: `Confirm` (decisão "Activate the effect of %s?", dlg
0xFA, tipo `OptionalEffect`), `ReturnToHand`, `LoseLifePoints`; `BoardView`
ganhou Spell/Traps, LP e tamanho das mãos; `CardInfo.IsSpell/IsTrap`. O console
responde escolhas de monstro por `select-flip SIDE SLOT`.

Classes: Man-Eater Bug, Hane-Hane, Bite Shoes, 4-Starred Ladybug of Doom,
Magician of Faith, Mask of Darkness (`GraveyardRecoverer`), Skelengel, Princess
of Tsurugi, Slate Warrior (o −500 de quem o destrói continua no Core),
The Immortal of Thunder (incluindo a perda de 5000 LP no cemitério) e Bubonic
Vermin. Saíram do despacho por ID, da heurística da CPU e da perda de LP do Core.

Validação: suíte ativa 51635 checks (testes de console de FLIP reescritos para o
comportamento observável; retirado o caso que injetava Royal Command no meio da
resolução; caso novo de FLIP por ataque); `RE/scripts/duel_smoke.sh 1 60`: 60/60,
1043 ataques. Os ramos antigos desses IDs ficaram inalcançáveis e saem na fatia
seguinte, junto com os 10 FLIPs restantes.

### A10.17 — Todos os FLIPs como classes; maquinário antigo de FLIP apagado (29/11/2026)

Os 10 FLIPs restantes (Penguin Soldier, Morphing Jar, Morphing Jar #2, Needle
Worm, Hiro's Shadow Scout, Greenkappa, Tornado Bird, Lady Assailant of Flames,
Fire Sorcerer, Dark-Eyes Illusionist), Invitation to a Dark Sleep, Dream Clown
(`OnChangedToDefense`, evento 0xB2) e as propriedades de ataque direto e de
penalidade em batalha (Mystic Lamp e família, Alligator's Sword Dragon, Zombyra,
Slate Warrior) viraram classes. A escolha de carta ficou genérica: monstro ou
Magia/Armadilha do campo, opcional ("Done"/`select-flip decline`). Passos novos
de zona planejados na hora de rodar: `MillDeck`, `DiscardHand`, `BanishTopOfDeck`,
`BanishRandomFromHand`, `DrawAndDiscard`, `ReturnToDeck`, `ExcavateUntilMonsters`,
e `PreventAttack` (modifier com duração explícita).

Apagados: `FlipEffectRules`/`DuelFlipEffect`, `PendingFlipTarget`,
`PendingFlipSpellTrapTargets`, `DemoQueuedMonsterFlipTargets`,
`DemoQueuedFlipSpellTrapPair`, `FlipSpellTrapSelectionRules`, `FlipBanishBurnRules`,
`ImmortalThunderRules`, `MonsterPositionEffectRules`, `TargetModifierEffects`,
`DirectAttackRules`, o recrutamento de mesmo nome e a recuperação do cemitério
antigos, os fluxos de baralho/Jar/Jar #2/banish-burn, 15 comandos de FLIP, o
tipo de decisão `DrawOneOnFlip`, a UI e a CPU antigas de FLIP e o
`select-st-pair`/`select-recruit` do console. Todo FLIP agora tem rota de batalha.

Validação: suíte ativa 51447 checks, 0 falhas (testes de console reescritos;
aposentados 3 arquivos históricos por carta: `ActionQueueFlipChecks`,
`QueuedFlipDeckFlowChecks`, `QueuedFlipBanishBurnChecks`; casos novos de passos
de zona); `RE/scripts/duel_smoke.sh 1 60`: 60/60, 1039 ataques.

Limitações: empate por baralho vazio simultâneo do Morphing Jar não é mais
detectado (quem compra primeiro perde); destruir/devolver uma Magia isolada não
faz a cascata do Destiny Board; um Royal Command ativado no meio de uma escolha
já aberta não a cancela; banish face-down da Lady Assailant não é modelado.

### A10.18 — Base `SpellCard`; magias de compra e LP como classes (29/11/2026)

Magia normal por classe: ativada da mão (com zona livre) ou Setada na Main Phase
do dono, vai ao cemitério e roda `OnActivate`; dica `CpuWantsToActivate`. Passo
`SimultaneousDamage` (empate se os dois chegam a 0). Classes: Pot of Greed,
Upstart Goblin, Sparks, Raimei, Hinotama, Final Flame, Ookazi, Blue/Red Medicine,
Goblin's Secret Remedy, Soul of the Pure, Dian Keto, Rain of Mercy, Tremendous
Fire. Validação: suíte 51447 checks; fumaça 60/60. Pendente: apagar
`LifePointSpellRules`/`FixedSpellEffects` e o executor antigo (agora
inalcançáveis para esses IDs); Card Destruction segue no caminho antigo.

### A10.19 — De-Spell como classe (20/12/2026)

De-Spell (1009) saiu do caminho legado de alvo de Magia/Armadilha (`SpellTrapTargetRules`, constante `PositionAndRemovalEffects.DeSpell`) e virou a classe `DeSpell`. Ela segue o perfil nativo P067, o mesmo da Armed Ninja:
- **Candidatos (`0057A6E0`):** qualquer carta virada para baixo, ou carta de face para cima que não seja Armadilha, numa zona de Magia/Armadilha ou de Campo dos dois lados, exceto a própria.
- **Primário (`005859E0`):** um alvo de face para cima é destruído. Um alvo virado para baixo é revelado (`RevealSetCard`, 0xF1 15) e destruído se não for Armadilha; uma Armadilha volta a ficar virada para baixo.

O legado só aceitava Magia de face para cima. O alvo virado para baixo era o limite do Partial, e a carta passa a `Done` (748/771).

**Validação:**
- 51832 checks.
- 8 replays como na baseline.
- Smoke 60/60 idêntico.
- Console: Waboku baixada é revelada e volta; Pot of Greed baixada é revelada e destruída.

### A10.20 — Remove Trap e Spiritualism como classes (20/12/2026)

Remove Trap (1004) e Spiritualism (1539) viraram classes em `Spells/RemoveTrapAndSpiritualism.cs`, ao lado da De-Spell (A10.19) e da MST. Com isso, o caminho legado de alvo de Magia/Armadilha ficou inalcançável:
- `SpellTrapTargetRules.SupportsQueued` agora é `false`.
- `Supports` só mantém a Remove Trap na mão da fixture sandbox, como `SpellTrapWipeRules.Supports` faz para os wipes.
- `QueuedTargetedSpellTrap`, `ActivateTargetedSpellTrapCommand` e o roteamento do App seguem no código, mas mortos. Apagá-los é o próximo passo.

**Motivo:** o caminho legado não carimbava `EffectOfSide`. A Remove Trap do oponente numa Armadilha de face para cima não oferecia a Driving Snow (C06); no console, agora oferece.

**Outras mudanças:**
- O `ydr-replay` deixou de passar o alvo dessas duas na linha de comando (`activate hand INDEX SIDE spell SLOT`): a escolha da classe é respondida pelo 008 do replay, como na MST.
- A verificação histórica `QueuedTargetedSpellTraps` (`CpuDuelChecks`, 93 checks) testava o caminho legado e foi aposentada, como a da Fissure.

**Validação:**
- 51739 checks.
- 8 replays como na baseline. O esgota-cartas (registro 336, Spiritualism) fecha em Match com a classe.
- Smoke 60/60 idêntico.
- Console: Remove Trap destrói a Skull Invitation de face para cima → Driving Snow oferecida. Spiritualism devolve a Pot of Greed baixada à mão → nenhuma janela (Gust não é oferecida).

**Limite:** a proteção da Spiritualism contra negação não é modelada; o legado também não modelava.

### A10.21 — Caminho legado de alvo de Magia/Armadilha apagado (20/12/2026)

Com MST, De-Spell, Remove Trap e Spiritualism como classes, o caminho legado estava inalcançável. Foi apagado:
- **Core:**
  - `QueuedTargetedSpellTrap.cs` (`QueuedSpellTrapTargetCandidates`, `TryQueueTargetedSpellTrap`);
  - `ActivateTargetedSpellTrapCommand`, com seu executor, apresentação e custo de mão;
  - os campos `PrimaryTarget`/`PrimaryDestroyed`/`PrimaryReturned`/`FlipPair` do `Wipe` (só o caminho apagado os preenchia);
  - `Duel.SpellTrapTargets` e `DuelSpellTrapTarget`;
  - `SpellTrapTargetRules.SupportsQueued/ReturnsToHand/AcceptsSide/Accepts`.
- **Protocolo online:** `TargetedSpellTrapIntent` ("targetedSpellTrap").
- **AI:** `DecideTargetedSpellTrap`; as classes têm a própria dica de CPU.
- **App:** a seleção provisória de alvo de Magia/Armadilha (`queuedSpellTrapSelection` e afins) em `DuelScreen` e na ajuda.
- **Console:** `activate hand|set INDEX SIDE spell SLOT|field` agora é recusado com a orientação de usar `select-flip`.

**Testes:**
- `QueuedTargetedSpellTrapChecks` (fora da execução) e `QueuedInsectBarrierChecks` (já aposentada) foram apagadas.
- As históricas `QueuedDarkDoorChecks` e `DynamicEquipmentLifecycleChecks` destroem a carta direto, sem a MST legada.

**Validação:**
- 51739 checks.
- 8 replays como na baseline.
- Smoke 60/60 idêntico.

### A10.22 — Eternal Rest como classe; três famílias antigas apagadas (22/12/2026)

- **Eternal Rest** (655) era a última carta no caminho antigo de destruição em massa. Agora é uma `MonsterWipe` com `FieldMonster.EquipCount`: conta o que está equipado ao monstro, como a Maha Vailo (`0057AAA0` chama `0056D5C0`, a mesma contagem). O oponente passa a poder responder em corrente.
- **Core, apagado:** `MonsterWipeRules`, `SpellTrapWipeRules`, `QueuedSpellTrapWipes.cs`, `QueuedTargetedMonsterSpells.cs`, a reserva `Wipe` da fila, o piloto `TryQueueRaigekiFromHand` e os seis comandos deles.
- **Intents, apagadas:** `TargetedMonsterSpellIntent`, `PaidTargetedMonsterSpellIntent`, `RaigekiFromHandIntent` e duas famílias de `ZoneSpellIntent`. Eram inalcançáveis.
- **App e console:** saiu a seleção provisória de alvo (`fissureSelection`); `activate` não recebe mais alvo.
- **Validação:** 51987 checks, 8 replays em `Match`, 117 duelos da demonstração até o fim com as mesmas decisões, 60 de 60 duelos de fumaça.

### A10.23 — O resto das magias por catálogo apagado (22/12/2026)

- **The Dark Door** e **Infinite Cards** viraram classes, com as regras de campo `OneAttackerPerBattle` e `NoHandLimit`. Eram as únicas Contínuas fora da API: agora podem ser respondidas em corrente e perdem o efeito com as Magias negadas.
- **Apagado no Core:** compra, LP, busca no Deck, manipulação de mão e Card Destruction por ID, a resposta de seleção antiga (`QueuedDeckSearch`, `QueuedHandSelection`), `CardSelectionFilter`, `CardSelectionDestination` e os comandos deles. As cartas já eram classes, então nada disso rodava.
- **Intents apagadas:** `ZoneSpellIntent`, `HandSelectionIntent` e `DeckSearchIntent`. Toda lista é respondida por `ZoneChoiceIntent`.
- **O que ainda vai por ID:** Rituais, Fusão, Equipamentos e Magias de Campo, que são mecânicas próprias.
- **Validação:** 51990 checks, 8 replays em `Match`, 117 duelos com as mesmas decisões, 60 de 60 duelos de fumaça.

### A10.24 — ATK/DEF contínuos e traços de batalha por classe (22/12/2026)

- **Classes novas:** os 12 monstros que contam cartas (Machine King, Buster Blader, Muka Muka, Nuvia…), as seis auras de atributo, Soul of Purity and Light, Spirit of Flames, The Rock Spirit, Kinetic Soldier, Insect Soldiers of the Sky, Mad Sword Beast e Hayabusa Knight.
- **Ganchos:** `StatBonus` recebe um `StatBoard` (campo, mãos, Cemitérios, fase). `MonsterCard` ganhou `BattleBonus`, `Pierces`, `AttacksPerTurn` e `DestroyedByNormalSummon`.
- **Corrigido pela leitura de `0056DD30` e `005B7DA2`:** as contagens e os bônus de batalha usam o Tipo e o Atributo com que o monstro é **tratado** (DNA Surgery, Dragonic Attack, Scroll of Bewitchment); um nome proibido pela Prohibition não dá bônus; um monstro que a batalha já vai destruir não dá aura aos outros; com Umi em campo, a Legendary Fisherman e a Deepsea Warrior ficam fora das auras e da Lightning Blade.
- **Apagado:** `CountedMonsterAttributes`, `ElementalBattleAttributeRules`, `MonsterAuraRules`, `ElementalPositionRules`, `GraveyardArrivalRules`, `TimedEquipmentRules` e a parte morta de `DeckFlowRules`.
- **Validação:** 52003 checks, 8 replays em `Match`, 208 duelos da demonstração com as mesmas 21227 decisões, 60 de 60 duelos de fumaça.

### A10.25 — Equipamentos por classe (22/12/2026)

- **As tabelas viraram classes:** cada Equipamento declara `CardBehavior.Equipment` (em quem cabe, o bônus fixo, se perfura) e, quando o valor muda, `StatsForEquipped` (Megamorph, United We Stand, Mage Power, 7 Completed, Germ Infection, Stim-Pack, Cocoon of Evolution). As 21 Magias simples ficam em `EquipSpells.cs`. Saíram `DynamicEquipmentRules` e as tabelas de `EquipmentRules`, que só confere o alvo.
- **Corrigido pela leitura de `0056FD40` e `0056DD30`:** o Tipo ou Atributo exigido é conferido sempre que o ATK é lido, então um Guerreiro tratado como Dragão perde o bônus da Legendary Sword mas fica com a carta; com Umi em campo, a Legendary Fisherman e a Deepsea Warrior não ganham nada de um Equipamento que não seja Armadilha.
- **The Emperor's Holiday** (a CPU) passa a contar qualquer Equipamento do oponente, não só os da tabela antiga.
- **Validação:** 52011 checks, 8 replays em `Match`, 208 duelos da demonstração com as mesmas 21227 decisões, 60 de 60 duelos de fumaça.

### A10.26 — Efeitos do dano de batalha e os últimos monstros por classe (22/12/2026)

- **Um caminho só:** White Magical Hat, Masked Sorcerer, The Bistro Butcher, Drill Bug e Kycoo usam `OnBattleDamageInflicted`, entre a queda dos LP e a explosão do monstro destruído (`00578540`). Saíram `BattleDamageEffectRules` e quatro comandos próprios.
- **Corrigido:** Kycoo escolhe antes de o monstro destruído chegar ao Cemitério (antes escolhia depois); a Kuriboh agora pode responder ao dano desses monstros também numa batalha; e a Wall of Illusion atacada por um deles também age.
- **Outras classes:** Goblin Attack Force, Dark Zebra, The Wicked Worm Beast e os quatro substitutos de Fusão. O Core não pergunta mais por eles.
- **App:** o sorteio de uma carta da mão (`0x21`) passa a mostrar a moldura correndo pelas cartas em todo efeito que sorteia, não só no White Magical Hat; antes a tela só esperava o tempo.
- **O que fica como tabela do original:** receitas de Fusão, pares de Ritual, Exodia, Destiny Board e a lista de monstros que só entram por Invocação-Especial.
- **Validação:** 52019 checks, 8 replays em `Match`, 208 duelos da demonstração com as mesmas 21227 decisões, 60 de 60 duelos de fumaça.

## A11 — Replays `.ydr` do original como gabarito

Proposta do mantenedor (29/11/2026). O `.ydr` ([estrutura](../../../RE/docs/29-replay-ydr.md))
guarda os decks e uma lista de registros de 8 bytes. É o mesmo formato que a
fila nativa grava em `005B9170` (opcode + 3 argumentos). Nos sorteios (opcode
0x60) o registro já leva o resultado do `rand()`. Um replay do original
contém, então, decks, decisões e aleatoriedade.

Objetivo: um importador headless, sem tocador visual, que:
1. lê o `.ydr`;
2. monta o estado inicial com os mesmos decks;
3. traduz cada opcode num comando tipado;
4. executa no Core e compara o estado a cada passo, apontando a primeira
   divergência, como em [duelos diferenciais](../../architecture/duel-differential-policy.md).

O custo principal é mapear os opcodes nativos, o que dá para fazer aos poucos:
invocar, atacar, trocar de fase, ativar e responder. Dependência: as janelas
de resposta no formato final (C06), para que as decisões do replay tenham
onde entrar. Status: `Planejado`, depois da unificação das janelas.

### Primeira fatia: `ydr-replay` (02/12/2026)

`YAMI.Lab` ganhou `YdrFile` (leitor C#; cabeçalho, 2 decks de 3 grupos, registros de 8 bytes, tamanho fechando
exato) e `YdrReplayRunner`. Comando: `dotnet run --project src/YAMI.Lab -- ydr-replay replay.ydr --dat ../passion/data.dat [--json out] [--max-records N]`;
saída 0 coincide, 1 diverge, 2 entrada inválida, 3 inconclusivo.

- **Abertura:** a ordem dos decks vem da reconstrução estática (seed do cabeçalho, `NativeRng.ShuffleHighMode`, lado inicial primeiro), igual
  a `reconstruct_joey_replay_opening.py`. `Duel.FromOrderedDecks` distribui as 5 primeiras cartas sem embaralhar. O relatório traz `openingSha256`; as duas ordens completas coincidem com a saída do script Python. Antes de cada
  colocação (mesmo fora do escopo mapeado), o executor confere que a carta na mão do C# é o resource ID gravado: primeira verificação em execução da reconstrução, já nos dois lados (lado 0 no #12/#15, lado 1 no #25).
- **Decisões (alimentadas pelo console):** 0x01 (compra do turno), CE (`summon`/`set`), CF Set de S/T, 0x33/0x34 (`attack`),
  0x53/0x54 (`battle begin/end`, hipótese: marcadores de fase), 0x55 (`turn end`, duas vezes se a End Phase ficar pendente).
- **Resultados (só comparados):** 0x61, 0x03, 0x42/0x43, 0x3C, 0x7C e as próprias CE/CF/33/34, contra `ActionTraceProjection`. Desvio,
  decisão rejeitada pelo motor, pergunta sem resposta no replay ou opcode sem mapa encerram a execução.
- **Ignorados (hipóteses, listados em todo relatório):** 0x0D, 0x50–0x52, 0x02, 0xE6, 0x6F, 0x92. Qualquer outro opcode para a execução.
- **Chainlink (`scratch/replays/chainlink-replay.ydr`, 694 registros):** turno 1 inteiro (compra, invocar 756, setar 1141, fim de turno)
  e a compra do turno 2 batem (5 linhas comparadas). Para no #25: CF com flag 1 (ativação face-up
  de Card of Safe Return). Próximo: ativação de Spell, 0x72 e correntes (0x0A/0x0B/0x0E); a trilha de ataque (0x32/0x33/0x30/0x31/0x3C/0x7C)
  só será exercitada em outro replay ou depois da ativação.
- Limites: o replay grava resultados do original, então a concordância cobre apenas o prefixo comparado e não prova a regra
  (ver [duelos diferenciais](../../architecture/duel-differential-policy.md)). Teste sintético em `YdrReplayChecks`. Playback visual fica para a fatia seguinte, reaproveitando o tradutor de decisões. **Tempo:** o `.ydr` não guarda
  tempo nenhum. Comparar timing exige rodar o mesmo replay no original (Proton, `RE/scripts/proton_capture.sh` + GDB) com carimbo por comando
  no despacho da fila e medir contra a duração de cada gate no App; dependência da fatia de playback.

### `ydr-replay`: 8 replays, o que mudou no Core e os bloqueios (02/12/2026)

Mantenedor copiou 7 replays para `scratch/replays/`. O executor aceita agora replays em que o primeiro lado é o nativo 1 (lado do motor =
nativo ^ primeiro; o último argumento do 033 também inverte), ativação face-up de Spell da mão (`activate hand`), entrada na Battle Phase
(0x32 → `battle begin`; 0x53 é só o marcador), Flip Summon (0xAD com B=0 e C=0 na Main Phase → `flip SLOT`) e ataque. Perguntas do motor são respondidas pelo replay: janela de ativação (aceita se o
registro 0x72 daquela carta vem logo depois, recusa se não vem), escolha de carta da mão/deck/cemitério (id em E6/DF, ou a chave de 8E:
byte alto = 2×posição no deck serializado+lado nativo, o que distingue cópias), posição de invocação especial (0x70, argumento 3: 1 ataque,
0x100 defesa) e alvo no campo (a única opção, ou o 0x79 que registra a carta removida). Dentro de um bloco de efeito/batalha os opcodes sem
mapa são pulados e contados (`skippedInEffects`); fora dele continuam parando a execução. Ignorados (hipóteses, listados no relatório):
0x0D, 0x50–0x52, 0x02, 0x7F, 0x91, 0x0E, 0xE6, 0x6F, 0x92. `YDR_TRACE=1` mostra cada comando emitido, linhas do motor e efeitos nativos
pulados; `YDR_CARD=id,id` imprime nome e texto. A mão é conferida contra o replay antes de toda colocação (abertura reconstruída bate nos 8).

**Mudanças no Core achadas por replay (evidência: registros):**
- Efeito FLIP de Flip Summon é o elo 1 da corrente e resolve mesmo se a resposta (Torrential Tribute, elo 2) destruiu o monstro antes (esgota-cartas-2 53–65: depois do Torrential, 0x62 manda 5 cartas ao cemitério). O motor descartava o efeito se o monstro saísse do campo; corrigido em `ResolvePosition`.
- Ordem da batalha: o replay tem 031 → 03C → 043 → 07C (chainlink 70–74). O código fazia 043 antes de 03C, contra o contrato A05.8 ("3C antes do
  dano"); corrigido em `QueuePlainBattleOutcome` e o teste A05.8 agora exige o snapshot antes do LP e o LP antes do 07C final. **A apresentação
  do App depende dessa ordem e não foi revista: conferir visualmente um ataque com dano e destruição.**
- O defensor recrutador (Mystic Tomato) também recebe 3C e 07C (chainlink 57–58): a projeção não o exclui mais.
- 043 com argumento 3 = 0 é Life Points pagos (custo); dano continua 1 (exodia 28, esgota-cartas 12). `DamageCommand.Paid`.
- Cartas novas: **Wall of Illusion** (1049; gancho `EffectMonster.OnAttacked`, depois do dano e antes da retirada; `EffectContext.BattleAttacker`;
  exodia 49–59) e **Gravekeeper's Servant** (1063; `CardBehavior.AttackDeckCost`, custo de ataque de descartar do topo do deck).

| Replay | Chegou em (linhas comparadas) | Parou por |
| --- | --- | --- |
| chainlink | **Match 694/694** (143 linhas) | o Appropriate compra 2 do deck vazio: as duas compras `061` são gravadas antes do duelo acabar |
| exodia2 | **Match 1065/1065** (193 linhas) | quarto replay completo; o Kuriboh da mão cancela o dano de batalha |
| esgota-cartas | **Match 951/951** (161 linhas) | sétimo replay completo |
| perdi-por-cartas | **Match 1179/1179** (221 linhas) | segundo replay completo (o fim é o `004` da compra com deck vazio) |
| replaycomrelinquishe | #987 de 1062 (155), inconclusivo | depois do Morphing Jar #2 (#862–927) o motor invoca outros monstros do deck do lado 0 (47 e 1901) e o original invoca 1049 e 1123 (mostra 730, 1049, 1123): a ordem do deck depois da embaralhada com semente (21074) difere; a causa provável é a ordem em que os monstros devolvidos entram no topo antes de embaralhar. As variantes testadas (inverter, ativo primeiro, por slot) não mudaram o resultado |
| esgota-cartas-2 | **Match 601/601** (106 linhas) | sexto replay completo |
| exodia | **Match 1062/1062** (196 linhas) | terceiro replay completo: vitória por Exodia `005` seguida do `004` |
| jam | **Match 1358/1358** (266 linhas) | primeiro replay completo: termina na compra com deck vazio (`061` + `004`) |

**Jam, de #364 a #842 (2026-12-02).** O playback nativo mostrou a ficha no slot 0: o Morphing Jar do slot 0 tinha sido destruído pela Torrential Tribute, mas o motor rejeitava a `DestroyCommand` de um monstro com Equip ligado quando já havia `finishScheduled` (a regra de "ação isolada" agora exige só fila vazia). Achados do original: (1) Jam Breeding Machine não impede o Set de monstro, só invocações (Set não é Summon; `SummonsLocked(lado, fonte, forSet)`); (2) Torrential Tribute responde também a Special Summon (Monster Reborn, #582); (3) a janela de resposta ao dano (Numinous Healer) abre entre `043` e `07C` (`ContinueAfterResponsesCommand`); (4) com efeito de dano depois da batalha (Drill Bug) a ordem é `031`, `03C`, `043`, `072`, `07C`; (5) trocar o Field Spell grava `079(10,1,2)` + `011` antes da nova ativação (ignorados no executor).

**Parasite Paracide e Drill Bug (jam, #842 a #1092).** A carta entra no topo do deck do oponente antes da embaralhada com a semente gravada (só assim o jam a compra em #841); só age quando quem a compra não é o dono original (Drill Bug a coloca no próprio deck e a compra em #680 não dispara nada); sem zona livre ou com invocações travadas (Jam Breeding Machine) ela vai da mão ao cemitério (`072`, `04D`, `079`) e o dano de 1000 não gera `043` (`Damage.Unlogged`). A compra da fase de compra agora oferece o efeito (`OfferDrawnCardEffect` em `TurnDrawCommand`). Drill Bug embaralha o deck inteiro com a Paracide dentro e só depois a leva ao topo.

**Jam fecha em Match.** Cold Wave (1312) entrou (`LockSpellTrapsUntilNextDrawPhase`: trava Set e ativação de Spell/Trap até a próxima Draw Phase de quem a jogou; o original grava `086` dos dois lados e `087` ao levantar), o seletor de alvo de campo passou a preferir o primeiro 079 do replay e não a primeira opção, e a compra com deck vazio mantém a palavra `061` (o replay a grava seguida de `004`).

**Chainlink no original (playback com screenshots, 2026-12-02).** A contagem do deck aparece sob a pilha no canto superior esquerdo (oponente) e inferior direito (jogador). No fim do chainlink a pilha do lado 0 já sumiu antes das compras do Appropriate: o deck dele estava vazio no original também, e a "carta faltando" era só o motor pular a compra. O Appropriate agora compra 2 mesmo com deck vazio (e perde o duelo), como o original.

**Perdi-por-cartas, de #115 a #458 (2026-12-03).** Bait Doll volta ao deck do dono e embaralha depois de resolver (`0060` com semente; entra no topo antes do embaralhar, como a Parasite Paracide). Royal Decree e outros Traps simples agora são oferecidos ao outro jogador depois da compra da Draw Phase (#164–166). Big Shield Gardna (1201) troca de posição depois de atacado. Ordem de batalha com efeito do defensor: `03C`, `043`, efeito, `07C`. Sangan: a carta buscada é nomeada pelo `075` seguinte quando nenhum `0E6/0DF/08E` a nomeia.

**Perdi-por-cartas fecha em Match.** Além do acima: as Effects de End Phase de cartas viradas (Swords of Revealing Light se destrói no fim do 3º turno do oponente) rodam antes do descarte de mão cheia (`079` e depois `08E`), Nimble Momonga faz uma pergunta por cópia (uma `072` e uma `070` por cópia), The Shallow Grave: cada `0DF` vale para o lado do seletor, Equip Spell virada (Magical Labyrinth) ativa-se com `equip set`, o `079` de um Equip ligado ao Tributo é ignorado e a ordem `03C`, `043`, efeito, `07C` vale também para o defensor com efeito `OnAttacked`.

**Exodia fecha em Match.** Reaper of the Cards (83) e Rocket Warrior (1231) entram; Reaper escolhe uma carta Set, destrói a Trap e só mostra e devolve a Spell (o original grava `075` e depois volta a face para baixo). Spellbinding Circle: o jogador escolhe qualquer monstro do oponente (a ativação não nega o ataque se ele não for o atacante) e a carta se destrói junto com o monstro escolhido (vínculo de Equip). Graceful Charity escolhe duas cartas pelas `08E`.

**Exodia2 fecha em Match.** Kuriboh (57) da mão: depois do `03C` o jogador pode descartá-lo (`072`, `0EA`, `08E`) e o dano `043` some; o `07C` segue.

**Esgota-cartas-2 fecha em Match.** Morphing Jar #2 não devolve a si mesma ao deck (ela é destruída pela batalha: `07C` do seu slot, uma invocação por lado) e todo monstro devolvido a um deck entra no topo antes da embaralhada com semente.

**Relinquished, de #598 a #783.** The Fiend Megacyber sem tributo é uma invocação especial inerente: não gera `0CE` e não gasta a Normal Summon do turno (`PlacementObservation.TributeWaived`). Um Equip Spell destruído enquanto espera na corrente não faz nada (Mystical Space Typhoon responde ao Snatch Steal e o controle não muda).

**Graverobber (1091) é um Trap na DAT** (classe 21), ativado do campo Set na Main Phase: pega uma Spell do cemitério do oponente para a mão (`0DF`), ela é jogada (`0CF`+`072`) e depois vem o dano de 2000 (`073`, `043`). Morphing Jar #2 só conta os monstros de Level 4 ou menos devolvidos, e a retirada continua até achar essa quantidade de monstros invocáveis (os de Level alto são descartados e não contam).

**Esgota-cartas fecha em Match.** Três regras do original: (1) um FLIP escolhe seus alvos na declaração, antes da janela de resposta (Tornado Bird: dois `008`, depois a Chain Destruction tira um deles e só o outro volta); a janela só abre depois das escolhas (`OfferRaisedEventsCommand` segura os eventos levantados); (2) os monstros de um mesmo wipe vão ao cemitério juntos e seus gatilhos formam uma corrente, oferecida quando o wipe termina, com o último resolvendo primeiro (Witch é o link 1 e Sangan o link 2, que escolhe antes); (3) um gatilho termina por inteiro, escolha incluída, antes de o próximo começar (a escolha de carta é legada e não segura a fila).

DNA Surgery: o mantenedor informa que o jogo tem um seletor de Tipo real, com ícones de Tipo; fica para depois.

**Crush Card no original (screenshots do playback, relinquished 268 e 282):** cada carta checada da mão do oponente aparece face-up, ampliada e com moldura, uma por vez, com o texto no painel esquerdo (a Change of Heart na ativação; a Witch of the Black Forest na compra). O motor agora emite `RevealHandCardCommand` por carta (a de ativação, na ordem da mão, e a de cada compra vigiada) e o evento `HandCardRevealed(lado, índice, carta)`; **o App ainda não anima a revelação**.

Crush Card (660), Solemn Judgment (1028) e Gryphon Wing (1062) saíram do relinquished (#282 → #598); uma ativação de carta Set gravada como `0x91`+`0E`+`0x72` que o motor não perguntou vira `activate set SLOT`. Cartas desta rodada: Solemn Wishes passou a ser oferecida depois da compra do oponente na Draw Phase (pagamento de 500 a cada compra própria depois de virada), Bait Doll (parcial), Giant Germ/Nimble Momonga com perguntas por cópia. Faltam nomeadas pelos replays: Crush Card (660), Parasite Paracide (762) e Drill Bug (1328), DNA Surgery (1145). O alvo `0x08` é `(lado, slot×256 + tipo)` com tipo 0 monstro, 5 Spell/Trap, 10 campo.

**Revival Jam: declaração e pagamento são duas perguntas (correção do mantenedor).** Em #601 o jogador declarou (072) e não pagou: deck de Time Machine, a ideia é a carta devolver o Jam sem custo, mas pagar antes também é possível. O motor agora pergunta a declaração na destruição (`Confirm`) e o pagamento só quando a declaração resolve, depois da janela de resposta e se o Jam ainda está no cemitério (`PayLifePointsForRevival`). O chainlink foi de #605 a #691 de 694 com isso.

**Revival Jam: pagamento na resolução, não na declaração.** No chainlink o pagamento `043 1000 (última palavra 0)` vem logo depois do `072` quando ninguém responde (#415–416), e não vem quando a Time Machine devolve o Jam primeiro (#377–393, #510–526, #564–579): a declaração resolve depois da janela e o efeito falha se o monstro já saiu do cemitério. O motor pagava ao aceitar; agora a pergunta continua na destruição, mas o pagamento e o agendamento do revival rodam depois da janela de resposta (`ResolveDeclaredRevivals`). O executor também escolhe, numa janela com várias armadilhas, a que o replay ativa (0x72) e cada ativação responde uma pergunta só.

**Ground Collapse (1320).** Correção do mantenedor: o jogador não escolhe as zonas; elas saem na mesma ordem de prioridade das invocações (chainlink 444–451: zonas 0 e 1 do oponente). `BlockFreeMonsterZones(lado, 2)` bloqueia as duas primeiras zonas livres do oponente enquanto a carta estiver face-up; `Duel.ZoneBlocked/ZoneFree` entram em todas as buscas de zona livre (invocações, tokens, controle, revival, ritual). Desconhecido: o comportamento com 4 ou 5 monstros do oponente (aqui exige 2 zonas livres para ativar). O seletor de zonas e o `UseZoneChooser` foram removidos.

**Embaralhar o campo (0xAE).** Depois do Cyber Jar o original grava `0xAE (semente, 0, máscara)` para o lado que ficou com 2 ou mais monstros virados: a máscara tem um bit por zona (3 = zonas 0 e 1, 5, 7, 15) e a semente alimenta o mesmo embaralhamento do gerador MSVC. Conferido no chainlink 189: o Jar (zona 0) e o Jam (zona 1) trocam, e o Jam fica na zona 0 como no screenshot. O mantenedor observou que o jogo embaralha os monstros em Set depois de Special Summon virado para baixo. Core: `ShuffleFieldCommand` (só com 2 ou mais monstros virados), usado pelo Cyber Jar e pelo Morphing Jar #2 (esse sem AE nos replays, onde só havia um monstro virado por lado). O pagamento de PV do Revival Jam e das magias de mão passa a sair como `043` com última palavra 0.

**Mudança de posição está gravada: é o `0x7F (slot, 0, 1)` (correção do relato anterior, 02/12).** O original só reproduz o que está no replay, então a mudança tinha que estar lá. Screenshots do playback (chainlink) mostram o Alpha do oponente (slot 0) deitado até #297 e em pé a partir de #303, e o Morphing Jar do mantenedor (slot 1) em pé em #283 e deitado em #320; os registros no meio são `0x7F 0 0 1` (lado 0, #297) e `0x7F 1 0 1` (lado 1, #308). Ou seja, `0x7F (A, 0, 1)` troca a posição do monstro do slot A do dono (Ataque ↔ Defesa), seguido de `0E (A, 17, 1)`; o `0x7F (A, 1, 1)` que segue um `E6` é o Flip Summon. Eu tinha tratado os `0x7F` como marcadores de espera e depois inferido a mudança pelos ataques seguintes; o executor agora mapeia o `0x7F` para `position SLOT attack|defense` (alterna). Nada é inferido; a tentativa de inferência foi removida.

Cartas feitas por pedido dos replays (02/12): Cyber Jar, Lightforce Sword (volta no Standby do 4º turno do oponente contando o da ativação: ativada em #171, volta em #305) e Spellbinding Circle (parcial). Novos mapeamentos: posição de Special Summon por decisão (0x70, 1 Ataque / 0x100 Defesa virada), pagamento de Revival Jam (043 com palavra final 0), descarte do End Phase (08E com a chave), Special Summon da mão banindo do cemitério (E6 carta,0,5 + 08E ×2 + 070), efeitos do End Phase (08B/079 depois do 055). As três paradas de posição acima não são regra: o monstro em Defesa que ataca é pulado como comportamento do original.

Novos mapeamentos do executor (02/12): tributo (0x57 slot → `summon … tributos`, 0x95 ignorado), Flip Summon por `E6 (carta,0,3)` ou `AD (carta,0,0)`, Spell de campo da mão (CF slot 10), alvo de troca de controle (0x83: slot×256+lado), posição de Special Summon ligada ao 0x70 pela segunda palavra do DF, tributos no CE da projeção (as palavras do CE são as mesmas). Core: um monstro FLIP atacado registra 03C antes do dano e do FLIP (`SnapshotBattleRemovalCommand.RecordOnly`) e sai do campo depois (`DetachBattleRemovalCommand`), e o 07C ainda é registrado quando o próprio FLIP o tirou do campo (Morphing Jar #2).

**Embaralhadas (decifradas):** o 0xC6 é o embaralhamento da mão e o 0x60 o do deck; o primeiro argumento de cada um é a semente (15 bits) do gerador MSVC (`NativeRng`, passada para trás: a mesma do embaralhamento da abertura). Conferido nos dois casos de mão (Sinister Serpent, Wall of Illusion) e confirmado pelos replays avançarem (exodia2 de #151 a #452). O jogador observou: toda carta que volta à mão embaralha a mão (com efeito visual), e cartas que viram Set embaralham as Set do campo (Morphing Jar; ainda não implementado). Core: `ShuffleHandCommand` depois de `ReturnToHand` (campo→mão) e de `MoveToHand` (cemitério→mão; do deck, depois do embaralhamento do deck) e `Duel.ShuffleLikeNative`; o evento `HandShuffled` existe, **o App ainda não anima o embaralhamento da mão**. O executor entrega as sementes gravadas ao motor.

Sorteios: o executor injeta no motor o descarte aleatório gravado (Delinquent Duo: a chave 8E do primeiro registro vira o índice da mão, via `Duel.UseEffectRandom`); isso fez o relinquished passar do #76 ao #119. Embaralhadas de efeito (recrutadores) ainda usam o RNG do motor: o 0x60 que as segue (`17226`) não está decodificado, e uma diferença de mão depois delas sai como inconclusiva, não como divergência. Swords of Revealing Light (347) foi implementada por causa do relinquished (#76).

Resumo: até 164 registros e 30 linhas comparadas por replay. A concordância cobre só o que foi comparado; opcodes pulados dentro de blocos
aparecem como `skippedInEffects` e o resumo imprime o total. Validação: build, 51367 checks, 60/60 duelos do `duel_smoke.sh` (964 ataques,
linha de base 962), testes Python de replay/trace.

**Replay no original (02/12/2026):** `RE/scripts/native_replay_play.py` toca um `.ydr` no Replay Mode do jogo original (Proton) e grava, por comando, o instante em que ele chega à cabeça da fila; `RE/scripts/native_replay_timing.py` resume por opcode. Primeiro resultado: ordem idêntica à do `.ydr` e medianas por opcode (compra 400 ms, início de turno 2134 ms, fase 566 ms, ataque 1099 ms…), em [native-replay-playback-timing.md](../../../RE/docs/research/native-replay-playback-timing.md). É a base para comparar o tempo do App; falta cruzar com as durações dos gates.

Próximos passos: (1) decodificar o 0x60 e reproduzir as embaralhadas do original (hoje só o descarte aleatório é injetado); (2) Cyber Jar e demais cartas que o replay nomeia
(`YDR_TRACE=1` lista os 0x72 pulados); (3) janela de armadilha contínua após compra; (4) 0xC6/ordem da mão; (5) playback no App e tempo
(o `.ydr` não guarda tempo; exige captura do original com carimbo por comando).

### Battle Phase só com atacante (02/12/2026)

`Duel.CanBeginBattle` exige ao menos um monstro do jogador da vez que possa declarar ataque
(face-up, em Ataque, sem trava de carta, custo pagável: `MayAttackInBattle`). A Main Phase 2 só se alcança
saindo da Battle Phase, então sem atacante nenhuma das duas é oferecida (botões, CPU e console). Regra
pedida pelo mantenedor; a evidência nativa do gate do botão ainda não foi extraída (conferir no replay).
O teste do CPU passou a dar um atacante ao lado 1 e o de equipamento em batalha usa um defensor que
não é Gearfried (1351 destrói o equipamento).

Relato 03/12/2026 (tempo × original): o harness `RE/scripts/app_replay_timing.sh` toca as fases ao vivo
(banners, giro) sem a apresentação produzir comandos; a compra de turno vem do replay. O gate deixa terminar a
continuação do lote do turno anterior (descarte de End Phase travava fila e fase). Evidência `004812B0`: o aviso de
fase retém a fila até o contador chegar a `0x80` (16/24 atualizações) e o fade segue sem reter; o App adotou a
retenção e enfileira a compra após o aviso de Draw. Chainlink: turno −1, fim −3,5, compra→colocação −7 atualizações.
[Detalhes](../../../RE/docs/research/replay-timing-comparison.md).

Relato 03/12/2026 (LP): o comando nativo de LP `00408470` pede a mudança com retenção, espera a rampa, pausa 11
atualizações, libera e espera o consumo; o flash não retém (`0047C4B0`). O App adotou o modelo (curas 54/55 e 50/51
atualizações no chainlink). Em aberto: a rampa do dano de batalha começa no estado 7 do combate (`00414110`), que o App
não apresenta; e a explosão de batalha está no snapshot (antes do dano) e não no `0x7C`: mudar a ordem no Core é
decisão do mantenedor. [Detalhes](../../../RE/docs/research/replay-timing-comparison.md).

Relato 03/12/2026 (resultado de batalha): o `0x31` nativo é o estado 7 do objeto de batalha (32 atualizações, busy
`00413F10`), que já pede o LP com retenção. O Core expõe o dano planejado na resolução (`PlannedDamage`); o gate do App
segura 32 depois da espada e prepara a rampa. Chainlink: ataque −35 → −3,4 e LP de batalha +32 → 0. Replays inalterados
(7 Match). Visual do objeto de carta do estado 7 não portado; cancelamento do pedido (Kuriboh) é hipótese.

Relato 03/12/2026 (ordem da destruição, decisão do mantenedor): o `0x3C` só registra; o monstro sai do campo com a
explosão no `0x7C`, depois do dano e da janela de resposta. Replays inalterados (7 Match); `0x3C` +22,5 → −3,5 no
chainlink e no jam. A taxa de quadros não faz parte da fidelidade (não copiar o fps baixo nativo); suavização depois.

Relato 03/12/2026 (uso do efeito e Standby): o comparador junta âncoras idênticas e seguidas, como a sonda 92. Gatilhos
de cartas viradas e efeitos de Standby mostram o uso (`ShowCardEffectCommand`, nativo `0x72`, 20 atualizações).
`BeginStandbyPhaseCommand` (nativo `0x51`) abre a Standby depois dos gatilhos da compra. Replays inalterados (7 Match).
Total chainlink −1192 → −936 e jam −2917 → −2575 atualizações. Aberto: FLIP/devolução ao deck do jam antes da Battle
Phase. Ver [comparação de tempo](../../../RE/docs/research/replay-timing-comparison.md).

Relato 03/12/2026 (revelação de carta baixada): o FLIP do jam era erro de pareamento; o comparador agora pareia por
turno (1c6df04). `0x91` (`00408030`) = virada de 9–10 atualizações + reação do Joey (`00402BE0` no lado dele, antes
da virada; `004030F0` no outro, depois). A reação segura a fila por max(32, WAV) + ~3 (probe 93, 12 casos no jam).
App: 29 sem reação. Portar depende dos bustos reaction02/04/10 e dos seletores (V18/V31). Ver
[comparação de tempo](../../../RE/docs/research/replay-timing-comparison.md#ativação-de-carta-baixada-0x91-e-reações-do-joey-6ª-rodada).

Relato 03/12/2026 (passagens do handler): compra 12, descarte (`0x8E`) 11, destruição (`0x79`) 7 e Magia/Armadilha
resolvida → GY (`0x8F`) 11 viram o mínimo de cada comando no App (`NativeCommandPacing`). Toda carta resolvida da zona
de Magia/Armadilha viaja ao GY, não só a Magia da mão. Chainlink −1891 → −1490, jam −3758 → −3481. Replays
inalterados.

Relato 03/12/2026 (reações do Joey): o App toca a reação nativa nas ativações da mão e de carta baixada de classe
21/22. `NativeReactionBank` implementa o Draw `00416BC0` para qualquer `reactionNN.txt`; `NativeReactionSelector`
implementa `00402BE0`/`004030F0`. O lado do Joey reage antes da viagem ou da virada; o outro lado reage depois, antes
do brilho. A fila espera o contador ≥ 256 e a fala pelo comprimento do WAV (cabeçalho do `Voice.dat`, também com
`--no-audio`). O harness passou a ver do lado 1, como o Replay Mode.

Totais: jam (probe 93, 220 lacunas) −2932 → −2422; chainlink −1490 → −1214. As lacunas com `0x91` ficam a ±4, salvo
as escolhas do sorteio, porque o RNG de apresentação do App não é o nativo. Falta: modo de seis escolhas, reaction10
(códigos 1001/13), IDs especiais, `0xE6` e comparação de pixels dos bustos. Ver
[comparação de tempo](../../../RE/docs/research/replay-timing-comparison.md#reações-do-joey-no-app-8ª-rodada).

Relato 03/12/2026 (Set do Joey e seis escolhas): o `0xCF` de −207 eram Sets do Joey com a reaction05 e a fala `0x41`
(`00405CB0` → `00403C50` → `00403700`, no máximo uma vez a cada 8 turnos, `005EB558` começa em −8). O App toca essa
reação antes do voo da carta. `00A577FA` = jogador do turno (bit 0) + fase (bits 1–3), e as seis escolhas valem para
Armadilha do Joey no Battle Phase do oponente. Jam −2422 → −1511, chainlink −1214 → −806. A reaction10 segue sem
busto (máscara do código 13). Ver
[comparação de tempo](../../../RE/docs/research/replay-timing-comparison.md#reação-do-joey-ao-baixar-carta-e-modo-de-seis-escolhas-9ª-rodada).

- **12/12/2026 — `0xE6` da Invocação-Virada.** `0xE6` da Invocação-Virada do Joey: fala `0x4D` por `00403310` (modo 3) antes da virada (jam −1504 → −1419). Medido com `app_replay_timing.sh` no jam contra a captura `BMbYGj`: só as 3 lacunas do Parasite Paracide mudaram (+28,5 cada). Detalhes na 10.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **12/12/2026 — `0x6F`/`0xAD` depois da virada.** Efeito de invocação depois da Invocação-Virada e reação `0xAD` (`00403770`: reaction05 com fala `0x50`/`0x4F` no lado do Joey, reaction04 com fala `0x58` no outro) antes do brilho do efeito FLIP. Jam −1419 → −878 contra `BMbYGj`. 11.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **12/12/2026 — Revelação do Cyber Jar.** `RevealDeckTopCommand` (Core, sem efeito nas regras) antes de cada carta pega; o App mostra a carta no painel, toca `card_open` e segura 9 + 31 (`0x20` + `0xF1`). Regressão dos 8 replays inalterada; chainlink −540 → −433. A virada da carta sobre a pilha do Deck ainda não é desenhada. 12.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **12/12/2026 — Drill Bug.** O Paracide colocado no topo do Deck vira, espera 15 e desvira (`RevealDeckTopCommand` com TurnBack). Regressão dos 8 replays inalterada; jam −878 → −774. 13.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **13/12/2026 — Reação ao dano.** `0x43` estágio 1 → `00403900`: o Joey reage ao dano (busto 10/6/12, fala `0x45+i`) depois de o LP assentar. Jam −774 → −544; os três danos no Joey ficaram em 195/195, 51/51 e 291/294. 14.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **13/12/2026 — Fala ao mudar a posição.** `0x7F` estágio 0 → `00403E10`: o Joey fala `0x4B` (para Ataque) ou `0x4C` (para Defesa) antes da pose. Chainlink −433 → −373. 15.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **13/12/2026 — Spear Cretin FLIP.** Passa a `FlipMonster` com `OnFlip` vazio; ganha reação `0xAD` + brilho na virada por ataque. Regressão dos 8 replays inalterada; chainlink −373 → −308 (ordem fina em volta do `0x7C` ainda diverge). 16.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **13/12/2026 — Invocação-Tributo forte.** reaction13 com duas falas antes dos Tributos (jam 134,5 → 288 contra 299). O RNG de apresentação mudou outra reação sorteada (291 → 141). Total jam −540. Cena do Red-Eyes capturada sob Proton e registrada em V54. 17.ª rodada de `RE/docs/research/replay-timing-comparison.md`.
- **13/12/2026 — Reações especiais.** Tabelas de ID dos seletores do Joey portadas (Monster Reborn, Mirror Force, Change of Heart, Dark Hole, Scapegoat etc.; invocações sem Tributo de Time Wizard, Rocket Warrior etc.; Invocação-Tributo do outro lado). Conferidas na probe 93 do jam; fora das lacunas limpas, totais inalterados. 18.ª rodada.
- **13/12/2026 — `0x8B` do Swords.** Contador de turnos (`AddSpellTrapCounter` → `AddCounterCommand` com zona) com 33 atualizações de animação no App; chainlink −171 → −70. O +81 da Appropriate é divergência do RNG de apresentação. 20.ª rodada.
- **13/12/2026 — Pausa do Cyber Jar e escolha no Cemitério.** `Pause`/`PauseCommand` (`0xF1`) e `GraveyardPick` (`0xDF` + `0x08`, 26) por carta escolhida no Cemitério; chainlink −70 → −12, regressão 8/8. 21.ª rodada.
- **13/12/2026 — Liberação da espada.** Espada segura 33 e resultado 36 (`0x33` 33 + `0x0C`/`0x35`/`0x30` + `0x31` 33); jam −540 → −466, chainlink `0x33` −101 → −46. 22.ª rodada.
- **13/12/2026 — Alvo virado.** `0x80` + `0x75` (13) no resultado de batalha quando o defensor estava virado; lacunas 82 vs 83,5. 23.ª rodada.
- **13/12/2026 — Tributo da marca.** Liberação a partir de 0x80 (34, medido 34–35); chainlink seq 373 307 → 275. 24.ª rodada.
- **13/12/2026 — Volta ao Deck.** `ReturnToDeckCommand` com mínimo de 11 (`0x8F`, 3 de 3 amostras); jam −468 → −436. 25.ª rodada.
- **13/12/2026 — Semente de apresentação no replay.** O original semeia o MT `0055C140` com `GetTickCount`, então a reação sorteada varia entre execuções. No App, o replay usa a semente das regras (determinístico, diferença intencional); o comparador deixa de fora as lacunas com reação sorteada. 26.ª rodada.
- **13/12/2026 — Set e `0x3C`.** Mínimo do Set 32 (monstro) / 34 (Magia/Armadilha), foto da remoção em batalha 4; chainlink −35 → +26, jam −266 → −158. 27.ª rodada.
- **13/12/2026 — Âncora `0x7C`.** O harness conta a âncora a partir do `DetachBattleRemovalCommand`; tira o deslocamento de 26 entre lacunas. 28.ª rodada.
- **13/12/2026 — `0x7F` 12.** A pose da virada/mudança de posição segura 12 como o `0x7F` nativo; jam −158 → −134, chainlink +26 → +46 (peças batem, sobras em outras partes). 29.ª rodada.
- **13/12/2026 — Virada sem efeito.** Sem brilho de uso na Invocação-Virada de carta sem efeito FLIP; chainlink +46 → +6. 30.ª rodada.
- **13/12/2026 — Alvo no campo e `0x80`.** Escolha de carta no campo segura 17 (`0x08`); virada por efeito 12 (`0x80`); jam −134 → −113. 31.ª rodada.
- **13/12/2026 — Fim de turno da Battle Phase.** `0x55` gravado na Battle Phase vira só "turn end", sem banner da Main 2; jam seq 111/302 +15,5 → −1,5. 32.ª rodada.
- **13/12/2026 — Parasite comprado.** Uso da mão 36 (`0x72` com 0041CF60) e dano sem `0x43` que não segura a fila; jam seq 462 +22 → +4,5. 33.ª rodada.
- **13/12/2026 — Cabeça do `0x03`.** A virada de turno começa 1 update depois, como o `0x03` nativo; mediana −1 → 0, jam −164 → −112. 34.ª rodada.

### Régua em Speedy (35.ª rodada, 14/12/2026)

- App padrão Fast (`a7fafab`); `proton_capture.sh` passa `-speedy`. `replay_timing_compare.py` converte o tempo
  nativo pelo valor de `005EB618` lido no probe, não mais por 30 fixo, e aborta se o valor faltar ou variar.
- Chainlink, mesmo App: Classic × `--classic` −22 (7839/7817); `-speedy` × Fast +100 (8036/8137). O original leva
  ≈150 s em vez de 373 s.
- As contagens variam com a velocidade: original +197 (`0xCE` +107, `0x3C` +82, `0x61` +43); App +320. A hipótese é
  espera por relógio de parede; não foi provada. O jam ainda não foi medido em Speedy.
- Detalhes: [comparação](../../../RE/docs/research/replay-timing-comparison.md#régua-em-speedy-35ª-rodada-14122026).
- Escala exata: contador do laço `005F2FB4` no probe 92 (12 168 contra 12 166 pelo relógio). A contagem do dispatcher
  pula iterações e não serve.
- A diferença entre os presets vem das falas do Joey: a reação espera `005C0490`, ou seja, a fala em tempo real. O App
  passou a converter a fala pela taxa do perfil (`VoiceFrameCount`) e agora cresce como o original em cada intervalo.
  Chainlink `-speedy` × Fast: +744, dos quais +403 são o seq 6 (sorteio nativo diferente); sem ele, +341 (+1 a +8 por
  intervalo). `YAMI.Tests` falha em `V31.11 Spell subtype`, tanto antes quanto depois da mudança.
- Probe 92: grava os sorteios do RNG `0055C140` por chamador (os seletores de reação são excluídos do total) e restaura
  `005EB558` = −8 no início do duelo, porque a demo deixava 0 e suprimia a reação ao Set no turno 0 (o seq 6).
  Chainlink +340 (108 intervalos); jam +472 (234 intervalos, nenhum acima de 20). Resíduo de +1 a +9 por intervalo só em Fast.
- Duas passadas do scheduler por atualização em qualquer perfil (`AdvanceDuelFrame`). Antes, Fast tinha uma passada
  por quadro, e cada passagem de 2 passadas custava uma atualização a mais. Chainlink +340 → +25; jam +472 → −17.
  Regressão 8/8. `YAMI.Tests` (`V31.11`) e `--check-console-startup` (combate) falham, como antes da mudança.
- Ataque direto com o bloco `0x31` antes do `0x43` (Core: `PlannedDamage` no ataque direto; App: `BattleResultHolding`
  também sem defensor). Chainlink +65 sem nenhum intervalo acima de 15; jam −17. Regressão 8/8; as duas falhas antigas continuam.
- Ativação da mão (`0xCF` C=1) virou âncora (Core: `Placement` na `ActivateCardCommand` da mão; Lab: comparada quando
  vai para uma zona comum, sem alvo). Chainlink 0 descartados (−72), jam 3 (−31). Expôs o C19 (perdi-por-cartas 1062);
  a regressão aceita esse Mismatch. Corrigidas as duas checagens antigas (Mirror Force no `V31.11`; reações do Joey
  nos laços do `--check-console-startup`).
- Esperas de `0xAE`/`0xC6` (33) no Cyber Jar e de `0x08` por zona bloqueada (15) na Ground Collapse. Chainlink +56,
  jam −31, nenhum intervalo limpo acima de 15. Desenho dos embaralhamentos e do apontador pendente.
- Outros 6 replays na régua (15/12/2026). Estado 6 da batalha (`004140B0`: +32 atualizações quando o defensor fica
  em campo e o lado dele não sofre dano): exodia −1129 → −1001, exodia2 −640 → −448, perdi −659 → −499. Custo do
  Gravekeeper's Servant depois da declaração, como no original (`0x33`, uso `0x1E` 19, moinho `0x62` 13): esgota-cartas-2
  −746 → −326 (18 → 8 intervalos acima de 15), esgota-cartas −1142 → −862 (16 → 10). O FLIP em batalha do Spear Cretin
  já segue o original (`0x3C`, `0xAD`, `0x72`, `0x7C`); o +106 restante é carta diferente no defensor (C20).
  Regressão 8/8, `YAMI.Tests` e `--check-console-startup` passam.
- Morphing Jar #2 mostra cada carta escavada antes de invocar ou descartar (`RevealDeckTopCommand`, como o original:
  `0x75`/`0x20`/`0xF1`, depois `0x62` ou `0x70`; esgota-cartas 681-712). esgota-cartas −862 → −542 (9 intervalos acima de 15),
  esgota-cartas-2 −326 → −246 (7); chainlink e jam iguais. Regressão 8/8 e `YAMI.Tests` passam.
- Sinister Serpent na Standby: o uso (`0x72`) aparece depois da confirmação opcional, e a volta do Cemitério à mão
  (`0x1F`, `0040AD90`) segura 34 atualizações (esgota-cartas 587-591). esgota-cartas −542 → −310 (7 intervalos acima de 15),
  esgota-cartas-2 −246 → −87 (5); chainlink e jam iguais. Regressão 8/8, `YAMI.Tests` e `--check-console-startup` passam.
- Busca do Deck para a mão segura 50 atualizações (`0x75` + `0x1F`, esgota-cartas 519-521). Régua nos 8 replays
  (15/12/2026): chainlink +56, jam −31, esgota-cartas-2 −37 (4 intervalos acima de 15), esgota-cartas −160 (6),
  exodia −1001 (9), exodia2 −398 (9), perdi −349 (11), replaycomrelinquishe −619 (45, pareamento Inconclusive).
  Regressão 8/8 e `YAMI.Tests` passam.
- Reação do Joey ao monstro destruído por efeito (`0x79` estágio 3 → `00403CB0` → `00403800`; o estágio 4 espera):
  lado do Joey com ATK impresso ≥ 2000 e Nível ≥ 5 → reaction04/voz 0x58; outro lado ATK ≥ 0x960 → voz 0x36 (este ramo
  sem amostra). Captura do exodia sob Proton (xuWoBW, 16/12/2026, probe 92 com o ID em `00A558B0` e breakpoint em
  `00403800`): 1515, 81 e 1242 seguram 91 atualizações, 1347/1401/1351 seguram 7; o tabuleiro do App é o mesmo. Régua:
  exodia −1001 → −611, exodia2 −384 → −320, esgota-cartas −160 → −82, replaycomrelinquishe −619 → −547; chainlink +56
  e jam −31 iguais. Regressão 8/8, `YAMI.Tests` e `--check-console-startup` passam.


## A12 — 17/12/2026

Aberto por C20: o `ydr-replay` fechou em Match o esgota-cartas e o perdi-por-cartas, mas os dois tinham +106 na régua do App. Ele não compara a carta revelada nem o FLIP dentro dos blocos que pula. Régua refeita no App (`scratch/t-c20-*`, LCS e `FlipActivates`): chainlink +56, jam −31, esgota-cartas-2 −37, esgota-cartas −172, exodia −611, exodia2 −320, perdi −419, relinquished −547.
- A12 concluído no mesmo dia. O `ydr-replay` compara a carta revelada pelo ataque (`0x35 0x80 0x75`) e o `0xAD` de batalha com o trace do motor (divergência `battle-block`). A primeira versão usava só `0x80 0x75` e pegava viradas por efeito (`0x80 zona,1,0x100`: Man-Eater Bug, Cyber Jar), gerando 5 falsos Mismatch; foi restrita ao `0x35`. Teste negativo: sem a correção da Magician of Faith, o perdi diverge em #240.

### A11 — 17/12/2026: `0xE6` tipo 4

Exodia, linha 406 da probe. A Premature Burial revive o Red-Eyes (0x51) no lado do Joey, e o original segura o `0xE6` por 207 atualizações antes do `0x70`.
- **Assembly:** o `00403310` decide pelo lado e pelo ID, com qualquer tipo. O Red-Eyes e o 0x2E8 rodam o cut-in `00414A20`, e os IDs listados têm voz. O outro lado, no tipo 4, só toca a voz 0x58, sem segurar (esgota-cartas: `0x70` na mesma atualização).
- **Antes:** o App só perguntava à persona na Invocação-Tributo e na Invocação-Virada.
- **Correção:**
  - `Duel.TryDescribeEffectSpecialSummon`: Invocação-Especial face-up por efeito. Uma virada para baixo não tem `0xE6` (esgota-cartas 197-205).
  - `PersonaTriggers.SummonEvent` atende o App e o `PersonaDirector` online.
- **Resultado:**
  - exodia `0x43`: de −233 a −26; total de −611 a −404.
  - Os outros 7 replays ficaram iguais.
  - 51832 checks; 8 replays como na baseline; smoke 60/60 igual.
- **Limite:** a voz imediata 0x58 do outro lado (`ImmediateSound`) ainda não toca.

### A11 — 17/12/2026: corrente de gatilhos no Cemitério

Esgota-cartas, seq 298 da régua (`0xCF` −102). Depois do Raigeki, o original mostra o `0x72` da Witch of the Black Forest e o do Sangan (27 cada), abre `0A 14 1` e `0A 14 2` e resolve `0B 14 2` (busca do Sangan, +44) antes de `0B 14 1` (busca da Witch, +17). O App já resolvia na ordem LIFO, mas mostrava um `ShowCardEffect` por gatilho e nenhuma corrente.
- **Assembly:**
  - A região 0x0E no `0045C280` lê a tabela 005DB5C0: (760,366) perto e (290,234) longe. É o mesmo centro do `GraveBounds`, e o slot não altera a posição.
  - O `00406B20` estágio 0, para carta do Cemitério fora do topo, leva a carta ao topo (`0056C910`/`0056C9E0`), toca o som 7 e espera o `0041D050`. Nas 8 probes, todo `0x72` de Cemitério dura 20 ou 27.
- **Correção:**
  - `Duel.RunOwnTriggerChain`: com 2 ou mais gatilhos próprios do mesmo evento, mostra os usos em ordem de elo, depois `ShowChainLinksCommand` e um `ReleaseChainLinkCommand` antes de cada elo. Um gatilho sem passos não é elo, e com menos de 2 elos os gatilhos seguem um a um.
  - `BeginChainLinks` desenha elos do Cemitério sobre a pilha.
  - `NativeCommandPacing.GraveyardEffectUseUpdates` = 27 quando a carta não está no topo (`Duel.BelowGraveyardTop`).
- **Resultado (`scratch/t-a15-*`):**
  - esgota-cartas: −172 → −82; o `0xCF` foi de −102 a −19.
  - esgota-cartas-2: −37 → −30.
  - perdi: −357 → −343.
  - relinquished: −547 → −533.
  - Os demais ficaram iguais.
  - 51832 checks; 8 replays como na baseline; smoke 60/60 igual.
- **Limites:**
  - A reordenação da pilha não foi modelada. Foi testada no Core, mas os efeitos guardam o índice do Cemitério (`ZoneCard`) durante o uso, e o esgota-cartas e o esgota-cartas-2 divergiram no Sinister Serpent.
  - O som 7 e a animação do novo topo não aparecem.
  - O aviso `0x8E` (11 atualizações antes de cada busca) continua sem equivalente; é o resto do −19.

### A11 — 17/12/2026: `0x8E`, virada na mão e Bait Doll

- **`0x8E` (`00408EE0`):** move uma carta entre zonas (origem e destino na palavra). Antes de toda volta à mão, vinda do Deck (região 0x0D) ou do Cemitério (0x0E), ele dura 11 atualizações nas 21 amostras das 8 probes. O App não o contava.
- **Virada `0x1F` (`0040AD90`):** vira a carta na mão e espera o campo parar (`0041D050`). Sem desvio por lado no código, mas na mão perto (lado nativo 1, a visão do App) dura 34 (13 amostras) e na longe 49 (9 amostras).
  - Primeira tentativa (a17) com os rótulos trocados: esgota-cartas-2 piorou para +59. Corrigida em a18.
  - A mão longe vinda do Cemitério não tem amostra; assume o mesmo `0x1F`.
- **Bait Doll (perdi-por-cartas, 4 lacunas `0xCF` de −43):** o original vira a carta escolhida (`0x80`, 12), mostra (`0x75` + `0xF1` 15, 16) e a desvira (`0x80`, 12), ou destrói uma Armadilha (`0x79`).
  - Novo passo genérico `RevealSetCard` → `RevealSetCardCommand`, sem mudança de estado. O App mostra a carta no painel, toca `card_open` e segura a fila.
  - A virada na zona não é desenhada, e o segundo `card_open` não toca.
- **Resultado (`scratch/t-a18-*`):**
  - esgota-cartas: −82 → −20.
  - esgota-cartas-2: −30 → −1.
  - perdi: −343 → −147; as lacunas da Bait Doll foram de −43 a −2.
  - relinquished: −533 → −519.
  - exodia2: −320 → −309.
  - chainlink, jam e exodia ficaram iguais.
  - 51832 checks; 8 replays como na baseline; smoke 60/60 igual.

### A11 — 18/12/2026: banimentos e Lightforce Sword

- **Banimento (`0x8E` para a região 0x0F):** no exodia (k5fSE9) dura 42 da mão (1 amostra) e do Cemitério (2 amostras). O primeiro do Cemitério, logo após o aviso da Main Phase (`0x52`), durou 58; os 16 a mais não têm explicação. O App desenha a exclusão sem segurar a fila (o objeto nativo não bloqueia) e o `BanishCommand` passava em 0. Agora segura 42 (`NativeCommandPacing.BanishUpdates`). Invocação tipo 5 do exodia: `0x61` de −100 a −17.
- **Volta da carta da Lightforce Sword:** `0x73` (aviso de efeito automático, 35 nas 9 amostras) e `0x8E` dos banidos para a mão (11). O `ReturnSetAsideCommand` (agora público) segura 46; o intervalo de −46 fechou.
- **Resultado (`scratch/t-a20-*`):**
  - exodia: −404 → −275.
  - Os outros 7 replays ficaram iguais.
  - 51832 checks; 8 replays como na baseline; smoke 60/60 igual.
- **Visto e não feito** (Dark Hole no exodia, −44):
  - Três destruições duram 85 no App e 91 no original.
  - A Beast of Gilfer mostra `0x72` (27) sem monstro para equipar. Há uma única amostra, e a regra do `005965E0` não foi esclarecida.

### A11 — 18/12/2026: olhadas antes de destruir e efeito "ao ser atacado"

- **Reaper of the Cards** (e Trap Master/Armed Ninja, perfil P017): com alvo Setado, o original vira, mostra e espera (`0x80` 12, `0x75` 1, `0xF1` 16) antes de destruir (`0x79`) ou desvirar (`0x80`). Agora usa o `RevealSetCard` da Bait Doll. Exodia −27 → +2; exodia2 −39/−29 → +2.
- **Nobleman of Crossout:** depois do `0x08`, o monstro vira (`0x80` 12, sem efeito FLIP) e é mostrado antes de ser banido. `RevealFaceUp` antes do `DestroyAndBanish`: exodia −19 → −6.
- **Efeito "ao ser atacado":** Wall of Illusion e Big Shield Gardna mostram `0x72` (20) depois do dano. Novo `ShowCardEffectCommand` no ramo `attacked` do `QueuedTargetedAttack`, desligado por `ShowsAttackedEffect` em Electric Lizard e Steel Scorpion (regra sem callback nativo). Exodia −31 → 0.
- **Field → mão:** o `0x8F` leva 11 updates em todas as 8 amostras (`FieldToHandUpdates`, pacing do `ReturnToHandCommand` do campo).
- **Big Shield Gardna:** destruída pelo ataque, não faz nada; nas linhas 144 e 209 do perdi, o original só mostra o `7C`. O `OnAttacked` agora recebe `DestroyedByBattle`, já existente no contexto. A Wall of Illusion devolve o atacante mesmo destruída (exodia2: `3C/3`, `72/419`, `8F`, `7C/3`). Perdi +30/+28 → 0/−1.
- Réguas `scratch/t-a22-*` e `t-a23-perdi`: chainlink +56, jam −31, esgota-cartas-2 −1, esgota-cartas −20, exodia −275 → −202, exodia2 −309 → −164, perdi −147 (as duas sobras da Gardna corrigidas), relinquished −519 → −457.
- Validação: 51832 checks; 8 replays como na baseline; smoke 60/60 igual à base.
- **Visto e não feito:** a segunda Nobleman do esgota-cartas fica fora do trecho pareado; a primeira foi negada antes da virada.

### A11 — 19/12/2026: reação do Joey à destruição no estágio 3

- O `0x79` (`00404B40`) cria a quebra no estágio 1, comita no 2 e só chama `00403CB0` → `00403800` (reação04 do Joey ao perder monstro forte) no estágio 3. O App começava a reação junto com a quebra: 85 contra 91 updates nas 14 amostras. `BeginDestroyedMonsterReaction` agora deixa a reação pendente por 3 updates (`AdvancePendingDestroyedReaction`), e a fila continua segura enquanto ela não começa.
- Régua `scratch/t-a24-*`: esgota-cartas −20 → −18, exodia −202 → −192, exodia2 −164 → −162, perdi −147 → −145, relinquished −457 → −455; chainlink, jam e esgota-cartas-2 iguais.
- Validação: 51832 checks; 8 replays como na baseline (relinquished Inconclusive como antes).
- **Visto e não feito:** no Dark Hole do exodia (seq 382), a Beast of Gilfer mostra `0x72` (27) com o campo já vazio: `005965E0` confere zona de Magia/Armadilha livre e candidato no estado 0, no momento do evento, e só depois a escolha do alvo da CPU (`005B0150`) falha. Reproduzir exige foto do campo no momento do evento no Core; fica para depois.

### A11 — 19/12/2026: lado de perto no replay e Crush Card

- **Lado de perto no replay:** o motor dá o lado 0 a quem joga o turno 1, e o lado nativo é o lado do motor XOR `FirstSide` (`YdrReplayRunner`). A tela de tempo fixava `ViewPlayer = 1`, certo só com `FirstSide = 0`. O relinquished é o único dos 8 com `FirstSide = 1`: lá a mão de perto/longe e as reações do Joey (`side != ViewPlayer`) estavam trocadas, e os sorteios de reação do lado errado geravam os pares de ±400. O `Host.CreateSession` agora recebe o lado de perto (`1 ^ first`).
- **Crush Card** (Wx9njs):
  - o `0x73` (35) toca depois do aviso de Draw (`0x50`) e antes do `0x61` em todos os 7 turnos vigiados; o `DuelPhaseScreen` segura a compra por 35 quando `Duel.TurnDrawWatched` vale (só a espera; o aviso ainda não é desenhado).
  - cada carta comprada é mostrada (`0x75`, 1) e virada na mão (`0x1F`): `RevealHandCardCommand` com 1 + virada (`HandCardShownUpdates`, longe 50, perto 35).
  - o monstro destruído na mão é um `0x79` (7), não o `0x8E` do descarte (11): `DiscardCommand.DestroyedByEffect`.
  - numa compra por efeito vigiada (Pot of Greed, seq 444), o `0x73` vem antes das compras; o App segura os 35 no `CardsDrawnCommand`, depois delas. Esse trecho fica fora dos pares da régua e não foi medido.
- **Embaralhar mão de uma carta:** o `0xC6` termina na hora (seq 184: 2 updates), como o embaralhamento de campo com menos de duas; pacing e visual só a partir de duas cartas.
- Régua `scratch/t-a27-*` (os 7 replays iguais a `t-a24`) e `t-a28-replaycomrelinquishe`: relinquished −455 → −10 em 153 intervalos (151 antes), 46 → 10 acima de 15; os seis `0x03` vigiados de 83 para 117 (original 117).
- Validação: 51832 checks; 8 replays como na baseline; smoke 60/60 igual à base.
- **Visto e não feito:** no original as cartas são mostradas logo depois de cada compra da Pot of Greed (`61 75 1F 61 75 1F 79`); o App mostra as duas depois do `0x43` de outra carta (seq 449, +97 lá e −37 no 444).

### A11 — 19/12/2026: efeitos mostrados na batalha (Zombyra, Goblin Attack Force, Rocket Warrior)

- **Zombyra the Dark** (1523, perde ATK ao destruir): o original mostra `0x72` (20) e `0x86` antes da explosão: `3C 72 86 7C` em todas as 3 amostras do exodia2. Já a mudança que o monstro destruído causa em quem o destruiu (perdi 1090/1211) não mostra `0x72`. `PlanBattleRemoval` agora põe um `ShowCardEffectCommand` do sobrevivente antes do `FinishBattleRemovalCommand`.
- **Goblin Attack Force** (1344): no fim da Battle Phase, mostra `0x72` (20) e vira para defesa com `0x7F` (12) em esgota-cartas-2 664, exodia2 641/1118 e perdi 1325. Cada defesa forçada vem agora precedida de `ShowCardEffectCommand`, e o `GoblinAttackForceDefenseCommand` conta como comando de posição (12).
- **Rocket Warrior** (1231): mostra o corte (`0x72`, 20) depois da revelação e antes do número de dano (`0x31`) em exodia 225, esgota-cartas 56 e esgota-cartas-2 46. Ficou no início de `QueuePlainBattleOutcome`.
- Réguas `scratch/t-a30-*` e `t-a31-exodia2`: exodia −192 → −172, exodia2 −162 → −74 (6 → 2 intervalos acima de 15), esgota-cartas-2 −1 → +23 (as linhas mudadas foram todas para o original: Rocket 79 → 103 de 108, `0x03` 47 → 83 de 82; o total sobe porque essas faltas compensavam os +35 do seq 64). Chainlink, jam, esgota-cartas, perdi e relinquished iguais.
- Validação: 51832 checks (a O07 online falhou uma vez sozinha e passou nas duas repetições); 8 replays como na baseline; smoke 60/60 igual à base.
- **Visto e não feito:**
  - perdi 352: o `0x7C` depois de um ataque direto durou 110 no original, contra 27/32 nas outras 102 amostras e sem sorteio no meio. Caso isolado, sem explicação.
  - exodia2 31: a Zombyra destrói a Wall of Illusion, e o `0x72` dela vem antes do da Wall; no App a Wall devolve a Zombyra antes (−19).

### A11 — 19/12/2026: Tributo da Panther Warrior depois da declaração

- No original, quem só precisa oferecer um Tributo para atacar (Panther Warrior, 744) declara primeiro (`0x33`/`0x34`, 33) e só depois oferece o Tributo (`0x95`, 37 nesta amostra, sem `0x57` de escolha), antes da janela de resposta: esgota-cartas-2 220 (seq 72) e esgota-cartas 1089 (ataque direto). O App pagava o Tributo antes de declarar: esgota-cartas-2 seq 64 +35 e seq 72 −37.
- O `PayAttackCost`, quando o custo é só o Tributo, reenfileira a declaração com `TributeAfter`. A declaração registra o ataque e agenda o Tributo (`ScheduleAttackTribute`); pago o Tributo, `ResumeAttackAfterCostCommand` abre a janela ou segue com a batalha (`ContinueAttack`). Custos em LP (Dark Elf) e `OnDeclaringAttack` continuam antes da declaração, por falta de amostra.
- Régua `scratch/t-a32-*`: esgota-cartas-2 sem nenhum intervalo acima de 15 (eram 2); os outros 7 iguais a `t-a30`/`t-a31`.
- Validação: 51832 checks; 8 replays como na baseline; smoke 60/60 igual à base.
- **Visto e não feito:** esgota-cartas seq 500 (+22, já existia): o App mostra um `ShowCardEffectCommand` (20) na Standby Phase do lado 1 que o original não mostra; a carta não foi identificada.

### A11 — 19/12/2026: efeito opcional da Standby só aparece depois do sim

- esgota-cartas seq 500 (+22): no turno 26, a Sinister Serpent do Cemitério foi recusada; o original não mostra nada (`0x51`, `0x52`, sem `0x72`). O App mostrava o `ShowCardEffectCommand` antes de perguntar (`RunStandbyEffects` mostrava diante de qualquer decisão). Agora uma pergunta sim/não (`OptionalEffect`) vem antes, e o efeito só é mostrado se a resposta levar a comandos; as outras decisões seguem como antes. A carta foi achada com um print temporário no `YdrReplayRunner`, já retirado.
- Régua `scratch/t-a33-*`: esgota-cartas com 1 intervalo acima de 15 (eram 2; o total vai de −18 para −38 porque o +22 compensava faltas); os outros 7 iguais.
- Validação: 51832 checks; 8 replays como na baseline.

### A11 — 19/12/2026: Sword Hunter no fim da Battle Phase

- perdi 621/691 (−35/−32): no fim da Battle Phase, a Sword Hunter (1327) mostra `0x72` (20), tira a vítima do Cemitério (`0x90`, 11) e a equipa (`0xB2`, 25). O App só fazia o equip (25).
- O efeito de vítima no fim da Battle Phase agora mostra `ShowCardEffectCommand` quando age sem perguntar; a Red-Moon Baby, que pergunta, ficou como estava (sem amostra). O `BecomeEquipCardCommand` vindo do Cemitério dura 11 + 25 (`GraveyardEquipUpdates`; vale também para a Beast of Gilfer, sem amostra própria).
- Régua `scratch/t-a34-*` (perdi, exodia, exodia2, esgota-cartas): perdi −145 → −83, de 6 para 4 intervalos acima de 15; os outros iguais a `t-a33`.
- Validação: 51832 checks; 8 replays como na baseline; smoke 60/60 igual à base.

### A11 — 19/12/2026: equip `0xB2` dura 25

- O `0xB2` (carta presa como equipamento) dura 25 em todas as 12 amostras dos 8 probes: depois do `0x08` de uma Equip Spell, depois da Invocação da Premature Burial (`0x92`) e depois do `0x90` da Sword Hunter. O `LinkEquipmentCommand` do App durava 0; agora segura 25 (`EquipLinkUpdates`).
- Régua `scratch/t-a35-*`: exodia −172 → −147 (seq 220 resolvido), perdi −83 → −58 (seq 255), relinquished −10 → +15 (o seq 69 foi de 146 para 171, com original 168; o −10 escondia essa falta); exodia2 igual.
- Validação: 51832 checks; smoke 60/60 igual à base.

### A11 — 19/12/2026: escolha aleatória na mão (`0x21`, `0x08`)

- Antes de uma carta sair da mão por sorteio, o original mostra `0x21` (34) e um `0x08` na carta sorteada (17), uma vez por passo, nas 4 amostras: Delinquent Duo em chainlink, esgota-cartas e replaycomrelinquishe; Lightforce Sword em exodia.
- Novo `PickRandomFromHandCommand` (sem efeito nas regras) antes da primeira carta de `DiscardRandomFromHand`, `BanishRandomFromHand` e `SetAsideRandomFromHand`. O App segura 51 (`RandomHandPickUpdates`); o ponteiro ainda não é desenhado.
- Régua `scratch/t-a36-*`:
  - esgota-cartas: seq 4 de −50 a +1, sem intervalo acima de 15, total −38 → +13.
  - relinquished: seq 12 resolvido, total +15 → +66 (de 9 para 8 intervalos acima de 15; as faltas restantes compensavam).
  - chainlink e exodia: totais iguais, porque as amostras deles caem fora dos pares.
- Validação: 51832 checks (a O07 online falhou uma vez e passou nas duas repetições); 8 replays como na baseline; smoke 60/60 igual à base.
- **Quantas cartas, um sorteio:** com várias cartas sorteadas (Lightforce Sword pega até 4), supõe-se um só `0x21`/`0x08`; a única amostra tinha uma carta.

### A11 — 20/12/2026: Jinzo anuncia a regra; Megacyber é tipo 5

- **Jinzo** (751): logo depois de invocado, o original mostra `0x72` (20) nas 4 amostras do replaycomrelinquishe (275/317 Normal, 524/604 Special). O `OnSummoned` dele devolve uma pausa vazia, só para o uso ser mostrado pela fila de gatilhos.
- **The Fiend Megacyber** (1350): invocada sem Tributo, o original registra Invocação-Especial da mão (`0xE6` tipo 5). Em `00403310`, o tipo 5 do outro lado dá reaction01 com voz `0x55` (74 updates nas 2 amostras); do lado do Joey não dá nada (exodia, recurso 1515, 1 update). `PersonaTriggers.TributeSummon` agora devolve o tipo 5 para Nível 5+ sem Tributo; o `JoeyPersona` já tratava o tipo 5.
- Régua `scratch/t-a37-*`: relinquished de 8 para 4 intervalos acima de 15 (275, 317, 341 e 460 resolvidos); o total foi a +258, porque sobram dois excessos que nada mais compensa (531 +157, 454 +97). Os outros 7 iguais.
- Validação: 51832 checks; 8 replays como na baseline; smoke 60/60 igual à base.
- **Visto e não feito:**
  - relinquished 531 (+157): depois do Dark Hole, o App roda a busca da Sangan destruída virada para baixo (27 + 46), e o probe não mostra `0x72` nem movimento até o fim do turno. Mas o replay precisa da carta 958 na mão mais tarde: ignorar o gatilho de monstro virado para baixo destruído por efeito quebrou esgota-cartas, perdi e relinquished. Hipótese revertida; a ordem nativa da busca segue em aberto.
  - relinquished 449/454: as cartas da Pot of Greed vigiada pela Crush Card aparecem fora de ordem (−37/+97, já anotado).

### A11 — 21/12/2026: compras por efeito vigiadas pela Crush Card

- A Pot of Greed com a Crush Card do oponente no campo mostrava as duas compras e só depois as olhadas. O original intercala: aviso (`0x73`) antes da primeira compra, e para cada carta a olhada (`0x75`/`0x1F`) e, se for monstro de ATK ≥ 1500, a destruição na mão (`0x79`) antes da compra seguinte.
- Core: `WatchedDrawNoticeCommand` e `SplitWatchedDraws` (passo `Draw` vigiado nos efeitos e caminho reservado das magias de compra); o `CheckWatchedDraws` posterior fica só com o embaralhamento da mão. App: o aviso usa o ritmo de aviso de efeito automático no lugar da compra.
- Régua `scratch/t-a38-*`: relinquished +258 → +168, 449/454 resolvidos; esgota-cartas +13 → +14, perdi −58 → −51, jam −31 igual; os outros 4 com o mesmo total de frames.
- Validação: 51739 checks; 7 replays Match + relinquished Inconclusive 987 como na baseline; smoke 60/60 sem diferença da base; 120 sementes de deck aleatório sem falha.
- **Visto e não feito:** relinquished 453 (−21; depois da segunda compra o original tem `0x75`, `0x1F`, `0x79`, `0x0E`, `0x73`) e 532 (+157, busca da Sangan virada para baixo após o Dark Hole), seguem abertos.

### A11 — 21/12/2026: aviso da Graverobber antes do dano

- No original, depois da magia emprestada resolver, vêm o `0x73` da Graverobber (35), o `0x43` 2000 e só então o `0x8F` da magia ao Cemitério (Wx9njs heads 859-863). O App mandava a magia ao Cemitério (11) e aplicava o dano sem aviso.
- `WatchedDrawNoticeCommand` virou `AutomaticEffectNoticeCommand` (o mesmo `0x73`), emitido por `BorrowedSpellDamage` antes do dano; o envio ao Cemitério passou para depois.
- Régua `scratch/t-a39-replaycomrelinquishe`: o intervalo 453 foi de −21 para menos de 5; sobram 302 (−18) e 533 (+157, busca da Sangan virada para baixo). Total +203, puxado pelo 533.
- Validação: 51739 checks; 8 replays como na baseline; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: relinquished fecha em Match; Morphing Jar #2 Invocado-Virado

- O +157 do relinquished 533 não era a Sangan: no original ela nem estava no campo. A Morphing Jar #2 Invocada-Virada (#862) devolve os sete monstros, ela inclusive (sete `0x8F`, heads 925-931), e o lado dela cava até quatro monstros (1246, 1338, 1343, 1174). O App mantinha a Jar no campo (regra vinda do esgota-cartas-2, onde ela é virada por ataque e destruída na batalha) e embaralhava os Decks na ordem dos lados do motor, trocando as sementes `0x60` quando o turno 1 é do jogador 1 do original.
- Agora a Jar só fica quando virada por ataque (`EffectContext.FlippedByAttack`); embaralhamentos e escavações seguem o jogador 0 do original (`Duel.SeatZeroSide`, 0 no App, ligado pelo `ydr-replay`; esgota-cartas-2 #432-443 e relinquished #876-979 mostram o jogador 0 primeiro, seja quem for o dono da Jar).
- `ydr-replay`: o `0xAD` logo depois do `0xE6` de Invocação-Virada da mesma carta é pulado mesmo que o efeito a tenha baixado de novo; `ritual hand` para Ritual da mão (`072`, `08E` por material da mão, `0E6 … 4`, `070`); `activate monster SLOT` para `00D 19` + `072` de monstro face-up do jogador do turno (Relinquished #1038).
- relinquished: Inconclusive 987 → **Match 1062/1062** (baseline atualizada). Régua `scratch/t-a40-replaycomrelinquishe`: +203 → +40 com 166 intervalos (eram 155); sobram 302 (−18) e 493 (−18, a sequência da Morphing Jar #2).
- Validação: 51739 checks; 8 replays em Match; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: Beast of Gilfer depois do Dark Hole

- No exodia (k5fSE9 749-757), o Dark Hole destrói a Beast of Gilfer primeiro; o original mostra o `0x72` dela (27) depois do `0x8F` do Dark Hole e para ali, sem pergunta: o gatilho vale pelo campo que restava quando ela chegou, e na resolução não há mais monstro. O App olhava o campo depois de todas as destruições e não mostrava nada.
- `DuelEventView.MonstersAtArrival` (monstros ainda no campo, ela fora, só para cartas com gatilho de chegada) e `Confirm.NeedsMonster` (sem monstro que passe no filtro, recusa sem perguntar). A Gilfer usa os dois.
- Régua `scratch/t-a41-exodia`: 384 de −38 para dentro de 15; exodia −147 → −118, um intervalo acima de 15 (125, −17).
- Validação: 51739 checks; 8 replays em Match; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: pick do Equip e elo negado

- Toda Equip Spell mostra, no original, `0x72` (20), `0x08` no monstro (17) e `0xB2` (25), nas 7 amostras dos probes; o App ia direto à viagem. Agora `EquipmentPick` aponta o monstro (pisca do campo) por 17 antes da viagem.
- Um elo negado pelo seguinte: depois do `0x0B` do elo que nega vem `0xB1` (25) e só então o `0x79` da carta negada, nas 6 amostras (perdi 47, esgota-cartas 616/1215, jam 674, relinquished 265/578). `ShowLinkNegatedCommand` reproduz a espera antes do `DestroyCommand`; a marca `0xB1` ainda não é desenhada.
- Régua `scratch/t-a43-*`: perdi −51 → −22 (328 resolvido); relinquished 302 resolvido (total +40 → +82, nenhum intervalo novo acima de 15); chainlink +56, jam −31, esgota-cartas +14, esgota-cartas-2 +23, exodia −118, exodia2 −74. Acima de 15 sobram perdi 352 (−82) e 512 (+19), exodia 125, exodia2 31/338 e relinquished 495 (−17 a −19).
- Validação: 51739 checks; 8 replays em Match; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: uma janela de resposta por destruição em massa

- Depois do Dark Hole no perdi (RznMX1 849-863: nove `0x79`, um par `0x0E` e o `0x8F`), o App perguntava a uma Respect Play Setada do jogador nove vezes, uma por monstro destruído, e cada recusa custava um quadro no harness (+11 no intervalo 512). O original abre a janela uma vez para a leva.
- `OfferRaisedEvents`: um `MonsterSentToGraveyard` que não foi por batalha, na mesma leva, só abre janela para candidatos que as janelas anteriores ainda não perguntaram.
- Régua `scratch/t-a44-*`: perdi 512 resolvido (total −22 → −30, só o 352 acima de 15); relinquished +82 → +77; exodia −118 e esgota-cartas +14 iguais.
- Validação: 51739 checks (uma execução falhou com exceção logo depois do build e passou nas três seguintes; não reproduzi); 8 replays em Match; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: Zombyra antes da Wall of Illusion

- exodia2 tMUWbh 70-76: a Zombyra destrói a Wall of Illusion e o original mostra primeiro o efeito dela (`0x72` 1523, 20, e `0x86`), depois o `0x72` da Wall, a volta da Zombyra à mão (`0x8F`) e o embaralhamento. O App mostrava a Zombyra depois, já na mão, com 0 atualizações.
- No ramo do efeito "ao ser atacado", o `ShowCardEffectCommand` do sobrevivente sai da remoção e vai antes do aviso do defensor.
- Régua `scratch/t-a45-exodia2`: intervalo 31 de −19 para dentro de 15; exodia2 −74 → −54; sobra o 338 (−18: o `0x72` da Kuriboh na mão dura 20 aqui, contra 36 das amostras de uso na mão do jam; não mexido).
- Validação: 51739 checks; 8 replays em Match; smoke 60/60 sem diferença da base.

### A11 — 21/12/2026: revelação do topo do Deck com 41

- Toda revelação do topo do Deck (Cyber Jar, Morphing Jar #2 e afins) dura no original `0x75` (1) + `0x20` (9) + `0xF1` (31) = 41 nas 60 amostras dos probes; o App segurava 40. A diferença de 1 por carta somava −18 no relinquished 495 (dez revelações da Morphing Jar #2).
- Régua `scratch/t-a46-*`: relinquished sem intervalo acima de 15 (total +97); esgota-cartas +32, chainlink +66, esgota-cartas-2 +25, perdi −20 (só o 352 acima de 15). Os totais positivos sobem porque o excesso já existente em outros intervalos deixa de ser compensado.
- Validação: build da solução; a mudança é só de apresentação no App (testes, replays e smoke não passam por ela).

### A11 — 21/12/2026: troca de turno sem o quadro a mais do harness

- Todas as 77 trocas de turno de três probes medem `0x03` → `0x01` (1) → `0x50` (64) → `0x61` (17) = 82; o App dava 83. O aviso e a virada já batiam; o quadro a mais era do harness: ele só emitia a compra quando o aviso de Draw acabava, e ela começava na atualização seguinte.
- `ReplayTimingScreen.VisualsBusy` deixa o replay emitir a compra durante o aviso (o `DuelPhaseScreen` a segura admitida) e, já admitida, ela vira a compra da fila na mesma atualização em que o aviso termina.
- Régua `scratch/t-a47-*` (8 replays em Match no App): a soma do anchor `0x03` foi de +58/+51/+30/+15 (jam, exodia, esgota-cartas, chainlink) para −2/0/0/0. Totais: chainlink +51, jam −91, esgota-cartas +2, esgota-cartas-2 +7, exodia −169, exodia2 −103, perdi −59, relinquished +59. Os totais negativos ficam mais negativos porque o viés compensava faltas em outros pontos (`0xCF`, `0xCE`, `0x7C`).
- Validação: build da solução; a mudança é só do App (harness e aviso de Draw).

### A11 — 21/12/2026: Invocação Normal com 48 até o próximo comando

- Nos oito probes, toda Invocação Normal da mão mede `0xCE` (13, o voo) → `0x6F` (34, efeito de 0044F9F0) → `0x92` (1) = 48 até a próxima operação (~100 amostras; os casos com `0x6F` de 36 têm `0x92` maior). O App dava voo 11 + efeito 33 = 44, mais 2 até o próximo comando: 46.
- `NativeCommandPacing.NormalSummonUpdates = 46` segura `SummonCommand` (fora a invocação em Defesa da Light of Intervention), como o Set de monstro (32). Na régua, a Invocação Normal passou a medir 48 em todas as amostras.
- Régua `scratch/t-a48-*` (8 replays em Match no App): chainlink +51 → +63, jam −91 → −73, esgota-cartas +2 → +14, esgota-cartas-2 +7 → +19, exodia −169 → −145, exodia2 −103 → −75, perdi −59 → −43, relinquished +59 → +83 (soma dos módulos 541 → 515). Os positivos crescem porque a falta da invocação compensava sobras em outros pontos.
- Aberto: ativação de Magia da mão com uso imediato (`0xCF` 57/134 + `0x72` 20, às vezes `0x0D` 1) fica 2–4 abaixo em 22 amostras; a parte antes do brilho depende da reação e da voz, e não há decomposição nativa ainda.
- Validação: build da solução; YAMI.Tests 51739 checks; 8 replays do App em Match. Mudança só do App (pacing), sem efeito no Lab nem no smoke (não executados de novo).

### A11 — 21/12/2026: ativação de Magia da mão com o início de efeito da invocação

- Ativação da mão com uso imediato: o original mede `0xCF` (57 do outro lado, 134 do lado do Joey, com a reação) + `0x72` (20) = 77/154, ou 78/155 com uma passada `0x0D` (1). O App dava 75/151 em todas as 22 amostras (2 a menos, mais o `0x0D`).
- `BeginActivation` dá ao voo da mão `NativePlacementTravel.ObservedEffectStartOffset(set: false)` (comprometimento + 2, o atraso observado no início do efeito da Invocação Normal). A carta fica parada no destino nesses 2 updates; a imagem não muda.
- Régua `scratch/t-a49-*` (8 replays em Match no App): só os 69 intervalos `0xCF` mudaram, soma −135 → +3. Totais: chainlink +63 → +85, jam −73 → −57, esgota-cartas +14 → +24, esgota-cartas-2 +19 → +27, exodia −145 → −119, exodia2 −75 → −57, perdi −43 → −17, relinquished +83 → +95 (soma dos módulos 515 → 481). Alguns intervalos que já sobravam (+4 a +11, com outros opcodes) sobem 2.
- Inferido: o atraso de 2 pertence ao voo; o probe não decompõe o `0xCF`. A passada `0x0D` não é modelada.
- Validação: build da solução; YAMI.Tests 51739 checks; 8 replays do App em Match. Mudança só do App.

### A11 — 21/12/2026: várias cartas do Deck ao Cemitério numa chamada

- O `0x62` (00571FC0) recebe a quantidade em A: 1 carta 13 (27 amostras), 3 cartas 35 (1), 5 cartas 57 (4, efeito FLIP 561 em esgota-cartas-2 RbGchg) = 13 + 11 por carta seguinte. O motor manda uma `SendToGraveyardCommand` por carta, e o App segurava 13 em cada (5 cartas: 65).
- `NativeCommandMinimum` segura 11 (`NativeCommandPacing.DeckToGraveyardNextUpdates`) quando o comando anterior também mandou uma carta do Deck do mesmo lado ao Cemitério. O pacing guarda o comando anterior (`previousPacedCommand`), e o reset do duelo o limpa.
- Régua `scratch/t-a50-*`: esgota-cartas-2 +27 → −1 (seq 76 +10 → +2 e os outros quatro casos de 5 cartas); esgota-cartas +24 e relinquished +95, sem mudança (só cartas isoladas). Os outros replays não têm `0x62`.
- Validação: build da solução; YAMI.Tests 51739 checks; esgota-cartas, esgota-cartas-2 e replaycomrelinquishe do App em Match. Mudança só do App.

### A11 — 21/12/2026: prelúdio da Invocação Normal

- Antes do `0xCE` de toda Invocação Normal sem Tributo, o original passa `0x0D` (A=16), `0x0D` (A=17) e `0xE6` tipo 0, uma atualização cada: 89 de 94 amostras (4 depois de um `0x54` sem o primeiro `0x0D`, 1 com mais um `0x0D` 19). Set de monstro: só `0x0D` 17 (às vezes com 19). Magia/Armadilha: nada.
- O App segura o `PrepareNormalPlacementCommand` por `NativeCommandPacing.NormalSummonPreludeUpdates = 3`, reconhecido por `Duel.TryDescribeTributeSummon` com 0 Tributos. Na compra seguida de invocação (esgota-cartas-2 seq 261), a lacuna foi de −2 para +1, o mesmo +1 de toda compra do turno.
- Régua `scratch/t-a51-*` (8 replays em Match no App): chainlink +85 → +100, jam −57 → −33, esgota-cartas +24 → +45, esgota-cartas-2 −1 → +11, exodia −119 → −89, exodia2 −57 → −24, perdi −17 → +7, relinquished +95 → +113 (soma dos módulos 455 → 422).
- Aberto: a compra do turno fica +1 em todas as trocas. `BeginStandbyPhaseCommand` vem de uma continuação, e isso custa uma passada a mais do scheduler. Set (32) e invocação (46) já descontam esse quadro na calibração, então mexer no scheduler exige recalibrar os dois.
- Validação: build da solução; 8 replays do App em Match. YAMI.Tests: a primeira execução logo depois do build lançou exceção em `Program.cs:63` (o mesmo caso intermitente de antes); as 3 execuções seguintes passaram os 51739 checks. Mudança só do App.

### A11 — 21/12/2026: saída da Fase de Batalha com 20

- Saindo da Batalha, o original passa `0x0C` (1), `0x56` (1), `0x0D` (1) e o aviso `0x54` (17) = 20 em ~80 amostras dos oito probes. O App dava 17 + 1. Com efeito de fim de batalha (Goblin Attack Force, exodia2 tMUWbh 577-584), só `0x0C` e `0x56` vêm antes do efeito; `0x0D` e o aviso vêm com o fim da fase (`FinishBattlePhaseCommand`, que já media 18).
- `ChangeBattlePhaseCommand { EnterBattle: false }` segura 19 (`NativeCommandPacing.LeaveBattleUpdates`). Se ao completar ainda não for a Main Phase 2 (`Duel.IsMainPhase2`), segura só 2 (`BattleEndPassUpdates`).
- Tentado e desfeito: entrada na Batalha com 26 (`0x32` + `0x53` 25 + `0x56` = 27). A média por replay já ficava entre −0,6 e +0,6, e o piso a levava a +0,4..+1,6.
- Régua `scratch/t-a54-*` (8 replays em Match no App): lacunas limpas de saída da Batalha com média −0,6..−3 por replay passaram para −1..+1,4. Totais: chainlink +100 → +106, jam −33 → −9, esgota-cartas +45 → +65, esgota-cartas-2 +11 → +23, exodia −89 → −65, exodia2 −24 → 0, perdi +7 → +39, relinquished +113 → +131. A soma dos totais piora porque os positivos escondiam sobras; a soma de |delta| por intervalo (abaixo de 15) foi de 1509 para 1463 (1708 em `t-a47`, 1578 em `t-a49`).
- Validação: build da solução; YAMI.Tests 51739 checks (2 execuções); 8 replays do App em Match. Mudança só do App.

### A11 — 21/12/2026: quadros de agendamento sem visual (aberto)

- Relinquished seq 406 (Cyber Jar: compra, 4 embaralhamentos, saída da Batalha): o original mede 164 e o App 177. Os embaralhamentos e a saída batem. Instrumentação por quadro (`XPF`, desfeita): entre `FinishFieldRemovalCommand` (14638) e `OfferPhaseTrapsCommand` (14647) não há visual ativo; são 3 passadas de continuação e 3 janelas opcionais `ActivateCard` recusadas pelo replay, 2 quadros cada.
- A causa é o contrato do App de uma passada do scheduler por quadro (`AdvanceQueuedDuel`, A03.1). O mesmo contrato dá o +1 de toda compra do turno (`BeginStandbyPhaseCommand` vem de continuação) e o +2 do ataque com janela de resposta recusada. As calibrações de Set (32), Invocação Normal (46) e saída da Batalha (19) descontam esse quadro.
- Não alterado: mudar o número de passadas por quadro é decisão de arquitetura (Core × apresentação) e exige recalibrar as constantes acima. Fica para o mantenedor.

### A11 — 21/12/2026: descartes da End Phase sem a passada a mais

- O original faz os descartes da End Phase com um `0x8E` (11) logo depois do outro (chainlink bsooYP 611-620: 10 descartes, 11 de cabeça a cabeça). No App cada `EndTurnDiscardCommand` durava 11, mas o próximo vem de continuação e começava 12 depois. O `DiscardCommand` comum já ia de 11 em 11.
- `CommandPacingHolding` segura 10 num descarte da End Phase que não é o último (`Duel.PendingEndDiscards > 0` ao completar); o último segura 11.
- Régua `scratch/t-a55-*` (8 replays em Match no App): chainlink seq 385 +11 → +2, total +106 → +96; perdi +39 → +37; os outros não têm descarte múltiplo. Soma de |delta| por intervalo (abaixo de 15) 1463 → 1451.
- Validação: build da solução; 8 replays do App em Match. YAMI.Tests: 51739 checks em 7 de 8 execuções; uma lançou exceção em `Program.cs:63` (`OnlineServerChecks`, servidor online, sem relação com o pacing). É o mesmo caso intermitente das entradas anteriores, agora localizado. Mudança só do App.

### A11 — 21/12/2026: uso do Kuriboh antes do descarte

- exodia2 tMUWbh 692-697: `0x3C` (4), `0x72` do Kuriboh (57) na mão (20), `0xEA` (1), `0x8E` (11), `0x7C`. O App não mostrava o uso; só descartava (lacuna −18).
- `ShowBeforeGuardDiscard` põe um `ShowCardEffectCommand { BeforeDiscard = true }` antes do descarte, se o jogador aceitou. Vale nos dois caminhos do Kuriboh (batalha entre monstros e ataque direto). O App segura esse uso por 20 (`NativeActivationTimeline.QueueUpdates`), não os 36 de uma carta que sai da mão; o visual é o mesmo do uso na mão (painel de detalhe). `0xEA` (1) não é modelado.
- Amostra única; o ataque direto não tem amostra.
- Régua `scratch/t-a56-exodia2`: seq 338 −18 → +2, total 0 → +20. Os outros replays não têm Kuriboh.
- Investigado sem mudança: `0xAD` do lado do Joey (virada em batalha) mede 84 a 86 nos probes, porque espera a fala em tempo real; o App dá 84, dentro da faixa.
- Validação: build da solução; YAMI.Tests 51739 checks; `replay_regression.sh` 8/8 Match; `duel_smoke.sh 1 60` 60/60 e 0 logs diferentes da base; exodia2 no App em Match.

### A11 — 21/12/2026: experimento de várias passadas por quadro (desfeito)

- Teste sem commit (`XSCHED=1`, `scratch/t-x57-*`): dentro do mesmo quadro, `AdvanceQueuedDuel` encadeava as passadas que só retomam continuações (nada ativo, até 8 por quadro).
- Resultado, sem recalibrar: os 8 replays ficam em Match no App, mas todos os totais ficam negativos (chainlink −45, jam −267, esgota-cartas −92, esgota-cartas-2 −65, exodia −185, exodia2 −119, perdi −149, relinquished −39). A soma de |delta| por intervalo sobe de 1451 para 1601. Por âncora: `0x61` +245 → −276, `0xCF` −48 → −252, `0xCE` −33 → −195; `0x33` fica em +172, porque esses quadros são das decisões que o harness responde entre quadros, não de continuações.
- Conclusão: a passada única por quadro faz parte das calibrações atuais. Trocar o contrato exige recalibrar ~todos os pisos de `NativeCommandPacing` e não resolve o `0x33`. Fica como decisão do mantenedor, com estes números.

### A11 — 21/12/2026: passada 0x02 antes da troca de turno

- Nos oito probes, todo avanço de turno (`0x03`) vem depois de um `0x02` de 1 atualização: 341 de 341. Então o aviso da End Phase (`0x55`, 17) ou o último descarte (`0x8E`, 11) dura 1 a mais até a troca. O App ia de `EndTurnCommand` a `AdvanceTurnCommand` em 17 (254 de 254) e do último descarte em 11 (15 de 15).
- `EndTurnCommand` segura 18 e o último `EndTurnDiscardCommand` 12 (`EndNoticeUpdates`, `TurnEndPassUpdates`). Com descartes pendentes, a passada fica só no último. Medido depois: 18 em 254 e 12 em 15.
- Régua `scratch/t-a59-*` (8 replays em Match no App): 279 intervalos sobem 1. A soma de |delta| por intervalo (abaixo de 15) vai de 1453 para 1460, ou seja, **não melhora**. O Set de monstro seguido de fim de turno melhora (soma 71 → 34 em 73 lacunas); a compra seguida de fim de turno piora (15 → 30 em 15), porque ali o App já sobrava 1. Mantido porque a duração do comando agora é a nativa e o excesso restante fica visível no lugar certo.
- Totais: chainlink +110, jam +44, esgota-cartas +93, esgota-cartas-2 +40, exodia −19, exodia2 +67, perdi +77, relinquished +167.
- Limitação: em 33 fins de turno há um efeito entre o aviso e a troca (`AddCounterCommand`, `ContinueEndPhaseCommand`). Neles, a atualização extra cai antes do efeito, e no original vem depois; a soma do intervalo é a mesma.
- Validação: build da solução; YAMI.Tests 51739 checks (2 execuções); 8 replays do App em Match. Mudança só do App; regressão do Lab e smoke não repetidos.

### 21/12/2026 — CI de volta ao verde

- O CI da `main` estava vermelho desde meados de dezembro. O `playability-manifest.json` citava `AttributeDialogScreen.cs`, renomeado no `16f25ed`; como a execução para no primeiro erro, outras falhas ficavam escondidas.
- Corrigido: a referência; `test_online_intent_guard`, que lia `CpuDuelController.cs` na pasta antiga e não protegia mais nada (agora lê `src/YAMI.AI/Controller/`, sem achados); `test_card_playability` e `test_publish_playability`, que dependiam de cartas ainda não implementadas na época (os estados do cenário agora são fixados no teste, com as mesmas asserções); a badge de ACTIONS.
- **Regressão minha no `c1a10ef`:** `--check-console-startup` passou a falhar. O laço do teste não avançava o relógio que segura os comandos (`AdvanceLifePresentation`), e o piso de 18 do fim de turno depende dele. O jogo avança esse relógio a cada quadro; corrigido o laço. Os relatos da A11 de hoje não rodaram essa verificação.
- **Falha intermitente do `YAMI.Tests` (`OnlineServerChecks`), resolvida:** o servidor sorteava a semente da partida, e em algumas o Joey não reage nenhuma vez, mas a verificação O07 exige ao menos uma reação. `OnlineServer` aceita uma semente opcional (em produção segue aleatória) e o teste usa uma em que há reação nos dois assentos. 8 de 8 execuções passaram.
- O mesmo arquivo tinha três outras corridas, uma delas vista no CI logo depois ("the first player waits in the lobby"): a ordem de entrada na sala, uma pausa fixa de 100 ms para decidir os lados e uma partida que podia acabar antes de o espectador entrar. Agora o teste espera o aviso de sala antes da segunda entrada e usa uma partida de ao menos 200 jogadas. 5 de 5 execuções passaram presas a um núcleo disputado, e 3 de 3 normais.

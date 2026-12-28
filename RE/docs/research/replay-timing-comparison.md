# Tempo do App × original no mesmo replay (03/12/2026)

Objetivo: conferir que **o comando de animação e o seu tempo** coincidem com o original, sem exigir pixel ou cor.
(Até 13/12/2026, ambos em Classic. A régua atual é `-speedy` × Fast; ver [Régua em Speedy](#régua-em-speedy-35ª-rodada-14122026).) O probe 92 lê o DWORD `005EB618` a cada troca de comando do original (valor **30** em todas as 677
trocas do replay) e o App usa o perfil Classic (30 atualizações/s, padrão desde e0e8494).

## Como rodar

```sh
python3 scripts/native_replay_play.py scratch/replays/X.ydr --seconds 720      # original sob Proton; probe.jsonl no RUN
scripts/app_replay_timing.sh scratch/replays/X.ydr scratch/timing-app-X.json   # App (gate real + loop de quadros) sob Xvfb
python3 scripts/replay_timing_compare.py scratch/proton-capture.RUN/probe.jsonl scratch/timing-app-X.json
```

O App toca o replay pelo mesmo `YdrReplayRunner` do YAMI.Lab (decisões do replay → comandos), com `AppActionPresentationGate`
e a metade de atualização de `DrawDuel` (`AdvanceDuelFrame`) mais o desenho, em quadros fixos de 1/60 s numa thread de
renderização; uma thread de trabalho alterna com ela (ping-pong), então nada roda ao mesmo tempo. Um bombeamento sem janela
travou em estados que só avançam no desenho (voos, poses). O tempo é contado em quadros, não em ms de parede.

## Resultado do chainlink (694 registros; original 372 s, App 184 s)

Pareamento por **sequência**: as âncoras (comandos que o motor mapeia às quatro palavras do registro) são alinhadas com
as linhas nativas por subsequência comum mais longa (`difflib`), não de forma gulosa. Só entram intervalos "limpos":
âncoras vizinhas também no App e sem comando nativo de tipo âncora entre elas. 64 âncoras pareadas, 49 intervalos limpos,
14 descartados (o original rodou um comando âncora que o App não produziu: divergência real a investigar à parte).
Diferença App − original, em atualizações de 30 Hz, por âncora de partida (mediana; resultado idêntico em duas execuções
do App, 11 042 e 11 052 quadros):

| Âncora | n | App − original | O que o original faz no intervalo |
| --- | ---: | ---: | --- |
| 0x03 avanço de turno | 5 | −81,0 | `0x01` (2134 ms) + `0x50` (566 ms) |
| 0x61 compra | 13 | −38,5 | `0x51` + `0x52` (566 ms cada) + `0x0D`/`0xE6` |
| 0xCE colocação | 5 | −18,5 | `0x6F`/`0x92` (≈1133 ms), `0x53`, `0x56` |
| 0xCF carta colocada | 3 | −39 | `0x55`/`0x02` (End Phase) |
| 0x33 declaração de ataque | 6 | −35,4 | `0x0C`/`0x35`/`0x80`/`0x75`/`0x30`/`0x31` |
| 0x3C remoção (snapshot) | 8 | **+22,5** | nada (4 atualizações no original, 26,5 no App) |
| 0x43 dano de LP | 1 | **+49,5** | nada (22 no original, 71,5 no App) |
| 0x7C remoção | 7 | −124 | efeitos (`0x72`, `0x8E`, `0x0A/0x0B`) que o App não executa como comandos |

**Achados:**
1. O App está **mais lento** que o original em `0x3C` (+22,5, constante em 8 de 8) e em `0x43` (+49,5): são os dois
   casos em que não há comando nativo no intervalo, logo a diferença é duração de animação do próprio comando. Candidatos
   de maior ganho: a remoção de batalha (`SnapshotBattleRemoval`, nativo 133 ms) e o dano de LP.
2. O App está **mais rápido** onde o original tem comandos sem contraparte no App: turno (`0x01`/`0x50`), fases `0x51`/`0x52`/
   `0x53`/`0x55`, notícias `0x6F`/`0x92`, bloco de batalha `0x30`/`0x31`/`0x35`/`0x80`/`0x75`.
3. **Armadilha do método (o motivo de 2):** com `labSession` ativo o App espelha a fase lógica e *suprime* banners de fase
   e de início de turno (`AdvanceDuelPhases`, "lab phase mirror only"). O harness atual mede esse caminho, então os banners
   não entram em nenhum dos intervalos. Esperar a apresentação ficar ociosa antes de cada decisão não mudou nada
   (11 042 → 11 052 quadros), o que confirma que nada está sendo exibido.
4. Constantes do App para os banners: 32 atualizações (fases comuns) e 40 (Battle); o original segura a cabeça da fila por
   17 (`0x50`–`0x52`) e 25 (`0x53`) atualizações e 64 no início de turno. Como a cabeça da fila e o banner visível são
   coisas diferentes, **não** dá para concluir daqui que a duração do banner está errada; é a próxima medição.

## Fases ao vivo e retenção nativa do aviso (03/12/2026, 2.ª rodada)

O harness agora toca o caminho **ao vivo** da fase (banners, giro de turno), sem que a apresentação produza comandos:
com `replayFrameElapsed` ativo, `AdvanceDuelPhases` não espelha mais a fase; no aviso de Draw ele espera a compra
de turno do próprio replay (`replayTurnDrawDue`) em vez de chamar `TryQueueTurnDraw`. Para isso o gate passou a
deixar terminar a continuação que sobra do lote do turno anterior (descarte de End Phase), que antes travava fila e
fase uma esperando a outra (também valia no jogo ao vivo).

**Evidência nativa (objdump no EXE de referência):** o comando de fase `00404920` inicia o aviso e depois consulta
o painel até ele ficar livre. A consulta de ocupado do painel (vtable `005DBB1C`, slot `0x14`, `004812B0`) devolve
ocupado enquanto o giro (`+0x150`) está abaixo de `0x200` **ou** o contador do aviso (`+0x14C`) está abaixo de `0x80`.
O aviso continua desenhando o fade de `0x80` a `0x100` (32 atualizações; Battle 40), mas a fila já segue: 16
atualizações (Battle 24) + uma de consulta = os 17/25 medidos na cabeça da fila. A compra de turno (`0x61`) vem depois
da retenção de `0x50`. O App adotou isso: `NativePhaseNotice.HoldUpdates` (16/24) define `PhaseBusy`, o banner
continua visível até 32/40, e a compra de turno é enfileirada após a retenção do aviso de Draw.

Exceção (relato do mantenedor, 03/12): na troca de turno, `00481230(-1)` chama `00480BC0`. Essa função reescreve o
mesmo aviso (estado `+0xA0` = 6, contador `+0xA4` = 0), então o fade do End Phase termina quando o giro do turno
começa. O App antes deixava o "End" desbotando por baixo do aviso do próximo turno. Agora zera o aviso nesse ponto,
sem mudar o tempo, que já seguia a retenção.

Resultado no chainlink (Match, 15 352 quadros; antes 11 042 no espelho e 17 273 ao vivo com retenção de 32/40):

| Âncora | espelho | ao vivo, retenção 32/40 | ao vivo, retenção nativa |
| --- | ---: | ---: | ---: |
| 0x03 avanço de turno | −81,0 | −17,0 | **−1,0** |
| 0x61 compra de turno → colocação | (−38,5 geral) | +47,5 | **−7** |
| 0xCE colocação (inclui Battle `0x53`) | −18,5 | +11,9 | **−2,5** |
| 0xCF fim (`0x55`/`0x02`) | −39 | −6,5 | **−3,5** (n=2 limpos; o 3.º tem efeito) |

O que sobra é fora da fase: `0x3C` (+22,5) e `0x43` (+50) mais lentos no App; o bloco de batalha `0x33` (−35, comandos
`0x30`/`0x31`/`0x35`/`0x80`/`0x75` sem contraparte) e efeitos (`0x7C`, compras dentro de efeito) mais rápidos.

**Próximo passo:** `SnapshotBattleRemoval` (nativo 4 atualizações, App 26,5) e dano de LP (`0x43`: 22 × 72), com
evidência nativa antes de mudar; depois o bloco de declaração de ataque. Repetir em outro replay (jam/exodia) exige
nova captura do original (≈13 min com `scripts/native_replay_play.py`).

## Comando de LP e ordem da batalha (03/12/2026, 3.ª rodada)

O `--timing-out` agora lista também `allCommands` (todo comando do App com quadros de início e fim), para atribuir cada
intervalo a um comando.

**Comando de LP (`0x42`/`0x43` → `00408470`, objdump):** máquina de cinco estágios em `A558AC & 0x7F`. 0: se nenhum dos
dois contadores de LP (`+0xE98`/`+0xED8`) já está retido, pede `0047C4F0(delta, -1, 1)` (com retenção: só a rampa).
1: espera a consulta de ocupado dos dois (`0047C4B0`: rampa `+0x34` < 0x100 ou delta sem retenção). 2: conta 0x80 por
atualização nos bits 7–13 até passar de 0x500 (11 atualizações). 3: `0047C4F0` de novo, que só libera a retenção.
4: espera o consumo. O flash depois do último passo não retém. Uma cura de 1000 no original segura 55 atualizações =
1 + 32 + 11 + 1 + 10. O App passou a modelar isso (`NativeLifePointPresentation.CommandPauseUpdates`, `CommandBusy`):
curas 54/55 e 50/51; antes, o flash de 31 também retinha.

**Dano de batalha:** o original segura o `0x43` só 22 atualizações porque a rampa já foi pedida antes, pela
apresentação do combate (`00414110` estado 7, chamada em `00414261`, retenção 1; ver
[V06](native-attack-life-routing-2026-11-24.md)), durante o `0x31` (33 atualizações). O App não tem a apresentação do
resultado de batalha e pede a rampa só no `DamageCommand` (52 atualizações; +32 no intervalo).

**Ordem da destruição:** no original a batalha é `0x31` (33) → `0x3C` (4) → `0x43` (22) → `0x7C` (27, a explosão). No App
o `SnapshotBattleRemoval` tira o monstro do campo e segura a explosão (26), o dano vem depois e o `FinishBattleRemoval`
não segura nada. A duração da explosão coincide, mas está no comando errado. Corrigido depois, por decisão do mantenedor (seção abaixo).

**Próximo passo:** (1) decidir a ordem da destruição acima; (2) feito na 4.ª rodada; (3) segundo replay com nova
captura do original.

## Resultado de batalha `0x31` (03/12/2026, 4.ª rodada)

**Evidência (objdump):** o handler `00407A20` chama `00413BA0 → 004140B0`, que põe o mesmo objeto da espada
(`005F2FC4`) no estado 7. Ele só vai para o 6 quando o alvo existe, o lado não atacante não leva dano e as flags do
registro não têm o bit 1. No chainlink as flags são 3 ou 6 (bit 1 ligado) ou o alvo é −1, então nenhuma batalha passa
pelo 6. Depois o handler consulta `00413B80`, ou seja, o slot +4 `00413F10`, ocupado nos estados 4, 6 e 7. O estado 7
(`00414180`), no contador 0, pede o LP dos dois lados com retenção (`00414261`), toca o som de dano e marca um objeto
de carta (`0041CEE0`, modo 2, 0x100). Depois soma 8 até 0x100: são 32 atualizações, e todo `0x31` medido segura 33.

**App:** a resolução devolve o dano que o Core enfileirou (`BattleCalculationObservation.PlannedDamage`, um plano: o
Kuriboh ainda pode cancelá-lo). Depois da espada, o gate segura `NativeBattleResult.Updates` (32) e prepara a rampa do
LP com retenção (`PrepareHeldChange`). Quando o `DamageCommand` chega, sobram só a pausa e o consumo. Se o dano não
chega, o pedido é cancelado quando a fila fica ociosa; isso é hipótese, porque o ponto de cancelamento do original não
foi recuperado. O visual do objeto de carta do estado 7 **não** está portado, nem o som: `0x414273` toca `0x10000009` só quando uma carta foi marcada e nenhum LP foi pedido (destruição sem dano); com dano, o som vem do pedido de LP (`0047C4F0`). O dano letal mantém o número inteiro (o alvo do Core é limitado a 0; teste em `NativeLifeDeltaChecks`). O ataque direto segue sem essa retenção:
o total do App (espada 32 + dano 59) já fica a ~4 atualizações do original (33 + 33 + 29).

Chainlink (Match, 15 704 quadros): bloco de ataque `0x33` −35 → **−3,4**; LP de batalha `0x43` +32 → **0,0**. Os 8
replays do `ydr-replay` continuam iguais (7 Match, relinquished Inconclusive em 987), e o exodia2 (Kuriboh) fecha em Match
também pelo App.

**Resta:** `0x3C` +22,5, a explosão no snapshot (ordem da destruição, decisão do mantenedor acima); efeitos
(`0x7C`/`0x61` dentro de efeitos, comandos nativos `0x72`/`0x91`/`0x0A`/`0x0B` sem contraparte); segundo replay com
captura nova.

## Validação fora da amostra: jam (03/12/2026)

Nova captura do original (`native_replay_play.py jam.ydr --seconds 1500`, 1357 comandos, palavra de velocidade 30) e o
App no mesmo replay (Match, 34 570 quadros). 219 âncoras pareadas, 191 intervalos limpos. Mediana App − original:

| Âncora | n | chainlink (ajuste) | jam (fora da amostra) |
| --- | ---: | ---: | ---: |
| 0x03 avanço de turno | 54 | −1,0 | **−1,0** |
| 0x33 ataque | 12 | −3,4 | **−4,5** |
| 0xCE colocação | 23 | −2,5 | **−2,5** |
| 0xCF fim | 14 | −3,5 | **−4,0** |
| 0x3C snapshot | 13 | +22,5 | **+22,5** (explosão no comando errado, pendente) |

LP: o `DamageCommand` de batalha com rampa preparada segura 12,5–13 atualizações no App contra 15 no original
(intervalo `0x43` sem comandos nativos); curas 48,5–53. As medianas de `0x43` (+19,5) e `0x42` vêm de intervalos com
efeitos (Drill Bug, Parasite Paracide, tokens) que o App executa antes do `FinishBattleRemoval` (`0x7C`) e o original
depois, ou com comandos nativos sem contraparte (`0x72`, `0x91`, `0x8F`, `0xA5`). Isso é ordem de efeitos, não duração.

## Ordem da destruição como no original (03/12/2026, decisão do mantenedor)

O mantenedor decidiu que a ordem dos eventos e o tempo de "drama" seguem o original. Na batalha comum, o `0x3C`
(`SnapshotBattleRemoval`) agora só registra a remoção. O monstro fica no campo durante o dano (`0x43`) e a janela de
resposta, e sai do campo com a explosão no `FinishBattleRemoval` (`0x7C`), que também o leva ao cemitério. O FLIP mantém
o `DetachBattleRemoval` próprio. Se o monstro já saiu por outro meio durante a janela, a remoção é pulada em vez de falhar.

| Âncora | chainlink antes → agora | jam antes → agora |
| --- | ---: | ---: |
| 0x3C snapshot | +22,5 → **−3,5** | +22,5 → **−3,5** |
| 0x43 LP de batalha | 0,0 → **0,0** | (efeitos) |
| 0x7C remoção | (efeitos) | −26 → **−2,5** |

Os −3,5 restantes do `0x3C` são a retenção de 4 atualizações do original no registro, ainda não investigada. Os 8
replays do `ydr-replay` continuam iguais. O resto da diferença está nos efeitos (comandos nativos `0x72`, `0x91`,
`0x8F`, `0x0A`/`0x0B` sem contraparte, e a ordem dos efeitos de dano de batalha em relação ao `0x7C`).

## Uso do efeito (`0x72`), Standby e compra (03/12/2026, 5.ª rodada)

**Comparador.** A sonda 92 registra a cabeça da fila só quando as palavras mudam. Dois comandos idênticos seguidos
(Appropriate comprando 2: `0x61 1 1`, `0x61 1 1`) viram uma linha nativa. O comparador passou a juntar do mesmo jeito
as âncoras idênticas e seguidas do App (sequências adjacentes). Os números de `0x61` das seções anteriores (−32, −38)
**não são comparáveis** aos de agora. Mesma ferramenta, antes → depois desta rodada: chainlink −1192 → −936 atualizações
no total; jam −2917 → −2575.

**Compra nativa = 12 atualizações por carta (estático + medido).** `0x61` → `00571E30` tem três estágios (0→1, 1 move a
carta por `0040CDB0`, 2 decrementa a contagem). Entre eles o portão `005BC740 → 005BDC40 → 0040CF20` não chama o
despachante enquanto a carta anda (8 passos de `00418B60`) e ainda devolve ocupado na chamada que libera: 3 passagens +
9 = 12. O App leva 9 (8 + 1). A diferença de 3 é a mesma das outras âncoras (−1 a −4: passagens do handler) e não foi
portada.

**Uso do efeito `0x72` = 20 atualizações** (`00406B20`, brilho `00450260` no lugar da carta, 17 passos + passagens). O
App já tinha o equivalente (`ShowCardEffectCommand`, 20), mas só nos gatilhos de monstro. Agora:

- Um gatilho de carta virada para cima que vira elo (Appropriate, Card of Safe Return) mostra o uso antes da corrente,
  depois de aceita a pergunta opcional. Isso inclui a zona de Magia/Armadilha, com o brilho da cor de Magia/Armadilha,
  porque `00406B20` passa o índice da carta a `00450260`. Chainlink: compra → 2×`0x72 1141` → `0x0A`×2 → `0x0B`;
  as quatro lacunas de −42 caíram para menos de 15.
- Um efeito de Standby que tem algo a fazer mostra o uso antes de agir (jam: `0x72 1441` antes dos 800 PV, `0x72 1426`
  antes da ficha). Sem nada a fazer, não mostra (o jam não tem `0x72` nesses turnos). Na End Phase o original não mostrou
  `0x72` nos dois replays, então lá nada muda. Antes de manutenções (pagar ou destruir) o brilho é **hipótese**: não há
  replay com elas.

**Standby como comando (`0x51`).** Ordem nativa no jam: `0x61`, gatilhos da compra (`0x88`, `0x72`, `0x42`), `0x51`,
efeitos da Standby, `0x52`. O Core agora oferece os eventos da compra antes e enfileira `BeginStandbyPhaseCommand`.
Esse comando abre a Standby uma vez por turno e então agenda revivals, cartas separadas, Dark Zebra e efeitos de
Standby. O App mostra o aviso nesse comando e segura a fila durante o hold (16 atualizações). A ordem gatilhos da compra
→ Standby foi **observada** no jam. A posição do revival e da carta separada em relação aos gatilhos da compra é
**inferida**. Padrão compra → `0x51` → `0x72` → cura: −40 → −2.

**Aberto.**
- ~~FLIP com devolução ao deck antes da Battle Phase no jam~~: não era divergência. O Parasite Paracide (762) é virado
  na Main Phase nos turnos 35, 37 e 39 nos dois lados (registros 741–750, 809–818, 865–874). O comparador é que
  pareava turnos diferentes num trecho repetitivo (turnos 33–45). Agora ele só pareia âncoras do mesmo turno (a
  contagem de `0x03` faz parte da chave): 120/120 âncoras no chainlink, 257/257 no jam. Os totais passam a somar mais
  lacunas (chainlink −1891 em 109, jam −3840 em 243) e não se comparam com os anteriores.
- `0x91`: virada + reação do Joey (seção acima). `0x70` (42), `0x8E`/`0x8F` (11) e o `0x72` de cartas ativadas da mão continuam sem contraparte no App.

## Ativação de carta baixada (`0x91`) e reações do Joey (6.ª rodada)

**Handler.** `0x91 → stub 005B96C7 → 00408030`, quatro subestados em `00A558AC` (tabela `004081F4`):
- **0 (`00408099`):** `00403BC0(lado, carta)` despacha `005DA3D8 = 00402BE0`. É a reação do lado do Joey (lado =
  `(~00A54E5C)&1`), que sorteia a fala com o RNG de apresentação `0055C140`.
- **1 (`004080C8`):** espera todos os objetos da cena `[005F3280+132C, +1330)` ficarem livres (`vtable+4`). Depois,
  se a carta ainda está baixada, pede o modo 2 em `0040CD70`. `0040CF20 → 0040CFA0` toca o som raw 6 (`card_open`)
  e vira a carta com `0041D580 → 004189D0`, em 8 passos de face mais o commit. A probe 93 registra o fim em
  `0040D051`.
- **2 (`0040815F`):** marca a face, `00570710` grava só um bit e `00403BF0` despacha `005DA3DC = 004030F0`. É a reação
  do outro lado.
- **3 (`004081AE`):** espera de novo os objetos da cena.

A reação é o objeto de `00402E00(reação, som)`, vtable `005DA840`:
- O ocupado `00416BB0` é `obj+1C && obj+4`.
- O contador soma 8 por atualização. O objeto se desliga com contador ≥ 256 e a fala terminada.
- Esse é o modelo de `NativeReactionPlayback`.

**Probe 93** (`scripts/regression/93-wine-replay-reaction-timing.gdb`) é a probe 92 mais `00402E00` e `0040D051`.
Jam no Classic, captura `scratch/proton-capture.BMbYGj`, até o turno 52. Os 12 `0x91` medidos (atualizações desde
o `0x91`):

| Lado | Reação (chamador) | Fala, duração do WAV | Fim da virada | `0x0E` |
| --- | --- | --- | ---: | ---: |
| Joey (0) | 2 (`00402DA7`) | `0x38` Joey_20, 111 | 122–123 | 125–126 |
| Joey (0) | 2 (`00402D7A`) | `0x33` Joey_15, 109 | 120 | 123 |
| Joey (0) | 10 (`00402DD9`) | `0x39` Joey_21, 206 | 218 | 221 |
| outro (1) | 4 (`00403303`) depois da virada | `0x52` Joey_46, 45 | 10 | 60 |
| outro (1) | 4 (`00403303`) depois da virada | `0x53` Joey_47, 54 | 10 | 68 |
| outro (1) | 4 (`004032DE`) depois da virada | `0x57` Joey_51, 21 → piso 32 | 9 | 44 |

**Regra observada.** A reação segura a fila por max(32, duração do WAV a 30/s) mais cerca de 3 atualizações. A virada
leva 9–10:
- No lado do Joey, a reação vem antes da virada, porque o subestado 1 espera por ela.
- No outro lado, a reação vem depois, e o subestado 3 espera por ela.
- O `0x72` seguinte (brilho, 20) não muda.

O App faz a revelação em 29 (virada 9 + brilho 20), sem reação. Faltam ≈ 50–60 por revelação do outro lado e
≈ 110–210 do lado do Joey. No jam antigo isso soma a maior parte dos 986 do `0x91`. Duração do WAV medida no
`Voice.dat` local, pelo cabeçalho `fmt`/`data`.

**Outras reações na mesma captura.**
- `0xCF` da mão: reação 7/`0x3A` (lado do Joey) e 4/`0x57` (outro lado). As duas já existem no App: `reaction07` e o
  pedido `PlayerActivationSound`.
- `0xE6`: `004036D6`, som `0x4D`.
- Pedidos (0, 0): não criam objeto.

**Aberto.** Portar as reações da revelação exige três coisas:
- os seletores de `00402BE0` e `004030F0` (classe, ID e RNG de apresentação);
- o desenho dos bustos `reaction02/04/10`, cujos manifestos têm grupos `12`, `13` e `1001` que o `NativeReaction07` não
  lê (Draw `00416BC0`);
- a voz.

Sem esse desenho, segurar a fila seria uma pausa sem imagem, e a pesquisa de reações proíbe isso. É trabalho da
trilha V18/V31, não de ordem.

## Passagens do handler em comandos que movem carta e `0x8F` (7.ª rodada)

**Medido nas três capturas** (jam `1D97Dn`, chainlink `oWe014`, jam `BMbYGj`), duração da cabeça até a cabeça seguinte:

| Comando | Original | App antes | Notas |
| --- | ---: | ---: | --- |
| `0x61` compra | 11–12 | 9 | estático `00571E30`: 3 passagens + 9 |
| `0x8E` descarte (mão → GY, inclusive End Phase) | 11 (48 de 50) | 8 | `00408EE0` |
| `0x79` destruição por efeito | 7 (74 de 79) | 4 | |
| `0x8F` Magia/Armadilha resolvida → GY (`00409240`) | 11 (46 de 53) | 0, ou 9 só para Magia da mão | |

**App.**
- `NativeCommandPacing` fixa o mínimo de cada um desses comandos, contado do início em atualizações:
  - compra 12;
  - descarte 11;
  - destruição 7;
  - resolvida → GY 11.

  O portão segura a conclusão até lá. São as passagens do handler e a chamada que libera ainda ocupada, que a viagem
  do App sozinha não tem.
- Todo `SendToGraveyardCommand` da zona de Magia/Armadilha (carta resolvida) agora viaja até o GY. Antes, só a Magia
  ativada da mão viajava; Armadilhas e Magias baixadas reveladas iam direto.

Harness (comparador por turno, Classic):
- chainlink −1891 → −1490 (compra: mediana −5,8 → +1,0; `0x42` −12,5 → −1,5; `0xCF` −13,0 → −3,5);
- jam −3758 → −3481 (compra: mediana −4,0 → 0,0).

A compra só com compras soma 63 no App e 60 no original (5 cartas). Isso é a meia atualização por quadro de 60 FPS,
não ajuste. Replays `ydr-replay` inalterados.

**Drill Bug sem Parasite no Deck.** O `0x43` de mediana +19,5 no jam não era duração. Era o uso (`0x72`, 20) que o App
mostrava depois do dano de batalha do Drill Bug mesmo sem Parasite Paracide no Deck. Nesse caso o original vai direto
ao `0x7C`, nos 8 casos do jam. Agora o Core não agenda o uso nem a busca sem Paracide (observado). `0x43`: +19,5 → −0,5.
Total do jam −3481 → −3644, porque o App deixou de ter um tempo que o original não tem. Replays inalterados.

**Aberto.**
- As reações do Joey: feitas na seção seguinte.

**Passo anterior (feito acima):** rodar o caminho "ao vivo" da fase (banners, giro de turno) no harness, sem deixar a apresentação
produzir comandos (compra do turno, mudança de fase); medir também comandos não mapeados do App (início/fim) para
atribuir cada intervalo a um opcode; repetir em outro replay (jam/exodia) para separar regra de ruído.

## Reações do Joey no App (8.ª rodada)

`NativeReactionBank` (LookAndFeel) lê qualquer `reactionNN.txt` como o Draw `00416BC0`:
- a base recortada pelo quadrilátero das linhas 1–4;
- os dois grupos (cabeçalho nas linhas 5 e 8) com os códigos 1/2/9, 3/8, 10, 4, 11 e 12.

`NativeReactionSelector` porta `00402BE0` (lado do Joey) e `004030F0` (outro lado). `NativeJoeyVoice` mapeia o pedido
para `Joey_NN.wav`.

O App (`LiveActivationReaction.cs`) toca a reação nas ativações da mão e de carta baixada de classe 21/22:
- **Lado do Joey (o lado de longe):** a reação vem antes da viagem ou da virada.
- **Outro lado:** a reação vem depois, antes do brilho. Ela substitui a legenda "Spell activated", que era
  provisória.

A fila espera:
- o contador ≥ 256;
- a fala pelo comprimento do WAV, lido do cabeçalho em `Voice.dat` (`JoeyVoiceLengths`), com ou sem `--no-audio`.

A reação 0 é só som, como `00403090`: espera a fala, sem mínimo.

O harness agora vê o duelo do lado 1, como o Replay Mode (`00A54E5C&1`). Assim o Joey é o lado 0 nos dois.

**Chainlink:** total −1490 → −1214. Três lacunas de `0x7C` com `0x91` foram de −45/−53 para +4/+12. Uma ficou em +81:
o original sorteou a reação só com voz (`Joey_18`, 39 atualizações, `0x91` = 52) e o App sorteou a `Joey_20`
(111 atualizações).

**Jam (captura da probe 93, mesmo trecho de 220 lacunas):** total −2932 → −2422.
- As lacunas com `0x91` do lado do Joey foram de −116,5 para −3,5 e de −167,0 para +3,0.
- As do outro lado foram de −60,5 para −3,5 e de −42,5 para +14,5.
- Duração no App (reação + `0x72`): 142 contra 125 + 1 + 20 no original, e 86 contra 60/68 + 21.

**Limites.**
- O RNG de apresentação do App não é o `0055C140`, por isso a fala sorteada pode diferir.
- O modo de seis escolhas foi ligado na 9.ª rodada (seção seguinte).
- A reaction10 (códigos 1001/13) não é desenhada: a fala e a espera acontecem, o busto não.
- Os IDs especiais dos dois seletores ainda não reagem, e a reação 0 de `0xE6` (`0x4D`, `004036D6`) ainda não tem
  contraparte.
- Os pixels dos bustos ainda não foram comparados com o original.
- O `0xCF` com −207,5 foi resolvido na 9.ª rodada.

## Reação do Joey ao baixar carta e modo de seis escolhas (9.ª rodada)

**`0xCF` de −207.** No jam, 4 Sets do Joey seguram a fila por 237 atualizações em vez de 34: DNA Surgery (turno 0),
Scapegoat (14), Magic Drain (26) e Michizure (40). Nenhum passa por `00402E00`, por isso a probe 93 não os registrou.

O subestado 0 de `CF` (`00405CB0`) despacha conforme o caso:
- Set: `00403C50 → 005DA3E4 = 00403700`.
- Ativação: `00403BC0`.

`00403700` só age no lado do Joey e cria o busto direto com `004166F0`: `bust_up/reaction05.txt` (`005EB578`), fala
`0x10000041`. Isso acontece quando o turno `00A577F8` está fora de `[005EB558, 005EB558 + 8)`, e a função grava o
turno em `005EB558`. O PE começa esse valor em −8.

Os Sets do Joey nos turnos 6 e 18 caem dentro da janela e ficam em 34, como o modelo prevê. No App, `BeginLiveSetReaction`
toca a reação, e o voo da carta espera a reação terminar. Os 4 casos foram de −207,5 para −3,5; jam −2422 → −1606. No chainlink, os 2 casos iguais foram para −3,5/−2,0.

**Modo de seis escolhas.** `00A577FA` guarda duas coisas:
- bit 0: o jogador do turno, invertido por `004048C0` junto com `00A577F8++`;
- bits 1–3: a fase, gravada por `00404920` com o argumento do opcode `0x50+n` (3 = Battle Phase).

Portanto, seis escolhas = Armadilha do Joey no Battle Phase do oponente. A reaction10 do jam (turno 25) veio logo depois
de `0x53`/`0x56`/`0x33`.

Com o modo de seis escolhas ligado:
- A lacuna da reaction10 no jam foi de −130,5 para −35,5 (o App sorteou outra das seis).
- Totais: jam −1511, chainlink −806 (antes −2422 e −1214).

**Reaction10 continua sem busto.** O código 13 compõe uma máscara com um fundo que rola pelo progresso
`contador·256 / max(256, voz·8)` (`004AD9C0`, superfície em `obj+B0`). Os grupos com flag (1001) desenham pela via
`00417F40` + `[+0x4C]`. Portar sem quadros nativos para comparar seria inventar a composição.

## `0xE6`: Invocação-Virada do Joey (10.ª rodada, 12/12/2026)

`0xE6` (`00407BE0`) chama `00403C20 → 00403310(lado, carta, tipo)` com o lado no bit 15 da palavra, a carta na palavra
alta e o tipo na palavra alta do 2.º argumento (0 normal, 1/2 invocação forte, 3 virada, 4 especial, 5 da mão).
Na captura do jam (`BMbYGj`), 29 de 32 `0xE6` duram 1 atualização. As exceções:
- 3 Invocações-Viradas do Parasite Paracide (762) do lado do Joey: reação 0, fala `0x1000004D`, 31 atualizações,
  depois `0x7F` (virada);
- 1 tipo 1 do Joey (carta 1440) com 177 atualizações sem registro de reação na probe: ainda não explicado.

**App.** `BeginFlipSummonReaction` (no início do `FlipCommand`) usa `NativeJoeyCinematicRouting.Summon(..., 3)`, que já
portava `00403310`, só no lado do Joey; a pose de virada espera a fala terminar. Jam: as três lacunas foram de 174,5 para
203 (+28,5) e nenhuma outra mudou; total −1504 → −1419. Fora do escopo: tipos 1/2 (bustos fortes, reação 13/8) e 4/5
do outro lado.

## `0x6F` e `0xAD` depois da virada (11.ª rodada, 12/12/2026)

Despacho lido do PE (`005B9AEC`/`005B9838`): `0x6F → 004061B0`, `0xAD → 00407440`, `0x60 → 00408B90`,
`0x86 → 00571BC0`, `0x7F → 00407C70`. O mapeamento confere com o já auditado `0x72 → 00406B20`.

Invocação-Virada do Parasite Paracide no original (jam `BMbYGj`), em atualizações: `0xE6` 31 · `0x7F` 3 · `0x6F` 34 ·
`0x92` 1 · `0x0E` 1 · `0xAD` 84 · `0x72` 20 · `0x86` 1 · `0x8F` 2 · `0x60` 42. Antes, o App fazia só a fala, o brilho
e o embaralhamento.

- `0x6F` é o efeito de invocação de `0044F9F0` (33), o mesmo da Invocação Normal.
- `0xAD` → `00403C80 → 005DA3E8 = 00403770(lado, carta, B)`. O 3.º argumento é a palavra baixa do 2.º argumento do
  comando (lido no assembly de `00407440`); vale 1 quando a virada veio de uma batalha. No lado do Joey, busto
  reaction05 com fala `0x50` (`0x4F` se B≠0); no outro lado, reaction04 com fala `0x58`. Nas duas capturas, o `0xAD`
  sempre vem antes do `0x72` de um efeito FLIP: Joey 84–85 atualizações, outro lado 44–45 (jam `BMbYGj`, chainlink `oWe014`).

**App.**
- Invocação-Virada: fala → pose → efeito de invocação → reação `0xAD` → brilho.
- Virada por batalha de um monstro FLIP: reação → brilho.
- O brilho fica escondido e pausado durante a reação (mecanismo existente).

**Jam:** −1419 → −878. Paracide de −146 para −21 (×3); virada com efeito (seq 53) de −89 para −5; efeito FLIP numa
batalha (seq 103) de −79 para +5. Nenhuma outra lacuna mudou.

**Aberto:**
- Os −21 restantes do Paracide.
- No App, o `FlipCommand` brilha mesmo sem efeito FLIP; ainda não se sabe se o original faz isso.
- **Chainlink (`oWe014`), remedido:** −806 → −540 em 109 lacunas. A Invocação-Virada da seq 115 ficou em −0,5. A Cyber Jar
  virada por batalha (seq 68) já mostra reação + brilho (63), mas fica em −72,5 pelos `0x79`/`0xF1`/`0x75`/`0x20` seguintes.
  A Spear Cretin (seq 57, −68,9) ganha `0xAD` (B=1) no original, mas no App o efeito dela não passa por `RunBattleFlipCommand`.

## Revelação das cartas pegas pelo Cyber Jar (12.ª rodada, 12/12/2026)

Despacho: `0x75 → 00407120`, `0x20 → 0040AE80`, `0xF1 → 0040BA20`, `0x6C → 005729E0`, `0x79 → 00404B40`.

No chainlink (`oWe014`), cada uma das 10 cartas pegas pelo Cyber Jar tem a sequência `0x75` 1 · `0x20` 9 · `0xF1` 31 e,
depois, `0x61` 3 (vai para a mão) ou `0x70` 40 (Invocação Especial).
- `0x75` põe a carta no painel de detalhes.
- `0x20` com B=13 pega a pilha do Deck (`0041CF60`: objeto lado·0x460+0x160), toca o som raw 6 (`card_open`) e vira a
  carta do topo (`0043C750`). Espera `0041D050`.
- `0xF1` espera a palavra alta do comando (30 aqui, 15 nos danos do Paracide no jam).

**Core.** `RevealDeckTopCommand`, sem efeito nas regras, antes de cada carta de `PickUpTopCard`.

**App.** Carta no painel, `card_open` e espera de 9 + 31. A virada da carta sobre a pilha do Deck **não** é desenhada
(geometria não portada): pendência visual.

**Resultado.** `replay_regression.sh`: os 8 replays iguais à linha de base. Chainlink −540 → −433 (113 lacunas limpas,
antes 109). As lacunas da revelação ficaram entre −0,1 e +0,6; o Cyber Jar (lacuna da batalha) passou de −72,5 para −32.
O `0x61` depois da revelação dura 3 no original e 12 no App; não foi alterado.

## Paracide no topo do Deck pelo Drill Bug (13.ª rodada, 12/12/2026)

No jam, depois do dano do Drill Bug, o original faz `0x72` 20 · `0x60` 42 · `0x6C` 1 · `0x20` 9 · `0xF1`(15) 16 · `0x20` 9: a
carta do topo vira, espera e desvira, sem `0x75`. Isso acontece 4 vezes. O App fazia o uso (20) e a busca com
embaralhamento (41).

**Core.** `ResolveBattleParasiteSearch` emite `RevealDeckTopCommand(lado, TurnBack: true)` quando o Paracide foi para o topo.

**App.** Segura 9 + 16 + 9. O segundo `card_open` e a virada sobre a pilha não são feitos (mesma pendência visual da
rodada anterior).

**Resultado.** Regressão dos 8 replays inalterada. As 3 lacunas limpas foram de ≈ −34 para +0,5 / 0,0 / +0,4; jam
−878 → −774.

## Reação do Joey ao sofrer dano (14.ª rodada, 13/12/2026)

`0x43` (`00408470`), estágio 1: quando o argumento 3 ≠ 0 (dano, não pagamento), chama `00403CE0 → 005DA3F0 = 00403900(lado, 0, −valor)`
depois de o LP assentar. Só o lado do Joey reage, com índice:
- 5 se LP − dano < 1;
- se LP ≤ 4000: 4 se dano > 2000, 3 se dano ≤ 1000, senão 2;
- se LP > 4000: (dano − 1)/500 − 1, limitado a 0..3.

Busto `005DA3C0[i]` = 10, 10, 6, 6, 12, 12; fala `0x10000045 + i`. `00A55D64` é lido como o LP **antes** do dano
(inferência: só assim o índice 5 significa "dano letal").

**App.** `NativeJoeyCinematicRouting.Damage`; a reação começa quando o LP assenta e segura o portão via `MotionBusy`.
Não pode ser via `CardMotionBusy`, porque a animação de LP espera por ele: travou o harness na primeira tentativa.
Bustos 6 e 12 passam a ser lidos pelo `NativeReactionBank`. A reaction10 continua com a fala e a espera, sem busto
(código 13).

**Jam:** dano de 1700 de 30,5 para 195 (original 195); de 18,5 para 51 (51); de 258,5 para 291 (294). Total −774 → −544.
Chainlink inalterado (−433): nenhuma lacuna limpa tem dano no lado do Joey.

## Fala do Joey ao mudar a posição (15.ª rodada, 13/12/2026)

`0x7F` (`00407C70`), estágio 0, com B alto ≠ 0 e B baixo = 0 (mudança manual, não virada): `00403E10(lado, 1 − bit0)`.
Só no lado do Joey, um objeto de som (`005DA3FC`) segura a fila pela fala `0x4B + (bit0 == 0)`. No chainlink #297
(defesa → ataque) o `0x7F` dura 71 = Joey_39 (`0x4B`, 58,6) + a pose. Logo, bit0 = 1 é Defesa: `0x4B` ao ir para Ataque,
`0x4C` (Joey_40) ao ir para Defesa.

**App.** `BeginPositionChangeReaction`: fala no início do `ChangePositionCommand` do lado do Joey; a pose espera a fala
(mesmo mecanismo da Invocação-Virada).

**Chainlink:** a lacuna foi de 61,5 para 121,5 (original 157); total −433 → −373. O que sobra é um `0x8B` (33) na End Phase,
sem contraparte no App. Jam inalterado (−544).

## Spear Cretin como carta FLIP (16.ª rodada, 13/12/2026)

No chainlink (`oWe014`), o Spear Cretin (1116) virado por ataque faz `0x3C` · `0xAD` (B=1) 44,5 · `0x72` 20 · `0x94` ·
`0x7C` 26,5 · `0x72` (efeito no Cemitério) … O original o trata como carta FLIP. No Core ele era `EffectMonster`, só com
o efeito no Cemitério. Agora é `FlipMonster` com `OnFlip` vazio (o "FLIP:" só arma o gatilho `WasFlipped`), e o
`RunBattleFlipCommand` mostra reação + brilho.

**Regressão:** os 8 replays continuam iguais à linha de base.

**Chainlink:** −373 → −308. As duas lacunas do trecho somam 182,5 contra 208 no original (antes 117). Mas a lacuna do
`0x3C` passou do original (92 contra 69,4) e a do `0x7C` ficou abaixo (90,5 contra 138,6): no App, a reação e o brilho
ainda caem antes da remoção, em outra ordem que no original. A investigar.

## Invocação-Tributo forte do Joey (17.ª rodada, 13/12/2026)

O tipo do `0xE6` é o número de Tributos: 0 sem Tributo, 1/2 com Tributo, 3 virada, 4/5 especiais. Ele vem antes dos
Tributos (`0x57`/`0x95`). Com ATK impresso > 0x739, `00403310` usa reaction13 (ou reaction08 para os IDs alternativos),
com fala `0x28`/`0x2A` (uma amostra do RNG de apresentação) e depois `0x2C` (1 Tributo) ou `0x2B` (2), por `00416A00`.
Jam: 177 = Joey_04 (107,8) + Joey_08 (63,4) + ~6. O manifesto da reaction13 só usa os códigos 1/2, já lidos pelo
`NativeReactionBank`: o bloqueio do código 13 era só da reaction10.

**App.**
- `BeginTributeSummonReaction` (no `PrepareNormalPlacementCommand`) toca a reação com a segunda fala promovida, e a
  espera é recontada pela duração dela.
- Bustos 8 e 13 passam a ser lidos.
- O som imediato `0x2000000C` ainda não é tocado.
- Red-Eyes/0x2E8 vão para a cena própria `summon.txt` (V54), ainda sem tempo reservado.

**Jam:** a lacuna foi de 134,5 para 288 (original 299). Outra lacuna (`0x43` com `0x91`) caiu de 291 para 141: a amostra
consumida pelo sorteio da reação forte muda a reação sorteada depois no `0x91`. O RNG de apresentação do App não é o
`0055C140`, e aquela lacuna antes batia por coincidência. Total −544 → −540.

**Correção da 14.ª rodada:** `native-joey-reaction-audio-2026-11-24.md` já registrava que `00A55D64` é o LP anterior ao
dano. Portanto, não é inferência.

## Reações a cartas especiais (18.ª rodada, 13/12/2026)

Comparações explícitas de ID nos seletores (nomes do catálogo do DAT local):

**`00402BE0`** (Joey ativa, antes de a carta mover):
- Monster Reborn, Call of the Haunted e The Shallow Grave: fala `0x43`/`0x44` (uma amostra).
- Mirror Force: reaction05 com fala `0x37`.
- Kunai with Chain, Shield & Sword, Magic-Arm Shield, Giant Trunade, Graverobber, Graceful Dice, Skull Dice, Copycat e
  Scapegoat: nada nesse ponto.

**`004030F0`**, ramo do Joey (depois da revelação):

| Carta | Reação | Fala |
| --- | ---: | --- |
| Dark Hole | 0 | `0x3B` |
| Kunai with Chain | 2 | `0x35` |
| Shield & Sword | 7 | `0x68` |
| Magic-Arm Shield | 7 | `0x6C` |
| Trap Hole | 0 | `0x3E` |
| Monster Reborn | 0 | `0x3D` |
| Change of Heart | 0 | `0x3C` |
| Mirror Force | 0 | `0x3F` |
| Giant Trunade | 2 | `0x69` |
| Graverobber | 2 | `0x6B` |
| Graceful Dice | 7 | `0x66` |
| Skull Dice | 7 | `0x6A` |
| Copycat | 5 | `0x6D` |
| Scapegoat | 7 | `0x67` |

O outro jogador recebe a reação genérica.

**`00403310`** (invocações, já portado em `NativeJoeyCinematicRouting.Summon`):
- Time Wizard: fala `0x61`.
- Thousand Dragon: reaction02 com fala `0x32`.
- Red-Eyes / Panther Warrior: cenas `summon.txt` / `summon2.txt` (V54).
- Jinzo: fala `0x2F`, ou `0x65` no ramo forte.
- Alligator's Sword: fala `0x63`.
- Insect Queen: fala `0x2E`.
- Rocket Warrior: fala `0x62`.
- The Legendary Fisherman: variante alternativa do busto forte.

**Evidência no original:** a probe 93 do jam (`BMbYGj`) registra, para o Monster Reborn do Joey, `0x43` vindo de
`00402CAE` e `0x3D` vindo de `004031CD`, e, para o Change of Heart, `0x3C` vindo de `004031BB`.

**App.**
- `NativeReactionSelector.JoeySide` com os ramos especiais e `JoeyAfter` (tabela de `004030F0`), tocado no brilho.
- O seletor de invocações passa a rodar em toda Invocação Normal face-up: as cartas especiais reagem mesmo sem Tributo.
- No outro lado, com tipo 1/2: reaction01 com fala `0x54` se ATK ≥ 2000, senão só a fala.

**Medição:** os totais não mudaram (jam −540, chainlink −308), porque esses casos caem fora das lacunas limpas do
comparador. O App ficou 211 atualizações mais longo no jam.

## Corte do Red-Eyes (19.ª rodada, 13/12/2026)

V54 portado (`SummonCutIn`). No chainlink, o `0xE6` do Red-Eyes passa a segurar 137 atualizações no App; o original
leva 121 em `iIfYWW` e 137 em `oWe014`. Totais: chainlink −308 → −171 contra `oWe014`, −367 → −230 contra `iIfYWW`.

## Contagem de Swords of Revealing Light (20.ª rodada, 13/12/2026)

O `0x8B` (`0040B270`) da End Phase do chainlink é o contador de turnos de Swords of Revealing Light: soma 1 aos bits
2..5 de `00A55D7A` do slot (saturando em 15), põe o objeto de status do card no estado 3 em 0x200 e espera os objetos
de campo (`0041D050`): 33 atualizações nas três ocorrências. No terceiro, `0x79` manda a carta ao Cemitério.

**Core.** `AddCounterCommand` agora é público, com zona (`Monster` ou `SpellTrap`). O passo `AddSpellTrapCounter`
existe, e o Swords soma um contador em cada End Phase do oponente, destruindo-se no terceiro.

**App.** `BeginCounterAnimation` segura 33 atualizações. O ícone do contador não é desenhado.

**Chainlink** (`oWe014`): −171 → −70. A regressão de replays passa.

**Ativação de Appropriate (+81 na seq 150).** No original, o `0x91` do Joey dura 52 atualizações; com reação em busto,
dura cerca de 125. Portanto, o original sorteou a reação só com voz (`0x36`), e o App sorteou um busto. É divergência
do RNG de apresentação, uma limitação já conhecida.

## Pausa do Cyber Jar e escolha no Cemitério (21.ª rodada, 13/12/2026)

**Cyber Jar.** Depois das destruições, o original faz um `0xF1` (B alto = 30, 31 atualizações) antes da primeira
revelação. Cada carta segue depois com `0x75` · `0x20` 9 · `0xF1` 31.
- Core: passo genérico `Pause(Side, Updates)` → `PauseCommand`, sem efeito nas regras.
- App: segura N + 1 atualizações.
- Lacuna seq 71: −32 → 0.

**Escolha no Cemitério.** Quando um jogador escolhe uma carta do Cemitério na janela de seleção (Spear Cretin, Monster
Reborn, The Shallow Grave), o original faz, antes da Invocação:
- `0xDF` (`00407160`): a pilha mostra a carta, toca `card_move` e espera o campo; 9 atualizações.
- `0x08` com 0xE (`00404460`): pilha no estado 1 em 0x100; 17 atualizações.

Time Machine e Revival Jam, sem escolha, não têm esses opcodes. `ResolveZoneChoiceCommand` ficou público, e o App
enfileira `GraveyardPick` (26) por carta escolhida no Cemitério. A troca do topo da pilha não é desenhada.

**Totais.** Chainlink (`oWe014`): −70 → −12. Jam: −540, inalterado. Regressão: 8/8.

**Restam no chainlink:**
- +81 da Appropriate, por divergência do RNG.
- +44 na seq 373.
- −36,5 nos `0x34` 248/250, compensados por +28,5 no 249 (pareamento).

## Liberação da espada e bloco de batalha (22.ª rodada, 13/12/2026)

No jam, cada ataque com alvo tem `0x33` 33 · `0x0C`/`0x35`/`0x30` 1 cada · `0x31` 33, ou seja, 69 atualizações. O App
gastava 64 (espada 32 + resultado 32), porque os opcodes nativos liberam um update depois do fim do contador e os três
comandos intermediários custam um update cada.

**App:**
- A espada segura 33; o último quadro desenhado continua sendo o 31.
- O resultado segura `NativeBattleResult.HoldUpdates` = 32 + 1 + 3. Os três updates entram depois do início, já com
  som e LP preparados, o que é uma aproximação.

**Resultado.** Jam −540 → −466 (`0x33`: −79 → −3,6). Chainlink −12 → +45 (`0x33`: −101 → −46); o −12 anterior
mascarava esse déficit com outros desvios positivos.

**Resta no chainlink:**
- `0x33` com alvo virado para baixo (`0x80`/`0x75`): −12 cada.
- `0x61` +117, em boa parte RNG.
- `0x7C` +45.
- `0x34` −71.

**Resta no jam:**
- `0x43` −153 na seq 288: RNG (reaction10 do Numinous Healer).
- `0x42` −107.

## Ataque contra monstro virado para baixo (23.ª rodada, 13/12/2026)

Entre `0x35` e `0x30`, o original faz:
- `0x80` (`00407E60`): vira o defensor por `0040CD70`; 12 atualizações.
- `0x75`: painel de detalhes; 1 atualização.

O App soma `NativeBattleResult.FaceDownTargetUpdates` (13) ao resultado quando o alvo estava virado para baixo na
declaração. Lacunas desse tipo: 82 no original, 83,5 no App (5 no chainlink, 1 no jam). A virada era desenhada no
impacto da espada; desde 27/12/2026 (V68) ela gira depois dele, no próprio `RevealBattleDefenderCommand`, que segura os 13.

**Totais.** Chainlink +45 → +110; os desvios positivos restantes ficaram expostos (`0x61` +117 com o RNG da
Appropriate, `0x7C` +45, `0x43` +26). Jam −466 → −452. Regressão: 8/8.

## Tributo continuando da marca (24.ª rodada, 13/12/2026)

O `0x57` marca cada Tributo, e a marca fica parada no contador 0x80. O `0x95` (`004074F0`) libera a marca e a
animação continua dali: 49 − 16 + 1 = 34, medido 34–35. Dois Tributos no chainlink medem 34 + 21; o segundo não está
modelado e leva 33 no App.

**App.** Fora da marca do jogador (CPU e replay), `TributePlacement` começa em `NativeTributeFrame.HoldUpdates`.

**Resultado:**
- Chainlink seq 373: 307 → 275 (original 263); total +110 → +78.
- Jam seq 241: 288 → 272 (original 299); total −452 → −468. O déficit desse trecho fica no resto dele (`0xE6` forte).
- Regressão: 8/8.

**Desvios que são pareamento, não duração:**
- Chainlink 248–250: ataque direto, `0x34` −36,5 compensado por `0x43` +28,5.
- Chainlink 57: o segundo `0x72` da Spear Cretin cai em outra lacuna.

## Volta ao Deck e lacunas restantes (25.ª rodada, 13/12/2026)

- Jam: depois do `0x86`, o Parasite Paracide volta ao Deck por `0x8F` (`00409240`), 11 atualizações nas 3 amostras.
  No App, o `ReturnToDeckCommand` durava 0. Agora tem mínimo de 11 (`NativeCommandPacing.ReturnToDeckUpdates`). Jam
  −468 → −436; regressão 8/8.
- Jam seq 241, `0xE6` forte (177 contra 153,5): é RNG. O original sorteou `0x28` (Joey_04, 107,8) e o App `0x2A`
  (Joey_06, 86,0); a fala seguinte é `0x2C` (Joey_08, 63,4).
- Jam seq 415/446: sobra o `0x7F` 12 (3 em outra amostra) contra a pose do App. A Standby + Main (`0x51` + `0x52`,
  34) coincide com o App (16 + 18 até o comando seguinte).
- Chainlink 248–250: o ataque direto e o dano formam par (100 contra 93); o último ataque encerra o duelo.

## Semente de apresentação no replay (26.ª rodada, 13/12/2026)

- O MT de apresentação `0055C140` é semeado com `GetTickCount()` (`00411063`) ao abrir o jogo. A reação sorteada
  dentro do grupo varia entre execuções do original. Se há reação e qual é o grupo não variam.
- O replay do App usa a semente das regras (`.ydr`) nesse gerador: diferença intencional,
  [semente de apresentação](../../../docs/architecture/replay-presentation-seed.md).
- Duas execuções do jam: os mesmos 15 sorteios, nos mesmos quadros, e 44848 quadros nas duas.
- O comparador deixa de fora as lacunas com reação sorteada:
  - chainlink: −35 em 108 lacunas; ficam de fora 5 (+120, o Appropriate é +81);
  - jam: −266 em 214 lacunas; ficam de fora 6 (−142, o `0x91` do seq 288 é −145).
- Regressão 8/8.

## Set e foto da remoção em batalha (27.ª rodada, 13/12/2026)

- `0xCE` (Set de monstro) e `0xCF` (Set de Magia/Armadilha) duram 34 de cabeça a cabeça em todas as amostras sem
  reação nem efeito. O `0xCF` ainda tem duas passagens `0x0D`, e o intervalo até a próxima cabeça vira 36. No App,
  voo + quadro de Set (22) = 31, mais 2 updates até o comando seguinte. Mínimo do `SetCommand`: 32 para monstro,
  34 para Magia/Armadilha.
- `0x3C` (foto da remoção em batalha, antes do dano): 4 em todas as 15 amostras do jam e em 11 das 16 do chainlink.
  O App não segurava nada (0,5). Mínimo de 4 no `SnapshotBattleRemovalCommand`, que passa a ser público.
- Sem reação sorteada: chainlink −35 → +26, jam −266 → −158. Regressão 8/8. As lacunas `0x3C` comuns agora ficam
  em +0,5 (meio quadro). Ficam acima as que trazem um `RunBattleFlipCommand` mais longo que o `0xAD` + `0x72` nativo,
  antes escondido: chainlink seq 71 +4 e 57 +26,6, jam seq 103 +9.

## Âncora `0x7C` no Detach (28.ª rodada, 13/12/2026)

O `0x7C` nativo começa a saída da carta removida em batalha (26,5). O Core mapeia essas palavras ao
`FinishBattleRemovalCommand`, que só começa depois do `DetachBattleRemovalCommand` (26) do App. Esses 26 caíam na
lacuna anterior: chainlink seq 57 +26,6 e seq 61 −22,1. O JSON de tempo agora conta a âncora a partir do Detach logo
antes dela. A correção é só do harness: o mapeamento do replay não muda. Totais iguais (chainlink +26, jam −158).
Chainlink seq 57 sai da lista; os `0x7C` do jam ficam entre −2,5 e −3,5, e o seq 111/302 (+15) é outra questão.

## `0x7F` segura 12 (29.ª rodada, 13/12/2026)

- Todas as amostras de `0x7F` sem fala medem 12: 4 + 2 no jam, 4 + 1 no chainlink, inclusive a virada do outro lado
  (590). O "3" da 11.ª rodada estava errado. Com fala, o chainlink seq 170 dá 71.
- No App, a pose (`NativeFieldPoseTransition`) dura 8. Durante um `FlipCommand` ou um `ChangePositionCommand`, ela
  agora segura 12, contados depois da fala. O `0x80` da batalha continua só no `battleResultHold`.
- Jam: as Invocações-Virada do Parasite Paracide vão de −10 para −6 (seq 415/446/474) e o seq 146 de −9,5 para −1,5.
  Total −158 → −134.
- Chainlink: as peças batem (seq 130: Flip 108 contra 113 nativo; seq 170: mudança de posição com fala 72 contra
  71), mas três lacunas passam a sobrar 3–4 por outras partes. Total +26 → +46. Regressão 8/8.

## Invocação-Virada sem efeito não brilha (30.ª rodada, 13/12/2026)

No chainlink seq 203, a carta 800, sem efeito FLIP, é virada duas vezes: `0xE6` 31, `0x7F` 12, `0x6F` 34,
`0x92`/`0x0E`. Não vêm `0xAD` nem `0x72`. O App tocava o brilho de uso (cerca de 20) depois de toda Invocação-Virada.
Agora o brilho só vem com efeito FLIP. Seq 203: +31 → −9. Chainlink +46 → +6; jam inalterado (−134). Regressão 8/8.

## Alvo no campo e `0x80` (31.ª rodada, 13/12/2026)

- `0x08` (`00404460`) depois de um uso de efeito (`0x72`) aponta a carta escolhida no campo (B = zona): 17 nas
  7 amostras do jam; no chainlink, 15 e 24. O `ResolveCardChoiceCommand` com alvo no campo segura 17 no App.
- `0x80`, um efeito que vira um monstro para cima: 12 em todas as amostras. O `RevealFaceUpAttackCommand` entra na
  espera de 12 da pose (como o `0x7F`).
- Os dois comandos passam a ser públicos no Core.
- Jam seq 103 (virada em batalha da carta 1337): −17,5 → +3,5. Jam −134 → −113; chainlink inalterado (+6). Regressão 8/8.

## Fim de turno direto da Battle Phase (32.ª rodada, 13/12/2026)

- Depois da batalha (`0x56`), o lado 0 sempre mostra o banner da Main Phase 2 (`0x54`, 17): 12 de 12 no jam.
  No jam, o lado 1 vai direto ao `0x55` em 2 de 3 casos. No replay, isso é um `0x55` gravado ainda na Battle Phase.
- O runner mandava "battle end" e depois "turn end", e o App mostrava a Main 2 (16,5). Agora manda só "turn end":
  o `EndTurnCommand` do Core já sai da Battle Phase (passa pela Main só com trabalho de fim de batalha).
- Regressão 8/8 (Match). Jam seq 111/302: +15,5 → −1,5. Total −113 → −147: os dois banners compensavam outra falta.

## Parasite Paracide comprado (33.ª rodada, 13/12/2026)

- No original: `0x72` da carta na mão 36, `0x4D` 1, `0x79` 7, sem `0x43`. O `0x72` é 20 em todas as outras 70+
  amostras; 36 só nos dois Parasites comprados.
- `00406B20`: com a carta na mão, o estágio 0 chama `0044EF40(7)` e `0041CF60(lado, 0xE, carta)`, e o estágio 1 espera
  `0041D050`. A carta sai da mão antes do uso.
- `0x4D` → `00571BF0` → `0056B1C0`: grava dois atributos de carta (`00A55D80`/`00A55DC0`). Não mexe no PV. O dano
  não segura a fila.
- **Core:** `OfferDrawnCardEffect` mostra o uso da carta na mão (`ShowCardEffectCommand`, que passa a aceitar a mão).
- **App:** o uso de carta na mão segura 36 e mostra a carta no painel de detalhe; o voo da mão ainda não é desenhado.
  O `DamageCommand` sem registro deixa a fila seguir enquanto o PV conta.
- Jam seq 462: +22 → +4,5. Total −147 → −164: o outro Parasite comprado também perdeu os 54 do dano. Regressão 8/8;
  chainlink inalterado (+6).

## Cabeça do `0x03` antes da virada (34.ª rodada, 13/12/2026)

- O `0x03` dura 1 em todas as amostras (jam 52, chainlink 28). Depois vêm a virada `0x01` (64) e o banner da Draw
  `0x50` (17): 82 no total. O App fazia 81.
- O App começa a virada sozinho, sem esperar o `AdvanceTurnCommand`; um mínimo no comando não mudou nada. Agora a
  virada começa em −1 (`NativeCommandPacing.TurnAdvanceUpdates`); o desenho limita o valor a 0.
- `0x03`: mediana −1,0 → 0,0 nos dois replays. Jam −164 → −112; chainlink +6 → +21. Regressão 8/8.

## Régua em Speedy (35.ª rodada, 14/12/2026)

Desde 14/12/2026 o App roda em Fast (60 atualizações/s) por padrão, e `proton_capture.sh` passa `-speedy` ao original
(`YUGIRE_CLASSIC=1` volta a 30). O comparador conta **atualizações lógicas**: o tempo do original multiplicado pelo valor
de `005EB618` lido no probe, e os quadros do App multiplicados pelo `updatesPerSecond` do perfil. Os dois pares, Classic e
Speedy, ficam na mesma unidade. Agora o comparador aborta se o valor de velocidade faltar ou mudar durante o replay.

Chainlink, mesmo código do App (`a7fafab` + comparador):

| Par | Original | App | App − original | Duração do original |
| --- | ---: | ---: | ---: | ---: |
| Classic × `--classic` | 7839 | 7817 | −22 | 373 s |
| `-speedy` × Fast (padrão) | 8036 | 8137 | +100 | ≈150 s |

- As contagens não são invariantes à velocidade. Em `-speedy`, o original faz +197 atualizações (+2,5%), concentradas em
  `0xCE` (+107), `0x3C` (+82) e `0x61` (+43). O App em Fast faz +320 em relação a `--classic`, com 3–12 a mais por
  intervalo nas reações e banners. Esperas de relógio de parede, como os timers por `GetTickCount` (ver
  [speedy-parser-and-timers](../evidence/speedy-parser-and-timers-findings-2026-11-06.md)), devem explicar parte disso.
  Isso ainda não foi provado.
- A régua da A11 passa a ser **`-speedy` × Fast**. Os totais anteriores (Classic) continuam válidos só para o par
  Classic. Uma lacuna só é atribuída a um opcode se aparecer nos dois pares.
- **Escala exata:** o probe 92 grava agora o contador do laço principal `005F2FB4` (`f`), que avança um por iteração.
  O comparador usa esse contador quando ele existe. No chainlink em `-speedy`, o contador deu 12 168 atualizações e
  tempo × 60 deu 12 166, e o total ficou igual (+102). Então a medida por relógio já era confiável: o original não
  atrasou sob GDB/Proton. A contagem de chamadas do dispatcher (`i`, `005B9470`) não serve como escala: ela pula
  iterações em blocos (10 643 chamadas contra 12 168 iterações), e daria −14% ao original.
- **Origem da diferença:** a reação do Joey (`0x91`, `0xAD`, `0xE6`, `0x7F`, `0xCF` da mão) só termina com o contador
  ≥ `0x100` **e** a fala terminada (`005C0490`). A fala toca em tempo real, então em `-speedy` custa o dobro de
  atualizações. Comparando os dois presets do original comando a comando: `0xAD` +41 nas 3 ocorrências, `0x7F` +59,
  `0xE6` +28/+27/+69, `0x91` +37/+54/+54; os outros opcodes variam no máximo 15 atualizações. O parâmetro de desenho `00416B80` (ms/33) não muda.
- **Correção no App:** `LiveActivationReaction.VoiceFrameCount` convertia a fala a 30 atualizações/s fixos. Agora usa
  a taxa do perfil (Classic continua igual). Ela também alimenta o cut-in de invocação. Depois disso, o crescimento do
  App de `--classic` para Fast bate intervalo a intervalo com o do original (59/59, 56/55, 41/41, 41/41, 202/202).
- **Total depois da correção:** +744 em 108 intervalos. O seq 6 (`0xCF`) dá +403 sozinho: nessa execução `-speedy`, o
  original sorteou (`GetTickCount`) uma reação curta, e na Classic uma longa; o seq 258 inverte. Sem o seq 6 sobram +341,
  com +1 a +8 por intervalo em quase todas as âncoras. O total anterior (+102) só parecia bom porque o −202 do seq 258
  escondia esse resíduo. Falta: tirar do total os sorteios nativos (hoje só os do App são excluídos) e explicar esse +1 a +8.
- **Sorteios e estado da demo:** o probe 92 grava as chamadas do RNG `0055C140` com o chamador. O comparador exclui
  os intervalos em que um seletor de reação (`00402000`–`00404000`) sorteou; no chainlink, foram os mesmos 5 do App. O
  seq 6 não era sorteio: a reação ao baixar carta (`00403700`) usa a janela de turnos `[005EB558, +8)`, e a demo
  anterior ao replay deixava 0 nesse endereço. Agora o probe restaura o valor de boot (−8) no início de cada duelo e
  grava o valor anterior (`k: "w"`).
- **Régua atual:** chainlink +340 em 108 intervalos (8439/8779); jam +472 em 234 (18 970/19 442). Nenhum intervalo do
  jam passa de 20. O resíduo é sistemático e só aparece em Fast: em relação ao par Classic, o App fica +1 a +9 por intervalo
  mais lento que o original (`0x7C` +9, `0xCE` +5,5, `0x61` +3). A hipótese é latência por quadro no App, que custa
  1 atualização a 60/s e meia a 30/s; ainda não foi provada.
- **Resíduo resolvido:** o App fazia uma passada do scheduler por quadro de 60 FPS, ou seja, 2 por atualização em
  Classic e só 1 em Fast. As passagens entre comandos custam 1 ou 2 passadas (162 de cada no chainlink); sob Fast,
  as de 2 passadas custavam uma atualização a mais. `AdvanceDuelFrame` agora faz `round(updates/s ÷ 30)` passadas por quadro
  (2 em Fast; fora do online). Resultado: **chainlink +340 → +25, jam +472 → −17**, medianas por âncora entre −2 e
  +1,5. Sobram `0x34` −36 (×2) e `0x43` +29 no chainlink. Regressão de replays 8/8.
- **Ataque direto:** no original, `0x34` (33) → `0x35`/`0x30` → `0x31` (33, resultado da batalha) → `0x43` (29). O App
  só segurava o `0x31` (`BattleResultHolding`) com defensor, e o ataque direto não preenchia `PlannedDamage`. Agora o
  bloco também roda no ataque direto, e `EnqueueDirectBattleDamage` devolve o dano planejado para a rampa de LP. Chainlink
  seq 248–250: −36/+29/−36 → dentro de ±15; total +65, sem nenhum intervalo acima de 15. Jam inalterado (−17).
- **Ativação da mão como âncora:** os intervalos descartados eram todos `0xCF` com C=1 (ativação face-up da mão), que o
  motor não mapeava. `RevealChainLink` agora grava a observação de posicionamento, e a projeção a mapeia como `0xCF` com
  C=1. O runner compara essa ativação quando ela é comum e vai para uma zona de Magia/Armadilha (sem Field Spell e sem alvo na
  linha). Isso expôs o C19 (Mirror Force sob Royal Decree, perdi-por-cartas 1062). Chainlink: 0 descartados, 133
  limpos, −72; jam: 3 descartados, 264 limpos, −31. Os novos intervalos visíveis acima de 15: chainlink seq 95 (`0x61`, −90,
  revelação `0x75`/`0x20`/`0xF1` com `0xAE`/`0xC6`) e seq 256 (`0xCF`, −34, `0x72`/`0x08`/`0x86`).
- **Embaralhamentos e zonas bloqueadas:** no Cyber Jar, `0xAE` (`0040AFC0`, troca os monstros virados para baixo de um lado) e
  `0xC6` (`00406060`, um objeto de carta por carta da mão) esperam os objetos em `0041D050`: 33 cada. Na Ground
  Collapse, um `0x08` (15) por zona bloqueada. O App agora segura esses comandos (`NativeCommandPacing.FieldShuffleUpdates`/
  `HandShuffleUpdates` e uma pausa por zona no `BlockZonesCommand`), mas ainda não desenha os objetos.
  Chainlink seq 95: −90 → dentro de ±15; seq 256: −34 → dentro de ±15. Total +56, sem nenhum intervalo acima de 15; jam −31.
- Medianas por âncora em Speedy: `0x34` −35, `0x7C` +8, `0x61` +4; as demais ficam entre +1 e +3.

## Limites do método (o que NÃO está provado)

- Só 143 dos 677 comandos do original têm contraparte mapeada; o resto do tempo está no intervalo, não numa medida.
- O original grava a ordem da fila com compras multi-carta expandidas e, a partir do registro ≈266 do chainlink, uma
  ordem que não coincide registro a registro com a do `.ydr`; por isso o pareamento é por palavras, não por índice.
- Um replay, uma execução do original; Wine/Xvfb com renderização por software lá e llvmpipe no App.

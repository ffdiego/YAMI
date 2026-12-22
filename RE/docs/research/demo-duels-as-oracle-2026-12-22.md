# Os duelos da demonstração como oráculo

O `joey_pc.exe` (SHA-256 `db8fe7b7…`) deixado parado no menu começa duelos sozinho (modo de cena 7). **A IA dele joga os dois
lados**, com decks e sementes sorteados. Cada duelo passa pelo mesmo gravador dos replays, então vira um `.ydr` completo: serve
para medir a nossa CPU em decisões que ninguém usou para ajustar, e para conferir as regras do motor.

## Como gerar

```sh
RE/scripts/proton_capture.sh RE/scripts/regression/96-wine-demo-replays.gdb 2400   # 40 minutos, sem janela e sem cliques
python3 RE/scripts/demo_replays.py scratch/proton-capture.XXXXXX/probe.jsonl scratch/demo-set
dotnet run --project src/Joey.Lab -c Release -- ydr-decisions --both --dat ../passion/data.dat scratch/demo-set/*.ydr
dotnet run --project src/Joey.Lab -c Release -- ydr-replay scratch/demo-set/demo-SEMENTE.ydr --dat ../passion/data.dat
```

- O probe lê o cabeçalho e os dois decks em `005BFEB0` (`005F3284`..`005F3290`, `00A54E60`, `00A54F42`) e cada registro em
  `00449D50`. Troca o 60 de `-speedy` em `005EB618` por 600. Sai cerca de um duelo por minuto; duas sessões cabem na máquina com
  `YUGIRE_DISPLAY` diferentes.
- O formato é o que `0044AD50` lê ([29](../29-replay-ydr.md)); os 8 bytes do save ficam em zero.
- `--both` compara os dois lados. Um duelo cortado termina no último turno completo.
- Os arquivos ficam em `scratch/` e não são versionados.

Registros novos lidos pelo executor de replays: `0xE0` (escolha, resultado, zona) é a moeda, com acerto quando os dois são iguais
(`005835F0`); `0xE2`/`0xE3` (face, zona) são os dados.

## Medidas

Sempre em duelos que não tinham influenciado nada até ali:

| Duelos novos | Decisões iguais |
| --- | --- |
| os 3 primeiros | 298 de 303 (98,3%) |
| os 26 primeiros, já com parte das correções abaixo | 1590 de 1618 (98,3%) |
| os 19 seguintes | 856 de 876 (97,7%) |
| 27 gravados depois de tudo isso corrigido | 2017 de 2037 (99,0%) |
| 45 gravados depois da rodada seguinte | 4124 de 4141 (99,6%), 39 deles até o fim |
| 48 gravados depois de corrigir esses | 4401 de 4407 (99,86%), 41 deles até o fim; com as escolhas dentro dos efeitos, 4512 de 4559 (98,97%) |
| 43 gravados depois disso, com escolhas, sim ou não e posições | 4166 de 4168 (99,95%), 42 deles até o fim |
| 41 gravados em seguida, sem nenhum ajuste vindo dos 43 | 4080 de 4087 (99,83%), 40 deles até o fim |
| 49 gravados depois de corrigir esses | 4600 de 4602 (99,96%), 48 deles até o fim |
| 52 gravados em seguida, medidos depois de corrigir o que os 49 mostraram | 4864 de 4870 (99,88%), 51 deles até o fim |
| 51 gravados e medidos em seguida | 4678 de 4688 (99,79%), 48 deles até o fim |
| 53 gravados e medidos em seguida | 4717 de 4720 (99,94%), 52 deles até o fim |

As seis últimas linhas, juntas, são a medida da CPU: **27105 de 27135 (99,89%)** em 289 duelos, cada leva medida antes de qualquer ajuste a ela. Os 27 anteriores mostraram ainda o
custo de ataque da Panther Warrior; com ele, dão 2024 de 2037, e os 45 primeiros, 3655 de 3673 (34 até o fim). Os oito replays antigos
ficam em 1035 de 1036.

Depois da rodada seguinte de correções, os 72 duelos vão até o fim com todas as decisões iguais: 4497 nos 45 primeiros e 2499 nos 27.
Não vale como medida, porque foram eles que mostraram o que corrigir. O mesmo aconteceu depois com os 45 seguintes (4571 de 4571) e
com os 48 seguintes (4653 de 4653). Nos 43 últimos não havia o que corrigir no Joey nem no motor: as duas diferenças eram do leitor de
replays (1797957928, 74–87: a carta invocada age logo depois da resposta à invocação dela). Os 41 seguintes mostraram duas regras: Card
of Safe Return e The Last Warrior from Another Planet, abaixo. Os 49 seguintes mostraram outras duas (ataque cancelado e
Blast Sphere em corrente), os 52 seguintes, as duas da Morphing Jar #2, os 51 seguintes,
cinco, e os 53 últimos, duas. Com todas, os 454 duelos gravados vão até o fim, com 44599 de 44601.

## Regras do motor corrigidas

| Regra | Evidência |
| --- | --- |
| A pergunta "ativar uma carta?" só abre para as cartas feitas para o evento; uma Armadilha sem evento próprio espera a compra do oponente, um ataque ou o fim do turno. Aberta por outra carta, vale qualquer uma. No fim da Battle Phase, só Ultimate Offering | `005976F0`, chamada por `00597A00` |
| O jogador atacado pode usar uma Magia Rápida baixada; antes só o atacante era perguntado | duelo 1797924499, registro 90 |
| Carta de Equipamento abre corrente | 1797925032, 152–167 |
| Um FLIP sem alvo possível não ativa (12 cartas) | `0059DD90` e a função de candidatos de cada carta; 1797924400, 174 |
| Dark-Eyes Illusionist só aponta monstros do oponente | `00579C40` |
| Rocket Warrior não sofre nada quando ataca, sofre no turno do oponente, e o corte de ATK vem depois da batalha | 1797924616, 32–41; 1797924445, 107–115 |
| Blast Sphere e Kiseitai são reveladas antes do efeito | 1797923792, 149; 1797924037, 157 |
| Backup Soldier embaralha a mão uma vez, depois das três cartas | 1797923938, 245–256 |
| A CPU é perguntada também na compra e no fim do **próprio** turno, e com qualquer carta; o jogador, só no turno do oponente | `005976F0`, casos 1 e 3; 1797924740, 219 |
| Um efeito que devolve várias cartas segue a mesa (jogador da vez, depois a zona), não a ordem da escolha, e embaralha cada mão uma vez, a do jogador da vez primeiro | 1797924499, 228; 1797925103, 135–140 |
| Um monstro equipado devolvido junto com outro volta; antes ficava em campo | 1797925694, 440 |
| Backup Soldier recolhe da última escolha para a primeira | 1797924740, 223–237 |
| Nobleman of Crossout e of Extermination embaralham primeiro o Deck do jogador da vez | 1797925554, 331; 1797925828, 248 |
| Morphing Jar #2 conta todo monstro devolvido e revelado, de qualquer nível, e começa pelo jogador da vez | `0058C490` |
| Magic-Arm Shield exige um monstro do dono, e o monstro tomado volta no fim da Battle Phase | `00569D50`; 1797925227, 51–69 |
| Premature Burial em Gearfried é destruída, e ele com ela | 1797925554, 101–112 |
| Zombyra perde ATK também quando destrói uma carta que era do próprio dono | 1797925694, 120 |
| Um ataque direto que perde o caminho (Call Of The Haunted) pode ser declarado de novo, sem pagar outra vez o Tributo | 1797925227, 251–268; 1797929090, 70–92 |
| O efeito de um monstro tributado (Sangan, Witch) é o primeiro elo; a resposta à invocação resolve antes, por inteiro | 1797925572, 546–566 |
| O efeito do monstro dado à Panther Warrior termina antes da batalha | 1797930429, 96–108 |
| Call Of The Haunted só vai embora quando o monstro é **destruído**; se ele é tributado, ela fica | 1797924445, 236–446 |
| Cada ataque pergunta duas vezes: na declaração (evento `0x12`, antes do `0x35`) e no passo de batalha (evento `0x13`, depois de revelar o monstro virado). A segunda só abre para as cartas da lista de `005683F0`: Kunai with Chain, Metalmorph, Reverse Trap, Reinforcements, Castle Walls, Rush Recklessly, The Reliable Guardian, Snake Fang, Aqua Chorus, os dois Dice, Shadow Spell, Limiter Removal, Mask of Weakness e Deal of Phantom | 1797930428, 195–205; `005976F0`, `00597B50` |
| Mask of Dispel tira 500 na Standby Phase de quem a controla | 1797929871, turnos 14 a 22 |
| Carta Contínua, de Campo ou de Equipamento destruída enquanto espera na corrente não faz nada | 1797947798, 146–160 |
| Lightforce Sword pode ser usada sempre que o oponente tem carta na mão, não só depois da compra dele | `00581000`; 1797947033, 603–613 |
| Supply embaralha a mão uma vez, depois da segunda carta | 1797947563, 568–572 |
| Um monstro tomado que volta para a mão vai para a do dono, e é essa que é embaralhada | 1797952150, 987–1014 |
| Goblin Attack Force só vira para defesa se o ataque chegou ao passo de batalha (`0x94`, depois do `0x35`); Magic Cylinder antes disso o deixa em ataque | 1797952948, 52–111 |
| O embaralhar do campo (`0xAE`) sorteia as zonas: o primeiro monstro vai para a primeira zona sorteada | 1797952789, 343–412 |
| Graverobber cobra os 2000 também de uma carta que fica em campo; não cobra se ela é negada e destruída | 1797952450, 216–227; 1797925694, 353–370 |
| Mask of Dispel aceita qualquer carta visível que não seja Armadilha, até um monstro usado como equipamento | `0057C060`; 1797952121, 339 |
| A Standby Phase percorre 27 funções numa ordem fixa, uma por carta (`005DD038`), e só depois cobra os custos de manutenção (`005A8040`) | `005A8090`; 1797952121, 361–369 |
| Card of Safe Return responde a um monstro que volta do Cemitério de quem a controla, vá ele para onde for; um do Cemitério do oponente não conta | `005ABA3E`; 1797961569, 184–196 |
| Beast of Gilfer é mostrada, mas não equipa ninguém quando uma invocação, um dano ou outro descarte veio depois da chegada dela ao Cemitério, como ao ser tributada | `005965E0`; 1797924843, 405; 1797948972, 607; Delinquent Duo com ela em primeiro (1797971802, 209) e por último (1797948335) |
| Um ataque direto cancelado só pode ser declarado de novo se for o próximo ataque; se outro monstro ataca antes, ele está gasto | 1797963271, 429–455 |
| O efeito da Blast Sphere e da Kiseitai atacadas viradas para baixo é o primeiro elo de uma corrente, ainda no passo de batalha, com todas as cartas dele | 1797965240, 198–211; 1797972248, 121–136 |
| O bônus de um Equipamento só entra quando ele resolve (`0xB2`), não enquanto a corrente está aberta; destruído nela, nunca chega | 1797925032, 152–167 (sem `0xB2`), contra as que resolvem |
| Morphing Jar #2 atacada só fica em campo se a batalha a destrói; viva, volta ao Deck e conta como os outros monstros | `0058C4C5`; 1797966459, 223–272 |
| Só o último evento (ou grupo de eventos, `00579810`/`00579890`) espera uma janela: um evento novo toma o lugar do anterior. Invocações do FLIP de um monstro que a batalha destrói não abrem pergunta | `00598590`; 1797967414, 380–433 |
| Forced Requisition é oferecida depois de um descarte feito por um efeito (`0x8E` com o último argumento 1), uma vez, quando a carta que o fez já saiu; ela não cobra esse descarte. Um descarte pago como custo não abre nada | `005759A0`, evento `0x1E`; 1797969654, 25–39; 1797952789, 518–527 |
| A Magia de Campo do oponente só é destruída (`0x79`) quando a nova resolve; se a nova é destruída na corrente, fica | 1797969427, 467–498 |
| Dois monstros tributados na mesma invocação formam uma corrente, e o último resolve primeiro | 1797970077, 484–507 |
| Uma carta feita para a invocação entra na corrente de um efeito contínuo que ouviu a mesma invocação, e a pergunta não se repete. Na compra, não: a pergunta vem depois do efeito | 1797971144, 240–259; perdi-por-cartas, 161–169 |
| Jowgen só ativa com um monstro Invocado por Invocação-Especial em campo | `0059DD90` |

A observação de 29/11 dizia que o prompt aparece "em vários eventos" no turno do oponente. É compatível: a compra, o ataque e o
fim do turno abrem para qualquer Armadilha.

Da CPU, nas duas últimas levas: ela vira todos os atacantes antes do próximo efeito (1797967786, 476–499); encadeia sobre o efeito de um monstro dela (não sobre uma Magia ou Armadilha dela), e usa só a Fusion Gate dela.
Nos 298 primeiros duelos, as nove reutilizações são da própria carta, e em 1797964852, 175, ela ignora a do oponente com uma fusão possível.

O motor recebe quem é CPU por `Duel.UseCpuPlayer`; só muda quando ela é perguntada.

## Em aberto

- 1797961618, 216: o Joey tributa Morphing Jar #2 para invocar Jinzo; o nosso invoca Dunames Dark Witch, que não custa nada, como
  manda `005B72A0`. A Dunames está na mão pelo nosso embaralhar, e o replay nunca a mostra. Sem explicação ainda.
- 1797969132, 139: depois de responder ao ataque com Magic-Arm Shield, o Joey não usa Aqua Chorus no passo de batalha, embora `005B22A0`
  diga que quer. Nos 401 duelos de então, nenhuma das 169 respostas no passo de batalha vem depois de uma resposta à declaração do mesmo ataque;
  pode ser que a segunda pergunta não abra nesse caso, mas não achei onde o executável decide isso.

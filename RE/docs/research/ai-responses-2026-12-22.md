# As respostas do Joey: quando ele usa uma carta no turno do oponente

Leitura estática de `joey_pc.exe` (SHA-256 `db8fe7b7…`, endereços virtuais), 22/12/2026. Continua
[ai-turn-order](ai-turn-order-2026-12-22.md). Conferida contra as respostas gravadas nos oito replays com `ydr-decisions`
([I03](../../../docs/plans/AI.md#i03)). Código: `YAMI.AI/Native/NativeCpuResponses.cs`.

## Duas listas

| Função | Tabela | Quando |
| --- | --- | --- |
| `005B3B50` | `005DD0A8`..`005DD308`, 76 entradas | um evento ou um ataque |
| `005B3B90` | `005DD308`..`005DD3C8`, 24 entradas, e depois as 76 | uma carta acabou de ser ativada |

`005B3620` testa cada entrada e a **primeira** que passa é usada. Antes de perguntar se ele quer:

- **carta anulada fica guardada** (`00598C40`): nada de Armadilha com Royal Decree em campo, nem de Magia com Imperial Order;
- não usa uma carta de que **já tem uma cópia na corrente** (`005B3655`, vetor `00A55B40`, contagem `00A55C80`);
- não encadeia na própria Magia ou Armadilha, exceto Fairy Box (`005B3B90`); no próprio monstro, sim.

## Ataque do oponente (`005B2640`)

*Vence*: ATK do atacante ≥ valor do alvo (ATK, ou DEF se em defesa). *Letal*: ATK ≥ LP do Joey. *Direto*: sem alvo.

| Carta | Regra |
| --- | --- |
| Widespread Ruin, Magic-Arm Shield | sempre |
| Negate Attack | ATK ≥ 1500, ou vence, ou direto letal |
| Magic Cylinder | o mesmo, ou ATK ≥ LP do oponente |
| Waboku, Mirror Force, Mirror Wall, Fairy Box | direto, ou vence, ou o Joey está pressionado |
| Call Of The Haunted, Scapegoat (`1245`, `1902`) | direto e sem monstros |
| Gravity Bind | atacante de nível 4 ou mais |
| Kunai with Chain | vence, e ele tem monstro visível |
| Magical Hats | alvo FLIP ainda virado; ou vence e o alvo vale 1800 ou mais |
| Spellbinding Circle, Enchanted Javelin | direto: só letal; senão, só o atacante mais forte |
| Shift | vence, e há outro atacante dele que supera o ATK |
| Dark Spirit of the Silent | vence, e o oponente tem monstro mais fraco que o alvo |

**Mudança de ATK/DEF** (`005B2E60`: Reinforcements, Rush Recklessly, Castle Walls, Reliable Guardian, Graceful Dice, Skull Dice,
Mask of Weakness, Snake Fang, Deal of Phantom): só se o monstro perderia e, com o ganho, deixa de perder. Os dados contam como 400.
Deal of Phantom conta o número de monstros no Cemitério, sem multiplicar por 100 (parece defeito do original, mantido).

## Eventos

| Carta | Função | Regra |
| --- | --- | --- |
| Torrential Tribute | `005B2450` | a invocação foi do oponente e o Joey está atrás |
| Mystical Space Typhoon, Dust Tornado | `005B1F10` | fim do turno, numa carta do oponente sem a marca `0x400` (`005686E0`, `005740E0`): Armadilha ou Magia Rápida **acabada de baixar**, ou uma que veio virada para cima, em qualquer turno |
| Michizure | `005B1D30` | o oponente tem monstro |
| Time Machine | `005B1C30` | perdeu monstro de nível acima de 4, Sangan ou Witch of the Black Forest |
| Sebek's Blessing | `005B1E00` | LP ≤ 1000, dano ≥ 1500 ou Fire Princess visível |
| Chain Destruction | `005B2310` | ATK ≤ 2000 e há outra cópia no Deck do oponente (**ele olha o Deck**) |
| Jar of Greed, Time Seal | `005B2620` | no próprio turno (a CPU é perguntada no fim dele, `005976F0`) |
| Mask of Restrict | `005B1B50` | no turno do oponente |
| Earthshaker | `005B1D60` | o oponente mostra mais de um atributo |
| The Regulation of Tribe | `005B1E50` | compra da Draw Phase do oponente, há atacante visível e ele não está à frente |
| Blind Destruction | `005B1EB0` | o oponente tem mais monstros |
| Ring of Destruction | `005B1F70` | o dano mata o oponente sem matar o Joey; ou ≥ 1500 e deixa o oponente com menos LP |
| Just Desserts | `005B2090` | dois ou mais monstros, ou 500 por monstro mata |
| Gift of The Mystical Elf | `005B2110` | mais de dois monstros ao todo |
| Ceasefire | `005B2160` | 500 por monstro de efeito mata; ou há monstro virado do oponente e nenhum FLIP virado dele |
| Two-Pronged Attack | `005B24C0` | o oponente mostra ATK maior que o melhor dele |
| Skull Lair | `005B2580` | há monstro visível cujo nível cabe nos monstros do Cemitério |
| Collected Power | `005B1BB0` | o oponente mostra Carta de Equipamento |
| Graverobber's Retribution | `005B1EF0` | o oponente tem monstro banido |
| Aqua Chorus | `005B22A0` | um monstro dele tem o nome de outro visível, **de qualquer lado** |
| Gust, Driving Snow | `005B4860` | o oponente tem Magia/Armadilha para destruir |
| Sanga, Kazejin, Suijin | `005B1B70` | o ataque a vence, ou o valor dela alcança os LP do oponente (`57E490` copia os dois números do evento `0x0D`) |

As outras 22 entradas dizem sempre sim (`00581040`), como Appropriate, Forced Requisition e Solemn Wishes.

## Correntes

| Carta | Função | Regra |
| --- | --- | --- |
| Mystical Space Typhoon, Dust Tornado | `005B3210` | na Magia ou Armadilha Contínua, de Campo ou de Equipamento do oponente |
| Graverobber | `005B3250` | no Magician of Faith do oponente |
| Magic Jammer e semelhantes; Imperial Order; Royal Decree | `005B32A0`, `005B3400`, `005B3440` | no que vale negar: ganho de LP não; dano direto só com LP ≤ 1000; remoção, salvo se mira Black Pendant ou Magic Jammer |
| Dados, Jar of Greed, Time Seal e os de ATK/DEF | `005B3480` | a carta seria destruída de qualquer jeito |

## Regras do jogo corrigidas

- **Forced Requisition** só vira em resposta a um descarte do dono (`005818C0`, evento `0x1E`); a nossa podia ser ativada a
  qualquer hora. A janela mostra dlg `0xC9`/`0xCA`, "You have discarded." / "Your opponent has discarded." (`00597B50`).
- **Michizure** não responde a um Tributo (`00582270`; jam, registro 1318).

## Não verificado

- **Uma diferença continua:** chainlink, registro 107. O oponente compra por Card of Safe Return no meio de um ataque do Joey e ele
  não usa Appropriate; em 246, com a compra de um FLIP na Main Phase, usa. `005818C0` e a lista não explicam; a causa pode ser o
  momento em que o original faz a pergunta.
- Monstros que respondem da mão (Kuriboh) não estão nestas listas; usam a dica da própria carta.
- Os oito replays têm só 18 respostas dadas. A maioria das regras acima foi lida, mas nenhum replay as exercita.

## Os dois momentos de um ataque (22/12/2026)

`005B2640` (Mirror Force, Magic Cylinder, Call Of The Haunted e as outras feitas para o ataque) só responde ao evento `0x12`, a
declaração. `005B2E60` (Dice, Mask of Weakness, Reinforcements e as outras que mudam a batalha) só responde ao `0x13`, depois do `0x35` e
de revelar o monstro atacado. O alvo delas é o monstro dele nesta batalha, se estiver na posição que a mudança favorece (`005B3FA0`).
O perigo de perder no próximo turno (`005B3D30`) soma `005ADDC0` nas cinco zonas do oponente, e uma zona vazia vale 1000.

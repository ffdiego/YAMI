# O turno do Joey: ordem, listas de cartas e Sets

Leitura estática de `joey_pc.exe` (SHA-256 `db8fe7b7…`, endereços virtuais), 22/12/2026. Completa as etapas 0, 1 e 7, que
[ai-decision-engine.md](ai-decision-engine.md) deixou em aberto. Conferida contra as decisões gravadas nos oito replays com
`ydr-decisions` ([I03](../../../docs/plans/AI.md#i03)).

## Etapas (`005B7B50`)

| Etapa | Função | O que faz |
| ---: | --- | --- |
| 0 | `005B6E10` | aviso da Main Phase 1 |
| 1 | `005B62F0` | percorre a primeira lista de cartas (`005DD3C8`..`005DD4C0`) |
| 2 | `005B72A0` | invocação normal; efeitos de monstro (`005B6690`); segunda lista (`005B6630`, `005DD4C0`..`005DD850`), recomeçando a cada carta usada; invocação por prioridade |
| 3 | `005B76C0` | efeitos de monstro e posições (`005B77F0`, modo 0) |
| 4 | `005B7A50` | batalha |
| 5 | `005B75A0` | invocação, se ainda não houve |
| 6 | `005B7960` | efeitos de monstro e posições (modo 1) |
| 7 | `005B69D0` | última lista (`005DD8D0`..`005DD980`) e os Sets |

## Listas

Cada entrada tem o ID do recurso e a função que diz se ele **quer** usar a carta; `00581040` diz sempre sim. `005B5E00` tenta
primeiro a carta já na mesa, depois a da mão. Extração: `RE/scripts/extract_cpu_activation_lists.py`.

**Carta fora das três listas do turno nunca é ativada por iniciativa dele.** Graceful Dice, Skull Lair e Forced Requisition só
estão nas [listas de resposta](ai-responses-2026-12-22.md) (`005B3B50`, `005B3B90`).

## Quando ele quer

| Carta | Função | Regra |
| --- | --- | --- |
| Change of Heart, Soul Exchange | `005B5120` | o oponente tem monstro, a invocação normal está livre e há na mão um monstro de nível 5 ou 6, ou de 7 ou mais se ele já tiver um monstro: rouba **para tributar** |
| Mystical Space Typhoon | `005B49A0` | o oponente tem Magia/Armadilha **virada para cima** |
| Harpie's Feather Duster | `005B4970` | o oponente tem duas ou mais |
| Heavy Storm | `005B4AE0` | o oponente tem mais que ele |
| Giant Trunade | `005B49D0` | tem Premature Burial na mesa; ou o oponente está sem monstros, mas com Magia/Armadilha, e ele tem monstro; ou um terceiro caso com Call Of The Haunted (não portado) |
| Soul Release | `005B4B50` | contador `+6A` do oponente ≥ 5, lido como o tamanho do Cemitério (inferido) |
| Tremendous Fire | `005B4910` | LP do oponente < os dele + 500 |

As que só contam o que está na mesa (`NativeCpuBoardWishes`):

| Carta | Função | Regra |
| --- | --- | --- |
| Card of Safe Return e outras contínuas | `005B4890` | nenhuma outra cópia no campo dele, nem baixada |
| Windstorm of Etaqua | `005B4B90` | há monstro visível que, virado, passaria de acima para abaixo do maior ATK dele |
| Toon World | `005B4C90` | sem outra cópia e com um Toon na mão |
| Mesmeric Control | `005B4D40` | há atacante mais fraco que o melhor dele |
| The Dark Door | `005B4DF0` | sem outra cópia; o oponente tem monstro em ataque |
| Ground Collapse | `005B4E30` | o oponente tem duas zonas livres |
| Burning Land | `005B4E60` | LP do oponente ≤ 500, ou os dele > 1500 |
| Infinite Cards | `005B4EC0` | sem outra cópia; mais de cinco cartas na mão |
| Swords of Revealing Light, Nightmare's Steelcage | `005B4F10` | nenhuma das duas no campo dele, e está atrás (`005AFE90` < 0) |
| Insect Barrier | `005B4F70` | sem outra cópia; há Inseto **visível**, pelo tipo atual |
| Final Destiny | `005B5100` | está atrás |
| Share the Pain | `005B5230` | tem mais monstros que o oponente |
| Mystic Box | `005B5270` | tem dois monstros |
| Mr. Volcano | `005B5290` | há monstro visível com ATK ≥ 1800 |
| Block Attack | `005B5720` | há atacante que ele não vence, mas venceria em defesa |
| Shield & Sword | `005B5830` | o ATK dele não supera o que o oponente mostra, mas a DEF sim |
| Megamorph | `005B5950` | tem menos LP e um monstro com ATK ≥ 1500 |
| Metalmorph | `005B5A00` | tem Red-Eyes B. Dragon visível |
| Karate Man | `005B5C60` | pode atacar, e há monstro com 1000 a 1999 no valor que conta |
| Cyber-Stein | `005B5DA0` | há batalha, e o oponente está sem monstros ou ele está atrás |

As restantes, lidas depois (a dica está em `NativeCpuBoardWishes` ou na classe da carta):

| Carta | Função | Regra |
| --- | --- | --- |
| cartas que curam (338 a 341, 1006, 1315) | `005B48D0` → `005AEF10` | Fire Princess (1434) visível no campo dele, ou nenhuma na mão e no Cemitério: ele guarda a cura para ela |
| De-Spell, Remove Trap, Bait Doll, os dois Noblemen, Tribute to The Doomed, Offerings to the Doomed, Mask of Dispel | `005B4860` | há alvo do lado do oponente |
| Eliminações por Tipo, Eternal Rest, Jowgen | `005B5B80` | nenhum monstro **dele** seria atingido |
| The Shallow Grave | `005B5490` | o monstro que ele traria tem ATK > 1700 e DEF que aguenta o que o oponente mostra e traria de volta, ou tem efeito |
| Black Illusion Ritual | `00581EB0` | o oponente tem monstro visível |
| Ring of Magnetism, Fairy Meteor Crush, Cyclon Laser | `005B5AB0` | sem outra cópia no campo dele, e a regra dos equipamentos |
| Cannon Soldier | `005B5AF0` | LP do oponente ≤ 500 por monstro dele, ou há um que não custa perder (`005AE9C0`) |
| Crimson Sentry, The Forgiving Maiden | `005B5BF0` | tem dois monstros, e o que voltaria tem efeito |
| Valkyrion the Magna Warrior | `005B5D60` | ainda pode atacar, e o oponente está sem monstros |
| Limiter Removal | `005B4B30` | duas Machines visíveis dele |
| Last Will, Return of the Doomed | `005B4FE0`, `005B4FB0` | sempre que as regras deixam |

**Efeitos dos próprios monstros** (`005B6690`, `005DD858`): só os desta lista, nesta ordem, e não os outros (Catapult Turtle, Bazoo):
Relinquished, Thousand-Eyes Restrict, Barrel Dragon, Red-Eyes B. Dragon, Zoa e Goddess of Whim sempre; Cannon Soldier, Time Wizard,
Jowgen, Amazon Archer, Crimson Sentry, The Forgiving Maiden, Karate Man, Valkyrion e Cyber-Stein pela função de cada um.

**Limiter Removal** (`005B6660`) sai na hora de entrar na Battle Phase, com um ataque planejado. **Thunder Dragon** (`005B6360`) é
descartado depois da primeira lista e antes da Invocação Normal, enquanto o Deck dele tiver outro; depois a lista recomeça.

**Card Destruction e Exchange** (`005B58B0`, `005B5920`) olham a **mão do oponente** (`005B0420`: cartas limitadas e 25 cartas fortes, de
Change of Heart a Sangan). Card Destruction exige ainda duas cartas lá, ou vale também com Magic Thorn dele em campo. Portado por decisão do
mantenedor (22/12/2026).

**Ele não volta atrás.** A primeira lista vale só na etapa 1: Giant Trunade não sai mais depois da invocação. Depois de acertar as
posições na etapa 6, só restam a última lista e os Sets. O controlador guarda as duas coisas.

**No primeiro turno do duelo a etapa 2 é pulada** (`005B72BB` sai se `00A577F8` é zero): nada da segunda lista, como Pot of Greed ou
Fusion Gate; a invocação vem na etapa 5.

**Equipamentos** (`005B5A20` → `005B0150`): no próprio monstro visível de maior ATK, a partir de 1300, que **possa atacar**; nunca em
Gearfried. **Call Of The Haunted** (`005B55A0`): se o monstro de maior ATK do Cemitério passa de 1700 e ao menos iguala o que o oponente
mostra, ou se tem efeito que não seja FLIP.

## Sets (`005B6BEC`)

Na ordem da mão, uma carta por vez: Armadilha ou Magia Rápida (ou qualquer Magia com Anti-Spell Fragrance em campo, não
portado), se houver **mais de uma** zona livre e nenhuma cópia dela já na mesa. Black Pendant sempre; Sebek's Blessing nunca.
Isso acontece **depois** da batalha.

## Não verificado

- Batalha, invocação e posições estão em [ai-battle-and-summon-2026-12-22.md](ai-battle-and-summon-2026-12-22.md).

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
estão nas listas de resposta (`005B3B50`, `005B3B90`).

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

As demais funções ainda não foram lidas; `CpuDuelController.WantsFixedSpell` as substitui.

## Sets (`005B6BEC`)

Na ordem da mão, uma carta por vez: Armadilha ou Magia Rápida (ou qualquer Magia com Anti-Spell Fragrance em campo, não
portado), se houver **mais de uma** zona livre e nenhuma cópia dela já na mesa. Black Pendant sempre; Sebek's Blessing nunca.
Isso acontece **depois** da batalha.

## Não verificado

- A escolha do atacante e do alvo, a postura (`005AE270`) e as posições (`005B77F0`).
- `005AFE90`, usado por Cold Wave, Dark Hole e Raigeki.

# Como o Joey planeja a batalha, invoca e escolhe posições

Leitura estática de `joey_pc.exe` (SHA-256 `db8fe7b7…`, endereços virtuais), 22/12/2026. Junta a pesquisa de
[ai-decision-engine.md](ai-decision-engine.md) às funções que faltavam (`005ADEC0`, `005B77F0`, `005B6690`, `005B76C0`,
`005B6E40`) e diz o que foi portado. Conferida contra as decisões gravadas nos oito replays
([I03](../../../docs/plans/AI.md#i03)): **686 de 686 iguais**.

Código: `NativeCpuField` (batalha), `NativeCpuSummons` (invocação, tributos, posição), `NativeCpuWishes` (cartas).

## Uma simulação decide quase tudo

Antes de agir, ele simula a Battle Phase numa cópia do campo (`005B08B0`):

1. Seus monstros que ainda podem mudar de posição ficam em ataque, menos os virados para baixo com efeito FLIP (`005B09C0`).
2. Repete: o atacante **mais fraco** com um alvo que valha a pena ataca (`005B0B90`); quem perde sai da cópia.
3. A soma dos resultados é o valor do turno.

O alvo é o de maior resultado (`005B0D90`). Num empate, um monstro virado para baixo substitui o anterior, e um virado para
cima só com mais DEF. Monstro oculto conta como 1000/1000 até o nível 4 e 1900/1900 acima (`005ADDC0`);
no desempate por DEF vale a impressa, sem bônus nem perda (1797972196, 148).

**Ele se protege** (`005B05A0`): um monstro que ainda poderia ir para defesa não ataca enquanto outro monstro do oponente tiver
1000 de ATK a mais que ele. Goblin Attack Force só ataca alvo visível com ATK ≥ 1900 ou DEF ≥ 2000. Jirai Gumo não ataca com
mais de 4000 LP, salvo ataque direto que vença. Insect Queen e Panther Warrior precisam de um monstro próprio mais fraco para
tributar.

## Etapas 1 a 6

| Etapa | Regra |
| --- | --- |
| 1 | depois da primeira lista de cartas, a invocação especial da mão: Soul of Purity and Light, Dark Necrofear, Valkyrion e outras (`005B6452`). É vista **uma vez, antes da invocação normal**; o que o tributo desta tornar possível fica para o próximo turno. |
| 2, invocação | a carta da mão que mais aumenta o valor do turno; no empate, a que destrói mais (`005B1360`). ATK ≥ 900, e ela mesma precisa atacar. Sem monstro para tributar de graça e com o valor atual diferente de zero, tenta primeiro sem tributo. |
| 2, **só se o valor do turno for zero** | efeitos de monstro, segunda lista de magias e, por fim, a invocação "por força", se for em ataque |
| 3 | efeitos; vira para ataque **quem atacou na simulação** |
| 4 | entra na batalha se houver ataque |
| 5 | a invocação "por força", agora também em defesa |
| 6 | efeitos; posição de cada monstro (`005ADEC0`) |

**Por força** (`005B16C0`): primeiro um monstro FLIP com uso agora; depois o de maior ATK ou DEF, se superar o ATK do campo dele
e alcançar o do oponente; senão o primeiro da mão até o nível 4. Aqui ele lê o ATK **impresso de monstros ocultos** do
oponente. É a única regra lida que faz isso, e foi reproduzida.

**Nunca ou quase nunca invoca** (`005AE3E0`): partes do Exodia, Relinquished e Kuriboh; Sangan e Witch of the Black Forest
quando pode perder no próximo turno; monstros FLIP sem uso; os que atacam direto (Leghul e outros) sem Gravity Bind em campo.

**Tributos** (`005AE9C0`, `005AED60`): primeiro os que não custam nada (o de Soul Exchange, o tomado com Change of Heart, Sangan,
Witch, um monstro preso por Spellbinding Circle e afins); depois o menor `2×ATK + DEF`, se a carta tiver mais ATK que ele. Um FLIP
oculto útil é virado antes do tributo (`005B6E40`).

**Posição** (`005AE0A0`), com `a` = ATK, `d` = DEF e `t` = maior ATK do oponente que pode atacar:

- oponente sem monstros e ATK do campo suficiente para vencer: ataque;
- `a` = 0: defesa; Fairy Box própria: ataque; `t − a` ≥ 1000: defesa;
- `a < d`: ataque se `t ≤ a` e `a ≥ 1700`; defesa se `d > 1500` e nada dele tem mais que `d`; ataque se `t ≤ a` e há monstro visível;
- `a ≥ d`: ataque se `t ≤ a`, ou se `t − a ≤ 300` e ele tem mais de 300 LP;
- fora disso, defesa se `t > a + 300`; senão, sem preferência (na invocação, ataque; no campo, deixa como está).

Monstros FLIP, Ancient Lamp, Blast Sphere, Kiseitai e Nuvia são sempre baixados (`005AE220`). Para virá-los pelo efeito há uma
lista própria em `005B6690`; **Skelengel, Magician of Faith e Mask of Darkness não estão nela** e esperam ser atacados.

## Outras cartas lidas

`005AFE90` compara as forças: 2 se o maior ATK dele supera tudo que o oponente mostra, 0 se aguenta, −2 se está atrás.

| Carta | Função | Regra |
| --- | --- | --- |
| Dark Hole | `005B5060` | pode perder no próximo turno, ou está atrás |
| Raigeki | `005B50A0` | o mesmo, ou o oponente tem três monstros |
| Cold Wave | `005B48F0` | está à frente |
| Time Wizard | `005B5B60` | não está à frente |
| Amazon Archer | `005B5BA0` | LP do oponente ≤ 1200, ou três monstros próprios |
| Campos e Fusion Gate | `005B5010` | não tem Campo próprio |
| Monster Reborn | `005B5300` | o monstro escolhido tem ATK > 1700 e supera o que o oponente mostra, ou tem efeito que não é FLIP; não rouba os que servem ao dono (Sangan, Mystic Tomato e afins, `005AE8F0`) |
| Premature Burial | `005B53E0` | o mesmo, sempre com o de maior ATK do próprio Cemitério |
| Graverobber | `005B5650` | tem mais de 2000 LP, e no Cemitério do oponente há uma magia da segunda lista que ele usaria agora; leva a primeira |
| Equipamentos | `005B5A20`, `005B5A60` | o alvo tem ATK ≥ 1300 |

**Quem reviver** (`005AF600`): entre os que resistem ao campo do oponente, o de maior ATK ou DEF; se nenhum resiste, o de maior ATK.

## Três regras do jogo encontradas pela comparação

- **Spellbinding Circle** não impedia o ataque nos turnos seguintes no YugiRE: `PreventAttack` só aceitava monstro como origem.
- **Quem atacou não muda de posição no mesmo turno**: `0056C180`, chamada na declaração, liga `0x20000`, a marca que `0056B5A0` lê.

- **Um monstro que só sai por Invocação Especial só é revivido se já saiu uma vez** (`00568BD0`: `00567A00` e o bit 14 da carta,
  ligado por `00573C30`). No YugiRE, Monster Reborn alcançava um Wall Shadow nunca invocado. Que a marca continue com a carta
  fora do Cemitério é inferência.

## Não verificado

- O alvo dos equipamentos (`005B0150`) e as outras escolhas dentro de efeitos: a comparação não as mede.
- Os casos especiais de `005AF600` (Call Of The Haunted e a busca por peças do Exodia).
- A cópia do campo não recalcula atributos depois de uma perda simulada; o original recalcula.
- `005AE3E0` para Dragon Piper e Weather Report (lê a mão do oponente) e a marca `0x400000` de dano.
- Os oito replays são os mesmos usados para achar as causas. Falta um conjunto separado para validar.

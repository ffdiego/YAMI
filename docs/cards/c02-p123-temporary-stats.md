# C02.9 — Atributos temporários P123

| ID | Carta | Origem | Delta |
| --- | --- | --- | --- |
| 1015 | Reinforcements | Armadilha | ATK +500 |
| 1016 | Castle Walls | Armadilha | DEF +500 |
| 1075 | Rush Recklessly | Quick-Play | ATK +700 |
| 1076 | The Reliable Guardian | Quick-Play | DEF +700 |
| 1082 | Snake Fang | Armadilha | DEF −500 |

O DAT fixa as classes e a duração durante o turno da ativação. O consumidor nativo `0056DD30` confirma os deltas. A coleta Ghidra 30 recuperou o candidato compartilhado `0057AE20`. O listing exige posição de monstro ocupada e face-up, chama `0056C510` e acrescenta `0056C460` para fonte de classe 22. Para esses dois helpers, o sandbox usa o tipo Dragon do DAT quando Lord of D. está ativo, e os IDs 1326/1329 quando Umi está ativo. Supressão dinâmica por outras cartas e cálculo de tipo alterado seguem pendentes.

Desde 22/12/2026 são classes de carta (`src/YAMI.Cards/Cards/BattleStatCards.cs`): ativadas na Main Phase ou em qualquer janela "ativar uma
carta?", com o alvo escolhido na ativação, e abrem a janela do passo de batalha (`005683F0`). Jogador e CPU usam as cinco; antes só o
console as alcançava. A CPU escolhe pelo `005B3FA0`: o monstro dela na batalha, se estiver na posição que a mudança favorece.

`BattleStatChecks.cs` cobre os cinco IDs, as duas perguntas do ataque e a resposta do Joey.

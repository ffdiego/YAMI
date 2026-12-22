# C02.9 — Final Destiny (1067/P144)

SQLite cumulativo v3 read-only, quick_check ok, SHA-256
9953a4eb3af861b034f91863aa99adfcaa83d7d34c671eb8f20315cfa37948ed.
card_identities (1067,319,Final Destiny,22);
card_callbacks (1067,P144,224), pack [1067,2,2] (Kaiba).
Preparation 0057D7C0 is present in decompilations. Resource 0x42b
chooses count=5 then calls 005BCE00(controller,5,0,0). The same switch
chooses 1 for 0x3ff/0x405, 2 for 0x430.
Primary 00589970 and availability 005813D0 absent in all three
decompilation tables and exact instruction windows. Script 30 updated;
its previous eight addresses are also absent in v3. No native order
or full availability inferred from missing bodies.

Desde 22/12/2026 é a classe `FinalDestiny` (`src/Joey.Cards/Cards/Spells/WipeSpells.cs`): cinco descartes escolhidos na ativação e a
destruição de tudo, o lado do jogador da vez primeiro (`00589970`, máscara `0x7FF07FF` de `00576940`). Antes só os testes a alcançavam;
agora o jogador e a CPU a usam (`005B5100`, quando está atrás). `BattleStatChecks.cs` cobre o custo e o campo vazio no fim.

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

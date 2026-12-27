# YAMI.Lab e as ferramentas menores

Laboratório sem janela, para medir e comparar a engine com o original.

`dotnet run --project src/YAMI.Lab -- <comando>`

| Comando | Uso |
| --- | --- |
| `duel-console (--fixture \| --dat data.dat) [script.txt]` | Console de duelo sem janela (`--trace-output=`, `--checkpoint-output=`). |
| `duel-sim (--fixture \| --dat data.dat --manifest pool.json) --duels N --seed S --output out.jsonl` | Duelos automáticos no sandbox. |
| `ydr-replay replay.ydr --dat data.dat [--json out.json] [--max-records N]` | Reaplica um replay do original na engine. |
| `online-local --dat data.dat [--seeds 1-60] [--logs DIR]` | Partidas online em processo, comparadas ao duelo direto. |
| `online-bot --dat data.dat [--url] [--name] [--room] [--matches N] [--persona joey\|kaiba\|yugi\|none] [--delay MS]` | CPU que entra no servidor como jogador. |
| `online-watch --dat data.dat [--url] (--room ROOM \| --match ID)` | Espectador sem tela. |
| `summarize`, `compare`, `combat-contexts`, `effect-pilot`, `action-trace-pilot`, `pool-candidates`, `experiment` | Análise de capturas do original (ver [RE/](../../RE/README.md)). |

Os comandos do console estão em [duel-console.md](../architecture/duel-console.md). Dentro do jogo aberto com `--dev`, o mesmo console abre com `'` ou F10.

## Ferramentas menores e testes

- `src/tools/YAMI.Combat -- data.dat atacante defensor attack|defense --declared-neutral`: cálculo de combate isolado.
- `src/tools/YAMI.DeckTrace -- capture.jsonl data.dat`: decks de uma captura do original.
- `src/YAMI.Coverage -- data.dat [--taxonomy-input]`: catálogo usado pelos relatórios de cobertura.
- `src/tests/YAMI.Tests [data.dat [deck.ydc]]`: a suíte de checks.
  - Sem argumentos roda só os checks sintéticos, que é o que o CI roda.
  - Com o DAT, também confere os dados reais.
  - `YUGIRE_HISTORICAL_CARD_TESTS=1` inclui os testes históricos de cartas.

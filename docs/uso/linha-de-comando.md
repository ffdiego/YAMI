# Linha de comando do YAMI

`YAMI [data.dat] [opções]`, ou, a partir do código, `dotnet run --project src/YAMI.App -- [data.dat] [opções]`.

Nada disto é necessário para jogar: as escolhas do dia a dia estão em Options. O que vem pela linha de comando vale só naquela execução. Sem o
caminho do `data.dat`, o jogo o procura ao lado do executável, na pasta atual e em `passion/`, nos diretórios acima dela.

| Opção | Efeito |
| --- | --- |
| `--duel` | Abre direto o duelo contra a CPU (`YUGIRE_DUEL_SEED` fixa a seed). |
| `--enhanced` | Gráficos em alta definição. É o padrão, e F4 troca durante o jogo; `--classic` e `--instant` abrem só com os originais. |
| `--opponent=joey\|kaiba\|yugi\|random` | Adversário da CPU só nesta execução (a escolha fica em Options). `--kaiba-dat=PATH` e `--yugi-dat=PATH` dizem onde está o `data.dat` dele. |
| `--classic`, `--instant` | Metade da velocidade ou sem animação; o padrão é Fast (igual ao original em `-speedy`). |
| `--speed=0.5\|1\|1.5`, `--user-dir=DIR` | Velocidade do duelo só nesta execução; pasta das opções e dos decks (padrão: `user/` ao lado do executável). |
| `--duel-layout=ID` | Disposição da tela do duelo nesta execução: `classic` ou, no Enhanced, `tall-card` (o padrão dele). |
| `--packs=DIR` | Pasta dos pacotes `.zip` do Enhanced nesta execução. Sem ela valem [estas](jogar.md#alta-definição); a lista fica em Options → Packs. |
| `--dev` | Desenvolvimento: liga as [teclas](#teclas-de-desenvolvimento) de depuração e o console. |
| `--hotseat`, `--test-fixture` | Desenvolvimento: duelo local com os dois lados na mão (aceita `--deck=`, `--deck-1=`), ou o mesmo com mãos cheias de cartas de teste. |
| `--mute-joey` | Joey sem bustos e sem voz. |
| `--reaction-log` | Escreve no terminal cada reação pedida, com a voz e a duração, e os quadros do duelo que passaram de 100 ms. |
| `--disable-ai-reactions` | Sem as reações da persona (Joey) durante o duelo: sem busto, fala nem pausa. Mantém o perfil de velocidade e os bustos de abertura e de resultado. |
| `--no-audio`, `--no-music`, `--voice-dat=PATH` | Sem áudio, sem música, ou outro `Voice.dat`. |
| `--include-unused` | Card List com os 1114 registros internos, inclusive os sem nome. |
| `--duel-console`, `--duel-script=ARQ` | Console de laboratório vazio, ou executando um roteiro. |
| `--duel-headless` | Duelo CPU × CPU sem janela, para regressão. |
| `--server=ENDEREÇO` | Servidor do 2-Player Duel só nesta execução, no lugar do `MasterServer` do [appsettings.json](partidas-em-rede.md#appsettingsjson). |
| `--online=ws://HOST:5180/ws [--name=] [--room=] [--deck=]` | Duelo online contra outro jogador no `YAMI.Server`, com o deck de `--deck=` ou um aleatório. |
| `--online-cpu`, `--persona=`, `--online-exit`, `--online-trace=ARQ` | Online: a CPU joga o assento local; persona do assento; sai ao fim (código 0 sem divergência); grava cada mensagem do protocolo. |
| `--replay-timing=X.ydr [--timing-out=out.json] [--timing-draws=N]` | Toca um replay do original e grava o tempo de cada comando. |
| `--duel-theme=DIR`, `--duel-board-dat=`, `--duel-back-dat=` | Tema, tabuleiro e verso de carta alternativos. |
| `--check-data`, `--check-deck`, `--check-graphics`, `--check-console-startup` | Verificações sem jogar (o CI usa a última). |
| `--inspect-visual-dat`, `--inspect-voice-dat` | Inventário dos recursos visuais e de voz. |
| `--review-*=…` | Telas isoladas de revisão visual (cadeias, fusões, dados, moeda, reações etc.). |
| `--native-cosine=ARQ`, `--legacy-selection`, `--raylib-verbose` | Diagnóstico. |

A versão pronta para Windows não abre um terminal: o que ela escreveria nele está em `user/yami.log`.

## Teclas de desenvolvimento

Só com `--dev` (e em `--duel-console` e `--duel-script`), para ninguém pausar ou deixar um duelo sem querer:

| Tecla | O que faz no duelo |
| --- | --- |
| F3 | Contornos das zonas, mensagem interna e os botões Menu e Reset |
| F6, F7 | Pausa a apresentação; pausada, avança um passo |
| F10, `'` ou `` ` `` | [Console](../architecture/duel-console.md): montar cenários, comprar, invocar. Fechado em rede |
| F12 | Imagem do quadro, com os dados dele em JSON, em `scratch/visual-review/` |

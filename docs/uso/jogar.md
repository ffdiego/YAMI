# Guia do jogo

## Instalar

1. Descompacte o YAMI numa pasta em que você possa gravar.
2. Copie para ela o `data.dat` e o `Voice.dat` da sua cópia de *Joey the Passion*. Sem o `Voice.dat` o jogo funciona sem som.
3. Abra o `YAMI` (`YAMI.exe` no Windows).

Os arquivos do jogo original são só lidos. O que o YAMI grava (opções, decks, estrelas, replays) fica na pasta `user/`, ao lado dele, ou na pasta
de dados do seu usuário (`%appdata%/YAMI` no Windows) se ali não der para gravar. As mensagens da última execução ficam em `user/yami.log`: é o que
mandar quando algo der errado.

## Kaiba e Yugi

O Joey é o adversário de *Joey the Passion*. Para enfrentar os outros dois, copie os arquivos dos jogos deles para a mesma pasta, com estes nomes:

| Jogo | `data.dat` vira | `voice.dat` vira |
| --- | --- | --- |
| *Kaiba the Revenge* | `dataK.dat` | `voiceK.dat` |
| *Yugi the Destiny* | `dataY.dat` | `voiceY.dat` |

A tela de título mostra quais foram encontrados. Escolha com quem jogar em Options → Opponent.

## Menu

| Botão | O que faz |
| --- | --- |
| **Duel Mode → Single Duel** | Um duelo contra a CPU |
| **Duel Mode → Match Duel** | Até três duelos, com troca de cartas pelo Side Deck entre eles |
| **Duel Mode → Duelist Lv.** | Suas estrelas: vencer dá uma, perder tira uma, e a CPU usa decks melhores quando você tem mais |
| **Duel Mode → Replay** | Os duelos que você gravou e os `.ydr` do jogo original postos em `user/replays` |
| **Duel Mode → 2-Player Duel** | [Partida em rede](partidas-em-rede.md) |
| **Deck Construction** | Montar decks |
| **Card List** | As 771 cartas, com busca: digite o nome |
| **Options** | Velocidade, adversário, comportamento dele, pacotes, tela cheia |

Parado no menu, o jogo joga uma demonstração sozinho, como o original.

## Durante o duelo

Dá para jogar com o mouse, o teclado ou um controle, e misturar os três. As setas levam o ponteiro de uma coisa à outra.

| Mouse | Teclado | Controle | O que faz |
| --- | --- | --- | --- |
| Mover | Setas | Direcional ou alavanca esquerda | Vai à próxima carta, botão ou opção |
| Clique | Enter | Botão de baixo (A, ✕) | Joga a carta, escolhe, confirma |
| Botão direito | Backspace | Botão da direita (B, ○) | Troca o que a carta vai fazer (Summon, Set, Activate); cancela; volta |
| Botão direito fora das cartas com ação | Esc | Start | Pergunta para onde vai o turno: batalha, fim ou continuar |

Para ver as cartas de uma pilha, clique nela: os Cemitérios, o seu Fusion Deck e as cartas fora do jogo, que ficam na seta com um número ao lado de cada
Cemitério (azul a sua, rosa a do adversário). O botão direito fecha a lista.

| Outras teclas | O que faz |
| --- | --- |
| Esc | Fora do duelo, volta; na cena do adversário, pula |
| F4 | Troca entre alta definição e o jogo como no original |
| F11 | Tela cheia |

## Decks

Os decks ficam em `user/decks`, em texto (`.txt`, uma carta por linha) ou no formato do original (`.ydc`). Em Deck Construction, IMPORT abre um
deles e EXPORT salva uma cópia em texto. Em `user/decks/Preset` ficam decks prontos do Joey. Você joga com
o último deck salvo ou aberto ali; sem escolha, um dos seus é sorteado.

Para montar ou conferir decks sem abrir o jogo, veja o [YAMI.Tools](yami-tools.md).

## Alta definição

O jogo abre em alta definição, na tela larga. **F4**, em qualquer tela, mostra tudo como no original, em 800×600, e volta. Imagens, animações,
reações e sons trocam juntos; as regras são as mesmas.

Pacotes (`.zip`) melhoram as artes das cartas e os botões, ou trocam os textos das cartas e os [sons](yami-tools.md#sons). Ligue ou desligue cada um em Options → Packs. O jogo
cria estas pastas ao abrir e procura nelas; a primeira vence se houver pacotes com o mesmo nome de arquivo:

1. `user/packs/`, ao lado do executável: só para aquela cópia do jogo.
2. `%appdata%\YAMI\packs\` no Windows, `~/.config/YAMI/packs/` no Linux: para todas as cópias do jogo no computador.
3. `%localappdata%\YAMI\packs\` no Windows, `~/.local/share/YAMI/packs/` no Linux: também para todas, e onde o YAMI.Tools põe os que ele faz.

Também dá para deixar o `.zip` ao lado do executável: ao abrir, o jogo leva para `user/packs/` os que forem pacotes, trocando um de mesmo nome.

Você pode [criar os seus](yami-tools.md).

### Cartas em português

Um pacote pode trocar o nome e a descrição das cartas. Com o código-fonte e o SDK do .NET 10, este comando baixa os textos do YGOPRODeck e deixa o
pacote no lugar certo, já ligado:

```sh
dotnet run --project src/tools/YAMI.Tools -- pack text
```

- A busca aceita os dois nomes, e os decks continuam os mesmos. Em rede, só você precisa do pacote.
- 66 das 771 cartas não têm tradução e ficam em inglês. `--language fr`, `de` ou `it` fazem os outros idiomas.
- As descrições são as atuais. Se uma carta mudou com os anos, vale a regra da época do jogo; F4 mostra o texto original.

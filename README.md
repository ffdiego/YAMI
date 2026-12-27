<div align="center">

<img src="docs/uso/icone.png" width="112" alt="">

### YAMI

**Yu-Gi-Oh! Power of Chaos** refeito do zero, em C# com raylib:<br>o duelo dos três jogos num só, para Windows e Linux.

</div>

- **As 771 cartas** dos três jogos, contra o **Joey**, o **Kaiba** ou o **Yugi**, com as reações, as vozes e os decks de cada um.
- **O visual do original**, ou em **alta definição** e tela larga, com animações novas.
- **Dois jogadores** pela rede local, sem servidor: um clica em HOST, o outro vê a partida e entra.
- Match com Side Deck, montagem de decks, estrelas e replays, inclusive os do jogo original.

## Jogar

Você precisa dos arquivos de uma cópia de *Joey the Passion*. Nenhum arquivo do jogo original acompanha o YAMI.

1. Baixe o YAMI em [Releases](https://github.com/ffdiego/YAMI/releases) e descompacte numa pasta.
2. Copie para ela o `data.dat` e o `Voice.dat` do jogo.
3. Abra o `YAMI`.

Para jogar também contra o Kaiba e o Yugi, veja o [guia do jogo](docs/uso/jogar.md).

## Saiba mais

| | |
| --- | --- |
| [Guia do jogo](docs/uso/jogar.md) | Instalação, adversários, controles, decks e alta definição |
| [Partidas em rede](docs/uso/partidas-em-rede.md) | Jogar com um amigo na mesma rede ou pela internet |
| [Servidor de partidas](docs/uso/servidor.md) | Manter um servidor sempre aberto |
| [Todos os documentos](docs/README.md) | Linha de comando, ferramentas, arquitetura e engenharia reversa |

## Compilar

Com o SDK do .NET 10:

```sh
dotnet run --project src/YAMI.App -- /caminho/do/data.dat
```

Projeto de fãs, sem vínculo com a Konami. *Yu-Gi-Oh!* e as cartas pertencem aos seus donos.

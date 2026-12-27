# Servidor de partidas

O `YAMI.Server` fica sempre aberto e guarda a lista de partidas: um jogador clica em HOST, o outro vê a partida em GUEST, e o duelo roda no
servidor. Para jogar com alguém na mesma rede ele não é necessário; veja [Partidas em rede](partidas-em-rede.md).

## Subir

Com o SDK do .NET 10 e o mesmo `data.dat` dos jogadores, que nunca trafega pela rede:

```sh
dotnet run -c Release --project src/YAMI.Server -- --dat /caminho/do/data.dat
```

Para levar a outra máquina, publique uma pasta que não precisa do .NET instalado:

```sh
dotnet publish src/YAMI.Server -c Release -r linux-x64 --self-contained -o servidor
./servidor/YAMI.Server --dat /caminho/do/data.dat
```

O servidor e os jogos precisam sair do **mesmo commit**: outra versão é recusada na entrada. Libere a porta **TCP 6666**. Ele atende por
IPv4 e IPv6 ao mesmo tempo.

## Configurar

| Onde | Opção | Efeito |
| --- | --- | --- |
| Linha de comando | `--dat ARQ` (ou a variável `YUGIRE_DAT`) | O catálogo de cartas |
| Linha de comando | `--urls http://*:6666` | Endereço e porta em que escuta |
| `appsettings.json` | `Online:MoveTimeoutSeconds` | Tempo de cada jogada, em segundos (padrão 300). Quem o estoura perde |
| `appsettings.json` | `Online:MatchLogDirectory` | Pasta do registro de cada partida (padrão `match-logs`; vazio desliga) |

## Usar

No `appsettings.json` de cada jogador, escreva o endereço em `MasterServer`:

```json
{ "Online": { "MasterServer": "duelos.exemplo.org" } }
```

A tela do 2-Player Duel passa a mostrar "Server: …" no lugar de "Games on this network".

`curl http://ENDEREÇO:6666/` mostra o estado do servidor e as partidas em andamento. Os navegadores bloqueiam a porta 6666 (era a do IRC); para ver a página
neles, use outra porta em `--urls`. `/ws` é a entrada dos jogos.

Não há senha nem cifra. Exposto à internet, o recomendado é um proxy com HTTPS na frente, com `wss://…` em `MasterServer`.

Para testar sem outra pessoa, o [YAMI.Lab](yami-lab.md) tem uma CPU que entra como jogador (`online-bot`). O funcionamento por dentro está em
[Modo online](../architecture/online-mode.md).

# Documentos do YAMI

## Usar

| Documento | Sobre |
| --- | --- |
| [Guia do jogo](uso/jogar.md) | Instalação, adversários, controles, opções, decks, replays e alta definição |
| [Partidas em rede](uso/partidas-em-rede.md) | Dois jogadores na rede local ou pela internet; `appsettings.json` |
| [Servidor de partidas](uso/servidor.md) | O `Joey.Server`: subir, configurar e acompanhar |
| [Linha de comando](uso/linha-de-comando.md) | Todos os parâmetros do jogo |
| [Joey.Tools](uso/joey-tools.md) | Ler o `data.dat`, montar decks e pacotes de imagens |
| [Joey.Lab](uso/joey-lab.md) | Laboratório sem janela: roteiros, simulações, replays e bots; e as ferramentas menores |

## Desenvolver

| Documento | Sobre |
| --- | --- |
| [PLANS.md](../PLANS.md) | O que está feito e o que vem depois; detalhes por trilha em [plans/](plans) |
| [AGENTS.md](../AGENTS.md) | Regras de trabalho; processo em [agents/](agents) |
| [architecture/](architecture) | Fila de ações, API de cartas, apresentação e [modo online](architecture/online-mode.md) |
| [cards/](cards) | Cartas: [painel de cobertura](cards/PLAYABILITY.md) e notas por carta |
| [src/](../src/README.md) | O que há em cada projeto do código |
| [RE/](../RE/README.md) | Engenharia reversa: hooks, scripts, evidências e pesquisa |

## Progresso

[![ACTIONS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Factions.json)](../PLANS.md#itens-da-trilha-actions)
[![CARDS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Fcards%2Fbadges%2Fall-packs.json)](cards/PLAYABILITY.md)
[![VISUALS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Fvisual.json)](architecture/VISUAL_COVERAGE.md)
[![AI](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Fai.json)](plans/AI.md#i07)

As badges acompanham quatro frentes do [PLANS.md](../PLANS.md):

- **ACTIONS:** marcos concluídos da trilha de ações (fila de comandos e scheduler). Não mede porcentagem de regras.
- **CARDS:** cartas jogáveis (Done+Verified) entre as 771 dos três jogos, com Partial contado à parte ([painel](cards/PLAYABILITY.md)).
- **VISUALS:** funções Draw nativas com implementação em C#. Mede cobertura de implementação, não fidelidade comprovada ([relatório](architecture/VISUAL_COVERAGE.md)).
- **AI:** decisões do Joey original que a nossa CPU repete, em duelos novos, medidos antes de qualquer ajuste a eles ([como se mede](plans/AI.md#i07)).

Os denominadores de ACTIONS e VISUALS crescem quando novos marcos ou rotinas são identificados; as quatro
porcentagens não são comparáveis entre si.

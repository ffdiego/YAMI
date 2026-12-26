# ONLINE — duelo online com servidor autoritativo

**Objetivo:** dois jogadores, cada um com nome e deck, duelam pela rede. O servidor tem a autoridade:
- recebe os intents de cada jogador;
- executa a regra na fila única;
- difunde o que mudou.

Por ora sem informação oculta, com o transporte pronto para um cliente web futuro. A arquitetura e as decisões estão em [online-mode.md](../architecture/online-mode.md). O histórico das fatias fica em [history/ONLINE.md](history/ONLINE.md).

Ordem das fatias: O01 → O02 → O03 → O04 → O05. O06 é independente, depois de O02.

## O01

<a id="o01"></a>

**`DuelSnapshot` + `StateHash`.**

Record imutável e completo do estado, com os campos listados na arquitetura. Ordenação explícita, JSON canônico e SHA-256. Inclui `ProjectFor(side)`, que por ora é a identidade.

Aceitação:
- O hash é igual em dois processos para o mesmo seed, decks e intents.
- Trocar um campo observável altera o hash.
- O hash não muda durante o gate visual: o estado muda na execução, não na apresentação.

Sem reidratação ainda.

Status: `Concluído` (05/12/2026). `src/YAMI.Core/Snapshot/`: `DuelSnapshot` (estado observável, JSON) e `DuelStateHash` (snapshot + digest canônico dos campos privados do `Duel`, inclusive a RNG). [Relato](history/ONLINE.md#o01)

## O02

<a id="o02"></a>

**Protocolo + `MatchSession` em processo, sem rede** (projeto `YAMI.Online`; intents em `YAMI.Core/Intents/`).

Conteúdo:
- Intents tipados, um por produtor público (`TryQueue*`) e por resposta de decisão, com despacho no modelo de `DuelConsoleSession.Execute`.
- `ExpectedActor(duel)`, cobrindo todas as escolhas pendentes.
- Mensagens `matchStarted`, `applied`, `settled` e `rejected`.
- Inventário dos passos de turno que o App dispara sozinho, que passam ao `MatchSession`.

Aceitação: dois `CpuDuelController` jogam pelo `MatchSession`, com round-trip JSON de cada mensagem. O trace e o hash são idênticos aos do duelo direto nas seeds do `duel_smoke.sh`.

Inclui testes de remetente: fora de vez, dono errado, fila ocupada, e intents de laboratório inexistentes no protocolo.

Status: `Concluído` (05/12/2026). [Relato](history/ONLINE.md#o02)

## O03

<a id="o03"></a>

**`YAMI.Server` com WebSocket + lobby.**

Conteúdo:
- ASP.NET Core com endpoint `/ws`.
- Handshake `hello`, com versão do protocolo, build e hash do catálogo.
- `join { name, deck }` validado contra o DAT local do servidor.
- Fila de pareamento com dois por partida, e código de sala opcional.
- Laço serial por partida (`Channel`).
- `matchEnded`.

Aceitação: o bot headless (`YAMI.Lab online-bot`) joga contra outro bot por loopback, com o mesmo critério de trace/hash de O02.

Status: `Concluído` (05/12/2026). [Relato](history/ONLINE.md#o03)

## O04

<a id="o04"></a>

**Cliente no App.**

Conteúdo:
- Menu "Duelo online", com servidor, nome e deck salvo.
- Participante remoto: a UI emite intents e não chama produtores diretamente.
- Espelho `Duel` com o seed recebido, aplicando `applied` pelos mesmos produtores.
- Gate visual normal.
- Comparação de hash e comandos a cada `settled`.
- Entrada bloqueada quando `expectedActor` não é o jogador local.

Aceitação: o App contra o bot do O03 termina o duelo sem divergência de hash. Captura de tela no lobby e no duelo.

Status: `Parcial` (10/12/2026). O App joga online por argumentos (decisão do mantenedor em 10/12/2026: menu depois):
- `--online=ws://… --name= --room= --deck=`, com tela de espera até o pareamento;
- o duelo da tela é o espelho do `MatchClient`, com o gate do App em volta do `HoldingGate`, sem edição de laboratório;
- vista fixa no assento local (lado 0 ou 1); a compra de turno, as respostas automáticas e a CPU local só agem com `CanAct`;
- a compra do lado remoto segura o banner de Draw como a do replay;
- aviso de W.O., desconexão e divergência por cima do duelo;
- `--online-cpu`, `--online-exit` e `--online-trace=` para testes com script.

Validado em Xvfb: 16 partidas App × bot (14 `--instant`, 2 Classic) e 4 App × App com espectador, sem divergência e com o mesmo hash final; capturas do lobby e dos lados 0 e 1.

Entrada pelo menu (17/12/2026), como no original: DUEL MODE abre o submenu de Duelo (`menu_?_d_ani*`). Nele, SINGLE DUEL é o duelo contra a CPU e 2-PLAYER DUEL abre a tela do 2-Player Duel. MATCH, DUELIST Lv. e REPLAY ficam cinza.
- A tela segue Update 004207D0 e Draw 00421630:
  - nome, com OK na alavanca;
  - persiana em 32 updates;
  - HOST/GUEST;
  - persiana aberta;
  - host à espera ou lista de jogos do guest.
- HOST abre um jogo listado no servidor. GUEST vê os jogos ao vivo e entra num deles. Depois segue o cliente online acima.
- O nome fica em `user/online.json`; sem ele, vale o usuário do sistema, senão "Nameless". O servidor vem de `--server=`, senão do `appsettings.json`; sem nenhum, a partida é na rede local ([O09](#o09)). O original guardava HostName/PortNo no registro, sem campo na tela.
- O deck é o do Single Duel.

Validado em Xvfb com entrada X falsa:
- App host × `online-bot --guest`;
- `online-bot --host` × App guest;
- Esc na lista e na seleção;
- servidor fora do ar.

Falta:
- o mantenedor jogar com cliques humanos, App × App;
- console e Reset desligados online, sem alternativa;
- na tela 2-Player:
  - fade de saída;
  - cursor de texto da caixa de nome;
  - cursor piscante da linha escolhida no estado 7;
  - blend exato dos sprites (keyed/opaco por inferência dos slots +8/+0xC).


[Relato](history/ONLINE.md#o04-cliente), [menu 2-Player](history/ONLINE.md#o04-menu)

## O05

<a id="o05"></a>

**Resync, reconexão e desconexão.**

Conteúdo:
- Reidratar `Duel` a partir de `DuelSnapshot` (`FromSnapshot`).
- Pedido de `resync` em caso de divergência.
- Retomada por `matchId` com o último `seq`.
- Política de abandono por tempo.

As decisões de política (tempo, vitória por W.O.) ficam com o mantenedor.

Status: `Parcial`. Tempo de jogada feito (05/12/2026): 5 min por padrão no `appsettings.json` (o mantenedor trocou de 60 s para 5 min em 05/12/2026), quem estoura perde (`Timeout`). Falta resync, retomada e decidir se a desconexão vira W.O. imediato ou dá prazo de volta. [Relato](history/ONLINE.md#o05)

## O06

<a id="o06"></a>

**CPU com persona como participante de rede** (redefinido pelo mantenedor em 05/12/2026).

A CPU joga como qualquer jogador: um participante que entra com `join { name, deck, persona }` e joga por intents, de qualquer lado. Isso permite Joey × Yugi entre duas CPUs.
- `persona` opcional no `join` e em `matchStarted.seats` (Joey; depois Kaiba e Yugi). A IA é a mesma (`CpuDuelController`); muda só busto e voz.
- O servidor pode ocupar um assento com uma CPU embutida (`join` com `cpu: true` ou sala com CPU). O `online-bot` já cobre a CPU em processo separado.
- Os assets de Kaiba e Yugi vêm dos DATs dos outros jogos ([I08](AI.md#i08), 24/12/2026).

Status: `Parcial` (05/12/2026). A parte de rede está feita:
- `persona` (`joey`, `kaiba`, `yugi` ou nenhuma) vai no `join` e é ecoada em `matchStarted.seats`. Persona desconhecida é recusada.
- O `online-bot` tem `--persona` (padrão `joey`) e `--delay MS`, para dar para acompanhar.
- Joey × Yugi validado com o DAT real.

Fica de fora a CPU embutida no servidor: o `online-bot` já cobre esse caso. Os bustos dependem de O07 e dos assets dos outros jogos. [Relato](history/ONLINE.md#o06-e-o08)

## O07

<a id="o07"></a>

**Bustos decididos pelo servidor** (ideia do mantenedor, 05/12/2026).

Hoje o App sorteia as reações com o seu próprio `Random`: `reactionRandom` em `LiveActivationReaction`, `Random.Shared` em `LiveOpeningBust` e `LiveResultBust`. A escolha é feita pelos seletores nativos de `YAMI.LookAndFeel/Joey` (`NativeReactionSelector`, `NativeJoeyCinematicRouting`). Online, cada cliente sortearia um busto diferente para o mesmo momento.

Proposta:
- O servidor sorteia com a própria RNG, pelos mesmos seletores (o `YAMI.LookAndFeel` não depende de raylib), e envia `cue { seq, reação, som }` junto do `applied`/`settled` que provocou o busto.
- O cliente toca no mesmo ponto da apresentação de hoje, com a escolha recebida no lugar do sorteio local. Tempo e quadros continuam os nativos; só a decisão muda de lugar.
- Os gatilhos são os de hoje: ativação da mão ou de carta Setada, a reação de Set a cada 8 turnos, abertura e resultado.
- Em humano × humano, quem é o "Joey"? Recomendação: para cada jogador, o lado de lá (o adversário), como no original. Assim o servidor manda um fluxo de bustos por espectador.

Atualização (05/12/2026): os bustos passam a ser por **persona do lado que reage** (Joey, Kaiba, Yugi), não "o lado de lá". O servidor manda o mesmo `cue` a todos: os dois jogadores e os espectadores.

Atualização (17/12/2026, I06): a decisão saiu do App e de `YAMI.LookAndFeel`: está em `YAMI.AI` (`IDuelPersona`, `JoeyPersona`), que o servidor já referencia. O servidor pode instanciar a persona de cada lado com a sua RNG e mandar o pedido (`PersonaReaction`/`PersonaResult`) no `cue`.

Status: `Concluído` (17/12/2026). Protocolo versão 3.
- **Servidor:** `MatchSession` usa como portão da fila o `PersonaDirector` (YAMI.AI). Ele não segura nada (a mesma execução do portão imediato) e só observa os comandos. Há uma persona por assento que declarou uma persona que esta versão sabe tocar; hoje só `joey` (`PersonaCatalog`). Kaiba e Yugi ficam sem persona, sem valores inventados.
- **RNG:** a de cada persona vem da semente da partida e do assento, nunca da RNG de regras. Os sorteios de abertura e resultado vão no `matchStarted.cues`, porque a contagem de variantes vem do banco do cliente.
- **Quando perguntar:** nos mesmos pontos do App. As condições ficam em `PersonaTriggers`, compartilhadas: ao iniciar o comando (virar, troca de posição, destruição, invocação com Tributo, dano) e depois de um comando aplicado, com a ação capturada antes (ativação, Set, efeito de virar).
- **Mensagem `cues { seq, cues }`:** vai depois de cada `applied`, vazia quando não há reação, e antes do `settled`. Cada cue tem o comando (sequência da fila, igual nos espelhos), o assento, o gatilho e a resposta. Vai para os dois jogadores e entra no histórico dos espectadores.
- **Cliente:** o `MatchClient` segura a fila depois de um `applied` até chegar o `cues` dele. O App troca a persona local por um `CuedPersona`, que responde só com os cues, sem sortear nada. Num assento sem persona não há busto: nem abertura nem resultado.
- **Um único jogador com persona (mantenedor, 17/12/2026: "apenas um dos jogadores pode ter reações"):** se os dois assentos pedem persona, só um fica com ela (`MatchSession.OnePersona`). Fica o primeiro assento cuja persona esta versão sabe tocar; se nenhuma for tocável, fica o lado 0. O outro joga sem persona, e `matchStarted.seats`, o log e o status `/` já mostram isso. Quem está do lado de lá desse assento vê as reações dele, como o Joey único do original. O espectador sem tela ainda (O08) usaria o lado de lá da vista escolhida. Os dois personas ao mesmo tempo ficam para o [E7](ENHANCEMENTS.md#e7).

[Relato](history/ONLINE.md#o07)

## O08

<a id="o08"></a>

**Assistir partidas.**
- `watch { matchId | room }`. O espectador recebe `matchStarted` com `yourSide = -1` e o log completo `applied`/`settled`. O `viewSide` ficou só no cliente: o servidor não precisa dele.
- Reconstrói o duelo reaplicando os intents. Assim entra no meio da partida sem reidratar um snapshot.
- O lado de baixo da tela é escolha do espectador, trocável durante a partida, e vale também para olhar pelo lado da CPU.
- No servidor: guardar o log de mensagens da partida e uma lista de partidas em andamento no status `/`.

Status: `Parcial` (05/12/2026). O servidor e o espectador headless estão feitos:
- histórico de mensagens por partida, com entrada no meio;
- lista `running` no status `/`;
- `MatchClient` em modo espectador;
- `OnlineBot.WatchAsync` e `YAMI.Lab online-watch`.

Um espectador que sai não afeta a partida, e uma jogada enviada por espectador é recusada. Falta a tela, que depende de O04. [Relato](history/ONLINE.md#o06-e-o08)

## O09

<a id="o09"></a>

**Partidas na rede local, sem servidor** (pedido do mantenedor em 24/12/2026, para o primeiro release).

- `Online:MasterServer` no `appsettings.json` do jogo diz onde HOST e GUEST abrem e procuram partidas. Vazio, vale a rede local. `--server=` ganha dele.
- Na rede local, quem clica em HOST roda o mesmo `OnlineServer` dentro do jogo. Quem clica em GUEST vê o nome de quem hospedou e entra.
- Quem tem outra versão do jogo ou do `data.dat` aparece como "(other version)" e não pode ser escolhido.

Status: `Concluído` (24/12/2026). Uso em [Partidas em rede](../uso/partidas-em-rede.md). Falta o mantenedor jogar entre dois computadores, inclusive Windows com firewall. [Relato](history/ONLINE.md#o09)

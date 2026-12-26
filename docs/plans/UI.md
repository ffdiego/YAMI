# UI — menus, telas e opções

> Trilha criada em 21/12/2026 a pedido do mantenedor. Reúne as telas fora do duelo. O visual e o ritmo do duelo seguem em [VISUALS](VISUALS.md); as melhorias gráficas, em [ENHANCEMENTS](ENHANCEMENTS.md). Estas telas podem se afastar do original onde o item disser.

Ordem sugerida: U1 → U7 → U6 (primeiras opções) → U3 → U5 → U4 → U2. A U5 é menor que a U4 e testa os mesmos componentes.

## U1 — Remover a UI provisória da raylib

<a id="u1"></a>

Tirar do jogo os botões e textos padrão da raylib que restaram para depuração.

Feito em 21/12/2026:
- **Menu principal:** saíram "Console lab", "Debug - hotseat" e "Ativar debug".
- **Console:** só pela tecla (`'`, `` ` `` ou F10), no menu e no duelo. Online segue fechado.
- **Duelos de desenvolvimento:** `--hotseat` e `--test-fixture` na linha de comando. O botão "Test fixture" saiu da tela de deck.

- **Duelo:** legendas e botões do rodapé trocados pelas janelas do jogo ([V48](VISUALS.md#v48), 22/12/2026).
- O F3 (depuração no duelo) e as telas `--review-*` não aparecem para o jogador e ficam, salvo pedido.

Status: `Concluído`. [Relato](history/UI.md#u1)

## U2 — Submenu Duel Mode completo

<a id="u2"></a>

A aparência fica como está ([V53](VISUALS.md#v53)). As opções passam a ser quatro:
- **Single Duel:** já abre o duelo contra a CPU.
- **Match Duel: feito** (21/12/2026), pelas [regras e telas do original](../../RE/docs/research/match-duel-2026-12-21.md) (`DuelMatch`, `MatchDuelScreen.cs`, `CardSwapScreen.cs`):
  - No máximo três duelos; um empate gasta um. Termina com vantagem de dois, ou no terceiro.
  - Quadro do placar depois de cada duelo e quadrados ao lado dos LP. Quem perdeu escolhe quem começa o seguinte; depois de um empate, jokenpô.
  - Tela Card Swap entre os duelos. O número de cartas de cada deck precisa ser o mesmo do começo. Vale só para aquela partida: o deck salvo não muda.
  - **Estrelas (escolha nossa):** a partida inteira vale uma estrela. Desistir no meio perde só aquele duelo, como no original, mas partida encerrada por desistência não tira estrela.
  - Joey não troca cartas.
- **Replay Mode: feito** (21/12/2026; `DuelRecording`, `ReplayLibrary`, `ReplayScreen.cs`):
  - Todo duelo terminado contra o Joey fica guardado como "Last duel" ou "Last match - duel N". Depois de um Single Duel vem a pergunta do original, "Would you like to save the duel as replay data?", para dar um nome.
  - Arquivos `.replay` (texto JSON) em `user/replays`: decks, semente, quem começou, as jogadas dos dois lados e o resultado. O duelo é refeito pelas regras; se uma regra mudar, um replay antigo pode seguir outro rumo, e a tela avisa.
  - Espaço pausa, Esc volta à lista. A velocidade é a das Options.
  - Não são gravados: duelo com o console aberto, desistência no Single Duel e partidas online.
  - **Replays do original:** um `.ydr` posto em `user/replays` aparece na mesma lista, em marrom, e toca com a apresentação normal (`OriginalReplayScreen.cs`, sobre o `YdrReplayRunner`). Se ele usar algo que o jogo ainda não acompanha, para e avisa.
- **2-Player Duel:** é o modo online; já abre a tela.
- **Duelist Lv.: feito** (21/12/2026). É a placa das estrelas, não um botão, como no original (`00489490`, `title.txt`).
  - Regra do mantenedor: vitória contra o Joey dá uma estrela, derrota tira uma, de 1 a 9; empate não muda. As estrelas escolhem os decks dele (`JoeyDecks.At`), das duas tabelas do jogo.
  - Sprites do jogo: `d_lv0`, a estrela ganha ou perdida piscando e "LEVEL UP!!"/"LEVEL DOWN...". A duração do piscar (4 s) é nossa.
  - O placar fica em `progress.json`, na pasta do usuário. Não contam: duelo em que o console foi aberto, `--cpu-deck=`, online e duelo abandonado no meio.
  - A progressão original, por sequência de resultados, continua em `CpuDifficultyProgression`, sem uso.

Status: `Concluído`. [Relato](history/UI.md#u2)

## U3 — Layout widescreen

<a id="u3"></a>

**Feito em 21/12/2026 para as duas telas que ganham com isso.** A tela lógica tem sempre 600 de altura; a largura segue a janela, de 800 até 16:9 (1067), só em Deck Construction e Card List.
- **Deck Construction:** a mala fica aberta ao lado do deck, sem gaveta, a partir de 908 de largura (3:2). Em 16:9 mostra duas colunas, 18 cartas por vez. A arte da mala é repetida para a direita.
- **Card List:** mais colunas (14 em 16:9, 70 cartas por página). O fundo é esticado só nas ripas e no chão escuro; placa, setas e desenhos mantêm o tamanho.
- Em janela 4:3, as duas telas ficam como antes.
- **As outras telas continuam em 4:3**, centralizadas entre faixas pretas. O Card Swap também, para não mudar de largura no meio da partida.
- O tabuleiro do duelo não faz parte deste item: mudar suas posições afeta a fidelidade e é decisão à parte.

Ideia, se incomodar: preencher as faixas pretas das telas 4:3.

Status: `Concluído`. [Relato](history/UI.md#u3)

## U4 — Deck Construction

<a id="u4"></a>

Interface parecida com a original (recursos em `j/deck_c` do DAT), adaptada para o widescreen (U3).
**Referência:** [a tela original](../../RE/docs/research/deck-construction-screen-2026-12-21.md), observada sob Proton.

**A tela está pronta (21/12/2026)**, com a arte do original (`DeckConstructionScreen.cs`, `DeckFilesDialog.cs`, regras em `DeckEditor` e `DeckLibrary`):
- Main, Side e Fusion Deck, contadores por tipo (vermelhos fora do tamanho), carta grande com o texto, gaveta que abre e fecha, filtro por categoria, janela de ordenação e barra de rolagem.
- **Mala com as 771 cartas:** busca por nome na primeira linha, cópias já usadas ("2/3"), carta escura quando não cabe outra e selo vermelho nas limitadas. Dois registros de Kuriboh, Blue-Eyes e Dark Magician contam juntos.
- **Pôr e tirar:** arrastar, com a moldura verde, ou clique duplo. Monstro de fusão solto no Main Deck vai para o Fusion Deck. O motivo de uma recusa aparece na tela.
- **EXPORT salva e IMPORT abre** os decks em texto; "(New deck)" começa um vazio. Decks prontos nunca são sobrescritos: salvar um deles cria a cópia do jogador. Sair ou abrir outro com mudanças pergunta antes.
- **O deck salvo ou aberto por último é o dos duelos**, contra o Joey e no 2-Player. Se ele não puder ser jogado, o duelo não começa e diz por quê.
- **Giro da carta grande:** a carta fecha em 8 updates e a nova abre em 8, com a largura pelo cosseno e transparência (`CardPreviewSpin`), medido quadro a quadro no original.
- O botão direito volta (no original, ele abria a ordenação).

Não portado: a posição exata das cartas mágicas dentro da ordem do Main Deck original.

**Já pronto (21/12/2026):**
- Leitura e gravação do formato (`DeckSpec`), usadas pelo duelo e pelo `YAMI.Tools`.
- **Decks prontos:** os 58 decks do Joey saem do `data.dat` como texto em `user/decks/Preset/`, na primeira vez que o jogo abre, cada um com um nome temático nosso (`JoeyDecks`). Conferidos carta por carta com os originais. Editar ou apagar é livre: a pasta só é criada se não existir. `YAMI.Tools deck export-joey` gera em outro lugar. No futuro podem ir para dentro do jogo.
- Sem deck escolhido, o jogador usa um dos seus, sorteado; sem nenhum, um dos prontos.

Formato:

```
# comentário
[main]
3 Baby Dragon
1 Time Wizard
2 Kuriboh 2

[fusion]
1 Thousand Dragon

[side]
```

- **Variação:** nome repetido no catálogo ganha 2, 3… no fim; a primeira fica sem número. Entre as 771 cartas jogáveis só há três casos, a mesma carta com outra arte: Blue-Eyes White Dragon (0 e 2000), Dark Magician (34 e 2034) e Kuriboh (57 e 1901). O segundo registro de Polymerization (1034) não é jogável. A ordem segue o ID do recurso.
- Não há conflito com nomes terminados em número: todos usam `#2` ou `T-34`.
- **Quantidade** no começo, opcional (`3 Nome` ou `3x Nome`). Ler primeiro a linha inteira como nome: "7 Colored Fish" e "7 Completed" começam com número.
- Leitura tolerante: nomes repetidos linha a linha somam, sem diferenciar maiúsculas. Um nome desconhecido é mostrado ao jogador, nunca descartado em silêncio.
- **YGOPRODeck:** o arquivo `.ydk` dele também é texto, mas guarda códigos numéricos, não nomes; o site tem à parte um "Export to List", cujo formato não foi conferido. Importar `.ydk` pode ser um extra. Só entram cartas do catálogo do jogo.
- O `.ydc` do original continua importável (`DeckFile`), para trazer decks antigos.
- Nome do deck vira nome de arquivo: tratar caracteres proibidos e confirmar antes de sobrescrever.
- **Pasta:** `user/decks`, na pasta do executável; se ela não aceitar gravação, `%appdata%/YugiRE` (mantenedor, 21/12/2026).

Status: `Concluído`. [Relato](history/UI.md#u4)

## U5 — Card List

<a id="u5"></a>

Feito em 21/12/2026 (`CardListScreen.cs`), sobre os recursos originais (`j/list`):
- **Busca por nome** num campo de verdade ([U7](#u7)). Ignora maiúsculas, hífens e apóstrofos, e aceita as palavras em qualquer ordem (`CardSearch`).
- **Placa do canto:** o original mostra as cartas desbloqueadas; aqui nada é bloqueado, então aparece sempre o total (771/771, ou 350/350 no filtro do Joey). Com uma busca, encontradas/total.
- **Transparência corrigida:** cada fonte tem a sua cor de fundo (vermelha em `page_font`, azul-clara em `get_font`), tirada do canto do sprite. As setas e a barra já estão em `list_bg.bmp`; o sprite amarelo só aparece sob o cursor.
- **Texto da carta** com as fontes e cores do painel do duelo, com barra de rolagem.
- A roda do mouse troca de página sobre a grade e rola o texto sobre o painel. O botão direito volta.
- **Carregamento:** ver a U7.

Status: `Concluído`. [Relato](history/UI.md#u5)

## U6 — Options

<a id="u6"></a>

Tela nova, sem seguir a original: as opções dela pouco interessam aqui.

Feito em 21/12/2026 (`OptionsScreen.cs`):
- **Velocidade do duelo:** 0,5× (normal), 1× (speedy) e 1,5× ([E8](ENHANCEMENTS.md#e8)).
- **Movimento das cartas:** original ou suave ([V61](VISUALS.md#v61)).
- **Opponent:** Joey, Kaiba, Yugi ou qualquer um deles ([I08](AI.md#i08)). **Reactions:** parando o duelo ou ao lado dele ([E7](ENHANCEMENTS.md#e7)).
- **Behaviour** (era "Joey"): completo, sem voz ou sem reações durante o duelo (confirmado pelo mantenedor; a dificuldade não entra aqui). Abertura e resultado continuam nos três casos.
- **Virada das cartas:** original ou 3D ([E9](ENHANCEMENTS.md#e9)).
- **Efeitos de luz:** desligados ou ligados ([E10](ENHANCEMENTS.md#e10)).
- **Cenas extras:** desligadas ou ligadas ([E11](ENHANCEMENTS.md#e11)).
- **Gráficos:** originais ou alta definição (o `--enhanced`, padrão desde 24/12/2026). Vale a partir da próxima abertura, porque os recursos carregam junto com o jogo; a tela avisa. Movimento suave, viradas, luz e cenas extras vêm ligados com ela, e cada um pode ser mudado à parte.
- **Tela cheia:** na opção ou por F11 em qualquer tela (janela sem borda no tamanho do monitor).
- As escolhas ficam em `options.json`, na pasta do usuário: `user/` ao lado do executável ou, se ela não aceitar gravação, `%appdata%/YugiRE` (`UserDirectory`; `--user-dir=` muda). A linha de comando vale mais, só naquela execução. O harness de replay, o console, as verificações e as telas de revisão ignoram o arquivo.

Falta:
- Volume de música, efeitos e voz: não foi pedido; sugestão.

Status: `Parcial`. [Relato](history/UI.md#u6)

## U7 — Componentes comuns

<a id="u7"></a>

- **Ícone** (mantenedor, 24/12/2026): três cartas, uma para cada jogo, com um pentagrama invertido. Desenho próprio, em `src/YAMI.App/Assets` (`icon.svg`; `icon-small.svg` até 32 pixels). Vai na janela (`WindowIcon.cs`) e no `.exe`. O Wayland só mostra o ícone de aplicativos instalados.
- **Sair do duelo** (mantenedor, 21/12/2026): só no próprio turno e pelo próprio deck. O primeiro clique troca o cursor por "Surrender"; o segundo abre "Do you surrender ?" (dlg 7); tirar o mouse do deck recomeça. Desistir volta ao submenu e não custa estrela; num Match, perde aquele duelo e a partida segue. Online, o servidor dá a partida ao oponente.
  - Esc não sai mais do duelo nem do jokenpô. Continua valendo no duelo de desenvolvimento, depois de uma falha e com a conexão perdida.
- **Esc ou o botão direito pulam a fala do Joey** antes do duelo (segue para o jokenpô) e depois dele (volta ao submenu).
- **Botão direito volta** ao menu anterior em todas as telas, como no original. Dentro do duelo, o botão direito já cancela escolhas e recusa ativações: sair do duelo não pode depender dele.
- **Campo de texto** (`TextFieldModel`, `TextField`): cursor, clique, setas, Home/End, apagar letra ou palavra (Ctrl), colar e repetição de tecla. Usado pela U5; servirá à U4.
- **Carregamento de cartas:** as imagens originais não precisam de espera, porque uma página de 50 sai em cerca de 1 ms. O peso está nas faces HD do Enhanced, cerca de 8 ms por JPEG. Eles agora são decodificados em segundo plano, com prioridade para o que está na tela, e a página seguinte é adiantada. Enquanto isso, a carta original aparece com um pequeno indicador girando.

Status: `Concluído`. [Relato](history/UI.md#u5)

## U8 — Teclado e controle

<a id="u8"></a>

Pedido do mantenedor (24/12/2026), antes do primeiro release: jogar pelo teclado como no original, e com um controle simples.

- Como no original, as setas só levam o ponteiro, e confirmar e cancelar são os dois botões do mouse (`ControlsScreen.cs`). Nenhuma tela tem um
  caminho separado para o teclado.
- **Duelo:** a tabela de setas do original (`005AA490`, `NativeDuelKeyboard`). [Pesquisa](../../RE/docs/research/native-keyboard-2026-12-24.md)
- **Fase:** cancelar sem carta sob o ponteiro pergunta para onde vai o turno, como no original. Vale também para o botão direito do mouse.
- **Outras telas:** cada coisa clicável é anunciada ao ser desenhada (`Focusable`), e a seta vai à mais próxima naquela direção (`DirectionalFocus`).
  As listas rolam ao passar da última linha. Escolha nossa: estas telas já não são as do original.
- **Controle:** direcional ou alavanca esquerda, botão de baixo confirma, o da direita cancela, Start pergunta a fase.
- **Diferenças do original:** Backspace também cancela (pedido do mantenedor); as setas repetem quando seguradas; F1 a F4 não levam às pilhas,
  porque F2, F3 e F4 têm outro uso aqui.

Status: `Concluído` (24/12/2026). [Relato](history/UI.md#u8)

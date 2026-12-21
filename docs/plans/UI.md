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

Falta:
- **Deck:** a tela ainda é o inspetor provisório ("DECK INSPECTOR", "Reload", "Play this deck"); a [U4](#u4) a substitui.
- **Duelo:** o inventário do que resta está na [V48](VISUALS.md#v48).
- O F3 (depuração no duelo) e as telas `--review-*` não aparecem para o jogador e ficam, salvo pedido.

Status: `Parcial`. [Relato](history/UI.md#u1)

## U2 — Submenu Duel Mode completo

<a id="u2"></a>

A aparência fica como está ([V53](VISUALS.md#v53)). As opções passam a ser quatro:
- **Single Duel:** já abre o duelo contra a CPU.
- **Match Duel:** melhor de 3. Falta a partida em si: placar, quem começa cada duelo e troca com o Side Deck entre duelos (o `DeckFile` já lê a lista 2 como Side). Conferir as regras do original antes de implementar.
- **Replay Mode:** o App já toca `.ydr` do original no harness (`--replay-timing`). Falta a tela de escolha, os controles e gravar as partidas do próprio jogo.
- **2-Player Duel:** é o modo online; já abre a tela.
- A linha "Duelist Lv.", hoje cinza, não está no pedido: confirmar se sai.

Status: `Não iniciado`.

## U3 — Layout widescreen

<a id="u3"></a>

Hoje tudo é desenhado numa tela lógica de 800×600, ampliada para a janela. Deck Construction (U4) e Card List (U5) são as primeiras telas a ganhar layout largo.
- Definir a área lógica larga (ex. altura 600 e largura conforme a proporção) e como o mouse é convertido.
- As telas sem versão larga continuam em 4:3, centralizadas.
- O tabuleiro do duelo não faz parte deste item: mudar suas posições afeta a fidelidade e é decisão à parte.
- Os fundos originais são 4:3; falta decidir como preencher as laterais.

Status: `Não iniciado`.

## U4 — Deck Construction

<a id="u4"></a>

Interface parecida com a original (recursos em `j/deck_c` do DAT), adaptada para o widescreen (U3).
- **Busca** por nome num campo de texto (componente da [U7](#u7)).
- **Imagens** com indicador de carregamento ([U7](#u7)).
- **Formato de deck:** arquivo de texto com os nomes das cartas. O nome do deck é o nome do arquivo, e os arquivos ficam na pasta do usuário.

Proposta de formato, ainda a aprovar:

```
# Main
3 Baby Dragon
1 Time Wizard

# Fusion
1 Thousand Dragon

# Side
```

- Leitura tolerante: aceita `3 Nome`, `3x Nome` e nomes repetidos linha a linha, sem diferenciar maiúsculas. Um nome desconhecido é mostrado ao jogador, nunca descartado em silêncio.
- **Nomes repetidos no catálogo:** Kuriboh (57 e 1901) e Polymerization (1003 e 1034) têm dois registros cada. É preciso uma regra fixa de qual registro o nome escolhe.
- **YGOPRODeck:** o arquivo `.ydk` dele também é texto, mas guarda códigos numéricos, não nomes; o site tem à parte um "Export to List", cujo formato não foi conferido. Importar `.ydk` pode ser um extra. Só entram cartas do catálogo do jogo.
- O `.ydc` do original continua importável (`DeckFile`), para trazer decks antigos.
- Nome do deck vira nome de arquivo: tratar caracteres proibidos e confirmar antes de sobrescrever.
- Pasta proposta: `Documentos/YugiRE/decks` (visível para o jogador). O cache já usa `LocalApplicationData/YugiRE`.

Status: `Não iniciado`.

## U5 — Card List

<a id="u5"></a>

Mesmo tratamento da U4: layout largo, campo de busca e indicador de carregamento.
- Já existe: a tela usa os recursos originais (`j/list`), filtra por nome enquanto se digita e alterna entre todas e as do Joey.
- Falta: trocar a caixa "Search:" provisória pelo campo da [U7](#u7) e compartilhar grade, busca e carregamento com a U4.

Status: `Não iniciado`.

## U6 — Options

<a id="u6"></a>

Tela nova, sem seguir a original: as opções dela pouco interessam aqui.

Feito em 21/12/2026 (`OptionsScreen.cs`):
- **Velocidade do duelo:** 0,5× (normal) e 1× (speedy). A de 1,5× espera a [E8](ENHANCEMENTS.md#e8).
- **Joey:** completo, sem voz ou sem reações durante o duelo. Abertura e resultado continuam nos três casos.
- **Tela cheia:** na opção ou por F11 em qualquer tela (janela sem borda no tamanho do monitor).
- As escolhas ficam em `user/options.json`. A linha de comando vale mais, só naquela execução. O harness de replay, o console, as verificações e as telas de revisão ignoram o arquivo.

Falta:
- **Gráficos:** animações 3D ([E9](ENHANCEMENTS.md#e9), [E11](ENHANCEMENTS.md#e11)), shaders e partículas ([E10](ENHANCEMENTS.md#e10)), interpolação ([V61](VISUALS.md#v61)) e reações dinâmicas ([E7](ENHANCEMENTS.md#e7)), quando existirem.
- Escolher o Enhanced pela tela: hoje só por `--enhanced`, porque os recursos são carregados na abertura.
- Confirmar se o comportamento do Joey inclui a dificuldade da CPU.
- Volume de música, efeitos e voz: não foi pedido; sugestão.
- A pasta `user/` é relativa a onde o jogo é aberto. Definir a pasta do usuário junto com a [U4](#u4).

Status: `Parcial`. [Relato](history/UI.md#u6)

## U7 — Componentes comuns

<a id="u7"></a>

- **Botão direito volta** ao menu anterior em todas as telas, como no original. Feito no Duel Mode, na Card List e no deck; faltam o 2-Player Duel e as cenas de abertura. Dentro do duelo, o botão direito já cancela escolhas e recusa ativações: sair do duelo não pode depender dele.
- **Campo de texto:** foco, cursor, apagar, colar, repetição de tecla. Usado por U4 e U5.
- **Carregamento de imagens:** as cartas são lidas fora do desenho e aparecem quando prontas, com um pequeno indicador girando no lugar. O `DatResourceManager` já distribui cargas entre quadros; falta usá-lo nessas telas e decodificar em outra thread (o envio à placa de vídeo continua na principal). Prioridade para a página visível.

Status: `Parcial`.

# Histórico — trilha UI

<a id="e23"></a>

### 24/12/2026 — E23 alta definição em movimento e no verso

- Cada efeito da mesa buscava a miniatura do DAT por conta própria. `TableCard`/`DrawTableCard` dão a face HD, a miniatura enquanto ela não está pronta, ou o verso.
- O verso do pacote só precisa ter 200 pixels de largura ou mais; o jogo o leva à proporção da carta, arredonda os cantos e gera a miniatura.
- **Conferido** sob Xvfb: Monster Reborn em 1920×1080, do brilho ao repouso; verso grande e pequeno. O pacote desta máquina foi refeito.
- **Não conferido** em imagem: exclusão, fusão e equipamento com a carta HD.

<a id="e22"></a>

### 24/12/2026 — E22 lugar sorteado das reações; padrões

- **Conferido** sob Xvfb com mesa vazia, com três e com oito monstros: nenhuma carta coberta. Suíte: sorteio, mesa apertada, mesa cheia e botões.
- Enhanced e "Tall card" passaram a ser o padrão. Quem já tem `options.json` continua com o que está salvo.

<a id="e7"></a>

### 23/12/2026 — E7 reações ao lado do duelo

- Todo o duelo esperava por uma variável só, `liveReaction`. No modo novo ela fica vazia, e `StartLiveReaction` devolve se o duelo deve esperar: as esperas de ativação, invocação, posição, dano e destruição somem sem mudar o caminho original.
- A primeira versão cobria o fim do ATK do monstro da ponta e saía serrilhada. O quadro diminuiu, e o busto passou a ser montado em pixels inteiros do original e suavizado depois.
- **Conferido** sob Xvfb: 75 s de demonstração em "Tall card" com cinco reações, uma delas com duas falas; "Classic" em 800×600; transparência sob o mouse; recortes dos dez bustos; ordem das reações na suíte.
- **Não conferido:** o som (`--no-audio`), duelo online e uma partida jogada à mão.

<a id="e21"></a>

### 23/12/2026 — E21 pacotes de melhorias

- Três caminhos soltos (arte, template e sprites) viraram um só: `ResourcePacks` responde de qual pacote vem cada arquivo. `HdArtworkStore`, `CardTemplate` e `ResourceOverlay` perguntam a ele, em vez de abrir pastas.
- **Conferido** sob Xvfb: folha de revisão das faces lida só do `highrescards.zip`, idêntica pixel a pixel à anterior; lista com cinco pacotes, um deles quebrado: ligar, desligar, mudar a ordem e o que fica salvo; duelo com o pacote ligado e desligado. Suíte: nomes em qualquer caixa, pasta compactada inteira, zip inválido, leitura por várias threads.
- **Não conferido:** Windows, o botão que abre a pasta e um pacote real de sprites.

<a id="e20"></a>

### 23/12/2026 — E20 tudo carregado antes do duelo

- Medido quadro a quadro com um registro provisório, na GPU Intel por um Mutter sem tela: o tempo de cada quadro lento e o que carregou nele.
- `RasterFont` separa a parte lenta de uma fonte (feita em outra thread) do envio à placa. As imagens do modelo passaram a ser divididas entre as faces normais e as grandes.
- **Conferido:** folha de revisão com uma face de cada moldura e subtipo, idêntica pixel a pixel à anterior; menu → fala pulada → pedra-papel-tesoura → duelo; sem o modelo de carta, com a moldura simples; fechar o jogo logo ao abrir, durante a leitura.
- **Não conferido:** Windows, disco lento e duelo online.

### 23/12/2026 — E5, "[Spell Card]" no meio da faixa

O mantenedor notou o texto baixo demais. Ele ficava 12 pixels do modelo (1394 de largura) abaixo do meio entre a moldura do nome e a da arte, e o ícone, 6. Agora a posição sai da altura das maiúsculas da fonte (`TemplateText.CapitalMiddle`). Medido numa captura em 1920×1080, com Mystical Space Typhoon.

<a id="e18"></a>
<a id="e19"></a>

### 23/12/2026 — E18 texto nítido, E19 cursor vetorial e "Tall card" mais centralizado (E13)

- Quatro pedidos do mantenedor depois de jogar. O texto era montado para 800×600 e ampliado sem suavização; agora todo `DrawTextEx` do App passa por `DrawTextAt`, que pede a fonte no tamanho da tela e alinha ao pixel.
- **Cursor nos layouts:** `ActiveWindowCursorSprite` roda fora do deslocamento da mesa; a mão funcionava porque o resultado dela já estava guardado, o campo não.
- **Conferido** sob Xvfb em 1920×1080: pergunta de sim ou não, Options, montagem de deck, lista de cartas, replays, painel do Classic; balões "Set!!", "Summon!" e "Defense Position" com a mesa deslocada; F4. Sem Enhanced, Classic e Fast comparados com a versão anterior em duas cenas: nenhum pixel mudou. Os dezesseis cursores vistos lado a lado com os originais.
- **Não conferido:** os balões "Attack!", "Activate!" e "Flip Summon!" dentro de um duelo (só gerados à parte), Windows e placa de vídeo real.

<a id="e16"></a>
<a id="e17"></a>

### 22/12/2026 — E16 entrada da Invocação-Tributo, E17 cantos arredondados, "Tall card" (E13) e a mão sob o mouse (V62)

- Quatro pedidos do mantenedor e uma ideia de layout. A cena do E16 ocupa o lugar do voo da carta: a fila espera por ela como esperava pelo voo.
- **Cantos:** as faces HD são recortadas quando compostas; as imagens do DAT ganham uma cópia mais fina, que informa o tamanho nativo, para o canto não virar um pixel faltando. O verso pequeno é feito a partir do grande.
- **"Tall card":** só posições novas, numa classe.
- **Conferido** sob Xvfb: a cena dos dois lados; os cantos ampliados na mesa, na mão, no verso e no painel; "Tall card" em 1280×720 e 1280×800; a linha dos cinco layouts nas Options. **Não conferido:** som e placa de vídeo real.

<a id="e13"></a>

### 22/12/2026 — E13 layouts do duelo

- `DuelLayout` só dá posições; a mesa inteira é desenhada, e o mouse lido, alguns pixels para o lado (`CanvasShift`), sem mudar as coordenadas dela.
- `CardFaceRenderer.Scale` compõe as cartas maiores sem mudar o desenho.
- **Conferido** sob Xvfb: os quatro layouts em 1280×720, "Floating card" também em 800×600; F2 no duelo; Options; menu → abertura → pedra-papel-tesoura → duelo contra a CPU com "Full card"; lista do Monster Reborn; cena de batalha e reação do Joey com a mesa deslocada; "Large text" no Classic; marcas do Match Duel nos quatro. O Classic, comparado com a versão anterior em duas cenas, não mudou nenhum pixel, com e sem `--enhanced`. Suíte com verificação de que nada sai da tela nem cobre a mesa em cinco formatos de janela.
- **Teste longo:** três replays do original do início ao fim, a 1,5×, com a batalha 3D: `jam` em "Full card", `exodia2` em "Floating card" e `exodia` em "Large text". Nenhum erro no log.
- **Não conferido:** tela de resultado nos layouts novos, duelo online, placa de vídeo real e monitores mais largos que 16:9.

<a id="e12"></a>

### 22/12/2026 — E12 batalha em 3D e listas de seleção com cartas HD

- Pedidos do mantenedor depois de jogar. Cena única em `ShowcaseScreen.cs`, montada com o resultado que o Core calculou (`BattleCalculationObservation` ganhou `AttackerRemoved`, `FlipFollows` e `DamageBeforeFlip`; nenhuma regra mudou).
- Listas de seleção (Monster Reborn, Fusão, Cemitério, removidas do jogo): miniaturas em HD no Enhanced, e a carta sob o mouse vai para o painel de detalhe em qualquer perfil.
- **Conferido** sob Xvfb com `--duel-script`, quadro a quadro: destruir atacando, ser destruído, ataque direto, defesa virada que cai, defesa virada que resiste, Man-Eater Bug, e a pergunta de Mirror Force com alvo e sem alvo. Lista do Monster Reborn com quatro cartas.
- **Não conferido:** som (`--no-audio`), duelo inteiro contra a CPU, dois destruídos ao mesmo tempo, modo online e placa de vídeo real.

<a id="u1"></a>

### 21/12/2026 — U1 menu principal sem botões de depuração (e U7, botão direito)

- Saíram os três botões da raylib do menu principal. O console de laboratório abre só pela tecla. O duelo local e o de teste passaram a `--hotseat` e `--test-fixture`; saiu também o botão "Test fixture" da tela de deck.
- U7: o botão direito volta da Card List e da tela de deck ao menu, com o som de retorno.
- README: argumentos novos; corrigida a linha que dizia que o padrão era Classic (é Fast desde 14/12/2026).
- **Conferido** sob Xvfb com cliques e teclas simulados: menu, console pela tecla `'`, ida e volta das duas telas, clique no lugar dos botões antigos sem efeito, abertura dos dois duelos por argumento. Build da solução sem erros. Som não conferido (`--no-audio`).

<a id="u6"></a>

### 21/12/2026 — U6 primeiras opções

- A linha OPTIONS do menu abre a tela: velocidade 0,5×/1×, comportamento do Joey e tela cheia. F11 alterna a tela cheia em qualquer tela sem refazer o perfil, porque `SetStyle` limparia o cue em andamento num duelo.
- `EnhancedLookAndFeel` ganhou `SpeedOverride` (padrão 2, como antes), para a velocidade valer também com `--enhanced`.
- **Conferido** sob Xvfb com cliques e teclas simulados: cada escolha, arquivo salvo, releitura ao reabrir, volta pelo botão direito; tela cheia ligada na abertura e alternada por F11 num monitor de 1600×900; arquivo inválido ou corrompido cai no padrão com aviso. `chainlink-replay` com `user/options.json` em 0,5× e sem reações: tempos idênticos aos de antes.
- **Não conferido:** um duelo inteiro com cada escolha; o som e a voz; gerenciadores de janela reais (o Xvfb não tem um) e Windows.

<a id="u5"></a>

### 21/12/2026 — U5 Card List e U7 campo de texto e carregamento

- Busca, placa com o total, transparências, texto com as fontes do duelo e roda do mouse. O mantenedor apontou as transparências erradas e o conteúdo da placa, com uma captura do original.
- **Medido:** 50 miniaturas lidas do DAT em 1 ms e 50 imagens grandes em 5 ms; 50 JPEGs HD em 409 ms numa thread e 132 ms em três. Por isso o indicador só aparece no Enhanced.
- **Conferido** sob Xvfb com teclas e cliques simulados: busca, filtro do Joey, cursor no meio do texto, volta, tela no Enhanced com indicadores. A placa bate com a captura do mantenedor (350/350). Suíte com 51778 verificações.
- **Não conferido:** colar da área de transferência, repetição de tecla e a fluidez com uma GPU real (o Xvfb desenha por software).

<a id="u2"></a>

### 21/12/2026 — Estrelas contra o Joey e decks prontos (U2, U4)

- Placa "Duelist Lv." com as estrelas; placar salvo; os decks do Joey seguem as estrelas. Depois do resultado, o jogo volta ao submenu Duel Mode, onde a mudança aparece.
- 58 decks exportados em texto com nomes temáticos; `DeckSpec` lê nomes que começam com número, distingue artes ("Kuriboh 2") e grava.
- **Conferido:** ida e volta dos 58 decks idêntica aos arquivos do DAT; toda carta com nome é reencontrada pelo nome escrito; `--check-console-startup` cobre vitória, derrota, contagem única e duelo com console. Placa vista sob Xvfb com 6 estrelas, subindo e descendo (a mudança foi forçada numa compilação temporária). Suíte com 51792 verificações.
- **Não conferido:** uma partida inteira jogada à mão até o resultado.

### 22/12/2026 — U1 e V48 sobras do duelo

- Rodapé do duelo sem texto nem botão da raylib; detalhes na [V48](../VISUALS.md#v48). Replays, 20 duelos de fumaça e suíte sem mudança de resultado.

### 22/12/2026 — U6 gráficos pela tela de Options

- **Conferido** sob Xvfb: escolher alta definição, aviso, reabrir com cartas HD e efeitos ligados, sem linha de comando. `--classic` e `--enhanced` continuam valendo mais, só naquela execução.

<a id="e11"></a>

### 22/12/2026 — E11 cenas de ativação e batalha

- **Conferido:** replay `esgota-cartas` no App com as cenas ligadas: magias dos dois lados e quatro batalhas, quadro a quadro. Tempos do harness iguais aos de antes (`esgota-cartas-2`). `ShowcaseChecks`; suíte com 51846 verificações.
- **Não conferido:** batalha em que os dois monstros são destruídos, armadilha na corrente e duelo inteiro jogado à mão com as cenas ligadas.

<a id="e15"></a>

**22/12/2026 — E15, os outros doze tipos.** O mantenedor gostou dos cinco primeiros e pediu o resto: mais dez golpes. Pedras, presas, espinhos e insetos pediram um traço novo na base, `Facet`, uma forma cheia com lados retos. A água e o fogo do Fiend foram refeitos depois das primeiras filmagens: pareciam fios de luz e manchas. Nenhum tipo usa mais o estouro comum. Suíte com 52056 verificações.

**22/12/2026 — E15, golpe por tipo de monstro.** O mantenedor escolheu variar o ataque pelo tipo. Cinco golpes próprios e um comum, cada um uma classe que só descreve o que se vê; o App desenha todos do mesmo jeito. Na primeira versão a carta quebrava 4 updates depois do golpe e o número do dano o cobria; agora são 8 updates até o dano e 12 até a quebra. `BattleStrikeChecks`: nada fora do tempo, mesmo desenho para o mesmo instante, e todo golpe alcança a carta dos dois lados antes da quebra. Suíte com 52056 verificações.

<a id="e14"></a>

**22/12/2026 — E14, tremor da Invocação-Tributo, e o custo do E10.** O mantenedor pediu uma shockwave que sacudisse as cartas conforme a distância, mais forte com dois tributos. A primeira versão também ondulava a mesa; ele preferiu só as cartas. `DuelNormalSummon.Tributes` leva ao App quantos tributos foram pagos. O `--measure-effects` do App solta o limite de quadros e mede a mesa com e sem os efeitos; rodou na GPU integrada desta máquina, numa sessão gráfica à parte. `ShockwaveChecks`: toda carta volta ao lugar, sem salto no fim. Suíte com 52051 verificações.

**24/12/2026 — E14 e E16 refeitos.** O mantenedor explicou melhor a ideia: a carta elevada sobre o slot, a queda violenta, e a mesa levando um soco. Saíram a onda e o
empurrão lateral. A inclinação muda só a projeção do desenho (`LeaningCard`), então vale para a carta, os números e a moldura de seleção. Filmado sob Xvfb com um e dois
tributos: o lado do oponente termina com diferença zero contra o quadro final. Do lado do Joey a carta é mostrada de
pé para o jogador e volta à posição dele antes de cair. **Não conferido:** o som (não há um próprio para a batida).

<a id="e10"></a>

### 22/12/2026 — E10 luz e partículas

- **Conferido:** ativação, invocação e Flip Summon do replay `jam`, quadro a quadro, no App com os efeitos ligados nas Options; limites e duração das partículas (`SparkFieldChecks`). Suíte com 51842 verificações.
- **Não conferido:** impacto de ataque e destruição em captura; custo por quadro numa placa de vídeo real (o Xvfb desenha por software).

<a id="e9"></a>

### 22/12/2026 — E9 virada das cartas em 3D

- Primeira versão girava a carta pelo centro; o mantenedor apontou que ela precisa respeitar a mesa e que há casos diferentes (ataque, defesa e só virar). Refeita com o eixo pela média das posições.
- **Conferido:** começo e fim idênticos ao original em sete combinações, nenhum ponto abaixo da mesa e sombra no ponto de apoio (`TurningCardChecks`); quadros do replay `jam` no Enhanced (Flip Summon e virada em defesa); tempos do replay `esgota-cartas-2` no Enhanced iguais aos do Fast sem o efeito (11947 quadros).
- **Não conferido:** virada de magia Set e de carta vinda da mão em captura; aparência em movimento numa tela real.

<a id="u3"></a>

### 21/12/2026 — U3 telas largas

- Largura lógica por tela, trocada só entre quadros; mouse, recorte e canvas do Enhanced acompanham.
- **Conferido** sob Xvfb: 1280×720 com deck importado, clique duplo, arrasto para o Side Deck e para fora, ordenação, rolagem e Enhanced; Card List com 14 colunas; 1280×800 com a mala de uma coluna; 800×600 igual a antes; volta ao menu em 4:3.
- **Não conferido:** monitor real, Windows e proporções acima de 16:9 (o código limita a 16:9 e centraliza).

### 21/12/2026 — U2 Replay Mode

- Gravação pelas jogadas admitidas na fila (`IntentAdmitted`, da trilha online) e reprodução pela mesma API, com a apresentação normal do duelo.
- **Conferido:** 12 duelos com decks sorteados entre todas as cartas, gravados em texto e refeitos, terminam com o mesmo hash de estado (com o DAT); 3 com monstros normais, sem o DAT, no CI. Sob Xvfb: dois duelos perdidos encerrando os turnos, pergunta, salvar, lista, replay até o mesmo final, pausa e volta. Suíte com 51830 verificações.
- **Replays do original na tela:** o mesmo executor do harness, um passo do duelo por vez, com o relógio real. `esgota-cartas-2` visto do começo ao "YOU WIN" a 1,5×, com pausa, saída no meio e reabertura; arquivo inválido recusado. No harness, os tempos desse replay continuam iguais.
- **Não conferido:** os outros sete `.ydr` na tela; replay de uma partida longa jogada à mão, com escolhas em janelas; replay de um duelo de Match na tela.

### 21/12/2026 — U2 Match Duel

- Partida de até três duelos, do menu ao resultado, com quadro, Card Swap e escolha de quem começa. Desistir virou um comando comum da fila (`SurrenderIntent`), usado só no Match.
- O letreiro de vitória ou derrota passou a escurecer o tabuleiro, como no original, também no Single Duel (lá, visto só no Match; o objeto é o mesmo).
- A música do Match é a do original (`m_duel3`).
- **Conferido** sob Xvfb com cliques simulados: partida perdida por duas desistências e vencida por dano de console, troca desequilibrada recusada, clique duplo e arrasto, porta, Joey escolhendo depois de perder, volta ao submenu. O quadro parado difere do original em até 12 de 255 por canal, a profundidade de cor da captura. `MatchDuelChecks`; `--check-console-startup` cobre as estrelas da partida; suíte com 51822 verificações; replays e 20 duelos de fumaça idênticos.
- **Não conferido:** uma partida jogada à mão até o fim, o terceiro duelo e o empate na tela (só nos testes), e o som.

### 21/12/2026 — U7 desistir pelo deck e pular as falas

- Dois cliques no próprio deck, com o cursor e a pergunta do jogo; Esc deixa de abandonar o duelo e passa a pular as falas do Joey.
- **Conferido** sob Xvfb, em duelo contra a CPU: Esc na abertura leva ao jokenpô; cursor "Surrender" depois do primeiro clique e normal de novo ao sair do deck; pergunta no segundo clique; "yes" volta ao submenu com as mesmas estrelas e sem gravar placar.
- **Não conferido:** desistência online. (Esc na fala do resultado foi visto depois, junto com o Match.)

<a id="u4"></a>

### 21/12/2026 — U4 tela Deck Construction

- Tela completa em 4:3 sobre a arte original; editor, biblioteca de decks e deck escolhido para o duelo.
- **Giro da carta:** três trocas gravadas no original a cerca de 400 quadros por segundo. Larguras 200, 196, 184, 166, 141, 111, 76, 39, 0 e de volta, 16 updates; a transparência é um ajuste (cos^0,8). O texto troca na hora (não verificado no original).
- **Defeito geral corrigido:** a tela intermediária era misturada, e não copiada, para a janela. Todo desenho translúcido do jogo (avisos sumindo, brilhos, sombras) saía mais escuro. Medido: visto (25, 34, 38), esperado (29, 37, 42); depois da correção (28, 37, 42).
- **Conferido** sob Xvfb com teclas e cliques simulados: importar, buscar, clique duplo, arrastar para o Side Deck e para a mala, limite de cópias, ordenação, gaveta, salvar, sobrescrever, sair com mudanças, deck inválido recusado no duelo e o Enhanced. `DeckEditorChecks`; suíte com 51809 verificações.
- **Não conferido:** uso prolongado à mão; deck de 80 cartas na tela; duelo online com o deck escolhido.

<a id="u8"></a>

### 24/12/2026 — U8 teclado e controle

- O mapa de teclas, as setas do duelo e a pergunta de fase foram lidos no executável e vistos no original sob Proton.
- **Conferido** sob Xvfb só com teclas: menu, Options, Card List, montagem de deck com busca, abertura, pedra, papel e tesoura, invocar, trocar Summon
  por Set, encerrar o turno. A 800×600 o ponteiro parou no mesmo pixel que no original, nas casas comparadas.
- **Conferido** com um controle virtual do Linux (Xbox 360): do menu ao duelo, invocar, entrar na Battle Phase, mirar, cancelar,
  atacar, ver o cemitério e encerrar o turno.
- `KeyboardNavigationChecks`: a tabela da mesa e a navegação por proximidade. Suíte com 52273 verificações; 60 de 60 duelos de fumaça e os 8 replays
  do original como antes.
- **Não conferido:** um controle de verdade, Windows, e as janelas de escolha de cartas pelas setas novas.

### 24/12/2026 — E24 textos das cartas em outro idioma

- Pedido do mantenedor: trocar nome e descrição por um `.zip`. Nada de raspar páginas: a API pública do site responde todas as cartas de um idioma de uma vez.
- Todas as letras dos 978 textos existem nas fontes da carta. Testes E24 em `ResourcePackChecks`.
- **Não conferido:** os textos carta a carta contra as regras daqui; francês, alemão e italiano, que só passam pelo mesmo caminho.

### 25/12/2026 — E22 reações no lado de quem reage

- O sorteio passou a valer só na metade da mesa de quem reage; antes era a mesa toda. Por ora só o adversário tem persona, então sempre a de cima.

### 27/12/2026 — E19 mão do clique; pastas prontas para os pacotes

- Notado pelo mantenedor: com o botão apertado, o cursor em HD era a mesma mão deslocada. Redesenhada sobre `cursor01.yga`. O sinal de proibido
  perdeu a sombra, que o original não tem. A sombra preta que o original pinta entre o indicador e os dedos ficou de fora, a pedido do mantenedor.
- O jogo cria `packs/` e `decks/` na pasta do usuário e `YAMI/packs` em `%appdata%` e `%localappdata%`, e lê pacotes das três. Os arquivos da versão já
  trazem `user/packs` e `user/decks`. A pasta comum chama-se só `YAMI`; a antiga, `YugiRE`, não é mais procurada.
- `tools/upscale`: registrado o hash do Real-ESRGAN para Windows, sem o qual o script parava na primeira execução; `-Prefix` aceita uma lista com `-File`.
- **Não conferido:** `upscale_sprites.ps1` no Windows.

### 27/12/2026 — U6 só o F4; tela cheia no Windows

- Pedido do mantenedor: um amigo podia ligar um modo errado sem querer. As escolhas soltas saíram das Options e do arquivo; um `options.json` antigo com elas é lido sem efeito.
- **Alt+Tab:** a versão Windows sob Proton, com uma sonda em `GetWindowLong`: antes `WS_EX_TOPMOST` ligado, agora desligado, com a janela ainda em 0,0–1280×800.
- **Não conferido:** Alt+Tab num Windows de verdade.

<a id="e25"></a>

### 27/12/2026 — E25 sons em pacotes

- Conferido com um pacote de tons puros e a saída de áudio gravada: música `.ogg` no menu, efeito `.mp3` ao confirmar, F4 volta à música do original e um `.ogg` quebrado cai no original.
- **Não conferido:** `tribute_impact` ouvido num duelo.

### 27/12/2026 — U1 teclas de desenvolvimento só com `--dev`

- O F6 pausava o duelo sem aviso na tela, e os botões do F3 saíam do duelo sem perguntar. Pedido do mantenedor.

### 27/12/2026 — `tools/upscale`: placa que devolve lixo

- O pacote feito pelo mantenedor no Windows saiu com cerca de 1190 imagens de ruído ou pretas, sem erro: só o modelo `realesrgan-x4plus-anime`; as 15 do
  `realesrgan-x4plus` saíram certas. A causa: o driver derruba a placa no meio (`vkQueueSubmit failed -4`, device lost, numa RTX 3060 Ti) e o que vem depois sai como lixo.
- Os scripts passaram a comparar cada resultado com a origem (bons até 0,09 de RMSE nas medidas; limite 0,2), e o do Windows troca de modelo sozinho.
- Na segunda tentativa do mantenedor, nove imagens de teste saíram boas e as mesmas nove saíram quebradas na leva de 1194: o defeito é da leva grande, não do modelo.
  O `.ps1` passou a trabalhar em lotes de 24, conferidos um a um, e a refazer só o que falhou.
- **Conferido** com o `.ps1` rodando no PowerShell do Linux e um Real-ESRGAN que estraga as levas grandes e duas imagens no modelo "anime". No Windows, 1029 de 1209 imagens boas; quase todas as que faltaram são pequenas.
  O pacote completo saiu do Linux, com as 15 do campo vindas do Windows; menu, lista de cartas e duelo vistos em 1920×1080 com ele.
  O pacote completo foi feito no Linux, com as 15 do campo vindas do Windows.

### 27/12/2026 — E21 pacotes ao lado do executável

- Ao abrir, o jogo leva para `user/packs/` os `.zip` ao lado dele que forem pacotes (ideia do mantenedor, para a primeira vez; vale sempre, porque um pacote pode chegar depois). Outros `.zip`,
  como o da própria versão, ficam onde estão.

### 27/12/2026 — U8 sem som nas setas, e o botão direito

- **Som:** o mantenedor ouvia um "ding" a cada tecla. Era `cursor.wav`, tocado nas setas. No original, `0044EF40` ignora os códigos 0, 1 e 2; só a tela de dois jogadores e o pedra, papel e tesoura pedem
  `0x10000000` direto. O som saiu das setas na mesa, nos menus e nas janelas, e também do clique nas janelas de posição e de ícones e da desistência de uma escolha.
- **Botão direito** no original sob Proton: pergunta para onde vai o turno na mesa vazia e não faz nada sobre monstro sem ação, Deck, Cemitério ou Fusion Deck. No App, só uma carta com ação fica com o
  botão; nos outros lugares ele pergunta. É uma diferença proposital.

<a id="e26"></a>

### 28/12/2026 — E26 carta alta nas listas

- Conferido em imagem sob Xvfb: Card List em 1280×720, 1920×1080 e 4:3; Deck Construction em 16:9 e 16:10, com cartas no deck, a janela EXPORT aberta e a BACK acesa; F4 na Card List.
- O texto da Blue-Eyes Toon Dragon (548 letras em português, um dos mais longos) cabe na carta e se lê em 1080p.
- As setas do teclado agora guardam o lugar das cartas já com o deslocamento da tela. Testado nas duas telas.
- Fundo: tijolos e parede das próprias artes `kabegami_l_e.bmp` e `list_bg.bmp`, repetidos ou esticados atrás da carta.

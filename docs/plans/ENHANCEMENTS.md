# ENHANCEMENTS — look and feel Enhanced

**Objetivo:** melhorias de apresentação do modo `--enhanced`. Por definição ficam **fora da fidelidade nativa**, e o Classic não muda. Desde 24/12/2026 é o padrão do jogo (mantenedor); Options → Graphics volta ao original. Medições, verificações e roteiros continuam no original. A ordem dos comandos e o resultado lógico são os mesmos; só mudam os recursos, a resolução e a velocidade de apresentação.

O assembly `YAMI.LookAndFeel.Enhanced` sobrescreve, por herança, os recursos do look and feel original. A trilha foi criada em 11/12/2026, a pedido do mantenedor, a partir do V49 da trilha VISUALS, que agora só aponta para cá. O histórico das fatias fica em [history/ENHANCEMENTS.md](history/ENHANCEMENTS.md).

Decisões do mantenedor (11/12/2026):
- canvas escalado, não overlay;
- o Enhanced referencia Raylib;
- atributo e tipo do frame são decodificados do DAT, não do JSON do ygoprodeck.

## E1

<a id="e1"></a>

**Assembly Enhanced e canvas escalado.**

`EnhancedLookAndFeel : DuelLookAndFeel` tem `Name` "Enhanced" e `Speed` 2 (Fast por padrão, pedido do mantenedor). `MaxCanvasScale`, `ArtworkDirectory`, `SpriteOverlayDirectory`, `OverridesResource`, `CreateResourceOverlay` e `CreateCardFaces` são virtuais.

No App:
- `--enhanced` tem precedência sobre `--fast`, `--instant` e `--mute-joey`: respeita o mute e avisa que ignora `--instant`;
- `--window-scale=N` escala a janela;
- o canvas passa a 800k×600k, onde k é a escala da janela, até 4, com `Camera2D`;
- coordenadas lógicas, mouse e assets DAT (filtro point) não mudam;
- a tesoura passa por `BeginLogicalScissor`;
- `--check-console-startup` cobre o tipo, os 60 ups, a precedência e o mute.

O caminho Classic não cria câmera nem renderer.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e1)

## E2

<a id="e2"></a>

**Cartas em alta definição: frame em código e arte do ygoprodeck.**

`CardFaceRenderer` desenha o frame da carta. Cada etapa é virtual:
- frame;
- nome;
- atributo (kanji);
- estrelas;
- linha de Magia/Armadilha com o ícone do subtipo;
- arte (cover-fit);
- caixa de texto, com ajuste de fonte e ATK/DEF.

Os dados vêm só do DAT. `CardFaceModel` usa:
- a classe (tipo e `NativeDetailPanel.TypeLine`);
- o subtipo, nos bits 17-19;
- o atributo, nos bits 29-31 (00402650);
- nível, ATK/DEF e texto;
- `monster-subtypes.json`, para Normal, Efeito, Fusão e Ritual.

"Token" no nome dá o frame de ficha.

Cada face é composta uma vez:
- numa textura 472×688 com mipmaps;
- fora do passe do canvas (`ComposePending` antes de `BeginTextureMode`, orçamento de 8 ms);
- com cache LRU de 160 faces.

A face HD aparece na mão, no campo, no painel de detalhe, na lista de cartas e na viagem de invocação. Sem arte HD, a carta mostra a imagem DAT. Fontes só do sistema: Liberation, Times ou Arial; o kanji do atributo usa uma fonte japonesa do sistema ou, na falta dela, o nome em inglês.

Arte, pela ferramenta `YAMI.Tools hd-art`:
- `hd-art map` casa os nomes do DAT com o `cardinfo.php` e grava `docs/cards/hd-art-passcodes.json`;
  - o `?misc=yes` só fornece os nomes beta;
  - 1109 de 1110 cartas mapeadas, com 21 correções manuais em `hd-art-overrides.json`.
- A face usa o passcode canônico, que é a primeira impressão e a arte mais antiga. Todas as variantes estão no mapa e no cache (1177 imagens).
- `hd-art fetch` baixa `cards_cropped/<passcode>.jpg` para `<LocalApplicationData>/YAMI/hd-art`, a no máximo 10 req/s; o cache nunca é versionado.
- `--hd-art=DIR` troca o cache.
- `--hd-card-review=OUT.png [--hd-card-ids=...]` gera uma folha de revisão sem abrir tela.

Limitações:
- Alguns efeitos ainda desenham a miniatura DAT: pose de campo, quebra, banimento, equipamento, fusão, lista de seleção e banco aleatório.
- Os IDs alternativos do Joey (+2000, 1210) usam a arte mais antiga.
- 1903 "Glory of the King's Hand" fica sem arte HD.
- Os ícones e rótulos dos tipos de Magia/Armadilha não foram conferidos contra cartas reais.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e2)

## E3

<a id="e3"></a>

**Sprites de `data/` com precedência sobre o data.dat.** Desde o [E21](#e21), os sprites vêm dos pacotes, e `data/` é a pasta solta de quem está criando um.

`ResourceOverlay` (Core) está ligado ao `Archive.Read`. Com `--enhanced`, o diretório `data/` vale sobre as entradas `.bmp`/`.yga` do data.dat que tenham o mesmo caminho, sem diferenciar caixa:
- `data/` fica no diretório de trabalho; `--data-overlay=DIR` troca o diretório;
- o arquivo é a entrada decodificada, como `YAMI.Tools dat extract` grava, então as chaves de cor, as intensidades e o decodificador YGA nativos continuam valendo;
- manifestos e caminhos que não existem no DAT não são trocados.

Na partida, o App lista os sprites trocados e avisa quando um BMP tem tamanho diferente do original; ele é desenhado no próprio tamanho. `/data/` está no `.gitignore`.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e3)

## E4

<a id="e4"></a>

**Sprites ampliados na geometria nativa e pipeline reproduzível.**

Um PNG no caminho de um BMP do overlay troca a textura quando é um múltiplo uniforme inteiro ≥ 2 do original (±1 px):
- O `Texture2D` informa as dimensões nativas. Como o raylib normaliza o UV por Width/Height, retângulos, células de atlas e vértices continuam nativos e só a densidade de texels cresce.
- O alpha é a máscara nativa reamostrada (bilinear), salvo se o PNG tiver alpha próprio.
- A intensidade dos números de campo é reaplicada.
- Mipmaps com filtro trilinear.
- As máscaras de clique continuam nativas.

Pipeline em `tools/upscale/` (ver o [README](../../tools/upscale/README.md)):
- `upscale_sprites.sh` (Linux) e `upscale_sprites.ps1` (Windows);
- Real-ESRGAN ncnn Vulkan v0.2.5.0 fixado por SHA-256; o hash do zip Windows é fixado no primeiro uso;
- a entrada é exportada pelo próprio App (`--export-upscale-input=DIR --sprite-prefix=P`), com as regras de transparência do jogo e sangria das bordas;
- regras por sprite em `sprites.conf`;
- 4× uma vez por modelo, depois redução Lanczos ao múltiplo exato;
- manifesto com hashes. Duas execuções deram hashes iguais.

Limitações:
- YGA ampliados (animações empacotadas) e texturas compostas em tempo de execução (`AffectTexture`) não são cobertos.
- O `realesrgan-x4plus` alisa demais o granulado da pedra do tabuleiro; a escolha estética está em aberto.
- O script `.ps1` ainda não foi executado.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e4)

## E5

<a id="e5"></a>

**Faces com o template de carta impressa (estilo ygoprodeck).**

Pedido do mantenedor (16/12/2026): as faces HD devem parecer cartas reais montadas num card maker como o do ygoprodeck, com os mesmos fundos, ícones e fontes.

- Fonte dos recursos: `kooriookami/yugioh-card` (código MIT), commit fixado `085245a3` (12/07/2025), o último com fontes WOFF 1.0, já com a correção da `ygo-en-race`.
- `YAMI.Tools card-template fetch` baixa 24 imagens e 5 fontes para um cache local nunca versionado (`<LocalApplicationData>/YAMI/card-template`, ou `--cache DIR`), como o `hd-art fetch`. As imagens incluem os 7 frames, a máscara da arte, a estrela, os 6 ícones de subtipo, os 8 atributos `-en` e a régua `atk-def.svg`. `WoffToSfnt` converte WOFF em OTF/TTF para o raylib (zlib por tabela e diretório refeito).
- `CardTemplate` e `TemplateAssets` carregam o cache na primeira composição. `DrawTemplateFace` segue o layout inglês do card maker (`yugioh-card/index.ts` e `en-style`, em coordenadas 1394×2031 escaladas para 472×688): frame, nome, atributo, estrelas ou `[Spell Card]`/`[Trap Card]` com o ícone, arte sob a máscara, linha de tipo, texto justificado (itálico na carta Normal) e ATK/DEF.
- Texto: uma linha longa é comprimida na horizontal (como o `CompressText`); o corpo cai de 42 para 36 e depois é comprimido. `TemplateFont` lê `head`/`hhea` e converte o tamanho em em do canvas para o tamanho por ascent−descent do raylib (sem isso, os dígitos de ATK/DEF saíam 1,17× maiores e o corpo 1,34× menor). `lineHeight` de 1,15 no nome e no rótulo (padrão do `CompressText`), 1,02 no tipo e no corpo e 1,4 em ATK/DEF (o `Text` do Leafer usa 1,5; 1,4 alinha os números à base de "ATK/").
- `SvgPathRaster` rasteriza a régua de ATK/DEF na CPU (M/L/C/Z, par-ímpar, 4×4 amostras).
- Sem o cache completo, ou se uma fonte ou imagem falhar ao carregar, a face mantém o frame procedural do E2.

Status: `Concluído` (16/12/2026). [Relato](history/ENHANCEMENTS.md#e5)

## E6

<a id="e6"></a>

**F4 alterna entre Enhanced e clássico durante o jogo.**

Com `--enhanced`, F4 troca só os recursos: o `ResourceOverlay` é pausado, as faces HD deixam de ser desenhadas e o canvas volta a 800×600 (filtro point, `canvasZoom` 1). O relógio de apresentação não muda: Enhanced e o Fast padrão já usam `Speed` 2 e 60 ups, e `SetStyle` não é chamado, porque ele limparia o cue em andamento.

Desde 27/12/2026 é a única escolha de visual do jogador ([U6](UI.md#u6)): troca também o movimento suave e os sons, e um aviso diz qual ficou. As opções separadas citadas nos itens abaixo não estão mais na tela.

Cache: uma entrada substituída pelo overlay ganha o sufixo `#classic` enquanto o overlay está pausado (`DatGraphics.Variant`, `ResourceOverlay.Replaces`). As duas variantes ficam em cache, nenhuma textura em uso é descarregada, e a variante clássica não conta como carga tardia de arte no duelo.

Limitação: sem `--enhanced` na partida, o F4 não faz nada, porque o overlay, as faces e o canvas escalado são criados só no início.

Status: `Concluído` (16/12/2026). [Relato](history/ENHANCEMENTS.md#e6)

## E7

<a id="e7"></a>

**Reações ao lado do duelo: feito** (23/12/2026; ideia do mantenedor, 17/12/2026; `SideReactions.cs`, `SideReactionScreen.cs`). O adversário reage num quadro inclinado, como um painel de quadrinho, e o duelo não para.
- **O que aparece:** o rosto, recortado do busto original, com os olhos, a boca e os fundos animados de sempre. A voz é a mesma.
- **Onde:** num lugar sorteado da mesa, sem carta embaixo ([E22](#e22)). Com o mouse em cima, o quadro fica transparente.
- **Uma de cada vez:** se outra reação chega, espera a atual terminar. Só a mais recente espera, e desiste depois de 2 s, para não comentar algo que já passou. Uma reação só de voz dá lugar a uma com imagem.
- **Quem decide** continua sendo a persona (YAMI.AI) ou os cues do servidor; mudou só a apresentação.
- **Continuam parando o duelo:** a fala de abertura, a do resultado e as cenas de tela cheia de duas invocações do Joey (V54), a do Red-Eyes entre elas. As do Kaiba e do Yugi vêm para o quadro ([I08](AI.md#i08)), na frente do que ele estiver dizendo.
- Ao lado no Enhanced, parando no perfil original; F4 volta ao original.
- As imagens dos bustos são carregadas no menu, com o resto do que todo duelo usa ([E20](#e20)).

Aberto: mostrar também a persona do próprio jogador no online ([O07](ONLINE.md#o07)), que depende dos arquivos dos outros jogos.

Status: `Concluído`. [Relato](history/UI.md#e7)

## E8

<a id="e8"></a>

**Velocidade do duelo configurável** (pedido do mantenedor, 21/12/2026). Escala combinada: 0,5× = normal (o Classic de hoje, 30 updates/s); 1× = speedy (o Fast de hoje, 60 updates/s, a base); 1,5× = 90 updates/s.
- Escolha na [U6](UI.md#u6) ou por `--speed=0.5|1|1.5`. A linha de comando vale só naquela execução.
- A 1,5×, o passo fixo da [V61](VISUALS.md#v61) roda a 90 Hz, e as durações nativas em updates não mudam.
- As falas tocam em tempo real e seguram as reações: não encurtam com a velocidade.
- O modo mais dramático (mais espaço entre os acontecimentos) é outra coisa e está anotado na V61.
- **Conferido** no `chainlink-replay`: a 1,5× a sequência de comandos é idêntica à de 1×, e 411 dos 435 comandos duram o mesmo número de updates; os outros são comandos com reação falada do Joey. De 209,8 s para 155,5 s.
- **Não conferido:** ouvir e jogar uma partida inteira a 1,5×.

Status: `Concluído` (21/12/2026).

## E9

<a id="e9"></a>

**Viradas em 3D: feito** (22/12/2026; `TurningCard`, `TurningCardScreen.cs`). A carta vira em perspectiva, nos mesmos updates do original.
- **A mesa é sólida** (mantenedor): a carta não gira em torno do próprio centro. Ela se ergue com a borda ou o canto mais baixo sempre apoiado na mesa, e a sombra encosta nesse ponto.
- **Três movimentos, uma regra** (mantenedor): a virada é meia volta em torno de uma reta da mesa, a média entre a posição inicial e a final.
  - Carta em pé (magia, armadilha): tomba sobre a borda lateral.
  - Monstro que só vira, em defesa: tomba sobre a borda de baixo, ainda deitado.
  - Flip Summon: tomba pelo canto, na diagonal, e já chega em pé, em ataque.
  - Mudar de posição sem virar continua sendo o giro plano do original.
- Vale para as cartas na mesa e para as que viram viajando da mão. No Enhanced, a face é a HD (antes, a virada mostrava a miniatura do DAT).
- **Botões de fase:** ficam com os nove quadros do original, que já mostram a placa girando dentro da moldura.
- Ligado no Enhanced; nas Options ("Card turns") pode ser ligado também no Classic. F4 mostra o original.
- Sem shader: a carta é desenhada em células pequenas. A altura do olho, a inclinação e a sombra são escolhas nossas.

Status: `Concluído`. [Relato](history/UI.md#e9)

## E10

<a id="e10"></a>

**Iluminação e partículas leves: primeira parte feita** (22/12/2026; `SparkField`, `LightEffectsScreen.cs`).
- **Faixa de luz** que atravessa a carta ao ser ativada (logo depois do clarão original) ou invocada.
- **Partículas:** pontos que sobem da carta ativada, poeira em volta da invocada, faíscas no impacto do ataque e brasas na destruição. No máximo 320, com fim em menos de um segundo.
- Luz somada sobre a mesa pronta, com texturas geradas no início. **Sem shader:** não há o que falhar ao compilar.
- Nada no duelo espera por eles; seguem a velocidade e a pausa.
- Ligado no Enhanced; nas Options ("Light effects") pode ser ligado também no Classic. F4 desliga.

**Custo** (22/12/2026, `RE/scripts/measure_effects.sh`): numa GPU integrada Intel (Alder Lake-N), com os 320 pontos e o tremor do E14 sem parar, até 0,1 ms por quadro, 0,5% do tempo de um quadro a 60 Hz.

| Janela | Só a mesa | Luz no máximo | Tremor | Os dois |
| --- | --- | --- | --- | --- |
| 1440×1041 (tela 1080p) | 2,52 ms | +0,04 | −0,03 | +0,02 |
| 2880×2121 (tela 4K) | 10,78 ms | +0,09 | +0,01 | +0,04 |

A diferença fica dentro da variação entre medidas. O que pesa em 4K é a própria mesa ampliada. O tempo é o do mais lento entre processador e placa, com o limite de quadros solto.

Ideias, se fizerem falta: luz que segue o cursor na carta em destaque e reflexo conforme a inclinação durante a virada (E9).

Status: `Concluído`. [Relato](history/UI.md#e10)

## E11

<a id="e11"></a>

**Animações extras de ativação e batalha: feito** (22/12/2026; `Showcase.cs`, `ShowcaseScreen.cs`).
- **Ativação de Magia ou Armadilha:** a carta sobe da zona até o meio da tela, grande, e volta; a do oponente gira no caminho e fica de frente para o jogador. 44 updates (0,7 s a 1×).
- **Batalha:** quando ela destrói um monstro, as duas cartas entram grandes, a atacante bate e a destruída se despedaça. 78 updates (1,3 s a 1×). A carta que quebra é a que o Core destruiu, não a de menor ATK; se forem as duas, quebram as duas.
- Sem destruição não há cena de batalha.
- A fila espera por elas, como espera pelas reações do Joey. Por isso nunca entram no harness de tempo (A11).
- Ligadas no Enhanced; nas Options ("Extra scenes") podem ser ligadas também no Classic. F4 desliga.

A cena de batalha foi ampliada pelo [E12](#e12). Ideia, se fizer falta: uma cena para efeitos de monstro.

Status: `Concluído`. [Relato](history/UI.md#e11)

## E12

<a id="e12"></a>

**Batalha inteira em 3D: feito** (22/12/2026; pedido do mantenedor depois de jogar).
- **Sem o voo da espada.** Escolhido o alvo, a cena começa. As espadas continuam na mesa como marca de quem pode atacar.
- A cena vale para **toda** batalha, com ou sem destruição, e para o ataque direto. Mostra o ATK ou a DEF que contam, já com bônus, e os pontos de vida perdidos sobre a carta de quem os perde.
- **Monstro em defesa** aparece deitado. Se estava virado para baixo, entra de costas, tomba para cima ainda em defesa e só então recebe o golpe (mais 34 updates).
- O monstro que se despedaça na cena não explode de novo na mesa. Se ainda tem um efeito FLIP a resolver (Man-Eater Bug), ele volta à mesa, resolve e sai com a explosão original.
- **Quando alguém pode responder** com uma armadilha, as duas cartas ficam acima da pergunta, com a espada apontando o alvo. No Classic, como no original, o ataque só aparece depois da resposta.
- Mesma opção do E11 ("Extra scenes"); F4 volta ao ataque original.

Status: `Concluído`. [Relato](history/UI.md#e12)

## E13

<a id="e13"></a>

**Layouts do duelo: feito** (22/12/2026; pedido do mantenedor). O campo é sempre o do original; muda o que fica em volta. Só **Classic** e **Tall card** são oferecidos (mantenedor, 24/12/2026); os outros continuam no código e nos testes (`ShelvedLayouts`). Escolha nas Options ("Duel layout") ou com **F2 durante o duelo**, que troca na hora e salva.

| Layout | O que é | Precisa do Enhanced |
| --- | --- | --- |
| **Classic** (padrão fora do Enhanced) | A tela do original, pelo mesmo caminho de antes | não |
| **Tall card** (padrão do Enhanced) | Pontos de vida em cima e embaixo, como no original, e entre eles a carta no maior tamanho que cabe; sem a descrição. O painel tem a largura da carta, e a sobra da tela vai para o outro lado, com tijolos: a mesa fica perto do meio | sim |
| **Full card** | A carta na altura inteira da tela, para ler nela mesma; pontos de vida em barras em pé ao lado | sim |
| **Floating card** | Só a mesa e as duas barras; a carta sob o mouse sobe grande do lado oposto, depois de 0,35 s. Um clique a guarda. | sim |
| **Large text** | Carta do tamanho original e o texto ao lado em letra grande | não |

- "Full card" e "Large text" são 16:9; em janela 4:3 sobram faixas pretas. "Floating card" se ajusta de 4:3 a 16:9, e "Tall card" de 16:10 a 16:9.
- As cartas desses layouts são compostas ao dobro do tamanho (`CreateLargeCardFaces`), para o texto continuar nítido em tela cheia.
- **Para criar outro:** uma classe que deriva de `DuelLayout` (`YAMI.LookAndFeel/Board`) e devolve posições, listada em `DuelLookAndFeel.Layouts`; `DefaultLayout` diz qual vale sem escolha. O Enhanced sobrescreve essa lista (`EnhancedDuelLayouts.cs`). O App só desenha (`DuelLayoutScreen.cs`), com a arte do painel original.
- O harness de tempo (A11) usa sempre o Classic.

Ideias, se fizerem falta: histórico das jogadas no espaço livre do "Large text" e do "Floating card" em 16:9.

Status: `Concluído`. [Relato](history/UI.md#e13)

## E14

<a id="e14"></a>

**Soco na mesa da Invocação-Tributo: feito** (24/12/2026; refeito a pedido do mantenedor; `TableBlow.cs`, `TableBlowScreen.cs`).
- Quando o monstro invocado com tributo cai, é como um soco na mesa: todas as cartas pulam quase juntas, inclinam um pouco, cada uma para um lado sorteado, e
  caem exatamente onde estavam, em menos de um segundo. Nenhuma desliza. A carta que caiu fica parada.
- A inclinação é em perspectiva, vista do mesmo ponto que a virada de carta (E9), com a sombra na mesa. Os decks e cemitérios pulam menos, em bloco.
- **Dois tributos** batem mais forte (até 38° contra 27°).
- Só as cartas e as pilhas se mexem; a mesa não. O desenho muda, a zona não.
- Baixar um monstro com tributo não treme. Nada no duelo espera por ele.
- Liga e desliga com "Light effects"; F4 desliga.

A primeira versão (22/12/2026) corria pela mesa como uma onda e empurrava as cartas para o lado; não era o que o mantenedor queria.

Conferido sob Xvfb com um e dois tributos: o lado do oponente assenta idêntico pixel a pixel. Não vale ainda para invocações especiais que pagam tributo (Toons) nem para rituais.

Status: `Concluído`. [Relato](history/UI.md#e14)

## E15

<a id="e15"></a>

**Golpe por tipo de monstro: feito** (22/12/2026; pedido do mantenedor; `Motion/Strikes/`, `StrikeScreen.cs`). Na cena de batalha (E12), o tipo impresso do atacante decide o golpe.

| Golpe | Classe | Tipos |
| --- | --- | --- |
| Sopro de fogo | `FlameBreath` | Dragon, Pyro |
| Dois cortes cruzados | `BladeSlash` | Warrior, Beast-Warrior |
| Garras | `ClawRake` | Beast, Dinosaur |
| Rajada de tiros | `CannonVolley` | Machine |
| Raios | `LightningBolt` | Thunder |
| Círculo mágico e orbe | `ArcaneOrb` | Spellcaster |
| Fogo negro, com olhos | `DarkFire` | Fiend |
| Névoa e mãos do túmulo | `GraveMist` | Zombie |
| Coluna de luz e auréola | `HolyBeam` | Fairy |
| Lâminas de vento | `WindBlades` | Winged Beast |
| Pedras que caem | `RockFall` | Rock |
| Jorro de água | `WaterSurge` | Aqua, Fish; Sea Serpent em espiral |
| Enxame | `InsectSwarm` | Insect |
| Cipós com espinhos | `ThornVines` | Plant |
| Mordida e veneno | `VenomFangs` | Reptile |
| Estouro comum | `PlainBlow` | nenhum; reserva para uma carta sem tipo |

- **Para criar um golpe:** uma classe que deriva de `BattleStrike` e diz, para cada instante, que faixas, manchas e formas cheias aparecem; depois, uma linha em `BattleStrikes` liga o tipo a ela. O desenho (`DrawStrike`) é um só para todos.
- Quem corta ou arranha avança sobre a carta; quem sopra, atira ou chama raios fica no lugar (`Lunge`).
- A cena ganhou 8 updates (0,13 s a 1×): o golpe aparece sozinho antes do dano e da quebra.
- Mesma opção do E11 e do E12 ("Extra scenes"). O golpe não muda o resultado nem a ordem de nada.

Conferido sob Xvfb: os quinze golpes contra um monstro em ataque; contra defesa, em ataque direto e a partir do lado do oponente, uma parte deles.

Ideias, se fizerem falta: a cor pelo atributo, o tamanho pelo ATK e um som para cada golpe (hoje todos usam o do original).

Status: `Concluído`. [Relato](history/UI.md#e15)

## E16

<a id="e16"></a>

**Entrada da Invocação-Tributo: feito** (22/12/2026; pedido do mantenedor; `TributeLanding.cs`, `ShowcaseScreen.cs`).
- Pagos os tributos, o monstro vai da mão para o alto do próprio slot e fica ali, elevado e maior, o bastante para ser visto; então é puxado um pouco
  para cima e cai reto, de uma vez (refeito em 24/12/2026; antes era mostrado grande no meio da mesa). Com dois tributos, sobe mais.
- O soco na mesa do E14 começa quando ela bate. A carta do Joey sai virada para baixo e vira no caminho.
- São 54 updates (0,9 s a 1×), no lugar do voo do original.
- Só para invocação virada para cima com tributo. Baixar um monstro e invocar sem tributo continuam com o voo do original.
- Mesma opção do E11 ("Extra scenes"); F4 volta ao voo do original.

Conferido sob Xvfb, quadro a quadro: dois tributos do lado do jogador e um do lado do Joey. Som não conferido: no impacto ainda não há um próprio.

Status: `Concluído`. [Relato](history/UI.md#e16)

## E17

<a id="e17"></a>

**Cantos arredondados: feito** (22/12/2026; pedido do mantenedor; `CardCorners.cs`). No Enhanced as cartas têm os cantos na proporção do YGOPRODECK, 12 px em 440 de largura: nas faces HD, no verso e nas imagens do DAT de cartas sem arte HD. A sombra das cartas grandes acompanha. F4 mostra as do original, retas.

Status: `Concluído`. [Relato](history/UI.md#e17)

## E18

<a id="e18"></a>

**Texto nítido: feito** (23/12/2026; pedido do mantenedor; `FineFonts.cs`, `FineTextScreen.cs`, `DigitArt.cs`). No Enhanced, cada texto é montado no tamanho exato em pixels da janela, com bordas suaves, e nunca é ampliado.
- Diálogos, menus, listas e descrições usam a fonte das descrições das cartas; nomes e ATK/DEF do painel, a da linha de tipo. Os algarismos da fonte da descrição são de estilo antigo (o 1 parece um I), então fora das cartas entram os da fonte dos nomes.
- As fontes vêm do modelo de carta que o jogador baixou (`card-template fetch`); sem ele, uma fonte lisa do sistema. Nada é distribuído com o jogo.
- Os números pequenos da mesa (ATK/DEF, contagem das pilhas, contadores) foram redesenhados nas mesmas células e cores do original.
- F4 mostra o texto do original. O perfil sem Enhanced não mudou.

Ficam como no original: os números grandes dos pontos de vida e do dano, e as letras que são desenho (botões, fases, avisos).

Status: `Concluído`. [Relato](history/UI.md#e18)

## E19

<a id="e19"></a>

**Cursor vetorial: feito** (23/12/2026; pedido do mantenedor; `CursorArt.cs`, `VectorCanvas.cs`, `VectorCursorScreen.cs`). A mão e os balões do original foram redesenhados com formas e são gerados no tamanho exato da janela.
- As coordenadas são as do original: o dedo aponta para o mesmo pixel. O polegar e as sombras, que o original corta na borda da imagem, agora aparecem inteiros.
- Com o botão apertado a mão é outra, como no original (`cursor01.yga`): indicador reto e polegar encostado (27/12/2026).
- São gerados fora do laço do jogo, em menos de um segundo em Full HD, quando a janela para de mudar de tamanho. Enquanto não ficam prontos, e no F4, aparece a imagem do original.
- As palavras usam uma fonte estreita do sistema, ajustada à largura de cada balão.

Corrigido junto: nos layouts com a mesa deslocada, o cursor lia as zonas do campo no lugar errado e não mostrava as ações (Activate, Attack, troca de posição).

Status: `Concluído`. [Relato](history/UI.md#e19)

## E20

<a id="e20"></a>

**Tudo carregado antes do duelo: feito** (23/12/2026; pedido do mantenedor, que notou uma travada quando as cartas começam a ser distribuídas).
- **Causa principal:** o modelo das cartas HD (molduras e fontes) só era lido quando a primeira carta aparecia, e de novo na primeira carta em tamanho grande. Agora é lido uma vez, fora do laço do jogo, já no menu (`TemplateAssets`).
- As faces HD dos dois decks são pedidas quando o duelo é criado e montadas durante a fala do Joey e o pedra-papel-tesoura. Se ainda assim faltar alguma da mão, a distribuição espera por ela.
- Os sprites e sons que todo duelo usa são carregados aos poucos no menu. A imagem grande do DAT não é mais carregada para cartas que têm face HD.
- Um duelo curto e invisível roda no menu em outra thread, para o .NET compilar as regras e a CPU antes do duelo de verdade (`WarmUpRules`).

Medido em 1920×1080 numa GPU integrada Intel (Alder Lake-N), da tela de título ao fim da distribuição, no caminho mais curto (demonstração, sem a fala do Joey):

| Momento | Antes | Depois |
| --- | --- | --- |
| Troca para o duelo | 561 ms | 118 ms |
| Primeira carta distribuída | 489 ms | sem pico |
| Primeira compra de turno | 64 ms | 20 ms |
| Primeira carta em tamanho grande | 506 ms | sem pico |

Continua carregando na hora, com uns 70 ms: o primeiro dano. As imagens das reações passaram para o menu com o [E7](#e7).

Status: `Concluído`. [Relato](history/UI.md#e20)

## E21

<a id="e21"></a>

**Pacotes de melhorias: feito** (23/12/2026; ideia do mantenedor; `ResourcePack.cs`, `ResourcePacks.cs`, `PacksScreen.cs`, `PackCli.cs`). As imagens e fontes do Enhanced vêm de arquivos `.zip`, lidos sem descompactar.
- **Instalar é copiar, remover é apagar.** O jogo cria e lê `packs/`, na pasta do usuário, e `YAMI/packs` em `%appdata%` e `%localappdata%`, comuns a todas as cópias do jogo (27/12/2026). Uma pasta com `pack.json` também serve.
- **O conteúdo é reconhecido pelas pastas** `cards/art/`, `cards/template/` e `sprites/`; um pacote pode ter uma ou várias. O formato está em [YAMI.Tools](../uso/yami-tools.md#pacotes). Só dados, nunca código.
- **Options → Packs** liga, desliga e ordena. O primeiro que tem o arquivo é quem o dá. Vale a partir da próxima abertura do jogo. Um pacote novo entra ligado e no topo.
- **Pacote com defeito** aparece na lista com o motivo e não impede o jogo de abrir.
- **`YAMI.Tools pack cards`** junta os downloads no `highrescards.zip` (1177 ilustrações e o template, 138 MB). Enquanto houver um pacote de cartas instalado, as pastas dos downloads não são lidas; sem isso, desligar o pacote não teria efeito.
- As leituras de um zip são feitas uma de cada vez, sob uma trava; a decodificação das imagens continua paralela.

Próximos: o pacote de sprites ampliados (E4 cobre só os BMP; as animações YGA ficam de fora) e uma pasta de sons.

Status: `Concluído`. [Relato](history/UI.md#e21)

## E22

<a id="e22"></a>

**Lugar sorteado das reações: feito** (24/12/2026; ideia do mantenedor; `ReactionPlace` em `SideReactions.cs`). O quadro do [E7](#e7) aparece num ponto sorteado da mesa, um pouco torto, como nos quadros de humor do anime.
- **Sempre no lado de quem reage** (25/12/2026; pedido do mantenedor): metade de cima para o adversário, de baixo para o jogador. Fica claro quem fala, também quando houver persona dos dois lados. Cada reação guarda o seu dono (`LiveReaction.Side`).
- **Nunca sobre uma carta enquanto houver lugar:** campo, mãos, decks, Cemitérios e cartas fora do jogo contam. As cartas mostradas grandes (ativação, batalha) contam também. Os botões das fases são poupados, mas valem menos que uma carta. Numa tela larga, os tijolos à direita também servem.
- **Lado cheio:** o quadro diminui (85% e 70%) antes de cobrir algo; sem saída, vai para onde esconde menos, sem passar para o outro lado.
- **Dois seguidos** aparecem em lugares diferentes. Se uma carta chega embaixo do quadro, ele pula para outro lugar.
- O quadro surge crescendo e some encolhendo, em vez de vir da borda.

Status: `Concluído`. [Relato](history/UI.md#e22)

## E23

<a id="e23"></a>

**Alta definição em movimento e no verso: feito** (24/12/2026; relato e pedido do mantenedor).
- **Em movimento:** na Invocação-Especial, na Normal, nas mudanças de posição, na quebra, na exclusão, na fusão, no Exodia e na viagem do equipamento, a carta aparecia com a miniatura original e só no fim virava a HD. Agora é a mesma imagem do começo ao fim (`DrawTableCard`).
- **Verso:** o do jogo tem 200×290 e ficava borrado no "Tall card". O Enhanced usa `card-back.png` do template, um verso ocidental de 927×1353 (Yugipedia) que `card-template fetch` baixa e `pack cards` põe no pacote. A miniatura do verso sai dele também. Sem o arquivo, o do jogo.

Status: `Concluído`. [Relato](history/UI.md#e23)

## E24

<a id="e24"></a>

**Pacote com os textos das cartas em outro idioma: feito** (24/12/2026; pedido do mantenedor; `CardTexts.cs`, `CardTextCli.cs`).
- `text/cards.json` num pacote troca o nome e a descrição das cartas. Tipo, atributo e o resto da tela continuam em inglês, como pedido.
- **Só o que aparece muda:** faces em alta definição, painéis, listas, janelas e a busca, que aceita os dois nomes e ignora acentos. Decks, replays, regras e
  partidas em rede seguem com o nome do `data.dat`: quem joga em rede não precisa do mesmo pacote.
- `YAMI.Tools pack text` faz o pacote com um único download da API pública do YGOPRODeck, pelos códigos já mapeados em `hd-art-passcodes.json`. Em português:
  705 das 771 cartas; as outras ficam em inglês. Também há francês, alemão e italiano.
- As notas modernas de arquétipo são retiradas. O pacote não é versionado nem distribuído: os textos têm dono.
- F4 mostra os textos do original.

**Limite:** as descrições são as oficiais de hoje. Onde uma carta mudou de efeito com os anos, o jogo segue a regra da época, e o texto pode dizer outra coisa.

Conferido sob Xvfb: lista, busca, montagem de deck, mão, painel nos dois layouts e F4.

Status: `Concluído`.

## E25

<a id="e25"></a>

**Sons em pacotes: feito** (27/12/2026; pedido do mantenedor; `ResourcePacks.Sound`, `DuelAudioPlayer`). `sounds/<nome>.wav|.ogg|.mp3` toca no lugar do efeito ou da música de mesmo nome
do `Voice.dat`. Os nomes estão em [YAMI.Tools](../uso/yami-tools.md#sons).
- F4 volta aos originais. Um arquivo que não toca é avisado no log e dá lugar ao original.
- As vozes ficam de fora: os bustos e as reações seguem a duração delas.
- `tribute_impact` é nosso: o soco na mesa do [E14](#e14), mudo sem pacote.

Aberto: o pacote em si. O repositório não leva sons de terceiros.

Status: `Concluído`. [Relato](history/UI.md#e25)

## E26

<a id="e26"></a>

**Carta alta na Card List e na Deck Construction: feito** (28/12/2026; pedido do mantenedor; `DuelLayout.CardBesideLists`). Rolar o texto da carta era incômodo. Com o visual Tall card (E13), as duas telas mostram a carta do tamanho do duelo,
e o texto se lê nela mesma. O painel de texto sai.

- O resto da tela anda para a direita. Em 16:9 a Card List fica com 12 colunas (eram 14) e a Deck Construction com uma coluna no baú, ao lado do deck.
- Em 16:10 o baú volta a ser a gaveta do original. Em 4:3 sobram faixas pretas, como no duelo.
- Na Deck Construction, a placa com EXPORT e IMPORT fica centrada sobre a carta, e não há BACK (mantenedor, 28/12/2026): sai-se com o botão direito ou Esc.
- Na Card List, a roda do mouse vira a página em qualquer lugar.
- F4 e o visual sem Enhanced continuam com o painel do original.
- A troca de cartas do Match Duel (CARD SWAP) não mudou.

Status: `Concluído`. [Relato](history/UI.md#e26)

## E27

<a id="e27"></a>

**Pacote leve de fundos para Full HD: feito** (28/12/2026; pedido do mantenedor). `joeyui-fullhd.zip`, fora do Git: só a mesa do duelo (15 campos), o painel lateral, os botões de fase, os LP (números, coração e barra), os números de dano e de cura, o fundo,
o logo, os botões e as estrelas do título, os três painéis da Deck Construction e o fundo da Card List. 66 imagens em 2x, 53 MB; o pacote da interface inteira tem 332 MB, com a mesa em 4x.

- **Modelo:** Remacri (`remacri-4x`, do Upscayl), escolhido entre 11. O `realesrgan-x4plus-anime` alisa asfalto, tijolo e papel. Botões de fase e barras: média com o `digital-art-4x`, que deixa as letras mais limpas.
- **Emendas:** painel, mesa, botões e barras passam juntos pelo modelo, montados como na tela, e são recortados depois. As cores são corrigidas pela imagem original.
- **No jogo:** uma imagem ampliada mostrava um fio da imagem vizinha, ou da borda oposta, à direita dos botões de fase. Agora ela não se repete na borda (`UploadHighResolution`) e cada quadro do botão é uma imagem à parte (`DatGraphics.Frame`). O que é igual nos quadros do original é igual nos ampliados: ao acender, só as letras mudam.
- **Erro das versões 1.0 e 1.1 do pacote:** seis fundos (título, logo, Deck Construction e Card List) saíram no tamanho errado e o jogo usava os originais. Na 1.2 as 66 imagens têm o dobro exato e o registro do jogo não recusa nenhuma.
- **Número da versão:** no canto inferior esquerdo do título, embaixo dos outros jogos (`DrawVersion`).
- **Limites:** os scripts e os modelos ficaram em `scratch/uibg`, não em `tools/upscale`. Os 14 outros campos e os quadros do meio do giro dos botões não foram vistos na tela.

Status: `Concluído`.

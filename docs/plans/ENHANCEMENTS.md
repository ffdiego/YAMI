# ENHANCEMENTS — look and feel Enhanced

**Objetivo:** melhorias opt-in de apresentação (`--enhanced`). Por definição ficam **fora da fidelidade nativa**: nunca são o padrão e o Classic não muda. A ordem dos comandos e o resultado lógico são os mesmos; só mudam os recursos, a resolução e a velocidade de apresentação.

O assembly `Joey.LookAndFeel.Enhanced` sobrescreve, por herança, os recursos do look and feel original. A trilha foi criada em 11/12/2026, a pedido do mantenedor, a partir do V49 da trilha VISUALS, que agora só aponta para cá. O histórico das fatias fica em [history/ENHANCEMENTS.md](history/ENHANCEMENTS.md).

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

Arte, pela ferramenta `Joey.Tools hd-art`:
- `hd-art map` casa os nomes do DAT com o `cardinfo.php` e grava `docs/cards/hd-art-passcodes.json`;
  - o `?misc=yes` só fornece os nomes beta;
  - 1109 de 1110 cartas mapeadas, com 21 correções manuais em `hd-art-overrides.json`.
- A face usa o passcode canônico, que é a primeira impressão e a arte mais antiga. Todas as variantes estão no mapa e no cache (1177 imagens).
- `hd-art fetch` baixa `cards_cropped/<passcode>.jpg` para `<LocalApplicationData>/YugiRE/hd-art`, a no máximo 10 req/s; o cache nunca é versionado.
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

**Sprites de `data/` com precedência sobre o data.dat.**

`ResourceOverlay` (Core) está ligado ao `Archive.Read`. Com `--enhanced`, o diretório `data/` vale sobre as entradas `.bmp`/`.yga` do data.dat que tenham o mesmo caminho, sem diferenciar caixa:
- `data/` fica no diretório de trabalho; `--data-overlay=DIR` troca o diretório;
- o arquivo é a entrada decodificada, como `Joey.Tools dat extract` grava, então as chaves de cor, as intensidades e o decodificador YGA nativos continuam valendo;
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
- `Joey.Tools card-template fetch` baixa 24 imagens e 5 fontes para um cache local nunca versionado (`<LocalApplicationData>/YugiRE/card-template`, ou `--cache DIR`), como o `hd-art fetch`. As imagens incluem os 7 frames, a máscara da arte, a estrela, os 6 ícones de subtipo, os 8 atributos `-en` e a régua `atk-def.svg`. `WoffToSfnt` converte WOFF em OTF/TTF para o raylib (zlib por tabela e diretório refeito).
- `CardTemplate` e `TemplateAssets` carregam o cache na primeira composição. `DrawTemplateFace` segue o layout inglês do card maker (`yugioh-card/index.ts` e `en-style`, em coordenadas 1394×2031 escaladas para 472×688): frame, nome, atributo, estrelas ou `[Spell Card]`/`[Trap Card]` com o ícone, arte sob a máscara, linha de tipo, texto justificado (itálico na carta Normal) e ATK/DEF.
- Texto: uma linha longa é comprimida na horizontal (como o `CompressText`); o corpo cai de 42 para 36 e depois é comprimido. `TemplateFont` lê `head`/`hhea` e converte o tamanho em em do canvas para o tamanho por ascent−descent do raylib (sem isso, os dígitos de ATK/DEF saíam 1,17× maiores e o corpo 1,34× menor). `lineHeight` de 1,15 no nome e no rótulo (padrão do `CompressText`), 1,02 no tipo e no corpo e 1,4 em ATK/DEF (o `Text` do Leafer usa 1,5; 1,4 alinha os números à base de "ATK/").
- `SvgPathRaster` rasteriza a régua de ATK/DEF na CPU (M/L/C/Z, par-ímpar, 4×4 amostras).
- Sem o cache completo, ou se uma fonte ou imagem falhar ao carregar, a face mantém o frame procedural do E2.

Status: `Concluído` (16/12/2026). [Relato](history/ENHANCEMENTS.md#e5)

## E6

<a id="e6"></a>

**F4 alterna entre Enhanced e clássico durante o jogo.**

Com `--enhanced`, F4 troca só os recursos: o `ResourceOverlay` é pausado, as faces HD deixam de ser desenhadas e o canvas volta a 800×600 (filtro point, `canvasZoom` 1). O relógio de apresentação não muda: Enhanced e o Fast padrão já usam `Speed` 2 e 60 ups, e `SetStyle` não é chamado, porque ele limparia o cue em andamento.

Cache: uma entrada substituída pelo overlay ganha o sufixo `#classic` enquanto o overlay está pausado (`DatGraphics.Variant`, `ResourceOverlay.Replaces`). As duas variantes ficam em cache, nenhuma textura em uso é descarregada, e a variante clássica não conta como carga tardia de arte no duelo.

Limitação: sem `--enhanced` na partida, o F4 não faz nada, porque o overlay, as faces e o canvas escalado são criados só no início.

Status: `Concluído` (16/12/2026). [Relato](history/ENHANCEMENTS.md#e6)

## E7

<a id="e7"></a>

**Reações dinâmicas** (ideia do mantenedor, 17/12/2026, para o futuro). As reações das personas não congelariam o jogo: tocariam em quadros menores, num único lado do campo, enquanto a fila segue. Isso permitiria mostrar os dois personas de uma partida online (ver [O07](ONLINE.md#o07)).
- Só no Enhanced. No Classic a reação segue segurando o comando, como no original.
- A decisão continua na persona (Joey.AI) e nos cues do servidor; muda só a apresentação.

Status: `Pronto` (sem trabalho iniciado).

## E8

<a id="e8"></a>

**Velocidade do duelo configurável** (pedido do mantenedor, 21/12/2026). Escala combinada: 0,5× = normal (o Classic de hoje, 30 updates/s); 1× = speedy (o Fast de hoje, 60 updates/s, a base); 1,5× = 90 updates/s.
- Já existe: `DuelLookAndFeel.Speed` é um multiplicador livre, mas na escala antiga (Classic 1,0; Fast 2,0). A opção do jogador usa a escala nova, e a conversão fica num lugar só.
- Depende da etapa 1 da [V61](VISUALS.md#v61). Hoje a fila dá uma passada por quadro a 60 fps, em qualquer velocidade. A 1,5×, as animações acelerariam e essas passadas não.
- As falas tocam em tempo real e seguram as reações: não encurtam com a velocidade.
- O modo mais dramático (mais espaço entre os acontecimentos) é outra coisa: aumenta as pausas, não desacelera as animações. Está anotado na V61.
- Pronto quando: a mesma partida dá o mesmo resultado e a mesma sequência de comandos nas três velocidades, e a 1× o tempo por comando não muda nos 8 replays.

Status: `Não iniciado`.

## E9

<a id="e9"></a>

**Viradas em 3D** (ideia do mantenedor, 21/12/2026). Virada de cartas e dos botões de fase como geometria 3D, com perspectiva, no lugar da versão atual.
- Hoje a virada de carta estreita a largura da imagem pelo cosseno, e os botões de fase usam quadros prontos do DAT (`NativePhaseTurnFlip`).
- A raylib já tem câmera e malhas 3D, sem dependência nova. A carta é um retângulo com frente e verso; o botão, uma peça fina com as duas faces.
- Mesma duração da virada original: troca só o desenho. Fica melhor com a V61, porque a virada de carta tem 8 updates.
- Só no Enhanced; o F4 volta à versão original.

Status: `Não iniciado`.

## E10

<a id="e10"></a>

**Iluminação e partículas leves** (ideia do mantenedor, 21/12/2026). Um toque de luz nas cartas e algumas partículas, sem deixar o jogo pesado nem exigir recursos novos.
- A raylib carrega shaders GLSL (`LoadShader`, `BeginShaderMode`) escritos em texto e compilados pela placa de vídeo. O App ainda não usa nenhum. Um shader pequeno por carta custa pouco.
- Candidatos, do mais simples ao mais elaborado: brilho que varre a carta ao ativar ou invocar; luz que segue o cursor na carta em destaque; faíscas e poeira em invocação, ataque e destruição; reflexo leve de acordo com a inclinação, junto com a E9.
- Limites: texturas geradas em código, teto fixo de partículas, desligável. Se o shader não compilar, a carta é desenhada como hoje.
- Medir o tempo por quadro antes e depois, também em GPU integrada.
- Primeiro passo sugerido: só o brilho ao ativar, para avaliar aparência e custo.

Status: `Não iniciado`.

## E11

<a id="e11"></a>

**Animações extras de ativação e batalha** (ideia do mantenedor, 21/12/2026).
- **Ativação de Magia:** a carta sobe do campo virando para a câmera e depois volta.
- **Batalha:** as duas cartas aparecem grandes na tela, e a de menor ataque se despedaça. A regra é mostrar quem o Core destruiu, não comparar ATK: empate, defesa e efeitos mudam o resultado.
- O estilhaçamento original (`NativeBreakTimeline`, `DuelBreakPresentation`) pode servir de base para a carta grande.
- Estas animações ocupam tempo: a fila espera por elas, como já espera pelas reações. Por isso só no Enhanced, desligáveis e fora da régua de tempo da A11.
- Depende da E9 (carta em 3D) e ganha com a V61 e a E10.

Status: `Não iniciado`.

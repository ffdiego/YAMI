# YAMI.Tools

Utilitários de linha de comando do projeto (.NET 10, Windows/Linux).
Não precisam do jogo em execução, Raylib, Ghidra ou Frida.
Execute a partir da raiz do repositório.

## DAT

```sh
dotnet run --project src/tools/YAMI.Tools -- --help
# Listar todos os recursos (tamanho descomprimido, tamanho armazenado, caminho):
dotnet run --project src/tools/YAMI.Tools -- dat list ../passion/data.dat
# Listar somente BMPs em uma pasta recursivamente:
dotnet run --project src/tools/YAMI.Tools -- dat list ../passion/data.dat --folder j/duel --ext bmp
# Extrair pelo nome completo:
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --name j/duel/field/fie_normal.bmp
# Pelo nome do arquivo (todos os caminhos que correspondem):
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --name title_1_e.bmp
# Toda uma pasta (inclui subpastas):
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --folder j/title
# Todos os BMPs do duelo:
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --folder j/duel --ext bmp
# Busca por trecho do caminho:
dotnet run --project src/tools/YAMI.Tools -- dat list ../passion/data.dat --match fie_
# Todo o arquivo (incluindo binários, áudio e YGA):
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --all
# Voice.dat: escolha um destino próprio para outro lote:
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/Voice.dat --ext wav --output scratch/voices
```

Os filtros são combinados por AND, sem distinção de maiúsculas/minúsculas.
Aceitam barras normais ou invertidas; prefira barras normais no shell.
`--name` é exato: se for só o nome base, seleciona todos os recursos com
esse nome; se tiver diretórios, seleciona o caminho interno completo.
`--folder` respeita fronteiras de pasta. `--match` procura uma substring.
`list` sem filtros lista tudo. `extract` exige filtros ou `--all` explícito.

Por padrão os resultados ficam em `scratch/dat-extracted/<nome-do-DAT-sem-extensão>/`,
por exemplo `scratch/dat-extracted/data/j/duel/field/fie_normal.bmp`.
O caminho interno e os bytes dos recursos são preservados após a descompressão
LZSS do arquivo. Não modifica o DAT, não converte YGA em PNG nem aplica máscaras
ou color keys de renderização. Limite de 256 MiB por recurso armazenado sem
compressão; recursos comprimidos conservam o limite de 16 MiB do Archive.
A ferramenta rejeita caminhos perigosos, links/reparse points existentes no
destino e colisões; nunca sobrescreve arquivos. Se quiser repetir uma extração,
use outro `--output` ou remova os resultados antigos manualmente.
Se ocorrer erro de leitura/escrita durante a extração, arquivos anteriores do
lote podem permanecer; não é uma operação transacional. Use diretório local
privado, não modificado simultaneamente por outro processo.

Para testes HD, comece por `j/title/title_1_e.bmp`,
`j/list/list_bg.bmp`, `j/duel/field/fie_normal.bmp` e
`j/duel/detail/detail.bmp`. Não versione recursos originais ou processados;
`scratch/` é ignorado pelo Git.

Leitura do DAT compartilhada com [YAMI.Core/Data/Archive.cs](../../src/YAMI.Core/Data/Archive.cs).
Testes sintéticos no runner YAMI.Tests, sem precisar de um DAT proprietário.

## Decks (.ydc)

```sh
# Spec: [main]/[fusion]/[side]; lines "3 Card Name", "Name x2" or "#resourceID"; order in [main] is kept.
python3 RE/scripts/extract_joey_banlist.py --exe ../passion/joey_pc.exe --output scratch/joey-banlist.json
dotnet run --project src/tools/YAMI.Tools -- deck build spec.txt ../passion/data.dat --output scratch/my.ydc \
    --pad "Gemini Elf" --limits scratch/joey-banlist.json
dotnet run --project src/tools/YAMI.Tools -- deck show scratch/my.ydc ../passion/data.dat
dotnet run --project src/tools/YAMI.Tools -- deck find ../passion/data.dat sangan
# Demo duel with your decks; --deck-ordered = file order is draw order (first 5 = opening hand):
dotnet run --project src/YAMI.App -- --deck=scratch/my.ydc --deck-1=scratch/other.ydc --deck-ordered
```

Limits come from the candidate native table (RE/docs/research/joey-native-banlist.md, not Verified): over-limit
cards are reported, `--strict` fails. The 8-byte header is copied (default or `--header-from`); whether the
original game's deck editor accepts a generated header is not yet validated.

## Arte HD (look and feel Enhanced)

O `--enhanced` do App desenha o frame da carta em código e usa só a arte quadrada do ygoprodeck, em cache local
(nunca versionado). O mapa DAT → passcode já está em `docs/cards/hd-art-passcodes.json`; para baixar as imagens:

```sh
dotnet run --project src/tools/YAMI.Tools -- hd-art fetch
# Regenerar o mapa (após baixar o banco uma vez):
curl -o scratch/cardinfo.json "https://db.ygoprodeck.com/api/v7/cardinfo.php"
curl -o scratch/cardinfo-misc.json "https://db.ygoprodeck.com/api/v7/cardinfo.php?misc=yes"
dotnet run --project src/tools/YAMI.Tools -- hd-art map ../passion/data.dat scratch/cardinfo.json scratch/cardinfo-misc.json
# Jogar:
dotnet run --project src/YAMI.App -- ../passion/data.dat --enhanced
```

No `--enhanced`, sprites em `data/` (ou `--data-overlay=DIR`) com o mesmo caminho de uma entrada BMP/YGA do DAT têm
precedência. Extraia, edite e coloque no mesmo caminho:

```sh
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/data.dat --name j/duel/field/fie_normal.bmp --output data
```

Correções de nomes que não casam ficam em `docs/cards/hd-art-overrides.json` (ID de recurso → passcode).

### Template de carta impressa

Para as faces terem o fundo, os ícones e as fontes de uma carta real (como no card maker do ygoprodeck), baixe uma vez o
template. Ele vem do `kooriookami/yugioh-card`, num commit fixado, e vai para um cache local que nunca é versionado; as
fontes WOFF são convertidas para OTF. O verso da carta (`card-back.png`) vem do Yugipedia:

```sh
dotnet run --project src/tools/YAMI.Tools -- card-template fetch
# Jogar (F4 alterna entre Enhanced e clássico durante a partida):
dotnet run --project src/YAMI.App -- ../passion/data.dat --enhanced
```

Sem o template, as faces usam o frame desenhado em código.

### Pacotes

Os dois pacotes de cartas, do zero, numa máquina com o SDK do .NET 10 (o passo a passo está nas seções acima e em [Textos das cartas](#textos-das-cartas)):

```sh
dotnet run --project src/tools/YAMI.Tools -- hd-art fetch            # as ilustrações, uns 130 MB
dotnet run --project src/tools/YAMI.Tools -- card-template fetch     # molduras, ícones, fontes e o verso
dotnet run --project src/tools/YAMI.Tools -- pack cards              # highrescards.zip
dotnet run --project src/tools/YAMI.Tools -- pack text               # cards-pt.zip
```

Eles saem em `~/.local/share/YAMI/packs/` (`%localappdata%\YAMI\packs\` no Windows); `--output ARQUIVO.zip` muda o lugar.

O que foi baixado vira um pacote, que o jogo lê sem descompactar:

```sh
dotnet run --project src/tools/YAMI.Tools -- pack cards          # highrescards.zip na pasta comum de pacotes
dotnet run --project src/tools/YAMI.Tools -- pack show ~/.local/share/YAMI/packs/highrescards.zip
```

Depois de instalar o pacote, as pastas dos downloads (`hd-art/` e `card-template/`) não são mais lidas e podem ser apagadas.

Um pacote é um `.zip` com um `pack.json` opcional (`name`, `version`, `description`) e estas pastas:

| Pasta | Conteúdo |
| --- | --- |
| `cards/art/` | ilustração quadrada de cada carta, `<passcode>.jpg` ou `.png` |
| `cards/template/` | molduras, ícones e fontes, com os nomes do `card-template fetch` |
| `sprites/` | os mesmos caminhos do data.dat: um `.bmp`/`.yga` substitui a entrada; um `.png` no lugar de um `.bmp` é a versão ampliada (2× ou mais) |
| `sounds/` | efeitos e músicas, com o [nome do original](#sons) |

```sh
# Um pacote com os sprites ampliados por tools/upscale (passo a passo em tools/upscale/README.md):
dotnet run --project src/tools/YAMI.Tools -- pack create highresjoeyui.zip --name "High resolution UI" --version 1.0 --sprites data
```

### Sons

Um arquivo `.wav`, `.ogg` ou `.mp3` em `sounds/` toca no lugar do som do jogo com o mesmo nome. O que faltar fica como no original, e F4 volta a todos os
originais. As vozes não podem ser trocadas, porque a boca dos personagens segue a duração delas.

| Nome | Quando toca |
| --- | --- |
| `attack`, `damage`, `life_up` | ataque; perder e ganhar pontos de vida |
| `card_attacked_brake`, `card_normal_brake`, `ignore` | carta destruída em batalha; destruída por efeito; excluída do jogo |
| `card_move`, `card_open`, `magic_active` | carta que se move; que vira; ativação |
| `ikenie`, `reborn`, `fusion1`, `fusion2` | tributo; invocação especial; começo e fim da fusão |
| `tribute_impact` | o soco na mesa da invocação com tributo. O original não tem: sem pacote, fica mudo |
| `start`, `turn_change`, `battle_turn` | começo do duelo; troca de turno; Battle Phase |
| `gofuken` | cena de invocação do adversário |
| `dice`, `uija`, `uija_all` | dado; cada letra do Destiny Board; as cinco |
| `cursor`, `decide`, `return` | mudar de opção; confirmar; voltar |
| `m_menu`, `m_kaban`, `m_jyank` | músicas do menu, da sala de 2 jogadores e da pedra, papel e tesoura |
| `m_duel1`, `m_duel2`, `m_duel3`, `m_yuri`, `m_furi` | músicas do duelo; ganhando; perdendo |

```sh
# Os originais, para comparar; e um pacote com os seus:
dotnet run --project src/tools/YAMI.Tools -- dat extract ../passion/Voice.dat --folder joey/english/internal --output scratch/sons
dotnet run --project src/tools/YAMI.Tools -- pack create meus-sons.zip --name "Meus sons" --sounds minha-pasta
```

### Textos das cartas

`pack text` faz `cards-pt.zip` com nomes e descrições em português (`--language fr|de|it` para os outros). `--database ARQ` usa uma cópia já baixada de
`https://db.ygoprodeck.com/api/v7/cardinfo.php?language=pt`.

O pacote tem um arquivo só, `text/cards.json`, fácil de corrigir à mão. O número é o ID da carta no `data.dat` (`deck find` mostra); o que faltar
fica como no jogo:

```json
{ "language": "pt", "cards": { "34": { "name": "Mago Negro", "description": "O mago definitivo em termos de ataque e defesa." } } }
```

Durante a criação, a pasta `data/` (ou `--data-overlay=DIR`) vale sobre todos os pacotes. `--hd-art=DIR` e `--card-template=DIR` fazem o mesmo com a arte e o template.

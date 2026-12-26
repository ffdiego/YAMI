# Código

| Projeto | Conteúdo |
| --- | --- |
| `YAMI.Core` | Regras, estado do duelo, fila de comandos, scheduler, leitura do `data.dat` e decks. Não depende de janela, som ou relógio. |
| `YAMI.Cards` | As cartas com efeito, uma classe pequena para cada ([API](../docs/architecture/card-api.md)). |
| `YAMI.AI` | A CPU, portada do original, e as reações do Joey, do Kaiba e do Yugi. |
| `YAMI.App` | O jogo (`YAMI`): telas, desenho, som e entrada, com raylib. |
| `YAMI.LookAndFeel`, `YAMI.LookAndFeel.Enhanced` | Tempos, posições e sequências do original; e o que muda na alta definição. |
| `YAMI.Online` | Protocolo, partida com autoridade, cliente e busca na rede local. |
| `YAMI.Server` | O servidor de partidas ([uso](../docs/uso/servidor.md)). |
| `YAMI.Lab`, `YAMI.Coverage`, `tools/` | Laboratório e utilitários ([uso](../docs/uso/yami-lab.md)). |
| `tests/YAMI.Tests` | A suíte de verificações. |

```sh
dotnet build YAMI.sln
dotnet run --project src/YAMI.App -- ../passion/data.dat
dotnet run --project src/tests/YAMI.Tests -- ../passion/data.dat   # sem o DAT, só as verificações sintéticas
```

No Visual Studio, abra `YAMI.sln` e escolha **YAMI.App** como projeto de inicialização. Sem caminho, o jogo procura o `data.dat` ao lado dele e
em `passion/`, nos diretórios acima da pasta atual.

O texto do primeiro protótipo está em [archive/prototipo-2026-11.md](../archive/prototipo-2026-11.md).

`tools/release.sh` gera os arquivos de um release, para Windows e Linux, em `scratch/release`. A versão está em `src/Directory.Build.props`.

Até 25/12/2026 os projetos se chamavam `Joey.*` e a solução, `YugiRE.sln`. As evidências, os handoffs e o `archive/` guardam os nomes antigos.

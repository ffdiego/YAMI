# Código

| Projeto | Conteúdo |
| --- | --- |
| `Joey.Core` | Regras, estado do duelo, fila de comandos, scheduler, leitura do `data.dat` e decks. Não depende de janela, som ou relógio. |
| `Joey.Cards` | As cartas com efeito, uma classe pequena para cada ([API](../docs/architecture/card-api.md)). |
| `Joey.AI` | A CPU, portada do original, e as reações do Joey, do Kaiba e do Yugi. |
| `Joey.App` | O jogo (`YAMI`): telas, desenho, som e entrada, com raylib. |
| `Joey.LookAndFeel`, `Joey.LookAndFeel.Enhanced` | Tempos, posições e sequências do original; e o que muda na alta definição. |
| `Joey.Online` | Protocolo, partida com autoridade, cliente e busca na rede local. |
| `Joey.Server` | O servidor de partidas ([uso](../docs/uso/servidor.md)). |
| `Joey.Lab`, `Joey.Coverage`, `tools/` | Laboratório e utilitários ([uso](../docs/uso/joey-lab.md)). |
| `tests/Joey.Tests` | A suíte de verificações. |

```sh
dotnet build YugiRE.sln
dotnet run --project src/Joey.App -- ../passion/data.dat
dotnet run --project src/tests/Joey.Tests -- ../passion/data.dat   # sem o DAT, só as verificações sintéticas
```

No Visual Studio, abra `YugiRE.sln` e escolha **Joey.App** como projeto de inicialização. Sem caminho, o jogo procura o `data.dat` ao lado dele e
em `passion/`, nos diretórios acima da pasta atual.

O texto do primeiro protótipo está em [archive/prototipo-2026-11.md](../archive/prototipo-2026-11.md).

`tools/release.sh` gera os arquivos de um release, para Windows e Linux, em `scratch/release`. A versão está em `src/Directory.Build.props`.

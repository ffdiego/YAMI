# Histórico — trilha UI

<a id="u1"></a>

### 21/12/2026 — U1 menu principal sem botões de depuração (e U7, botão direito)

- Saíram os três botões da raylib do menu principal. O console de laboratório abre só pela tecla. O duelo local e o de teste passaram a `--hotseat` e `--test-fixture`; saiu também o botão "Test fixture" da tela de deck.
- U7: o botão direito volta da Card List e da tela de deck ao menu, com o som de retorno.
- README: argumentos novos; corrigida a linha que dizia que o padrão era Classic (é Fast desde 14/12/2026).
- **Conferido** sob Xvfb com cliques e teclas simulados: menu, console pela tecla `'`, ida e volta das duas telas, clique no lugar dos botões antigos sem efeito, abertura dos dois duelos por argumento. Build da solução sem erros. Som não conferido (`--no-audio`).

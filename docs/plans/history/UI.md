# Histórico — trilha UI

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

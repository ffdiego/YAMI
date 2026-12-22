# Tela Deck Construction do original

Observado em 21/12/2026 sob Proton + Xvfb (800×600), com `RE/scripts/proton_capture.sh`, sonda GDB vazia e entrada XTest.
Prefixo novo, sem save: deck inicial de 42 cartas. Capturas locais em `scratch/deck-native/` (não versionadas).
Coordenadas medidas nas capturas, não lidas do código. Recursos em `j/deck_c` do DAT.

## Disposição

| Região | Posição aproximada | Conteúdo |
| --- | --- | --- |
| Título, EXPORT, IMPORT | x 10–207, y 8–85 | botões com destaque sob o cursor |
| Carta grande | x 10–207, y 92–375 | verso até a primeira carta ser apontada |
| Texto | x 5–207, y 380–540 | nome em azul, tipo em vermelho, texto; embaixo atributo, tipo e ATK/DEF |
| BACK | x 5–207, y 545–597 | volta ao menu |
| Contadores | x 220–250 | de cima para baixo: Normal 18, Efeito 08, Magia 10, Armadilha 06, Ritual 00; total 42; Side 00; Fusão 01 |
| Main Deck | x 253–677, y 10–387 | linhas de 11 cartas; menos espaço entre cartas quando a gaveta abre |
| Side Deck | x 253–677, y 400–495 | |
| Fusion Deck | x 253–677, y 500–597 | |
| Mala (cartas possuídas) | x 685–800, ou x 590–800 aberta | 10 por vez, 55 px cada, com barra de rolagem à direita |

## Comportamento observado

- **Ordem do Main Deck:** monstros normais, de efeito, magias, armadilhas. A ordem se refaz a cada mudança.
- **Mala fechada:** miniatura e ATK/DEF. O botão amarelo do canto (705, 18) a abre como gaveta: nome, ATK/DEF, atributo,
  tipo e nível (monstros), ou ícones de Magia/Armadilha.
- **Miniaturas escuras:** as cópias possuídas já estão todas no deck (inferido: era o caso de todas as dez visíveis).
- **"1" vermelho:** carta limitada a uma cópia (Call of the Haunted, Change of Heart).
- **Filtro por categoria:** a faixa colorida ao lado do botão; padrão "ALL".
- **Ordenação ("ABC"):** janela com NAME, TYPE, ATK, ATTRIBUTE, DEF e LEVEL. O botão direito a abriu com o cursor sobre o
  deck; clicar fora dela não a fecha, e o botão direito fecha.
- **Mover carta:** arrastar. A carta ganha moldura verde e acompanha o cursor. Solta na mala, sai do deck (42 → 41).
- **EXPORT:** janela com a lista de arquivos, campo do nome e EXPORT / CANCEL. IMPORT não foi aberto; os recursos são
  análogos.

- **Troca da carta grande** (22/12/2026, 30 updates/s): a carta fecha em 8 updates e a nova abre em 8. Largura
  200·cos(k·π/16); opacidade média medida 0,97, 0,93, 0,86, 0,76, 0,64, 0,46, 0,27, 0.

## Não observado

Arrastar da mala para o deck (as cartas visíveis não tinham cópias sobrando), Side Deck, avisos de deck inválido,
sobrescrever arquivo, IMPORT.

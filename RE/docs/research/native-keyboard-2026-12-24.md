# Teclado e controle no original

Lido no Ghidra (EXE `db8fe7b7…`) e conferido com o jogo sob Proton em 24/12/2026, com teclas simuladas no X.

## Teclas

`004797E0` liga cada ação a teclas do DirectInput e a botões do controle. `005664A0(n)` diz se a ação foi apertada agora, `00566450(n)` se está
segurada. Não há repetição automática.

| Ação | Teclado | Controle | No duelo (`005BEEE0` → `00A54E54`) |
| --- | --- | --- | --- |
| 1, 2, 3, 4 | setas e 8, 2, 4, 6 do numérico (cima, baixo, esquerda, direita) | 0 a 3 | 0x40, 0x80, 0x20, 0x10 |
| 5 | Espaço | | 0x08 |
| 6 | Enter e Enter do numérico | 4 | 0x01 |
| 7 a 0x12 | F1 a F12 | | 0x10000 << n |
| 0x13 | Tab e 7 do numérico | | 0x400 |
| 0x14 | Esc e 0 do numérico | 5 | 0x100 |
| 0 | Esc | | 0x02 |
| 0x15, 0x16 | Shift, Ctrl | | |
| 0x17, 0x18 | Page Up, Page Down | | |
| 0x19, 0x1A | − e + do numérico | 7, 6 | |

O botão esquerdo do mouse liga 0x200 e o direito 0x100. Os testes usam as máscaras juntas:

- **0x201:** confirmar (esquerdo ou Enter).
- **0x102:** cancelar (direito, Esc ou 0).
- **0x502:** o mesmo, mais Tab.

Backspace não está no mapa e não faz nada no duelo.

## Setas na mesa (`005AA490`)

As setas só movem o ponteiro: `0047FC80` o leva até o alvo, e tudo responde como se o mouse estivesse ali. Essa função só age quando a última
entrada foi do teclado. `005AA490` não roda com uma janela aberta (`0040CA70`).

Regiões: 0 monstros, 5 Magias e Armadilhas, 0xA campo, 0xB mão, 0xC Fusion Deck, 0xD deck, 0xE cemitério, 0xF banidas. Para o lado próximo:

| De | Esquerda | Direita | Cima | Baixo |
| --- | --- | --- | --- | --- |
| Monstro i | i − 1; do 0, campo | i + 1; do 4, cemitério | monstro 4 − i do outro lado | Magia i |
| Magia i | i − 1; da 0, Fusion Deck | i + 1; da 4, deck | monstro i | mão, a mais próxima |
| Campo | cemitério | monstro 0 | banidas do outro lado | Fusion Deck |
| Mão | anterior, dando a volta | seguinte, dando a volta | Magia mais próxima | mão do outro lado |
| Fusion Deck | deck | Magia 0 | campo | mão |
| Deck | Magia 4 | Fusion Deck | cemitério | mão |
| Cemitério | monstro 4 | campo | banidas | deck |
| Banidas | monstro 4 | campo | campo do outro lado | cemitério |

Do lado distante, cada seta faz o que a oposta faz deste lado. "Mais próxima" é pela distância horizontal (`005BF330`). O ponteiro vai ao centro
da carta (`0045C140`); na mão, um quarto de carta para dentro (`005BF1C0`). F1 a F4 vão direto ao deck, ao cemitério, ao Fusion Deck e às banidas;
apertadas de novo, trocam de lado.

## Botão direito, Esc e a fase

- Sobre uma carta com ação, o botão direito e Tab passam à próxima ação (`005B8910`).
- Na mesa vazia, o botão direito pergunta para onde vai o turno. Sobre uma carta ou pilha, mesmo sem ação, não (visto sob Proton em 27/12/2026: `005A0CD0` devolve 1). Esc pergunta em qualquer lugar (`005A0CD0` desiste da carta com 0x02).
- Main Phase (`005A5A40`): se algum monstro puder atacar (`005A0DD0`), dlg 0xE5, "End your Main Phase?" com três respostas; senão, 0xE6, "End your turn?".
- Battle Phase: dlg 0xDD, ou 0xDC com a carta 0x246 em jogo.
- Cancelar essas janelas é a última resposta, "Continue" (`005BF9A0(3, 2)`).

## Visto sob Proton

Menu, montagem de decks (as setas só alternam BACK, IMPORT e EXPORT), pedra, papel e tesoura, e o primeiro turno: o ponteiro parou nos mesmos
pixels que o nosso; Esc abriu "End your turn?"; Backspace não fez nada. Tab, o controle e a Battle Phase foram só lidos.

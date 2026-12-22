# Match Duel do original

Lido do assembly de `joey_pc.exe` (SHA-256 `db8fe7b7…`, endereços virtuais) e observado em 21/12/2026 sob Proton + Xvfb
(800×600, 60 updates/s), com `RE/scripts/proton_capture.sh`, sonda GDB vazia e entrada XTest. Duas partidas perdidas por
desistência. Capturas locais, não versionadas.

## Regras

| Endereço | O que faz |
| --- | --- |
| `005F3294` | modo do duelo: 1 é Match |
| `005F3258`..`5A`, `005F325B` | resultado de cada duelo (1 vitória, 2 derrota, 3 empate) e número do duelo atual |
| `0044BAF0` | registra o resultado. Vantagem de 2 encerra; no terceiro duelo encerra sempre, para quem estiver na frente, ou empate |
| `005F3254` | resultado da partida; 0 enquanto continua |
| `0044C12F` | duelo seguinte: soma um ao número e reaproveita os decks |
| `0045E7F0` | do segundo duelo em diante, pula o jokenpô: **quem perdeu o anterior escolhe** quem começa; Joey escolhe ao acaso. Depois de um empate, há jokenpô de novo |
| `00446F24` | o Duelist Lv. só pode mudar quando a partida termina |

- A saudação do Joey aparece só no primeiro duelo; a fala do resultado, só no fim da partida.
- Desistir no meio perde aquele duelo: os LP vão a 0 de uma vez e a partida continua.

## Quadro do placar (`005DAFAC`, `00444CD0`, `00444870`, `j\duel\match\match.txt`)

O letreiro do duelo fica 128 updates e some em 16, enquanto o quadro entra. Fases de 32 updates cada:
1. Desce pelas correntes, da altura da própria imagem, com transparência; os dois pelo cosseno.
2. A última marca pisca (4 updates acesa, 4 apagada), a 1,25 do brilho. Sem resultado da partida, espera o clique.
3. O carimbo encolhe de 1,5 para 1 em 8 updates, o quadro treme (±8 px) por 8, e nos 16 seguintes o carimbo sobe 128 px e o quadro desce 64.
4. Espera o clique. Só na vitória o quadro ainda some, em 32 updates.

Marca do duelo `i`, a partir do canto do quadro: (179 + 74i, 103 + 3i) para o Joey, 4 px à esquerda e 74 abaixo para o jogador.

## Quadrados ao lado dos LP (`0047C906`, `j\duel\life\match.txt`)

X 189, Y 2 (Joey) e 528 (jogador); cortes em 14, 26 e 38. O quadrado do duelo atual alterna duas artes a cada 16 updates.

## Card Swap (`00476E80`, `j\deck_c\kaban_swap.txt`)

- A tela de deck sem a mala. As cartas mudam livremente entre os decks; BACK segue para o próximo duelo.
- A porta da direita não é um botão. Ela mostra quantas cartas faltam e a seta aponta para o deck que as espera.
  A antiga sai em 10 updates; a nova entra em 10, depois de 15.
- Com número diferente do inicial, BACK abre "The Decks have different numbers of cards."

## Não verificado

- Vitória e empate no original (só lidos do código); a transição entre as telas; se o Joey troca cartas (o código reaproveita o deck).
- O objeto `00444EB0`, criado só depois de uma vitória, não foi investigado.

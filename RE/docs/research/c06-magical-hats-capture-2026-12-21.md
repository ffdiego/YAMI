# Magical Hats contra um ataque declarado (21/12/2026)

Alvo: `joey_pc.exe` SHA256 db8fe7b7…, endereços VA. Captura sob Proton: sonda
`RE/scripts/regression/95-wine-magical-hats-attack.gdb`, Single Duel dirigido por `RE/scripts/proton_drive.py`, topo dos
decks forçado com `RE/scripts/native_force_cards.py` (humano = lado 1: Magical Hats idx 890; CPU: Vorse Raider idx 807).
Sessão `scratch/proton-capture.ZTSg5M` (não versionada; `probe.jsonl` e `shots/`). Estático:
[c06-magical-hats.txt](../evidence/c06-magical-hats.txt) e [c06-magical-hats-2.txt](../evidence/c06-magical-hats-2.txt).

## Cenário

Lado 1 (humano): Witch of the Black Forest em Ataque na zona 0, Magical Hats baixada. Lado 0 (CPU): duas Vorse Raider
(zonas 0 e 1) e The Gross Ghost of Fled Dreams (zona 2), em Ataque.

## Sequência observada (opcodes da fila, `005B9170`)

1. A Vorse da zona 0 declara ataque à zona 0 (`0x56 7`, `0x33 0 0 2`); o humano recebe "Your opponent has declared
   battle. Activate the effect of a card?" (sim/não) e ativa a Magical Hats (`0x91`, `0x0E`, `0x72`).
2. Primária `00587A90` (sonda `h`): dlg 0x7C "Designate one of your monsters." (OK) → clique na Witch (`0x08`); dlg
   0x20 "Please select Spell and/or Trap card(s) from the list." (OK) → lista do Deck (modo 8), 2 escolhas.
3. `005754A0`: a Witch vira para baixo em Defesa (`0x7F 0 1`). Cada carta do Deck vai para uma zona livre virada em
   Defesa (`0xF1 10`, `0x70`, `0x92`, duas vezes) e ganha um registro `0x86 890 … 3` (`005747E0`).
4. `00576170`: `0xAE` embaralha as 3 zonas viradas (0, 1, 2); `0x60` embaralha o Deck.
5. **O ataque é repetido**: `0x0E`, `0x8F 11 285` (emitido de `00576B30`), e a mesma Vorse declara de novo
   (`0x33 0 2 2`, sem `0x56` antes) contra a zona 2. O ataque original não chega à batalha.
6. A zona 2 era um chapéu: `0x35`, vira (`0x80 2 1`, `0x75`), batalha sem dano (Defesa 0), `0x3C` e `0x7C`: destruído e
   para o Cemitério.
7. A segunda Vorse ataca a zona 1 (`0x56 6`, `0x33 1 1 2`): era a Witch, destruída; o efeito dela dispara.
8. The Gross Ghost ataca a zona 0 (`0x33 2 0 2`): o último chapéu é destruído do mesmo jeito.
9. No fim, o Cemitério do humano tem 5 cartas (Alligator's Sword anterior, Magical Hats, Witch e os dois chapéus).

## Conclusões

- A Magical Hats não mexe no ataque; o resolvedor de batalha **repete a declaração** do mesmo atacante, que escolhe
  um alvo de novo entre as zonas (a CPU, pela escolha normal de alvo, `0x33` do mesmo chamador `005A19DF`). O ataque
  do atacante não é gasto pela declaração anulada.
- Um chapéu é um monstro 0/0 virado em Defesa: atacado, vira, batalha sem dano e é destruído para o Cemitério.
- A destruição no fim da Battle Phase não foi vista (nenhum chapéu sobrou); fica pelo texto e pelo registro `0x86`
  tipo 3.
- Não observado: atacante humano (se escolhe de novo ou se o ataque volta ao menu), nem nova janela de resposta à
  declaração repetida.

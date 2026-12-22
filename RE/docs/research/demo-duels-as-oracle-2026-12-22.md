# Os duelos da demonstração como oráculo

O `joey_pc.exe` (SHA-256 `db8fe7b7…`) deixado parado no menu começa duelos sozinho (modo de cena 7). **A IA dele joga os dois
lados**, com decks e sementes sorteados. Cada duelo passa pelo mesmo gravador dos replays, então vira um `.ydr` completo: serve
para medir a nossa CPU em decisões que ninguém usou para ajustar, e para conferir as regras do motor.

## Como gerar

```sh
RE/scripts/proton_capture.sh RE/scripts/regression/96-wine-demo-replays.gdb 2400   # 40 minutos, sem janela e sem cliques
python3 RE/scripts/demo_replays.py scratch/proton-capture.XXXXXX/probe.jsonl scratch/demo-set
dotnet run --project src/Joey.Lab -c Release -- ydr-decisions --both --dat ../passion/data.dat scratch/demo-set/*.ydr
dotnet run --project src/Joey.Lab -c Release -- ydr-replay scratch/demo-set/demo-SEMENTE.ydr --dat ../passion/data.dat
```

- O probe lê o cabeçalho e os dois decks em `005BFEB0` (`005F3284`..`005F3290`, `00A54E60`, `00A54F42`) e cada registro em
  `00449D50`. Troca o 60 de `-speedy` em `005EB618` por 600. Sai cerca de um duelo por minuto; duas sessões cabem na máquina com
  `YUGIRE_DISPLAY` diferentes.
- O formato é o que `0044AD50` lê ([29](../29-replay-ydr.md)); os 8 bytes do save ficam em zero.
- `--both` compara os dois lados. Um duelo cortado termina no último turno completo.
- Os arquivos ficam em `scratch/` e não são versionados.

Registros novos lidos pelo executor de replays: `0xE0` (escolha, resultado, zona) é a moeda, com acerto quando os dois são iguais
(`005835F0`); `0xE2`/`0xE3` (face, zona) são os dados.

## Primeira medida

Sem nenhum ajuste, nos três primeiros duelos: **298 de 303** decisões iguais (98%). As cinco diferenças eram uma regra do motor.
Depois das correções abaixo: **1590 de 1618** (98,3%) em 21 duelos; os oito replays antigos ficam em 920 de 921.

## Regras do motor corrigidas

| Regra | Evidência |
| --- | --- |
| A pergunta "ativar uma carta?" só abre para as cartas feitas para o evento; uma Armadilha sem evento próprio espera a compra do oponente, um ataque ou o fim do turno. Aberta por outra carta, vale qualquer uma. No fim da Battle Phase, só Ultimate Offering | `005976F0`, chamada por `00597A00` |
| O jogador atacado pode usar uma Magia Rápida baixada; antes só o atacante era perguntado | duelo 1797924499, registro 90 |
| Carta de Equipamento abre corrente | 1797925032, 152–167 |
| Um FLIP sem alvo possível não ativa (12 cartas) | `0059DD90` e a função de candidatos de cada carta; 1797924400, 174 |
| Dark-Eyes Illusionist só aponta monstros do oponente | `00579C40` |
| Rocket Warrior não sofre nada quando ataca, sofre no turno do oponente, e o corte de ATK vem depois da batalha | 1797924616, 32–41; 1797924445, 107–115 |
| Blast Sphere e Kiseitai são reveladas antes do efeito | 1797923792, 149; 1797924037, 157 |
| Backup Soldier embaralha a mão uma vez, depois das três cartas | 1797923938, 245–256 |

A observação de 29/11 dizia que o prompt aparece "em vários eventos" no turno do oponente. É compatível: a compra, o ataque e o
fim do turno abrem para qualquer Armadilha.

## Em aberto

- Nove dos 21 duelos ainda param numa diferença do motor ou num registro não mapeado, e dois num embaralhamento sem semente. Em ordem de aparição: a mão depois de um
  efeito que embaralha (1797924037, 1797924616, 1797924740, 1797924843, 1797925103), ataques (1797924445, 1797925227), uma busca no
  Deck (1797925174) e um `0x79` (1797924655).
- Diferenças da IA: Giant Trunade, Fusion Gate, United We Stand, Magic-Arm Shield sem monstros, Aqua Chorus e o ataque ao lado
  de um monstro mais forte em defesa.
- Com a corrente de um Equipamento aberta, o bônus já conta; no original ele só entra na resolução.
- Na compra do oponente, o original também pergunta ao humano que só tem Magia Rápida (`005976F0`, caso 1); aqui é preciso ter
  uma Armadilha.

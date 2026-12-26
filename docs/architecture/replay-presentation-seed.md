# Semente de apresentação na reprodução de replays

**Decisão (13/12/2026):** ao reproduzir um replay `.ydr`, o App usa a semente das regras (a do cabeçalho do `.ydr`,
a mesma do embaralhamento) também no gerador de apresentação. O mesmo replay sempre sorteia as mesmas reações do Joey.

## Diferença intencional do original

- O original tem dois geradores:
  - as regras usam o `rand` do CRT, com a semente gravada no `.ydr`;
  - a apresentação usa o MT de `0055C140` (objeto `005F25E8`, já portado em `NativeDeckRng`).
- O MT é semeado uma vez, ao abrir o jogo, com `GetTickCount()` (`00411063`). Antes do duelo, ele também é consumido
  por menus, janken, escolha de deck da CPU e partículas.
- O `.ydr` não guarda o estado desse gerador. Por isso, o mesmo replay tocado duas vezes no original pode escolher
  outra reação do mesmo grupo (outro busto e outra fala), com outra duração.
- O que é fixo: se há reação e qual é o grupo (o seletor). Isso depende só da carta e da situação (ID, classe, lado,
  Tributos, ATK impresso, batalha). Nos seletores lidos (`00402BE0`, `004030F0` e `00403310`), o sorteio escolhe só
  entre as variantes do grupo.

O App não tenta reproduzir o estado do MT do original. Na reprodução de replay, troca-o por uma semente determinística
para facilitar consistência e testes. Fora do replay, o sorteio da apresentação não muda.

## Implementação

- `Game.SeedPresentationForReplay(seed)` (`src/YAMI.App/Joey/LiveActivationReaction.cs`) troca o gerador das reações
  pela semente do replay. O harness de tempo (`ReplayTimingScreen`) chama essa função antes de rodar o `.ydr`.
- O gerador das regras não vê esses sorteios.

## Comparação com o original (A11)

- O JSON de tempo do App lista em `reactionDraws` cada sorteio de reação: o quadro e o grupo (seletor).
- `RE/scripts/replay_timing_compare.py` tira do total as lacunas que contêm um desses sorteios e as lista à parte.
  A duração da reação sorteada varia no original, então essas lacunas não medem erro de tempo.
- O grupo da reação continua tendo de bater com o do original.
- Reações sem sorteio continuam na comparação.

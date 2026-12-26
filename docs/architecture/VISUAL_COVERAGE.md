# Cobertura de Draw nativas — YugiRE

Denominador: **rotinas Draw nativas distintas identificadas** em
[native-renderer-inventory.md](native-renderer-inventory.md). Uma rotina
compartilhada por várias famílias conta uma vez. Funções Draw ainda
desconhecidas não entram no denominador, que poderá aumentar.

**Implementadas (inclusive parciais): 41/41 (100.00%).**
**Validadas no Joey original: 0/41.**

Partial indica um componente visual C# relacionado, mas divergências
conhecidas. Done exige escopo visual concluído em C#; Verified exige
comparação com o executável original. Esta badge mede implementação,
**não fidelidade pixel-perfect comprovada**.

**Não cobre toda a UI:** seleções, diálogos e outros objetos com Draw
desconhecido ainda não entram neste denominador. Ver
[famílias visuais em investigação](../../RE/docs/research/visual-unmapped-families-2026-11-21.md).

| VA Draw | Família | Estado | Implementação C# |
| --- | --- | --- | --- |
| `00449850` | Campo e troca de cenário | Partial | `src/YAMI.App/Duel/DuelScreen.cs` |
| `0046F7A0` | Painel de detalhes | Partial | `src/YAMI.App/Duel/DuelDetailScreen.cs` |
| `00418EF0` | Cartas e mão | Partial | `src/YAMI.App/Duel/DuelScreen.cs` |
| `0043C980` | Deck, cemitério e pilhas | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `004194D0` | Atributos ATK/DEF | Partial | `src/YAMI.App/Duel/DuelScreen.cs` |
| `0047C660` | LP, dano e placar | Partial | `src/YAMI.App/Duel/DuelDetailScreen.cs` |
| `00481420` | Fases, botões e troca de cor | Partial | `src/YAMI.App/Duel/DuelPhaseScreen.cs` |
| `00480C60` | Avisos de fase e novo jogador | Partial | `src/YAMI.App/Duel/DuelPhaseScreen.cs` |
| `0043B280` | Seleção nativa de cartas | Partial | `src/YAMI.App/Dialogs/NativeSelectionListScreen.cs` |
| `0045E4A0` | Ajuda | Partial | `src/YAMI.App/Presentation/DuelHelpPresentation.cs` |
| `0040E260` | Efeito de estado persistente | Partial | `src/YAMI.App/Presentation/DuelAffectPresentation.cs` |
| `004142C0` | Combate declarado e espada | Partial | `src/YAMI.App/Duel/CpuDuelScreen.cs` |
| `004514B0` | Explosão de destruição | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `00450FD0` | Quebra / remoção alternativa | Partial | `src/YAMI.App/Presentation/DuelBreakPresentation.cs` |
| `0044F390` | Set | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `0044FA10` | Invocação normal | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `00450100` | Invocação especial | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `004505D0` | Ativação no campo | Partial | `src/YAMI.App/Duel/DuelActivationScreen.cs` |
| `00450AD0` | Ativação alternativa | Partial | `src/YAMI.App/Duel/DuelNoticeScreen.cs` |
| `00451980` | Abertura | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `00451E60` | Resultado do duelo | Partial | `src/YAMI.App/Duel/DuelResultScreen.cs` |
| `004524F0` | Fusão | Partial | `src/YAMI.App/Presentation/DuelFusionPresentation.cs` |
| `004877F0` | Fusão | Partial | `src/YAMI.App/Presentation/DuelPickMarkPresentation.cs` |
| `00453560` | Embaralhamento | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `0041F870` | Corrente | Partial | `src/YAMI.App/Presentation/DuelChainPresentation.cs` |
| `004531C0` | Indicador de corrente desativada | Partial | `src/YAMI.App/Presentation/DuelDisabledChainPresentation.cs` |
| `0043DBE0` | Remoção / exclusão | Partial | `src/YAMI.App/Presentation/DuelExclusionPresentation.cs` |
| `004870B0` | Sacrifício | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `00457520` | Moeda | Partial | `src/YAMI.App/Presentation/DuelRandomBankPresentation.cs` |
| `00456B90` | Dado | Partial | `src/YAMI.App/Presentation/DuelRandomBankPresentation.cs` |
| `00454010` | Exodia | Partial | `src/YAMI.App/Duel/DuelCardEffectsScreen.cs` |
| `004584C0` | Vija | Partial | `src/YAMI.App/Duel/DuelSpiritMessageScreen.cs` |
| `00455FF0` | Layerfont A | Partial | `src/YAMI.App/Duel/DemonstrationScreen.cs` |
| `00456360` | Layerfont B | Partial | `src/YAMI.App/Duel/OnlineDuelScreen.cs` |
| `00414DC0` | Invocação signature | Partial | `src/YAMI.App/Joey/SummonCutInScreen.cs` |
| `00415840` | Busto de abertura | Partial | `src/YAMI.App/Joey/LiveOpeningBust.cs` |
| `00416260` | Busto de resultado | Partial | `src/YAMI.App/Joey/LiveResultBust.cs` |
| `00416BC0` | Busto de reação | Partial | `src/YAMI.App/Joey/LiveActivationReaction.cs` |
| `00444490` | Saída do banner de resultado | Partial | `src/YAMI.App/Duel/DuelResultScreen.cs` |
| `0043FCE0` | Caixa de sim/não | Partial | `src/YAMI.App/Dialogs/EffectDecisionScreen.cs` |
| `00460640` | Pedra, papel e tesoura | Partial | `src/YAMI.App/Shell/JankenScreen.cs` |

O conjunto de endereços deve corresponder ao inventário.
Diálogos e ícones com Draw desconhecido permanecem listados no
inventário, mas não inflam a porcentagem.

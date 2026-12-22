namespace Joey.Core;

/// <summary>
/// Audit of an automatic, non-targeting Deck movement effect. The current
/// sandbox has no chain, draw-response triggers or native card-move events.
/// </summary>
public sealed record DuelDeckFlowResult(
    ushort EffectResourceId, int Controller, int AffectedPlayer,
    int Requested, int MovedFromDeck, int KeptInHand,
    int SentToGraveyard, int NewlyDrawnSpellsDiscarded, bool DrawFailed);

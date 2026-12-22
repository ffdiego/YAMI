namespace Joey.Core;

/// <summary>Position in the source zone (not the DAT catalog index) identifies each copy.</summary>
public enum CardSelectionSource { Deck, Graveyard, Hand, Banished, FusionDeck }
public sealed record CardSelectionCandidate(int SourceIndex, Card Card)
{
    /// <summary>For a list spanning both sides: where the card lies, and its index there
    /// (<see cref="SourceIndex"/> then only identifies the option).</summary>
    public int? Side { get; init; }
    public int? ZoneIndex { get; init; }

    /// <summary>For a list spanning the hand and the Deck: the zone the card lies in.</summary>
    public DuelZone? Zone { get; init; }
}

/// <summary>A list of cards a card class asked its chooser to pick from; the picks go back to it (A10).</summary>
public sealed record PendingCardSelection(int Owner, CardSelectionSource Source, IReadOnlyList<CardSelectionCandidate> EligibleCards,
    int MinSelections, int MaxSelections, ushort EffectResourceId, Func<Card, bool> Accepts, Func<Card, int> CpuPreference,
    bool MaySelectFaceDownDefense = false, int? HandSourceSide = null)
{
    public int SourceSide => HandSourceSide ?? Owner;

    /// <summary>A card effect discards the picks from the hand (presented by the native discard window).</summary>
    public bool Discards { get; init; }

    /// <summary>The card's native text, shown with OK before the human picks.</summary>
    public string? Prompt { get; init; }

    /// <summary>One list of the hand's cards, then the Deck's (Elegant Egotist, native 00599E30 case 0x13D).</summary>
    public bool HandAndDeck { get; init; }

    /// <summary>How many the CPU picks when the card decides it (null: <see cref="MaxSelections"/>).</summary>
    public int? CpuSelections { get; init; }
}

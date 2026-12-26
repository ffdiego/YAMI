using YAMI.Cards;

namespace YAMI.Core;

public enum DeckZone { Main, Fusion, Side }

/// <summary>What the Deck Construction screen counts and filters by, in the order the Deck is shown.</summary>
public enum DeckCardKind { Normal, Effect, Ritual, Spell, Trap, Fusion }

/// <summary>
/// A Deck being built (U4): the three lists, always sorted, and the rules a card must pass to enter. No screen, file or
/// duel here. The original keeps its Main Deck in kind order and rearranges it on every change.
/// </summary>
public sealed class DeckEditor
{
    private readonly List<Card>[] zones = [[], [], []];

    /// <summary>The Deck's name, which is its file's; empty for a new one.</summary>
    public string Name { get; set; } = "";
    /// <summary>Changed since it was opened or saved.</summary>
    public bool Changed { get; private set; }

    /// <summary>Between the duels of a Match: cards only change places, so the Decks may pass their size on the way.</summary>
    public bool Swapping { get; init; }

    public IReadOnlyList<Card> this[DeckZone zone] => zones[(int)zone];
    public IReadOnlyList<Card> Main => this[DeckZone.Main];
    public IReadOnlyList<Card> Fusion => this[DeckZone.Fusion];
    public IReadOnlyList<Card> Side => this[DeckZone.Side];

    public static int Capacity(DeckZone zone) => zone switch
    {
        DeckZone.Main => DeckRules.MaximumMain,
        DeckZone.Fusion => DeckRules.MaximumFusion,
        _ => DeckRules.MaximumSide,
    };

    public static DeckCardKind Kind(Card card) =>
        card.ClassCode == 22 ? DeckCardKind.Spell
        : card.ClassCode == 21 ? DeckCardKind.Trap
        : MonsterSubtypeCatalog.Kind(card.Id) switch
        {
            MonsterKind.Effect => DeckCardKind.Effect,
            MonsterKind.Fusion => DeckCardKind.Fusion,
            MonsterKind.Ritual => DeckCardKind.Ritual,
            _ => DeckCardKind.Normal,
        };

    /// <summary>Where a card goes when the player does not say: Fusion Monsters to the Fusion Deck.</summary>
    public static DeckZone HomeOf(Card card) => Kind(card) == DeckCardKind.Fusion ? DeckZone.Fusion : DeckZone.Main;

    public int Copies(Card card) => zones.Sum(zone => zone.Count(c => c.Name.Equals(card.Name, StringComparison.OrdinalIgnoreCase)));
    public int CopiesLeft(Card card) => Math.Max(0, DeckRules.CopiesAllowed(card) - Copies(card));

    /// <summary>Why the card cannot enter that zone, in words for the player; null when it can.</summary>
    /// <param name="moving">It comes from another zone of this Deck: its copy is already counted.</param>
    public string? Refusal(Card card, DeckZone zone, bool moving = false)
    {
        if (zone == DeckZone.Main && HomeOf(card) == DeckZone.Fusion) return "Fusion Monsters go to the Fusion Deck.";
        if (zone == DeckZone.Fusion && HomeOf(card) != DeckZone.Fusion) return "Only Fusion Monsters go to the Fusion Deck.";
        if (!Swapping && zones[(int)zone].Count >= Capacity(zone)) return $"The {Title(zone)} is full: {Capacity(zone)} cards.";
        if (!moving && CopiesLeft(card) == 0)
        {
            int allowed = DeckRules.CopiesAllowed(card);
            return $"Only {allowed} {(allowed == 1 ? "copy" : "copies")} of {card.Name} allowed.";
        }
        return null;
    }

    public bool Add(Card card, DeckZone zone, out string? refusal)
    {
        refusal = Refusal(card, zone);
        if (refusal is not null) return false;
        Insert(card, zone);
        return true;
    }

    public bool Remove(Card card, DeckZone zone)
    {
        int at = zones[(int)zone].FindIndex(c => c.Id == card.Id);
        if (at < 0) return false;
        zones[(int)zone].RemoveAt(at);
        return Changed = true;
    }

    public bool Move(Card card, DeckZone from, DeckZone to, out string? refusal)
    {
        refusal = from == to ? null : Refusal(card, to, moving: true);
        if (from == to || refusal is not null || !Remove(card, from)) return false;
        Insert(card, to);
        return true;
    }

    public void Clear()
    {
        foreach (var zone in zones) zone.Clear();
        (Name, Changed) = ("", false);
    }

    /// <summary>Opens a Deck as it is, even one that breaks a rule: <see cref="Problems"/> tells the player.</summary>
    public void Open(string name, DeckFile deck, IReadOnlyList<Card> catalog) => Open(name, deck.Resolve(0, catalog),
        deck.Resolve(DeckFile.FusionGroup, catalog), deck.Resolve(DeckFile.SideGroup, catalog));

    public void Open(string name, IEnumerable<Card> main, IEnumerable<Card> fusion, IEnumerable<Card> side)
    {
        zones[(int)DeckZone.Main] = [.. main];
        zones[(int)DeckZone.Fusion] = [.. fusion];
        zones[(int)DeckZone.Side] = [.. side];
        foreach (var zone in zones) zone.Sort(Compare);
        (Name, Changed) = (name, false);
    }

    public DeckFile ToFile() => DeckFile.Create(DeckFile.DefaultHeaderHex, [.. Main.Select(c => c.Id)],
        [.. Fusion.Select(c => c.Id)], [.. Side.Select(c => c.Id)]);

    public void MarkSaved(string name) => (Name, Changed) = (name, false);

    public IReadOnlyList<string> Problems() => DeckRules.Problems(Main, Fusion, Side);

    public static string Title(DeckZone zone) => zone switch
    { DeckZone.Main => "Deck", DeckZone.Fusion => "Fusion Deck", _ => "Side Deck" };

    private void Insert(Card card, DeckZone zone)
    {
        zones[(int)zone].Add(card);
        zones[(int)zone].Sort(Compare);
        Changed = true;
    }

    /// <summary>Kind, then the strongest monsters first, then the name.</summary>
    private static int Compare(Card a, Card b)
    {
        int order = Kind(a).CompareTo(Kind(b));
        if (order == 0) order = b.Attack.CompareTo(a.Attack) * (a.IsMonster ? 1 : 0);
        if (order == 0) order = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        return order != 0 ? order : a.Index.CompareTo(b.Index);
    }
}

using System.Reflection;

namespace Joey.Cards;

/// <summary>How many copies of a card a Deck may have, when fewer than three. On a card class it covers the class's
/// <see cref="CardIdAttribute"/>; a card without a class of its own is named by ID on <see cref="CardLimits"/>.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class LimitedAttribute(int copies, params ushort[] ids) : Attribute
{
    public int Copies { get; } = copies;
    public IReadOnlyList<ushort> Ids { get; } = ids;
}

/// <summary>
/// The copy limits of the original (table at 0x005EFBCC of joey_pc.exe, RE/docs/research/joey-native-banlist.md). Its
/// seven Forbidden Cards are always allowed here, one copy each, as with its "Forbidden Cards" option on (maintainer's
/// choice). Only Deck building asks; the duel never does.
/// </summary>
[Limited(1, 16, 17, 18, 19, 20)] // the five pieces of Exodia
[Limited(1, 1449, 1450)] // United We Stand, Mage Power
public static class CardLimits
{
    public const int Default = 3;

    /// <summary>The cards with a limit of their own.</summary>
    public static IReadOnlyDictionary<ushort, int> Limited { get; } = Discover();

    public static int For(ushort id) => Limited.GetValueOrDefault(id, Default);

    private static Dictionary<ushort, int> Discover()
    {
        var limits = new Dictionary<ushort, int>();
        foreach (var type in typeof(CardLimits).Assembly.GetTypes())
        foreach (var limited in type.GetCustomAttributes<LimitedAttribute>())
        {
            var ids = limited.Ids.Count > 0 ? limited.Ids : type.GetCustomAttribute<CardIdAttribute>()?.Ids;
            if (ids is null || limited.Copies is < 1 or >= Default)
                throw new InvalidOperationException($"{type.Name}: [Limited] needs a card and 1 or 2 copies.");
            foreach (ushort id in ids)
                if (!limits.TryAdd(id, limited.Copies)) throw new InvalidOperationException($"Card {id} is limited twice ({type.Name}).");
        }
        return limits;
    }
}

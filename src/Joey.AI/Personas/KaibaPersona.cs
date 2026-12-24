namespace Joey.AI;

/// <summary>
/// Kaiba's reactions, from kaiba_pc.exe (Kaiba the Revenge): the same nine questions as Joey's, in the same order, in the table at
/// 0059D4AC. His voices are 0x10000021 (ka01.wav) to 0x10000065 (ka69.wav).
/// </summary>
public sealed class KaibaPersona(Func<string, uint> reactionSample, Func<uint> bustSample) : IDuelPersona
{
    public string Id => "kaiba";
    public void BeginDuel() { }

    private static PersonaReaction Say(int voice, int bust = 0) => new(bust, 0x10000000u | (uint)voice);

    /// <summary>00401C80: before the card is revealed.</summary>
    public PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn)
    {
        int Random() => (int)(reactionSample("00401C80") & 0x7fffffff);
        int voice = resourceId switch
        {
            0x290 => 0x61,
            0x294 => 0x2f + (Random() & 1),
            0x3ca => 0x63,
            0x3f0 => 0x3f + (Random() & 1), // Monster Reborn
            _ => 0,
        };
        if (resourceId == 0x3c0) return null;
        if (voice != 0) return Say(voice, cardClass == 22 ? 9 : 0);
        return cardClass switch
        {
            21 => Say(ownTurn ? 0x32 + 2 * (Random() & 1) : 0x32 + Random() % 3, 5),
            22 => Say(spellSubtype == 2 ? 0x4d : 0x36, 9),
            _ => null,
        };
    }

    /// <summary>00401E40 on his side: these cards, and any other Trap.</summary>
    public PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass)
    {
        if (resourceId == 0x3c0) return Say(0x64, 12);
        int voice = resourceId switch
        {
            0x290 or 0x3ca => 0,
            0x294 => 0x31,
            0x150 => 0x37,
            0x3ab => 0x3b,
            0x3ea => 0x3a,
            0x3f0 => 0x39,
            0x403 => 0x38,
            0x4c4 => 0x62,
            0x4db => 0x60,
            _ => cardClass == 21 ? 0x35 : 0,
        };
        return voice == 0 ? null : Say(voice, cardClass == 21 ? 9 : 0);
    }

    /// <summary>00401E40 on the other side.</summary>
    public PersonaReaction? OpponentActivation(ushort resourceId, int cardClass) => cardClass switch
    {
        21 => Say(0x4e, 11),
        22 => resourceId == 0x3f0 ? Say(0x50, 3) : Say(0x53, 11),
        _ => null,
    };

    /// <summary>004023A0: a word for every card he Sets.</summary>
    public PersonaReaction? Set(bool own, int turn) => own ? Say(0x3d) : null;

    /// <summary>004021A0. The Blue-Eyes White Dragon has a scene of its own (activate.txt).</summary>
    public PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType)
    {
        bool tribute = eventType is 1 or 2;
        if (!own)
            return eventType switch
            {
                1 or 2 => Reaction(printedAttack >= 2000 ? 3 : 0, 0x4f),
                4 => new(PersonaSummonKind.SoundOnly, 0, 0, 0, 0, 0x1000004e, false),
                _ => default,
            };
        if (resourceId is 0 or 0x7d0) return Reaction(PersonaReaction.ActivationScene, 0x29);
        int voice = resourceId switch
        {
            0x20 => 0x2a,
            0x179 => 0x2b,
            0x17a => 0x5f,
            0x17b => 0x2e,
            0x345 => 0x5d,
            0x581 => 0x5e,
            _ => eventType == 3 ? 0x49 : 0,
        };
        if (!tribute || printedAttack < 2000) return Reaction(0, voice);
        if (voice == 0) voice = eventType == 1 ? 0x28 : 0x27;
        return new(PersonaSummonKind.Reaction, 8, 0, 0x10000024u + reactionSample("004021A0") % 3, 0x10000000u | (uint)voice, 0x2000000e, true);

        static PersonaSummonReaction Reaction(int bust, int voice) => voice == 0 ? default
            : new(bust == 0 ? PersonaSummonKind.SoundOnly : PersonaSummonKind.Reaction, bust, 0, 0x10000000u | (uint)voice, 0, 0, false);
    }

    /// <summary>004023E0.</summary>
    public PersonaReaction? FlipEffect(bool own, bool battle) => own ? Say(battle ? 0x4b : 0x4c) : Say(0x4e, 11);

    /// <summary>00402460: no matter the Level.</summary>
    public PersonaReaction? Destroyed(bool own, int printedAttack, int level) =>
        own ? printedAttack >= 2000 ? Say(0x54, 3) : null : printedAttack >= 0x960 ? Say(0x24) : null;

    public PersonaReaction? PositionChange(bool own, bool toDefense) => null;

    private static readonly int[] DamageBusts = [2, 6, 10, 10, 3, 7];

    /// <summary>004028E0: how bad it is counts as with Joey.</summary>
    public PersonaReaction? Damage(bool own, int life, int damage)
    {
        if (!own || damage <= 0 || life <= 0) return null;
        int index = damage >= life ? 5
            : life <= 4000 ? damage > 2000 ? 4 : damage <= 1000 ? 3 : 2
            : Math.Clamp((damage - 1) / 500 - 1, 0, 3);
        return Say(0x41 + index, DamageBusts[index]);
    }

    public int OpeningVariant() => (int)(bustSample() % 3);

    public PersonaResult Result(int nativeResult, uint variantCount)
    {
        uint variant = bustSample() % Math.Max(1, variantCount);
        return new(nativeResult, (int)variant, 0x10000000u + nativeResult switch { 2 => 0x55u, 3 => 0x58u, _ => 0x59u } + variant);
    }
}

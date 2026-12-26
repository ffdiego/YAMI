namespace YAMI.AI;

/// <summary>
/// Yugi's reactions, from yugi_pc.exe (Yugi the Destiny). He mostly speaks: his picture shows when the opponent does something (1 to 4,
/// the game's o1 to o4) and when he is hurt (5 to 7, d1 to d3). His voices are 0x1000001E (yugi_01.wav) to 0x10000065 (yugi_72.wav).
/// </summary>
public sealed class YugiPersona(Func<string, uint> reactionSample, Func<uint> bustSample) : IDuelPersona
{
    public string Id => "yugi";
    public void BeginDuel() { }

    private static PersonaReaction Say(int voice, int bust = 0) => new(bust, 0x10000000u | (uint)voice);

    /// <summary>00404210 on his side, before the card is revealed. Swords of Revealing Light has a scene of its own
    /// (activate.txt).</summary>
    public PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn)
    {
        int Random() => (int)(reactionSample("00404210") & 0x7fffffff);
        return resourceId switch
        {
            0x15b => Swords(Random() & 1),
            0x3f0 => Say(0x3c + (Random() & 1)), // Monster Reborn
            _ => cardClass switch
            {
                21 => Say(ownTurn ? 0x2f + 2 * (Random() & 1) : 0x2f + Random() % 3),
                22 => Say(spellSubtype == 2 ? 0x4a : 0x33),
                _ => null,
            },
        };
    }

    private static PersonaReaction Swords(int line) => Say(0x2c + line, PersonaReaction.ActivationScene + line);

    /// <summary>004043D0 on his side: these cards, and any other Trap.</summary>
    public PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass)
    {
        int voice = resourceId switch
        {
            0x150 => 0x34,
            0x15b => 0,
            0x15c => 0x63,
            0x3b1 => 0x61,
            0x3c9 => 0x64,
            0x3ea => 0x37,
            0x3f0 => 0x36,
            0x403 => 0x35,
            0x420 => 0x38,
            0x4be => 0x62,
            0x4c5 => 0x65,
            0x4d0 => 0x5f,
            _ => cardClass == 21 ? 0x32 : 0,
        };
        return voice == 0 ? null : Say(voice);
    }

    /// <summary>00404210 on the other side: he looks at a Spell before it is seen.</summary>
    public PersonaReaction? OpponentActivationBefore(int cardClass) => cardClass == 22 ? Say(0x50, 1) : null;

    /// <summary>004043D0 on the other side.</summary>
    public PersonaReaction? OpponentActivation(ushort resourceId, int cardClass) =>
        cardClass == 21 ? Say(0x4b + (int)(reactionSample("004043D0") & 1), 2) : null;

    public PersonaReaction? Set(bool own, int turn) => own ? Say(0x3a) : null;

    /// <summary>Summoned Skull, Dark Magician and Curse of Dragon have a scene of their own (summon.txt) when they are Normal Summoned, and only
    /// its last voice when they come otherwise.</summary>
    public PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType)
    {
        if (!own)
            return eventType switch
            {
                1 or 2 => Reaction(printedAttack >= 2000 ? 4 : 0, 0x4d),
                4 => new(PersonaSummonKind.SoundOnly, 0, 0, 0, 0, 0x1000004b, false),
                _ => default,
            };
        bool scene = eventType <= 2 && resourceId is (0x15 or 0x22 or 0x26 or 0x4ba or 0x7f2);
        return Reaction(!scene ? 0 : PersonaReaction.SummonScene + (int)(reactionSample("Summon") % 3) + (eventType == 1 ? 0 : 3), resourceId switch
        {
            0x15 => 0x27,
            0x22 or 0x4ba or 0x7f2 => 0x26,
            0x26 => 0x28,
            0x24 => 0x2b,
            0x2d1 => 0x5b,
            0x2f7 => 0x5a,
            0x328 => 0x5c,
            0x34d => 0x5d,
            _ => eventType == 3 ? 0x46 : 0,
        });

        static PersonaSummonReaction Reaction(int bust, int voice) => voice == 0 ? default
            : new(bust == 0 ? PersonaSummonKind.SoundOnly : PersonaSummonKind.Reaction, bust, 0, 0x10000000u | (uint)voice, 0, 0, false);
    }

    public PersonaReaction? FlipEffect(bool own, bool battle) =>
        own ? Say(battle ? 0x48 : 0x49) : Say(0x4b + (int)(reactionSample("FlipEffect") & 1), 2);

    /// <summary>The voice for a monster of the opponent's is played with no wait in the game; here it is a reaction as the others.</summary>
    public PersonaReaction? Destroyed(bool own, int printedAttack, int level) =>
        printedAttack < 2000 ? null : own ? Say(0x51, 3) : Say(0x2f);

    public PersonaReaction? PositionChange(bool own, bool toDefense) => own ? Say(toDefense ? 0x45 : 0x44) : null;

    /// <summary>00404B60.</summary>
    public PersonaReaction? Damage(bool own, int life, int damage)
    {
        if (!own || damage <= 0 || life <= 0) return null;
        int Random() => (int)(reactionSample("00404B60") & 0x7fffffff);
        if (damage > 2000 || life <= 4000)
        {
            int index = Random() % (damage < life ? 3 : 2);
            return Say(0x41 + index, index == 0 ? 7 : 6);
        }
        if (damage > 1500) return Say(0x3f, 7);
        return Say((Random() & 1) != 0 ? 0x3e : 0x40, 5);
    }

    public int OpeningVariant() => (int)(bustSample() % 3);

    public PersonaResult Result(int nativeResult, uint variantCount)
    {
        uint variant = bustSample() % Math.Max(1, variantCount);
        return new(nativeResult, (int)variant, 0x10000000u + nativeResult switch { 2 => 0x52u, 3 => 0x55u, _ => 0x56u } + variant);
    }
}

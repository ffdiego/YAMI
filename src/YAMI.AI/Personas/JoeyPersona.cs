namespace YAMI.AI;

/// <summary>
/// Joey's reactions, from joey_pc.exe. The native code names the persona's side "the Joey side" ((~00A54E5C)&amp;1).
/// reactionSample draws the presentation RNG 0055C140 for activation and summon reactions (the label is the native
/// selector, for the A11 harness log); bustSample draws for the opening and result busts.
/// </summary>
public sealed class JoeyPersona(Func<string, uint> reactionSample, Func<uint> bustSample) : IDuelPersona
{
    public string Id => "joey";

    /// <summary>00402BE0: card IDs with their own branch (no generic reaction here).</summary>
    static readonly HashSet<int> OwnSpecial = [0x28a, 0x3c7, 0x3de, 0x3f0, 0x420, 0x438, 0x443, 0x447, 0x487, 0x4b3, 0x4b4, 0x4de, 0x76e];

    /// <summary>004030F0, Joey-side branch: the reaction after a Joey activation of these cards (Dark Hole, Kunai with
    /// Chain, Shield &amp; Sword, Magic-Arm Shield, Trap Hole, Monster Reborn, Change of Heart, Mirror Force, Giant Trunade,
    /// Graverobber, Graceful Dice, Skull Dice, Copycat, Scapegoat). Other cards: nothing on the Joey side.</summary>
    static readonly Dictionary<int, PersonaReaction> OwnAfterSpecial = new()
    {
        [0x14f] = new(0, 0x1000003b), [0x28a] = new(2, 0x10000035), [0x3c7] = new(7, 0x10000068),
        [0x3de] = new(7, 0x1000006c), [0x3ea] = new(0, 0x1000003e), [0x3f0] = new(0, 0x1000003d),
        [0x403] = new(0, 0x1000003c), [0x420] = new(0, 0x1000003f), [0x438] = new(2, 0x10000069),
        [0x443] = new(2, 0x1000006b), [0x4b3] = new(7, 0x10000066), [0x4b4] = new(7, 0x1000006a),
        [0x4de] = new(5, 0x1000006d), [0x76e] = new(7, 0x10000067),
    };

    /// <summary>00402BE0 for a card of class 21 (Trap) or 22 (Spell); null when it requests nothing or takes a special
    /// branch. opponentBattlePhase: 00A577FA has the other side's bit and state 6 in bits 1..3 (six choices instead of three).</summary>
    public PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn)
    {
        uint Random() => reactionSample("00402BE0");
        // Monster Reborn, Call of the Haunted, The Shallow Grave: voice 0x43/0x44 (one sample); Mirror Force: reaction05.
        if (resourceId is 0x3f0 or 0x447 or 0x487) return new(0, 0x10000043u + (Random() & 1));
        if (resourceId == 0x420) return new(5, 0x10000037);
        if (OwnSpecial.Contains(resourceId)) return null;
        if (cardClass == 22) return new(7, spellSubtype == 2 ? 0x10000051u : 0x1000003au);
        if (cardClass != 21) return null;
        return (Random() % (opponentBattlePhase ? 6u : 3u)) switch
        {
            0 => new(2, 0x10000033),
            1 => new(0, 0x10000036),
            2 => new(2, 0x10000038),
            3 => new(1, 0x10000034),
            4 => new(5, 0x10000037),
            _ => new(10, 0x10000039)
        };
    }

    /// <summary>004030F0 on the Joey side: the card-specific reaction after the activation, or null.</summary>
    public PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass) =>
        OwnAfterSpecial.TryGetValue(resourceId, out var request) ? request : null;

    /// <summary>004030F0 else-branch: reaction 4 with a Trap or Spell voice.</summary>
    public PersonaReaction? OpponentActivation(ushort resourceId, int cardClass) => cardClass switch
    {
        21 => new(4, 0x10000052u + (reactionSample("004030F0") & 1)),
        22 => new(4, 0x10000057u),
        _ => null
    };

    // 005EB558: the turn (00A577F8) of the last Set reaction; the PE starts it at -8.
    int lastSetReactionTurn = -8;

    public void BeginDuel() => lastSetReactionTurn = -8;

    /// <summary>CF case 0 of a Set: 00403C50 -> 00403700. On the Joey side, reaction05 with voice 0x41 when the turn is
    /// at least 8 after the last one (or before it).</summary>
    public PersonaReaction? Set(bool own, int turn)
    {
        if (!own || turn >= lastSetReactionTurn && turn < lastSetReactionTurn + 8) return null;
        lastSetReactionTurn = turn;
        return new(5, 0x10000041);
    }

    /// <summary>00403310 for raw native summon event types, by printed ATK (00402460/004027B0), not the field value.
    /// The strong-summon sample is drawn whenever the Joey side summons with one or two Tributes and printed ATK
    /// &gt; 0x739, even when the signature or Jinzo branch then overrides it.</summary>
    public PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(resourceId);
        if (printedAttack is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(printedAttack));
        bool strongType = eventType is 1 or 2;
        uint? sample = own && strongType && printedAttack > 0x739 ? reactionSample("00403310") : null;
        return Summon(own, resourceId, printedAttack, eventType, sample);
    }

    internal static PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType, uint? presentationRandom)
    {
        if (!own)
        {
            return eventType switch
            {
                1 or 2 => SummonReaction(printedAttack >= 2000 ? 1 : 0, 0x10000054),
                4 => new(PersonaSummonKind.SoundOnly, 0, 0, 0, 0, 0x10000058, false),
                5 => SummonReaction(1, 0x10000055),
                _ => default
            };
        }
        if (resourceId is 0x51 or 0x2e8)
            return new(PersonaSummonKind.Signature, 0, resourceId == 0x51 ? 1 : 2, 0, 0, 0x2000000b, false);

        bool strongType = eventType is 1 or 2;
        bool alternate = resourceId is 0x2ef or 0x2f9 or 0x52e;
        int reaction = resourceId == 0x44 ? 2 : 0;
        uint secondary = resourceId switch
        {
            0x2ef => strongType ? 0x10000065u : 0x1000002fu,
            0xf => 0x10000061,
            0x44 => 0x10000032,
            0x4cf => 0x10000062,
            0x2f8 => 0x10000063,
            0x2f9 => 0x1000002e,
            _ when eventType == 3 => 0x1000004d,
            _ => 0
        };

        if (!strongType || printedAttack <= 0x739)
            return SummonReaction(reaction, secondary);

        // Even the fixed alternate/Jinzo branch consumes the native UI RNG value before overriding its result.
        if (presentationRandom is not uint sample)
            throw new ArgumentException("Strong summon requires a presentation RNG sample.", nameof(presentationRandom));
        if (secondary == 0) secondary = eventType == 1 ? 0x1000002cu : 0x1000002bu;
        uint primary = 0x10000028u + 2 * (sample & 1);
        reaction = 13;
        if (alternate) { reaction = 8; primary = 0x10000029; }
        if (secondary == 0x10000065) { primary = secondary; secondary = 0; }
        return new(PersonaSummonKind.Reaction, reaction, 0, primary, secondary, 0x2000000c, true);
    }

    static PersonaSummonReaction SummonReaction(int number, uint sound) =>
        new(sound == 0 ? PersonaSummonKind.None : number == 0 ? PersonaSummonKind.SoundOnly : PersonaSummonKind.Reaction,
            number, 0, sound, 0, 0, false);

    /// <summary>Native 0xAD: 00403770(side, card, battle). The Joey side shows reaction05 with voice 0x50, or 0x4F when the
    /// monster was flipped by an attack; the other side shows reaction04 with voice 0x58.</summary>
    public PersonaReaction? FlipEffect(bool own, bool battle) =>
        own ? new(5, battle ? 0x1000004Fu : 0x10000050u) : new(4, 0x10000058);

    /// <summary>00403800(side, card): on the Joey side a printed ATK &gt;= 2000 and Level &gt;= 5 shows reaction04 with voice
    /// 0x58; on the other side a printed ATK &gt;= 0x960 plays voice 0x36 alone.</summary>
    public PersonaReaction? Destroyed(bool own, int printedAttack, int level) =>
        own ? printedAttack >= 2000 && level >= 5 ? new(4, 0x10000058) : null
            : printedAttack >= 0x960 ? new(0, 0x10000036) : null;

    /// <summary>00403E10 on the Joey side: voice 0x4B (to Attack Position) or 0x4C (to Defense), no bust.</summary>
    public PersonaReaction? PositionChange(bool own, bool toDefense) =>
        own ? new(0, toDefense ? 0x1000004Cu : 0x1000004Bu) : null;

    // 005DA3C0: the bust of each damage index of 00403900.
    static readonly int[] DamageBusts = [10, 10, 6, 6, 12, 12];

    /// <summary>00403900 (043 stage 1 through 00403CE0, argument 3 nonzero): only the Joey side reacts to damage. life is
    /// 00A55D64 for that side (read here as the Life Points before the damage: inference), damage &gt; 0.</summary>
    public PersonaReaction? Damage(bool own, int life, int damage)
    {
        if (!own || damage <= 0 || life <= 0) return null;
        int index;
        if (life - damage < 1) index = 5;
        else if (life <= 4000) index = damage > 2000 ? 4 : damage <= 1000 ? 3 : 2;
        else index = Math.Clamp((damage - 1) / 500 - 1, 0, 3);
        return new(DamageBusts[index], 0x10000045u + (uint)index);
    }

    /// <summary>004152D0 always consumes one UI RNG sample for start.txt.</summary>
    public int OpeningVariant() => StartVariant(bustSample());

    internal static int StartVariant(uint sample) => (int)(sample % 3);

    /// <summary>00415C90 branches on the native result code (2 lose, 3 draw, else win) and picks the variant by the
    /// unsigned remainder of the first bank parameter; a zero count needs no sample (the App draws one anyway).</summary>
    public PersonaResult Result(int nativeResult, uint variantCount)
    {
        uint variant = ResultVariant(variantCount, bustSample());
        return new(nativeResult, (int)variant, ResultSound(nativeResult) + variant);
    }

    /// <summary>The first result voice (Joey_53/56/57); the variant adds to it.</summary>
    public static uint ResultSound(int nativeResult) => nativeResult switch
    {
        2 => 0x10000059,
        3 => 0x1000005c,
        _ => 0x1000005d
    };

    internal static uint ResultVariant(uint firstBankParameter, uint? presentationRandom)
    {
        uint count = firstBankParameter % 1000;
        if (count == 0) return 0;
        if (presentationRandom is not uint sample)
            throw new ArgumentException("Result requires a presentation RNG sample.", nameof(presentationRandom));
        return sample % count;
    }
}

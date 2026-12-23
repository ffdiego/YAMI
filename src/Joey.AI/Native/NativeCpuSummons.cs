using Joey.Cards;
using Joey.Core;

namespace Joey.AI;

/// <summary>A Tribute Joey would offer: one of his zones, or the opponent's zone lent by Soul Exchange.</summary>
internal readonly record struct NativeCpuTribute(int Slot, bool Lent);

/// <summary>
/// Which hand monster Joey summons and how: the choice that improves the battle (005B1360), the choice by strength when none
/// does (005B16C0), the Tributes (005AE9C0, 005AED60), the position (005AE270) and the monsters turned up for their FLIP
/// effect (005B6690). Reads the duel only. Evidence: RE/docs/research/ai-battle-and-summon-2026-12-22.md.
/// </summary>
internal sealed class NativeCpuSummons(Duel duel, int side)
{
    private const ushort Sangan = 0x2F, WitchOfTheBlackForest = 0x23D, Relinquished = 0x2DA, ThousandEyes = 0x536, Umi = 0x14D,
        SwordsOfRevealingLight = 0x15B, GravityBind = 0x52B, LightOfIntervention = 0x47F, AncientLamp = 0x4DB, BlastSphere = 0x2DF,
        Kiseitai = 0x492, Nuvia = 0x585, Fisherman = 0x52E, DeepseaWarrior = 0x531, DancingFairy = 0x59E, DragonCaptureJar = 0x148;

    private readonly int enemy = 1 - side;
    private readonly NativeCpuField now = new(duel, side);

    private IReadOnlyList<Card> Hand => duel.HandFor(side);
    private int EnemySets => Enumerable.Range(0, 5).Count(z => duel.Spells[enemy, z] is not null && duel.SpellFaceDown[enemy, z]);
    private int EnemySpellTraps => Enumerable.Range(0, 5).Count(z => duel.Spells[enemy, z] is not null) + (duel.FieldSpells[enemy] is null ? 0 : 1);
    private bool HasFreeZone => FreeZone([]) >= 0;
    private int FreeZone(IReadOnlyList<int> tributes) => duel.FirstFreeMonsterZone(tributes);
    private bool InGraveyard(int classCode) => duel.Graveyard(side).Any(card => card.ClassCode == classCode);
    private static bool HasFlip(Card card) => CardRegistry.For(card.Id) is FlipMonster;

    /// <summary>The battle he expects with the field as it is (005B08B0).</summary>
    public NativeCpuBattle Outlook() => new NativeCpuField(duel, side).Prepare().Fight();

    // ---- Tributes ----

    /// <summary>005AE9C0: a monster it costs nothing to lose. The one lent by Soul Exchange, one taken with Change of Heart, his
    /// Sangan or Witch of the Black Forest, or one held by a card such as Spellbinding Circle.</summary>
    internal NativeCpuTribute? FreeTribute(NativeCpuTribute? except)
    {
        ReadOnlySpan<ushort> chains = [0x60C, 0x2DF, 0x58B, 0x4DC, 0x15C];
        if (duel.LentTributeSlot(side) is int lent && except is not { Lent: true }) return new(lent, true);
        for (int z = 0; z < 5; z++)
            if (Offerable(z, except) && duel.Modifiers(duel.Monsters[side, z]!).OfType<ControlReturnModifier>().Any()) return new(z, false);
        for (int z = 0; z < 5; z++)
            if (Offerable(z, except) && duel.Monsters[side, z]!.Id is Sangan or WitchOfTheBlackForest && (duel.OriginalOwner(duel.Monsters[side, z]!) ?? side) == side)
                return new(z, false);
        for (int z = 0; z < 5; z++)
            foreach (ushort chain in chains)
                if (Offerable(z, except) && duel.EquippedWith(side, z, chain) > 0) return new(z, false);
        return null;
    }

    private bool Offerable(int z, NativeCpuTribute? except) => duel.CanTributeForSummon(side, z) && !(except is { Lent: false } taken && taken.Slot == z);

    /// <summary>005AED60: among the zones offered, a monster it costs nothing to lose, else the least valuable; -1 when there is none.</summary>
    public int LeastValuable(Func<int, bool> offered) => FreeTribute(null) is { Lent: false } free && offered(free.Slot) ? free.Slot
        : Enumerable.Range(0, 5).Where(z => offered(z) && duel.Monsters[side, z] is not null).OrderBy(Worth).Append(-1).First();

    private int Worth(int z) => duel.Monsters[side, z]!.Id is Relinquished or ThousandEyes ? int.MaxValue : now.OwnStats(z).Attack * 2 + now.OwnStats(z).Defense;

    /// <summary>005AECE0: the next Tribute for this card: a free one, else the least valuable if the card has more ATK than it.</summary>
    private NativeCpuTribute? Tribute(NativeCpuTribute? except, Card card)
    {
        if (FreeTribute(except) is { } free) return free;
        int weakest = Enumerable.Range(0, 5).Where(z => Offerable(z, except))
            .OrderBy(Worth)
            .Append(-1).First();
        return weakest >= 0 && duel.AttackValue(side, weakest) < card.Attack ? new(weakest, false) : null;
    }

    /// <summary>The Tributes he would offer for the card, or null when he would not summon it.</summary>
    public IReadOnlyList<NativeCpuTribute>? Tributes(int handIndex)
    {
        var card = Hand[handIndex];
        int needed = duel.SummonTributesFor(handIndex);
        var chosen = new List<NativeCpuTribute>();
        while (chosen.Count < needed)
        {
            if (Tribute(chosen.Count == 0 ? null : chosen[^1], card) is not { } next || chosen.Contains(next)) return null;
            chosen.Add(next);
        }
        return chosen;
    }

    // ---- Which monster ----

    private bool MayPlace(int index) => Hand[index].IsMonster && !duel.SummonsAsSpecial(index) &&
        duel.NamedTributeIds(Hand[index]) is null && (duel.CanSummonFromHand(index) || duel.CanSetFromHand(index));

    /// <summary>005B72A0, first step: the monster to summon in Attack Position for the battle of this turn, or -1.</summary>
    public int ForBattle()
    {
        if (duel.FaceUpSpellTraps(SwordsOfRevealingLight, enemy) > 0) return -1;
        bool? withTribute = FreeTribute(null) is not null ? true : Outlook().Score != 0 ? false : null;
        int first = withTribute is null ? -1 : ForBattle(withTribute);
        return first >= 0 ? first : ForBattle(null);
    }

    // 005B1360: the summon that raises the expected score, or keeps it and destroys more.
    private int ForBattle(bool? withTribute)
    {
        var before = Outlook();
        int best = -1, bestScore = before.Score, bestLosses = before.EnemyLosses;
        for (int i = 0; i < Hand.Count; i++)
        {
            var card = Hand[i];
            // With The Last Warrior from Another Planet in play he plans the same way and then sets the card (005B702C, 1797961488 #93).
            if (!MayPlace(i) || Unwanted(card, 2) || StaysSet(card)) continue;
            bool costs = duel.SummonTributesFor(i) > 0;
            if (withTribute is bool only && only != costs || Tributes(i) is not { } tributes) continue;
            var field = new NativeCpuField(duel, side).Prepare();
            int[] own = [.. tributes.Where(t => !t.Lent).Select(t => t.Slot)];
            int slot = FreeZone(own);
            if (slot < 0) continue;
            int attack = field.Summon(card, slot, own, tributes.Where(t => t.Lent).Select(t => (int?)t.Slot).FirstOrDefault());
            var battle = field.Fight();
            if (attack < 900 || !battle.Attacked(slot) ||
                !(battle.Score > bestScore || battle.Score == bestScore && battle.EnemyLosses > bestLosses && battle.OwnSurvivors > 0)) continue;
            (best, bestScore, bestLosses) = (i, battle.Score, battle.EnemyLosses);
        }
        return best;
    }

    /// <summary>005B16C0: a monster with a use for its FLIP effect, else the strongest one if it beats his field and the
    /// opponent's, else the first that costs nothing. Like the original, it reads the printed ATK of Set monsters.</summary>
    public int ForField()
    {
        bool freeTribute = FreeTribute(null) is not null;
        if (!freeTribute && HasFreeZone && ForFlip() is >= 0 and var flip) return flip;

        int theirs = Enumerable.Range(0, 5).Select(z => duel.AttackValue(enemy, z)).Append(0).Max();
        int best = -1, threshold = now.StrongestOwnAttack;
        for (int i = 0; i < Hand.Count; i++)
        {
            var card = Hand[i];
            int power = Math.Max(card.Attack, card.Defense);
            if (!MayPlace(i) || Unwanted(card, 2) || !(power > threshold && power >= theirs || freeTribute && card.Level > 4) ||
                card.Level <= 4 && !HasFreeZone || Tributes(i) is null) continue;
            (best, threshold) = (i, power);
        }
        if (best >= 0) return best;
        if (!HasFreeZone) return -1;
        bool pressed = NativeCpuWishes.Pressed(duel, side);
        return Enumerable.Range(0, Hand.Count).Where(i => Hand[i].IsMonster && Hand[i].Level < 5 && MayPlace(i) && !Unwanted(Hand[i], pressed ? 1 : 2)).Append(-1).First();
    }

    private int ForFlip()
    {
        const ushort manEaterBug = 0x1F4, haneHane = 0x21C, magicianOfFaith = 0x1AB, maskOfDarkness = 0x65, skelengel = 0x21B, morphingJar = 0x24E,
            weatherReport = 0x246, dragonPiper = 0x27, princessOfTsurugi = 0x109, greenkappa = 0x249, trapMaster = 0xDF, morphingJar2 = 0x48B,
            cyberJar = 0x452;
        int hand = Hand.Count;
        (ushort Card, bool Useful)[] order =
        [
            (manEaterBug, now.EnemyCount > 0), (haneHane, now.EnemyCount > 0),
            (magicianOfFaith, InGraveyard(22)), (maskOfDarkness, InGraveyard(21)),
            (skelengel, hand < 3 || hand + 2 < duel.HandFor(enemy).Count), (morphingJar, hand < 3 || hand + 2 < duel.HandFor(enemy).Count),
            (weatherReport, duel.FaceUpSpellTraps(SwordsOfRevealingLight, enemy) > 0), (dragonPiper, duel.FaceUpSpellTraps(DragonCaptureJar, enemy) > 0),
            (princessOfTsurugi, EnemySpellTraps > 1), (greenkappa, EnemySets > 1), (trapMaster, EnemySets > 0),
            (morphingJar2, now.Balance < 0), (cyberJar, now.Balance < 0),
        ];
        foreach (var (wanted, useful) in order)
            if (useful && Enumerable.Range(0, hand).FirstOrDefault(i => Hand[i].Id == wanted && MayPlace(i), -1) is >= 0 and var at) return at;
        return -1;
    }

    /// <summary>005AE3E0: monsters he keeps in the hand. Strictness 1 applies when the opponent could defeat him next turn.
    /// Dragon Piper and Weather Report wait for the card they answer while the opponent still has it in the hand or the Graveyard.</summary>
    private bool Unwanted(Card card, int strictness) => card.Id switch
    {
        >= 0x10 and <= 0x14 => true, // Exodia
        Relinquished => true,
        Sangan or WitchOfTheBlackForest when strictness == 1 => true,
        0x452 when now.Balance > 0 => true, // Cyber Jar
        _ when strictness < 2 => false,
        0xF => now.Balance > 0, // Time Wizard
        0x39 or 0x76D => true, // Kuriboh
        0x65 => !InGraveyard(21), // Mask of Darkness
        0x27 => StillToCome(DragonCaptureJar), // Dragon Piper
        0x246 => StillToCome(SwordsOfRevealingLight), // Weather Report
        0x1AB => !InGraveyard(22), // Magician of Faith
        0xDF or 0x109 or 0x249 => EnemySets == 0, // Trap Master, Princess of Tsurugi, Greenkappa
        0x182 or 0x18C or 0x18D or 0x1A5 or 0x1E7 or 0x27A => duel.FaceUpSpellTraps(GravityBind) == 0, // the weak direct attackers
        0x4DE => now.FaceUpEnemyCount == 0, // Copycat
        Fisherman or DeepseaWarrior => duel.FaceUpSpellTraps(Umi) == 0 && duel.HandFor(side).Concat(duel.Graveyard(side)).Any(other => other.Id == Umi),
        _ => false,
    };

    private bool StillToCome(ushort card) => duel.FaceUpSpellTraps(card, enemy) == 0 && duel.HandFor(enemy).Concat(duel.Graveyard(enemy)).Any(held => held.Id == card);

    // ---- Position ----

    /// <summary>005AE220: monsters he places face-down and leaves there.</summary>
    private static bool StaysSet(Card card) => HasFlip(card) || card.Id is AncientLamp or BlastSphere or Kiseitai or Nuvia;

    /// <summary>005AE270: whether a Normal Summon, or a Special Summon that lets him choose, goes face-down.</summary>
    public bool Sets(Card card)
    {
        if (duel.FaceUpSpellTraps(LightOfIntervention) == 0)
        {
            // Time Wizard, Dream Clown, Dragon Seeker, Cannon Soldier, Relinquished, Senju, Sonic Bird, Berfomet, Copycat, Slate
            // Warrior, Thousand-Eyes Restrict, Fire Princess, Maryokutai: their effects need them face-up.
            if (card.Id is 0xF or 0x77 or 0x1F3 or 0x1FF or Relinquished or 0x455 or 0x462 or 0x4D8 or 0x4DE or 0x4E6 or 0x534 or ThousandEyes or 0x59A or 0x5F5)
                return false;
            if (card.Id is Fisherman or DeepseaWarrior && duel.FaceUpSpellTraps(Umi) > 0) return false;
            if (StaysSet(card)) return true;
        }
        return PrefersDefense(card);
    }

    /// <summary>005AE0A0 on the printed attributes; without a preference, Attack Position.</summary>
    public bool PrefersDefense(Card card) => now.PrefersDefense(card.Attack, card.Defense) ?? false;

    /// <summary>005B77F0: the position he wants for the monster in the zone, or null to leave it. Before the battle only the
    /// monsters that would attack turn; afterwards 005ADEC0 weighs each one.</summary>
    public bool? WantsDefense(int slot, NativeCpuBattle? battleAhead)
    {
        if (battleAhead is not null) return battleAhead.Attacked(slot) ? false : null;
        var card = duel.Monsters[side, slot]!;
        bool faceDown = duel.MonsterFaceDown[side, slot];
        if (faceDown && (HasFlip(card) || card.Id is AncientLamp or BlastSphere or Kiseitai)) return true;
        if (!faceDown && card.Id == DancingFairy && now.EnemyCount == 0 && now.OwnCount > 1) return true;
        var stats = now.OwnStats(slot);
        return now.PrefersDefense(stats.Attack, stats.Defense);
    }

    // ---- FLIP effects ----

    /// <summary>005B6690: Set monsters he turns up for their effect alone. The others wait to be attacked.</summary>
    public bool FlipsForEffect(int slot) => duel.MonsterFaceDown[side, slot] && duel.Monsters[side, slot]!.Id switch
    {
        0x53 or 0xDF => EnemySets + Enumerable.Range(0, 5).Count(z => duel.Spells[enemy, z] is { ClassCode: 21 } && !duel.SpellFaceDown[enemy, z]) > 0, // Reaper of the Cards, Trap Master
        0x1F4 or 0x21C or 0x259 or 0x280 => now.EnemyCount > 0, // Man-Eater Bug, Hane-Hane, Penguin Soldier, Invader of the Throne
        0x231 or 0x2FA => true, // Needle Worm, Parasite Paracide
        0x249 or 0x5F1 => EnemySpellTraps > 1, // Greenkappa, Tornado Bird
        0x24E => Hand.Count < 5, // Morphing Jar
        0x452 or 0x48B => now.Balance < 0, // Cyber Jar, Morphing Jar #2
        0x4E7 => FaceUpEnemies.Any(z => duel.BattleProspectOf(enemy, z).Stats.TypeCode == 7), // Electromagnetic Bagworm
        0x53A => FaceUpEnemies.Any(z => duel.Monsters[enemy, z]!.Level == 4), // 4-Starred Ladybug of Doom
        _ => false,
    };

    private IEnumerable<int> FaceUpEnemies => Enumerable.Range(0, 5).Where(z => duel.Monsters[enemy, z] is not null && !duel.MonsterFaceDown[enemy, z]);

    /// <summary>The Clowns change position for their effect: Crass Clown to Attack, Dream Clown to Defense (005B6690).</summary>
    public bool TurnsForEffect(int slot) => !duel.MonsterFaceDown[side, slot] && now.EnemyCount > 0 && duel.Monsters[side, slot]!.Id switch
    {
        0x5E => duel.DefensePosition[side, slot],
        0x77 => !duel.DefensePosition[side, slot],
        _ => false,
    };

    /// <summary>005B6E40: a Set FLIP monster about to be Tributed is turned up first when its effect is of use.</summary>
    public bool FlipsBeforeTribute(int slot) => duel.MonsterFaceDown[side, slot] && HasFlip(duel.Monsters[side, slot]!) && duel.CanChangePosition(slot) &&
        duel.Monsters[side, slot]!.Id switch
        {
            0x53 or 0xDF or 0x1F4 or 0x21C or 0x259 or 0x280 or 0x452 or 0x48B => FlipsForEffect(slot),
            0x249 => EnemySpellTraps > 1,
            0x24E => Hand.Count <= 5,
            _ => true,
        };
}

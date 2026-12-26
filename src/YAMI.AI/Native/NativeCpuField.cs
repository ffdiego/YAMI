using YAMI.Cards;
using YAMI.Core;

namespace YAMI.AI;

/// <summary>One attack Joey would declare: from his zone to the opponent's, or directly (target -1).</summary>
internal readonly record struct NativeCpuAttack(int Source, int Target, short Score, bool OwnLost, bool EnemyLost);

/// <summary>What Joey expects of the Battle Phase: the sum of the scores, who attacked, and the monsters lost and left.</summary>
internal sealed record NativeCpuBattle(int Score, int Attackers, int OwnLosses, int EnemyLosses, int OwnSurvivors)
{
    public bool Attacked(int slot) => (Attackers & 1 << slot) != 0;
}

/// <summary>
/// The two rows of monsters as Joey sees them when he plans a battle: his own as if revealed, the opponent's Set ones as
/// 1000/1000 up to Level 4 and 1900/1900 above. It is a copy of the duel, so a plan can remove monsters from it. Port of
/// 005B08B0 (plan), 005B0A50, 005B0B90 (attacker), 005B0D90 (target) and 005B05A0 (willingness) for every card; the score
/// of one battle is <see cref="NativeAiCombat"/>. Attributes are not recalculated after a planned loss, a difference from
/// the original. Evidence: RE/docs/research/ai-battle-and-summon-2026-12-22.md.
/// </summary>
internal sealed class NativeCpuField
{
    private const ushort InsectQueen = 0x2F9, PantherWarrior = 0x2E8, JiraiGumo = 0x16E, GoblinAttackForce = 0x540, Dreamsprite = 0x5F2,
        TotalDefenseShogun = 0x31C, Metalmorph = 0x291, FairyMeteorCrush = 0x521, CyclonLaser = 0x604;

    private sealed record Fighter(Card Card, NativeAiStats Stats, bool FaceUp, bool Defense, bool MayAttack, bool MayChange, bool AttacksPast, bool NeverDirect)
    {
        public NativeAiMonster Native => new(Stats, Card.Id, Defense, FaceUp, Card.Level);
        /// <summary>005ADDC0: what the other side counts for it.</summary>
        public int SeenAttack => Native.OpponentStats.Attack;
    }

    private readonly Duel duel;
    private readonly int side;
    private readonly Fighter?[] own = new Fighter?[5], enemy = new Fighter?[5];
    private int attacked;

    public NativeCpuField(Duel duel, int side)
    {
        this.duel = duel;
        this.side = side;
        for (int z = 0; z < 5; z++)
        {
            own[z] = Read(side, z);
            enemy[z] = Read(1 - side, z);
        }
    }

    private Fighter? Read(int player, int z)
    {
        if (duel.Monsters[player, z] is not { } card) return null;
        var prospect = duel.BattleProspectOf(player, z);
        // 0056B7D0: Zombyra the Dark is no attacker against an empty field, so it is no threat to one either.
        bool stopped = prospect.NeverDirect && Enumerable.Range(0, 5).All(other => duel.Monsters[1 - player, other] is null);
        // 0056DD30 gives a Set monster its printed values, whatever would count once it is turned up (demo duel 1797972196 #148: Flash
        // Assailant); his own he plans as if turned up.
        var stats = player != side && duel.MonsterFaceDown[player, z] ? prospect.Stats with { Attack = card.Attack, Defense = card.Defense } : prospect.Stats;
        return new(card, stats, !duel.MonsterFaceDown[player, z], duel.DefensePosition[player, z], prospect.MayAttack && !stopped,
            duel.PositionMayChange(player, z), prospect.AttacksPast, prospect.NeverDirect);
    }

    /// <summary>The hand monster on the field in Attack Position, its Tributes gone (005B1610). Its calculated ATK is returned.</summary>
    public int Summon(Card card, int slot, IReadOnlyList<int> tributes, int? lent)
    {
        var prospect = duel.BattleProspectOf(side, slot, card, tributes);
        foreach (int tribute in tributes) own[tribute] = null;
        if (lent is int taken) enemy[taken] = null;
        for (int z = 0; z < 5; z++)
        {
            if (z != slot && own[z] is { } beside && duel.BattleProspectBeside(side, z, side, slot, card, tributes) is { } mine)
                own[z] = beside with { MayAttack = mine.MayAttack, Stats = mine.Stats };
            // Demo duel 1797947882 #185: Nuvia the Wicked has 1800, not 2000, once Goblin Attack Force would be there.
            if (enemy[z] is { } facing && duel.BattleProspectBeside(1 - side, z, side, slot, card, tributes) is { } theirs)
                enemy[z] = facing with { MayAttack = theirs.MayAttack, Stats = facing.FaceUp ? theirs.Stats : facing.Stats };
        }
        // The planned zone has no marks yet, so the monster counts as free to change position, as in the original.
        own[slot] = new(card, prospect.Stats, true, false, prospect.MayAttack, true, prospect.AttacksPast, prospect.NeverDirect);
        return prospect.Stats.Attack;
    }

    /// <summary>His monsters that may still turn to Attack Position do, except Set ones with a FLIP effect (005B09C0).</summary>
    public NativeCpuField Prepare()
    {
        for (int z = 0; z < 5; z++)
            if (own[z] is { Defense: true, MayChange: true } waiting && (waiting.FaceUp || CardRegistry.For(waiting.Card.Id) is not FlipMonster))
                own[z] = waiting with { FaceUp = true, Defense = false };
        return this;
    }

    /// <summary>Attack after attack until none is worth it (005B0A50); nothing in a turn without a Battle Phase, such as the
    /// duel's first (005A0DD0). Changes this copy.</summary>
    public NativeCpuBattle Fight()
    {
        int score = 0, ownLosses = 0, enemyLosses = 0;
        while (duel.MayPlanBattle(side) && NextAttack() is { } attack)
        {
            score += attack.Score;
            attacked |= 1 << attack.Source;
            if (attack.OwnLost) { own[attack.Source] = null; ownLosses++; }
            if (attack.EnemyLost) { enemy[attack.Target] = null; enemyLosses++; }
        }
        return new(score, attacked, ownLosses, enemyLosses, own.Count(m => m is not null));
    }

    /// <summary>The next attack: the weakest attacker with a target worth it (005B0B90).</summary>
    public NativeCpuAttack? NextAttack() => Attacks().Cast<NativeCpuAttack?>().FirstOrDefault();

    /// <summary>The attack each monster would make now, in Joey's order.</summary>
    public IEnumerable<NativeCpuAttack> Attacks()
    {
        var ready = Enumerable.Range(0, 5).Where(z => (attacked & 1 << z) == 0 && own[z] is { FaceUp: true, MayAttack: true } m &&
            (!m.Defense || m.Card.Id == TotalDefenseShogun)).Select(z => new NativeAiAttackKey(z, own[z]!.Card.Id, own[z]!.Stats.Attack));
        foreach (int source in NativeAiSequence.OrderAttackers(ready))
            if (Target(source) is { } attack) yield return attack;
    }

    // 005B0D90. Equal scores: a Set target always replaces the one before it, a face-up one only with more DEF.
    private NativeCpuAttack? Target(int source)
    {
        var attacker = own[source]!;
        if (attacker.AttacksPast || !attacker.NeverDirect && enemy.All(m => m is null))
            return attacker.Stats.Attack > 0 && Willing(source, -1) ? new(source, -1, unchecked((short)attacker.Stats.Attack), false, false) : null;
        NativeAiCombatEvent? best = null;
        int bestTarget = -1;
        for (int target = 0; target < 5; target++)
        {
            if (enemy[target] is not { } defender || !duel.AttackerMayChoose(side, source, attacker.Card, target) || !Willing(source, target)) continue;
            var battle = NativeAiCombat.Evaluate(attacker.Native, defender.Native, source, target, Context(source)).Value!;
            if (!NativeAiSequence.PreferTarget(battle, best, defender.FaceUp, defender.Stats.Defense, best is null ? 0 : enemy[bestTarget]!.Stats.Defense)) continue;
            best = battle;
            bestTarget = target;
        }
        return best is null ? null : new(source, bestTarget, best.Score, best.AttackerRemoved, best.DefenderRemoved);
    }

    private NativeAiCombatContext Context(int source) => NativeAiCombatContext.ResolvedNoExternalModifiers with
    {
        MetalmorphCount = duel.EquippedWith(side, source, Metalmorph),
        PierceToOpponent = duel.EquippedWith(side, source, FairyMeteorCrush, side) + duel.EquippedWith(side, source, CyclonLaser, side) > 0,
        PierceToAttacker = duel.EquippedWith(side, source, FairyMeteorCrush, 1 - side) + duel.EquippedWith(side, source, CyclonLaser, 1 - side) > 0,
        SuppressDamageToDefender = duel.BattleDamagePrevented(1 - side),
        SuppressDamageToAttacker = duel.BattleDamagePrevented(side),
    };

    /// <summary>005B05A0: whether he accepts the risk of this attack. A monster that could turn to Defense Position instead
    /// does not attack while another of the opponent's has 1000 ATK more than it.</summary>
    private bool Willing(int source, int target)
    {
        var attacker = own[source]!;
        int attack = attacker.Stats.Attack;
        switch (attacker.Card.Id)
        {
            case InsectQueen or PantherWarrior when !duel.AttackTributePaid(side, source) && !own.Any(m => m is not null && m.Stats.Attack < attack):
                return false; // The Tribute it needs must be weaker.
            case JiraiGumo when (enemy.Any(m => m is not null) || attack < duel.Life[1 - side]) && duel.Life[side] > 4000:
                return false;
            case GoblinAttackForce when target >= 0 && enemy[target]! is var facing &&
                (!facing.FaceUp || (facing.Defense ? facing.Stats.Defense < 2000 : facing.Stats.Attack < 1900)):
                return false;
        }
        if (target < 0)
        {
            if (duel.Life[1 - side] <= attack || !attacker.MayChange) return true;
            if (attack < 300) return false;
        }
        else
        {
            if (enemy[target] is { FaceUp: true, Card.Id: Dreamsprite } && enemy.Any(m => m is not null && !(m.FaceUp && m.Card.Id == Dreamsprite))) return false;
            if (!attacker.MayChange) return true;
        }
        return StrongestEnemyAttack(target) < attack + 1000;
    }

    /// <summary>005ADE40: the opponent's highest ATK among monsters that may attack, or -1.</summary>
    public int StrongestEnemyAttack(int except = -1) =>
        Enumerable.Range(0, 5).Where(z => z != except && enemy[z] is { MayAttack: true }).Select(z => enemy[z]!.SeenAttack).DefaultIfEmpty(-1).Max();

    public int OwnAttackSum => own.Sum(m => m?.Stats.Attack ?? 0);
    /// <summary>005B0330 over 005ADDC0, which does not look whether there is a monster: an empty zone reads as a Set one of Level 4 or
    /// less, 1000 (demo duels 1797925828 #410, 1797929483 #524).</summary>
    public int EnemyAttackSum => enemy.Sum(m => m?.SeenAttack ?? 1000);
    public int StrongestOwnAttack => own.Select(m => m?.Stats.Attack ?? -1).Max();
    public int StrongestOwnDefense => own.Select(m => m?.Stats.Defense ?? -1).Max();
    public int OwnCount => own.Count(m => m is not null);
    public int EnemyCount => enemy.Count(m => m is not null);
    public int FaceUpEnemyCount => enemy.Count(m => m is { FaceUp: true });
    public NativeAiStats OwnStats(int slot) => own[slot]!.Stats;

    /// <summary>005AFE90: 2 when his strongest ATK beats everything the opponent shows, 0 when he holds, -2 when he is behind.</summary>
    public int Balance
    {
        get
        {
            var shown = enemy.Where(m => m is { FaceUp: true }).ToArray();
            int attack = shown.Select(m => m!.Stats.Attack).Append(0).Max(), top = shown.Select(m => m!.Stats.Defense).Append(attack).Max();
            int ownAttack = Math.Max(0, StrongestOwnAttack);
            return top < ownAttack ? 2 : attack <= Math.Max(ownAttack, StrongestOwnDefense) ? 0 : -2;
        }
    }

    /// <summary>005AE0A0, for a monster with these attributes: true Defense Position, false Attack Position, null no preference.</summary>
    public bool? PrefersDefense(int attack, int defense)
    {
        const ushort fairyBox = 0x590;
        if (EnemyCount == 0 && duel.Life[1 - side] <= OwnAttackSum) return attack == 0;
        if (attack == 0) return true;
        if (duel.FaceUpSpellTraps(fairyBox, side) > 0) return false;
        int threat = StrongestEnemyAttack();
        if (threat - attack > 999) return true;
        if (attack < defense)
        {
            if (threat <= attack && attack >= 1700) return false;
            if (Math.Max(StrongestOwnAttack, StrongestOwnDefense) <= defense && defense > 1500) return true;
            if (FaceUpEnemyCount > 0 && threat <= attack) return false;
        }
        else if (threat <= attack || threat - attack <= 300 && duel.Life[side] > 300) return false;
        return threat <= attack + 300 ? null : true;
    }
}

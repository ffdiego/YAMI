namespace YAMI.Cards;

/// <summary>
/// One face-up monster gains or loses ATK or DEF until the end of the turn. All five share the native primary 00588AE0 and the
/// candidate 0057AE20 (face-up, on either side); the target is picked on activation. Usable in the Main Phase and in every
/// "activate a card?" window, and they open the window of the battle step (005683F0).
/// </summary>
internal static class BattleStats
{
    public static bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(Candidate);

    /// <summary>005B3FA0, cases 0x3F7 and 0x43A: the CPU changes the monster of <paramref name="side"/> in this battle when it is
    /// in the position the change is for.</summary>
    public static int CpuPreference(EffectContext ctx, FieldMonster monster, int side, bool defense)
    {
        var fighting = ctx.Board.Attack is { } attack ? attack.Attacker.Side == side ? attack.Attacker : attack.Target : null;
        bool inBattle = fighting is not null && fighting.Side == monster.Side && fighting.Slot == monster.Slot && monster.InDefensePosition == defense;
        return (inBattle ? 100000 : 0) + (monster.Side == side ? 10000 : 0) + (defense ? monster.Defense : monster.Attack);
    }

    public static IEnumerable<EffectStep> Change(EffectContext ctx, int side, int attack, int defense)
    {
        var pick = ctx.ChooseMonster(Candidate, monster => CpuPreference(ctx, monster, side, defense != 0)).OnActivation();
        yield return pick;
        if (pick.Chosen is { } monster) yield return ctx.ChangeStats(monster, attack, defense);
    }

    private static bool Candidate(FieldMonster monster) => !monster.FaceDown;
}

// "Increase 1 selected monster's ATK by 500 points during the turn this card is activated."
[CardId(1015)]
public sealed class Reinforcements : TrapCard
{
    public override bool TargetsOneMonster => true;
    public override bool OpensBattleStep => true;
    public override bool CanActivate(EffectContext ctx) => BattleStats.CanActivate(ctx);
    public override bool CpuWantsToActivate(EffectContext ctx) => false; // only as an answer (NativeCpuResponses)
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => BattleStats.Change(ctx, ctx.Owner, 500, 0);
}

// "Increase a selected monster's DEF by 500 points during the turn this card is activated."
[CardId(1016)]
public sealed class CastleWalls : TrapCard
{
    public override bool TargetsOneMonster => true;
    public override bool OpensBattleStep => true;
    public override bool CanActivate(EffectContext ctx) => BattleStats.CanActivate(ctx);
    public override bool CpuWantsToActivate(EffectContext ctx) => false;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => BattleStats.Change(ctx, ctx.Owner, 0, 500);
}

// "Decrease 1 selected monster's DEF by 500 points during the turn this card is activated."
[CardId(1082)]
public sealed class SnakeFang : TrapCard
{
    public override bool TargetsOneMonster => true;
    public override bool OpensBattleStep => true;
    public override bool CanActivate(EffectContext ctx) => BattleStats.CanActivate(ctx);
    public override bool CpuWantsToActivate(EffectContext ctx) => false;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => BattleStats.Change(ctx, ctx.Opponent, 0, -500);
}

// "Increase 1 monster's ATK by 700 points during the turn this card is activated."
[CardId(1075)]
public sealed class RushRecklessly : SpellCard
{
    public override bool OpensBattleStep => true;
    public override bool CanActivate(EffectContext ctx) => BattleStats.CanActivate(ctx);
    public override bool CpuWantsToActivate(EffectContext ctx) => false;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => BattleStats.Change(ctx, ctx.Owner, 700, 0);
}

// "Increase 1 monster's DEF by 700 points during the turn this card is activated."
[CardId(1076)]
public sealed class TheReliableGuardian : SpellCard
{
    public override bool OpensBattleStep => true;
    public override bool CanActivate(EffectContext ctx) => BattleStats.CanActivate(ctx);
    public override bool CpuWantsToActivate(EffectContext ctx) => false;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => BattleStats.Change(ctx, ctx.Owner, 0, 700);
}

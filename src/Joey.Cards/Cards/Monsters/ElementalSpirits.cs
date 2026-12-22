namespace Joey.Cards;

// Both are Special Summoned by banishing 1 monster of their Attribute from the Graveyard (Core
// GraveyardBanishSummonRules). Their position effect shares the native primary 005907D0: the chosen
// face-up opposing monster (candidate filter 0057B1F0: opponent's Monster Card Zone, not shielded by
// 0056C510) changes position. The choice is optional ("you may", "you can").
internal static class ElementalSpirit
{
    public static IEnumerable<EffectStep> ChangeOpponentPosition(EffectContext ctx, bool locksForTurn)
    {
        if (ctx.Board.ActivePlayer != ctx.Opponent) yield break;
        bool Candidate(FieldMonster monster) => monster.Side == ctx.Opponent && !monster.FaceDown;
        if (!ctx.Board.Monsters.Any(Candidate)) yield break;
        // Preparation 0057CD40 asks the human dlg 0xFA ("Activate the effect of …?"); with yes, the target text of
        // 005944D0 and the pick follow. The CPU turns the strongest attacker to Defense.
        var use = ctx.Confirm() with { CpuAccepts = ctx.Board.Monsters.Any(m => Candidate(m) && !m.InDefensePosition) };
        yield return use;
        if (!use.Accepted) yield break;
        var pick = ctx.ChooseMonster(Candidate, monster => monster.InDefensePosition ? -1 : monster.Attack);
        yield return pick;
        if (pick.Chosen is { } target) yield return new ChangePosition(target) { LocksForTurn = locksForTurn };
    }
}

// "...As long as this monster remains face-up on the field, during each of your opponent's Standby
// Phases, you can change the battle position of 1 of your opponent's face-up Monster Cards. Once
// changed, the monster must remain in this position for the rest of the turn."
[CardId(1517)]
public sealed class AquaSpirit : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx) =>
        ElementalSpirit.ChangeOpponentPosition(ctx, locksForTurn: true);
}

// "...As long as this monster remains face-up on the field, you may change the battle position of 1 of
// your opponent's face-up Monster Cards at each End Phase of your opponent's turn."
[CardId(1519)]
public sealed class GarudaTheWindSpirit : EffectMonster
{
    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx) =>
        ElementalSpirit.ChangeOpponentPosition(ctx, locksForTurn: false);
}

// "...Decreases the ATK of all your opponent's monsters by 300 points during your opponent's Battle Phase only." (0056E512)
[CardId(1515)]
public sealed class SoulOfPurityAndLight : EffectMonster
{
    public override (int Attack, int Defense) StatBonus(int owner, StatBoard board, StatTarget monster, StatTarget? self) =>
        monster.Side != owner && !monster.FaceDown && board.BattlePhase && board.ActivePlayer == monster.Side ? (-300, 0) : default;
}

// "...Increase the ATK of this card by 300 points during your Battle Phase only." (0056E3E0)
[CardId(1516)]
public sealed class SpiritOfFlames : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        board.BattlePhase && board.ActivePlayer == owner ? (300, 0) : default;
}

// "...Increase the ATK of this card by 300 points during your opponent's Battle Phase only." (0056E3FA)
[CardId(1518)]
public sealed class TheRockSpirit : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        board.BattlePhase && board.ActivePlayer != owner ? (300, 0) : default;
}

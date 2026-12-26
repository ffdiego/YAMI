namespace YAMI.Cards;

// "During your Standby Phase, you can look at 1 face-down card that's been Set by your opponent as long as this card remains
// face-up on the field."
// Native (scratch/ghidra-peek-card-primaries.zip): availability 0057F9F0 (own Standby Phase, face-up, once), candidates
// 0057AA30 (an occupied face-down zone of the opponent: monsters, Spells/Traps, Field), primary 00585E70: turn it face-up
// (00575160 arg 1), show it (00578430, opcode 0x75), wait 0xF updates (0xF1), turn it face-down again (00575160 arg 0).
[CardId(579)]
public sealed class PatrolRobo : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfOnField is not { FaceDown: false }) yield break;
        bool Hidden(FieldMonster m) => m.Side == ctx.Opponent && m.FaceDown;
        bool HiddenCard(FieldSpellTrap c) => c.Side == ctx.Opponent && c.FaceDown;
        if (!ctx.Board.Monsters.Any(Hidden) && !ctx.Board.SpellTraps.Any(HiddenCard)) yield break;
        var use = ctx.Confirm() with { CpuAccepts = true };
        yield return use;
        if (!use.Accepted) yield break;
        var pick = ctx.ChooseSpellTrap(HiddenCard, card => 1) with { AlsoMonsters = Hidden, MonsterPreference = _ => 1 };
        yield return pick;
        if (pick.ChosenMonster is { } monster)
        {
            yield return ctx.RevealFaceUp(monster);
            var shown = monster with { FaceDown = false };
            yield return ctx.ShowMonster(shown);
            yield return ctx.TurnFaceDown(shown);
        }
        else if (pick.Chosen is { } card)
        {
            yield return new TurnSpellTrap(card, FaceDown: false);
            yield return new Pause(ctx.Owner, 0xF);
            yield return new TurnSpellTrap(card with { FaceDown = false }, FaceDown: true);
        }
    }
}

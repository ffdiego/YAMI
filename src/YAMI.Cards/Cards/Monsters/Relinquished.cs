namespace YAMI.Cards;

// "This monster can take on the ATK and DEF of 1 opponent's monster on the field (a face-down monster results in an ATK
// and DEF of 0). Treat the selected monster as an Equip Spell Card and use it to equip [this card]. You may use this
// effect only once per turn and can equip [this card] with only 1 monster at a time."
// Shared native slots (730 and 1334): availability 0057FF50 needs no absorbed card yet (0056D560, link type 5), a free
// Spell & Trap Zone of its own (0056A400) and the once-per-turn bit 9. Candidates 00579C40: any monster of the opponent,
// either face, not shielded (0056C510). Primary 00586FB0: with this card still face-up on the field and a free zone, the
// target moves there as it is (00577CA0) and is linked with type 5 (005749B0); otherwise the target is destroyed (00577C60).
// 0056DD30 then takes the absorbed card's printed ATK/DEF as the base (0 while it is face-down). In battle, a would-be
// destruction of this card destroys the absorbed card instead, attacking or defending (005B8210, 005A3510): see
// EquipFromField.Absorbed. The CPU always uses the effect (005AE3E0 returns true for 0x2DA); its target is a heuristic.
public abstract class AbsorbingMonster : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false, AbsorbedMonsters: 0 } && ctx.FreeSpellTrapZonesOf(ctx.Owner) > 0 &&
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.Shielded);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? 0 : 1 + monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        if (ctx.SelfOnField is { FaceDown: false } self) yield return ctx.AbsorbMonster(chosen, self);
        else yield return ctx.Destroy(chosen);
    }
}

// "... When your opponent's monster attacks this monster with an ATK higher than [this card], the equipped monster is
// destroyed instead of [this card]. Any Life Point damage you receive from the attacking monster when [this card] is
// equipped is also inflicted on your opponent."
// Native 00578540 mirrors the damage of any battle it loses while holding the absorbed card (only 0x2DA, not 1334).
[CardId(730)]
public sealed class Relinquished : AbsorbingMonster
{
    public override bool MirrorsBattleDamageWhileAbsorbing => true;
}

// "As long as this card remains face-up on the field, other monsters cannot change their positions or attack. ..."
// The attack check 0056B7D0 and the position check 0056B5A0 count face-up copies (005699C0(0x536)) other than the
// monster itself. The battle substitution of 005B8210 also covers this card, although its text does not say so.
[CardId(1334)]
public sealed class ThousandEyesRestrict : AbsorbingMonster
{
    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => !IsSelf(ctx, attacker);

    public override bool HoldsPosition(EffectContext ctx, FieldMonster monster) => !IsSelf(ctx, monster);

    // Another copy of this card is locked by this one, as in the native count.
    private static bool IsSelf(EffectContext ctx, FieldMonster monster) =>
        ctx.SelfOnField is { } self && self.Side == monster.Side && self.Slot == monster.Slot;
}

namespace YAMI.Cards;

// "When your opponent uses a Spell, Trap, or Effect Monster Card to destroy your Trap Card(s), this card can be destroyed
// as a substitute for your Trap Card(s)."
// Native (RE/docs/evidence/c-spirit-elimination-fake-trap.txt, fake-trap-guard.txt): availability 0057FC70 answers an
// opponent's link of a listed card. Heavy Storm, Gryphon Wing, Harpie's Feather Duster and Final Destiny (0x425, 0x426,
// 0x29F, 0x42B) need another Trap in the owner's Spell/Trap Zones; Greenkappa (0x249, 2 picks) and the single-target cards
// (0x53, 0xDF, 0x3EC, 0x437, 0x46E, 0x46F, 0x609) need a picked Trap. The primary 00586B30 shows each of those Traps that
// is face-down (00575160, 00578430, 0xF1 15, turned back) and sets the link's flag 0x10; the destruction filter 00576200
// then skips the owner's Traps in the Spell/Trap Zones except a Fake Trap (flag 4). For a single-target link it destroys
// itself at once (00577880); otherwise it stays face-up and the link destroys it in their place.
[CardId(689)]
public sealed class FakeTrap : TrapCard
{
    private static readonly HashSet<ushort> MassDestroyers = [1061, 1062, 671, 1067];
    private const ushort Greenkappa = 585;
    private static readonly HashSet<ushort> TargetedDestroyers = [83, 223, 1004, 1079, 1134, 1135, 1545];

    // It waits face-up for the link it answers (destroyed by it, or by itself on a single-target link).
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => Guarded(ctx).Any();

    public override bool CpuWantsToActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link) yield break;
        foreach (var trap in Guarded(ctx).Where(trap => trap.FaceDown))
            yield return new RevealSetCard(trap, TurnBack: true);
        yield return ctx.GuardTrapsFromLink(link);
        if (TargetedDestroyers.Contains(link.Card.Id) && ctx.SelfSpellTrap is { } self)
            yield return ctx.Destroy(self);
    }

    // The owner's Traps the link would destroy.
    private static IEnumerable<FieldSpellTrap> Guarded(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link || link.Side != ctx.Opponent) return [];
        bool NotSelf(FieldSpellTrap card) => ctx.SelfSpellTrap is not { } self || card.Slot != self.Slot;
        bool OwnTrap(FieldSpellTrap card) => card.Side == ctx.Owner && !card.IsFieldSpell && card.Card.IsTrap && NotSelf(card);
        if (MassDestroyers.Contains(link.Card.Id)) return ctx.Board.SpellTraps.Where(OwnTrap).ToList();
        if (link.Card.Id == Greenkappa || TargetedDestroyers.Contains(link.Card.Id))
            return link.TargetSpellTraps.Where(OwnTrap).ToList();
        return [];
    }
}

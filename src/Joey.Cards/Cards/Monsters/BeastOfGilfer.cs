namespace Joey.Cards;

// "When this card is sent to the Graveyard, it can be treated as an Equip Spell Card and can be used to equip 1
// monster on the field. The ATK of a monster equipped with this card decreases by 500 points."
// Native P219 (RE/docs/evidence/c03-gilfer-kiseitai.txt): the trigger 005965E0 needs a free Spell & Trap Zone of the
// owner (0056A400) and a candidate of the Equip Spell filter 0057A470 (face-up, not shielded); the human is asked
// (dlg 0x42 with the card name) and picks the monster, the CPU always equips an opponent's monster (005B0150).
// The primary 0058E580 moves it from the Graveyard to that zone and links it (00574990).
[CardId(1242)]
public sealed class BeastOfGilfer : EffectMonster
{
    public override EquipmentEffect? Equipment { get; } = new(-500);

    private static bool Candidate(FieldMonster monster) => !monster.FaceDown && !monster.Shielded;

    public override IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx)
    {
        if (ctx.SelfInOwnGraveyard() is null || ctx.FreeSpellTrapZonesOf(ctx.Owner) == 0 ||
            !(ctx.Arrival?.MonstersAtArrival ?? ctx.Board.Monsters).Any(Candidate))
            yield break;
        // The trigger is kept on what the field held when the card arrived; it is shown used (0x72), and with no candidate
        // left by then it ends there, without the question (exodia k5fSE9 749-757: Gilfer first of Dark Hole's victims). So it does
        // when a summon or damage came after its arrival: it is not among the latest events (005965E0; demo duels 1797924843 #405,
        // a Tribute, and 1797948972 #607, Blast Sphere).
        var ask = ctx.Confirm() with
        {
            Question = "@2Beast of Gilfer@0 has been sent to the @2Graveyard@0. Do you wish to @3equip@0 it to a monster on the Field?",
            CpuAccepts = ctx.Board.MonstersOf(ctx.Opponent).Any(Candidate),
            NeedsMonster = monster => ctx.Overtaken?.Invoke() != true && Candidate(monster),
        };
        yield return ask;
        if (!ask.Accepted) yield break;
        // 005965E0 state 2: the pick follows the yes with no text.
        var pick = ctx.ChooseMonster(Candidate, monster => (monster.Side == ctx.Opponent ? 10000 : 0) + monster.Attack) with
            { Prompt = ChooseMonster.SilentPick };
        yield return pick;
        if (pick.Chosen is { } target && ctx.SelfInOwnGraveyard() is { } self)
            yield return ctx.EquipFromGraveyard(self, target);
    }
}

namespace YAMI.Cards;

// "Remove any number of cards in your Graveyard from play. Destroy 1 face-up monster on the
// field whose Level Stars are equal to the number of the cards you removed from play."
// Native 0057CE80 (RE/docs/evidence/v48-skull-lair.txt, v48-field-pick-cards.txt): flipped from Set with a
// target available (00583240 = 2), the human is asked 0x10E "Use the effect now?" (no: it just stays face-up);
// then OK 0xA4 and the own-Graveyard list (mode 0x23, up to 12), reopened without the text until some face-up
// monster's Level equals the count (0059DCA0); the picks are banished; 00591040 shows OK 0x6D and the human
// clicks a face-up monster of that Level (0057C1C0), which is destroyed. The CPU takes the highest count that
// matches an opposing monster, else one of its own.
// Under Spirit Elimination (RE/docs/evidence/c-spirit-elimination-consumers.txt) the count is the owner's field
// monsters (00569D50 in 00583240); after OK 0xA4 the owner clicks its own monsters, each removed from play at once
// (00577950), while some monster's Level lies above the count and within the count plus the monsters left; a right
// click ends once some face-up monster's Level equals the count (0059DCA0). That branch has no CPU pick, so the CPU
// leaves a flipped Skull Lair face-up then.
[CardId(1532)]
public sealed class SkullLair : TrapCard
{
    private const int MaxCount = 12;

    // A Continuous Trap: it stays face-up and its effect can be used again.
    public override bool ActivatesAgainWhileFaceUp => true;

    // A Set Skull Lair can always be flipped (00583240 = 3); face-up, it needs a target.
    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfSpellTrap is { FaceDown: true } || HasTarget(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => !ctx.Board.BanishesFromFieldInstead(ctx.Owner) && HasTarget(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (!HasTarget(ctx)) yield break;
        bool substitute = ctx.Board.BanishesFromFieldInstead(ctx.Owner);
        if (!ctx.ActivatedWhileFaceUp)
        {
            var use = new Confirm(ctx.Owner) { Question = "Use the effect now?", CpuAccepts = !substitute };
            yield return use;
            if (!use.Accepted) yield break;
        }

        if (substitute)
        {
            // ctx.Board is the field at activation: the removed slots are tracked here.
            var gone = new List<int>();
            bool Stays(FieldMonster monster) => monster.Side != ctx.Owner || !gone.Contains(monster.Slot);
            int removed = 0;
            while (true)
            {
                int left = ctx.Board.MonstersOf(ctx.Owner).Count(Stays);
                if (left == 0 || !ctx.Board.Monsters.Where(Stays).Any(monster =>
                        monster.Card.Level > removed && monster.Card.Level <= removed + left)) break;
                var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && Stays(monster), monster => -monster.Attack) with
                {
                    Optional = removed > 0 && Matching(ctx, removed).Any(Stays), IgnoresShield = true,
                    Prompt = removed == 0 ? GraveyardPrompt : ChooseMonster.SilentPick
                };
                yield return pick;
                if (pick.Chosen is not { } removal) break;
                yield return ctx.Banish(removal);
                gone.Add(removal.Slot);
                removed++;
            }
            if (removed == 0 || !Matching(ctx, removed).Any(Stays)) yield break;
            foreach (var step in DestroyOfLevel(ctx, removed)) yield return step;
            yield break;
        }

        int max = Math.Min(MaxCount, MonstersInGraveyard(ctx));
        int cpuCount = Enumerable.Range(1, max).Reverse()
            .Where(count => Matching(ctx, count).Any(monster => monster.Side == ctx.Opponent))
            .Concat(Enumerable.Range(1, max).Reverse().Where(count => Matching(ctx, count).Any()))
            .First();
        string prompt = GraveyardPrompt;
        ChooseFromZone cost;
        while (true)
        {
            cost = ctx.ChooseFromGraveyard(card => card.IsMonster, min: 1, max: max,
                card => -card.Attack) with { Prompt = prompt, CpuCount = cpuCount };
            yield return cost;
            if (cost.Chosen.Count == 0) yield break;
            if (Matching(ctx, cost.Chosen.Count).Any()) break;
            prompt = "";
        }

        int level = cost.Chosen.Count;
        foreach (var card in cost.Chosen) yield return ctx.Banish(card);
        foreach (var step in DestroyOfLevel(ctx, level)) yield return step;
    }

    private const string GraveyardPrompt = "Select the number of monsters to remove from the graveyard.";

    private static IEnumerable<EffectStep> DestroyOfLevel(EffectContext ctx, int level)
    {
        var target = ctx.ChooseMonster(monster => !monster.FaceDown && monster.Card.Level == level,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -10000) with
            { Prompt = "Designate a monster that you wish to destroy." };
        yield return target;
        if (target.Chosen is { } doomed) yield return ctx.Destroy(doomed);
    }

    // 0056CDC0 counts monsters only, and the list of 00599E30 (case 0x5FC) holds nothing else.
    private static int MonstersInGraveyard(EffectContext ctx) => ctx.Board.GraveyardOf(ctx.Owner).Count(card => card.IsMonster);

    private static IEnumerable<FieldMonster> Matching(EffectContext ctx, int count) =>
        ctx.Board.Monsters.Where(monster => !monster.FaceDown && monster.Card.Level == count);

    private static bool HasTarget(EffectContext ctx)
    {
        int count = ctx.Board.BanishesFromFieldInstead(ctx.Owner)
            ? ctx.Board.MonstersOf(ctx.Owner).Count()
            : Math.Min(MaxCount, MonstersInGraveyard(ctx));
        return ctx.Board.CanBanishFromGraveyards(ctx.Owner) && ctx.Board.Monsters.Any(monster => !monster.FaceDown &&
            monster.Card.Level >= 1 && monster.Card.Level <= count);
    }
}

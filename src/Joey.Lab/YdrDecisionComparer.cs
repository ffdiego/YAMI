using System.Globalization;
using Joey.AI;
using Joey.Core;

namespace Joey.Lab;

/// <summary>One recorded decision of Joey beside the one of <see cref="CpuDuelController"/> for the same state.</summary>
/// <param name="Later">Joey did what our CPU wanted, but afterwards in the same turn: only the order differs.</param>
public sealed record YdrDecisionPair(int Record, int Turn, string Joey, string Ours, bool Same, bool Later, string State);

/// <summary>
/// I03: the original's replays hold every decision Joey made. While <see cref="YdrReplayRunner"/> plays one, our CPU is
/// asked at each of them what it would do, without acting, so both choose from the same state. The slot a card goes to is
/// left out; the card, the action, the target and the changes of phase are compared. So are his answers to events (whether he
/// activates a Set card, and which) and what he picks inside an effect (a discard, a target, a card of a list) or discards at the end of
/// the turn, his yes or no and the position of a Special Summon; a pick with one choice, among copies of one card, or that the original
/// draws at random is not counted.
/// </summary>
public static class YdrDecisionComparer
{
    /// <summary>A replay of a player's duel puts Joey on the original's side 0. In the attract demo he plays both.</summary>
    public const int JoeySide = 0;

    public static (YdrReplayReport Replay, IReadOnlyList<YdrDecisionPair> Pairs) Run(YdrFile replay, IReadOnlyList<Card> catalog, bool both = false)
    {
        CpuDuelController?[] cpus = [new(0), new(1)];
        if (!both) cpus[1 - (JoeySide ^ (int)replay.FirstSide)] = null;
        var pairs = new List<YdrDecisionPair>();
        var report = YdrReplayRunner.Run(replay, catalog, host: new()
        {
            OnDecision = (duel, record, line) =>
            {
                int joey = duel.ActivePlayer;
                if (cpus[joey] is not { } cpu || line.StartsWith("turn draw", StringComparison.Ordinal) || duel.Actions.IsBusy) return;
                string theirs = Recorded(duel, joey, line);
                var decision = cpu.Decide(duel);
                string ours = decision.Choices.Count == 0 ? "nothing (" + decision.IdleReason + ")" : Chosen(duel, joey, decision.Choices[0]);
                // From the Battle Phase the original goes straight to the end of the turn; ours leaves the phase first.
                bool same = theirs == ours || theirs == "end turn" && ours == "leave battle";
                pairs.Add(new(record, duel.Turn, theirs, ours, same, false, State(duel, joey)));
            },
            OnPick = (duel, side, theirs, record) =>
            {
                if (cpus[side] is null) return;
                var (names, source) = duel.PendingCardChoice is { } choice
                    ? (choice.Options.Select(option => (option.Target.Side == side ? "his own " : "") + NameAt(duel, option.Target)).ToArray(), Name(choice.Source))
                    : duel.PendingCardSelection is { } list ? (list.EligibleCards.Select(option => Name(option.Card)).ToArray(), Name(catalog.First(card => card.Id == list.EffectResourceId)))
                    : (duel.Hand.Select(Name).ToArray(), "the end of the turn");
                // A draw of the original's own generator says nothing about the choice.
                if (names.Distinct().Count() < 2 || NativeCpuPicks.Drawn(duel)) return;
                string Of(DuelIntent? intent) => intent switch
                {
                    CardChoiceIntent { Target: { } target } => names[duel.PendingCardChoice!.Options.ToList().FindIndex(option => option.Target == target)],
                    ZoneChoiceIntent picks => string.Join(" + ", picks.SourceIndices.Select(index => Name(duel.PendingCardSelection!.EligibleCards.First(option => option.SourceIndex == index).Card)).Order(StringComparer.Ordinal)) + (picks.FaceDownDefense ? " face-down" : ""),
                    EndTurnDiscardIntent discard => names[discard.HandIndex],
                    _ => "nothing",
                };
                string joey = "pick " + Of(theirs), ours = "pick " + Of(new CpuDuelController(side).Decide(duel).Choices.FirstOrDefault()?.Intent);
                pairs.Add(new(record, duel.Turn, joey, ours, joey == ours, false, $"for {source}, among {string.Join(", ", names)} | {State(duel, side)}"));
            },
            OnQuestion = (duel, request, yes, record) =>
            {
                if (cpus[request.Owner] is null) return;
                string Word(bool accepted) => request.Kind == EffectDecisionKind.SummonPosition ? accepted ? "place in attack" : "place in defense" : accepted ? "say yes" : "say no";
                string joey = Word(yes), ours = Word(CpuDuelController.DecideOptionalEffect(duel, request) == EffectDecisionAnswer.Accept);
                pairs.Add(new(record, duel.Turn, joey, ours, joey == ours, false, $"for {Name(request.Source)} ({request.Kind}) | {State(duel, request.Owner)}"));
            },
            OnResponse = (duel, request, activated, record) =>
            {
                int joey = request.Owner;
                if (cpus[joey] is null) return;
                string offered = string.Join(", ", (request.Choices ?? []).Select(choice => NameAt(duel, choice)));
                string theirs = activated is null ? "no answer" : "answer " + Name(activated);
                var (answer, choice) = CpuDuelController.DecideActivation(duel, request);
                string ours = answer != EffectDecisionAnswer.Accept ? "no answer"
                    : "answer " + (choice is { } at ? NameAt(duel, at) : Name(request.Source));
                pairs.Add(new(record, duel.Turn, theirs, ours, theirs == ours, false, $"to {request.Prompt?.Event.ToString() ?? request.Event?.Kind.ToString() ?? "?"}, may use {offered} | {State(duel, joey)}"));
            },
        });
        for (int i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            if (!pair.Same && !IsResponse(pair.Joey) && Kind(pair.Joey) is not ("pick" or "say" or "place") && pairs.Skip(i + 1).TakeWhile(next => next.Turn == pair.Turn).Any(next => next.Joey == pair.Ours)) pairs[i] = pair with { Later = true };
        }
        return (report, pairs);
    }

    /// <summary><c>ydr-decisions --dat data.dat a.ydr b.ydr … [--all] [--both]</c>: the score by kind of decision, and what differs.
    /// <c>--both</c> is for the original's demo (RE/scripts/demo_replays.py), where he plays the two sides.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        string? dat = null;
        bool all = false, both = false;
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--dat" && i + 1 < args.Length) dat = args[++i];
            else if (args[i] == "--all") all = true;
            else if (args[i] == "--both") both = true;
            else files.Add(args[i]);
        if (dat is null || files.Count == 0) { error.WriteLine("Usage: ydr-decisions --dat data.dat replay.ydr… [--all] [--both]"); return 2; }
        try
        {
            using var archive = new Archive(dat);
            var catalog = Catalog.Load(archive).ToArray();
            var every = new List<YdrDecisionPair>();
            foreach (string file in files)
            {
                var (replay, pairs) = Run(YdrFile.Read(file), catalog, both);
                output.WriteLine($"== {Path.GetFileNameWithoutExtension(file)}: {replay.Status}, {pairs.Count(p => p.Same)}/{pairs.Count} the same, {pairs.Count(p => p.Later)} only in another order");
                foreach (var pair in pairs.Where(p => all || !p.Same))
                    output.WriteLine($"  #{pair.Record} T{pair.Turn} Joey: {pair.Joey} | ours: {pair.Ours}{(pair.Same ? " | same" : pair.Later ? " | later" : "")}\n      {pair.State}");
                every.AddRange(pairs);
            }
            output.WriteLine("== total");
            foreach (var kind in every.GroupBy(p => Kind(p.Joey)).OrderByDescending(g => g.Count()))
                output.WriteLine($"  {kind.Key}: {kind.Count(p => p.Same)}/{kind.Count()} the same, {kind.Count(p => p.Later)} later; otherwise ours: " +
                    string.Join(", ", kind.Where(p => !p.Same && !p.Later).GroupBy(p => Kind(p.Ours)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
            output.WriteLine($"  all: {every.Count(p => p.Same)}/{every.Count} the same, {every.Count(p => p.Later)} later");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { error.WriteLine("Invalid replay or catalogue: " + ex.Message); return 2; }
    }

    private static bool IsResponse(string decision) => decision == "no answer" || decision.StartsWith("answer ", StringComparison.Ordinal);

    private static string Kind(string decision) => IsResponse(decision) ? decision == "no answer" ? decision : "answer" : decision.Split(' ')[0] is var first && first is "end" or "enter" or "leave" ? decision
        : decision.Contains("->", StringComparison.Ordinal) ? "attack" : first is "attack" or "defense" ? "position" : first;

    /// <summary>The console line a record became, by card instead of by index.</summary>
    private static string Recorded(Duel duel, int side, string line)
    {
        string[] words = line.Split(' ');
        int At(int word) => int.Parse(words[word], CultureInfo.InvariantCulture);
        string Hand(int word) => Name(duel.HandFor(side)[At(word)]);
        switch (words[0])
        {
            case "summon" or "summon-banish": return "summon " + Hand(1);
            case "set": return "set " + Hand(1);
            case "activate" when words[1] == "monster": return "effect " + Name(duel.Monsters[side, At(2)]!);
            case "activate":
            {
                var card = words[1] == "hand" ? duel.HandFor(side)[At(2)] : words[1] == "field" ? duel.FieldSpells[side]! : duel.Spells[side, At(2)]!;
                return "activate " + Name(card);
            }
            case "fusion-begin": return "activate " + (words[1] == "field" ? "Fusion Gate" : Name(words[1] == "hand" ? duel.HandFor(side)[At(2)] : duel.Spells[side, At(2)]!));
            case "fuse":
                return Fusion(duel, side, At(1), words.Skip(2).Where(word => word != "defense").Select(word => word.Split(':'))
                    .Select(part => (part[0] == "field", int.Parse(part[1], CultureInfo.InvariantCulture))));
            case "equip": return "activate " + Name(words[1] == "hand" ? duel.HandFor(side)[At(2)] : duel.Spells[side, At(2)]!);
            case "attack": return $"attack {Name(duel.Monsters[side, At(1)]!)} -> " + (words[2] == "direct" ? "direct" : Name(duel.Monsters[1 - side, At(2)]!));
            case "position": return $"{words[2]} {Name(duel.Monsters[side, At(1)]!)}";
            case "flip": return "attack " + Name(duel.Monsters[side, At(1)]!); // a Flip Summon is the change to Attack Position
            case "battle": return words[1] == "begin" ? "enter battle" : "leave battle";
            case "turn": return "end turn";
            default: return line;
        }
    }

    private static string Fusion(Duel duel, int side, int deckIndex, IEnumerable<(bool Field, int Index)> materials) =>
        $"fuse {Name(duel.FusionDeck(side)[deckIndex])} from " + string.Join(" + ", materials
            .Select(part => part.Field ? Name(duel.Monsters[side, part.Index]!) + " on the field" : Name(duel.HandFor(side)[part.Index])).Order(StringComparer.Ordinal));

    private static string Chosen(Duel duel, int side, CpuChoice choice)
    {
        string Hand(int index) => Name(duel.HandFor(side)[index]);
        string At(DuelZone zone, int index) => zone == DuelZone.Hand ? Hand(index) : Name(duel.Spells[side, index]!);
        string Of(CardTarget target)
        {
            for (int i = 0; i < duel.HandFor(side).Count; i++)
                if (duel.TryCaptureCardTarget(side, DuelZone.Hand, i, out var held) && held == target) return Hand(i);
            for (int i = 0; i < 5; i++)
                if (duel.Spells[side, i] is { } card && duel.TryCaptureCardTarget(side, DuelZone.SpellTrap, i, out var set) && set == target) return Name(card);
            return "?";
        }
        return choice.Intent switch
        {
            NormalPlacementIntent i => (i.FaceDown ? "set " : "summon ") + Hand(i.HandIndex),
            SpellTrapSetIntent i => "set " + Hand(i.HandIndex),
            ActivationIntent i => "activate " + At(i.FromSet ? DuelZone.SpellTrap : DuelZone.Hand, i.Index),
            FusionGateIntent => "activate Fusion Gate",
            FusionSummonIntent i => Fusion(duel, side, i.DeckIndex, i.Materials.Select(part => (part.Zone == FusionMaterialZone.Field, part.Index))),
            BeginFusionSelectionIntent i => "activate " + At(i.Zone, i.Index),
            EquipmentIntent i => "activate " + Of(i.Source),
            RitualSummonIntent i => "activate " + Of(i.Spell),
            GraveyardBanishSummonIntent i => "summon " + Of(i.Source),
            MonsterEffectIntent i => "effect " + Name(duel.Monsters[side, i.Slot]!),
            HandMonsterEffectIntent i => "effect " + Hand(i.Index),
            ChangePositionIntent i => (duel.DefensePosition[side, i.Zone] ? "attack " : "defense ") + Name(duel.Monsters[side, i.Zone]!),
            AttackIntent i => $"attack {Name(duel.Monsters[side, i.AttackerSlot]!)} -> " + (i.DefenderSlot < 0 ? "direct" : Name(duel.Monsters[1 - side, i.DefenderSlot]!)),
            BattlePhaseIntent i => i.Enter ? "enter battle" : "leave battle",
            EndTurnIntent => "end turn",
            var other => other.GetType().Name,
        };
    }

    private static string NameAt(Duel duel, CardTarget target)
    {
        for (int i = 0; i < 5; i++)
        {
            if (target.Zone == DuelZone.SpellTrap && duel.TryCaptureCardTarget(target.Side, target.Zone, i, out var set) && set == target) return Name(duel.Spells[target.Side, i]!);
            if (target.Zone == DuelZone.Monster && duel.TryCaptureCardTarget(target.Side, target.Zone, i, out var monster) && monster == target) return Name(duel.Monsters[target.Side, i]!);
        }
        for (int i = 0; target.Zone == DuelZone.Hand && i < duel.HandFor(target.Side).Count; i++)
            if (duel.TryCaptureCardTarget(target.Side, target.Zone, i, out var held) && held == target) return Name(duel.HandFor(target.Side)[i]);
        return "?";
    }

    private static string Name(Card card) => card.Name.Length > 0 ? card.Name : $"#{card.Id}";

    private static string State(Duel duel, int side)
    {
        string Field(int player) => string.Join(", ", Enumerable.Range(0, 5).Where(z => duel.Monsters[player, z] is not null).Select(z =>
            $"{Name(duel.Monsters[player, z]!)} {duel.AttackValue(player, z)}/{duel.DefenseValue(player, z)}" +
            (duel.MonsterFaceDown[player, z] ? " set" : duel.DefensePosition[player, z] ? " def" : "")));
        string Spells(int player) => string.Join(", ", Enumerable.Range(0, 5).Where(z => duel.Spells[player, z] is not null)
            .Select(z => Name(duel.Spells[player, z]!) + (duel.SpellFaceDown[player, z] ? " set" : "")));
        return $"LP {duel.Life[side]}/{duel.Life[1 - side]} | hand: {string.Join(", ", duel.HandFor(side).Select(Name))} | " +
            $"Joey: {Field(side)} + {Spells(side)} | player: {Field(1 - side)} + {Spells(1 - side)} | " +
            $"Graveyards: {string.Join(", ", duel.Graveyard(side).Select(Name))} / {string.Join(", ", duel.Graveyard(1 - side).Select(Name))}";
    }
}

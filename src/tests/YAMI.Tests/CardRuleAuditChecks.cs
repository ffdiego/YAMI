using YAMI.Core;

/// <summary>C23: what the 28/12/2026 comparison of the card classes with the original's callbacks found different.</summary>
internal static class CardRuleAuditChecks
{
    // Properties: 0x100000 an Effect Monster, class code from bit 20, Level at 25, ATK / 10 at 9, DEF / 10 at 0.
    static Card Monster(ushort id, uint attack = 1500, uint defense = 1000, uint level = 4, uint type = 1) =>
        new(id, id, $"Monster {id}", "", (type << 20) | (level << 25) | (attack / 10u << 9) | defense / 10u);
    static Card Spell(ushort id) => new(id, id, $"Spell {id}", "", 22u << 20);
    static Card Trap(ushort id, uint subtype = 0) => new(id, id, $"Trap {id}", "", (21u << 20) | (subtype << 17));

    const uint Machine = 7, Insect = 10;

    static readonly Card[] catalogue = [Monster(901), Monster(902, 1000, 500), Monster(903, 2000, 2000), Monster(904, 1200, 800, type: Machine), Monster(905, 900, 900, level: 5, type: Insect),
        Monster(1255, 300, 1500), Monster(845, 3500, 3850, level: 8), Monster(737, 1400), Monster(756, 1500), Monster(800, 1700), Monster(1444, 850, 2000), Monster(461, 1500, 1300),
        Spell(1054), Spell(1421), Spell(1312), Spell(1159), Spell(1221), Spell(1318), Spell(1414), Spell(1545), Spell(1011), Spell(1320), Spell(1026), Spell(990),
        Trap(1324, 4), Trap(1424, 4), Trap(1317), Trap(939), Trap(1532, 4), Trap(1534), Trap(1150), Trap(950), Trap(1055)];

    sealed class Table
    {
        public Duel Duel { get; } = DuelConsoleSession.EmptyLabDuel();
        readonly DuelConsoleSession session;
        public List<PendingEffectDecision> Asked { get; } = [];
        /// <summary>What to answer; null declines (a window without a "no" goes on either way).</summary>
        public Func<PendingEffectDecision, (EffectDecisionAnswer Answer, CardTarget? Choice, int? Option)?> Answer { get; set; } = _ => null;

        public Table(params string[] setup)
        {
            session = new(Duel, cards: catalogue);
            for (int i = 0; i < 6; i++) { Setup("spawn 901 0 deck"); Setup("spawn 901 1 deck"); }
            foreach (string line in setup) Setup(line);
        }

        void Setup(string line) { if (!Do(line)) throw new InvalidOperationException(line); }

        public bool Do(string line)
        {
            bool ok = session.Execute(line) is { Success: true };
            Drain();
            return ok;
        }

        public void Drain()
        {
            for (int i = 0; i < 400 && session.Queue.IsBusy; i++)
            {
                if (session.Queue.PendingDecision is { } decision)
                {
                    if (Asked.All(asked => asked.Id != decision.Id)) Asked.Add(decision);
                    var (answer, choice, option) = Answer(decision) ?? (EffectDecisionAnswer.Decline, null, null);
                    session.Queue.SubmitDecision(decision.Id, answer, choice, option);
                }
                session.Queue.Tick();
            }
            if (session.Queue.Fault is { } fault) throw fault;
        }

        public bool NextTurn() => Do("turn end") && Do("turn draw");
        public int Grave(int side, ushort id) => Duel.Graveyard(side).Count(card => card.Id == id);
        public bool OnField(int side, ushort id) => Enumerable.Range(0, 5).Any(slot => Duel.Monsters[side, slot]?.Id == id);
    }

    static (EffectDecisionAnswer, CardTarget?, int?)? Yes(CardTarget? choice = null, int? option = null) => (EffectDecisionAnswer.Accept, choice, option);

    public static void Run(Action<bool, string> check)
    {
        LastWill(check);
        Spells(check);
        Traps(check);
        Monsters(check);
        GroundCollapse(check);
        DeFusion(check);
    }

    static void LastWill(Action<bool, string> check)
    {
        // A monster lost before the card is played counts; the card is in the Graveyard, and the Deck is used when its owner wants.
        var table = new Table("spawn 902 0 deck", "spawn 902 0 monster 0 attack", "spawn 1054 0 hand");
        check(table.Do("activate hand 0") && table.Grave(0, 1054) == 1 && !table.Duel.CanUsePileEffect(DuelZone.Deck), "C23: Last Will goes to the Graveyard; without a lost monster the Deck offers nothing");
        table = new("spawn 902 0 deck", "spawn 902 0 monster 0 attack", "spawn 1054 0 hand", "destroy 0 0");
        check(table.Do("activate hand 0") && table.Duel.CanUsePileEffect(DuelZone.Deck) && !table.Duel.CanUsePileEffect(DuelZone.Graveyard),
            "C23: Last Will counts a monster lost earlier in the turn");
        table.Answer = _ => Yes();
        check(table.Do("activate deck") && table.Do("select-hand 0") && Enumerable.Range(0, 5).Count(slot => table.Duel.Monsters[0, slot] is not null) == 1 &&
            !table.Duel.CanUsePileEffect(DuelZone.Deck), "C23: the Deck summons one monster, once");
        table = new("spawn 902 0 monster 0 attack", "spawn 1054 0 hand", "destroy 0 0");
        table.Do("activate hand 0");
        table.Asked.Clear();
        check(table.Do("turn end") && table.Asked.Any(asked => asked.Kind == EffectDecisionKind.OptionalEffect && asked.Source.Id == 1054),
            "C23: what was not used is asked about in the End Phase");
        check(!table.OnField(0, 901), "C23: and can be declined");

        table = new("spawn 902 0 hand", "spawn 1421 0 hand");
        check(table.Do("activate hand 1") && table.Do("select-hand 0") && table.Grave(0, 1421) == 1, "C23: Return of the Doomed goes to the Graveyard");
        table = new("spawn 1444 0 monster 0 attack");
        check(table.Do("activate monster 0") && table.Grave(0, 1444) == 1 && !table.Duel.CanUsePileEffect(DuelZone.Graveyard),
            "C23: The Forgiving Maiden can be offered before any monster was lost in battle; the Graveyard waits for one");
    }

    static void Spells(Action<bool, string> check)
    {
        var table = new Table("spawn 1312 0 hand", "spawn 901 0 monster 0 attack");
        check(table.Do("activate hand 0"), "C23: Cold Wave as the turn's first action");
        table = new("spawn 1312 0 hand", "spawn 901 0 hand");
        check(table.Do("summon 1 0") && !table.Do("activate hand 0"), "C23: not after another action in Main Phase 1");
        table = new("spawn 1312 0 hand", "spawn 901 0 monster 0 attack");
        table.NextTurn(); table.NextTurn();
        check(table.Do("battle begin") && table.Do("battle end") && !table.Do("activate hand 0"), "C23: nor in Main Phase 2");

        table = new("spawn 1159 0 hand", "spawn 901 0 grave");
        check(!table.Do("activate hand 0") && table.Do("spawn 901 1 grave") && table.Do("activate hand 0"), "C23: The Shallow Grave needs a monster in both Graveyards");
        table = new("spawn 1221 0 hand", "spawn 901 0 hand");
        check(table.Duel.HandFor(1).Count == 0 && table.Do("activate hand 0") && table.Duel.HandFor(0).Count == 1, "C23: Card Destruction does not need a card in the opponent's hand");
        table = new([.. Enumerable.Repeat("spawn 901 0 hand", 7), "spawn 1221 0 hand"]);
        check(!table.Do("activate hand 7"), "C23: but its owner's Deck must hold as many cards as the rest of the hand");
        table = new("spawn 1318 0 hand", "spawn 901 0 monster 0 attack");
        check(!table.Do("activate hand 0") && table.Do("spawn 905 0 deck") && table.Do("activate hand 0"), "C23: Insect Imitation needs the Insect of the next Level in the Deck");
        table = new("spawn 1414 0 hand", "spawn 901 0 hand", "spawn 901 0 hand", "spawn 1545 0 hand");
        check(!table.Do("activate hand 0") && table.Do("spawn 1545 0 hand") && table.Do("activate hand 0"), "C23: Chosen One needs 2 cards that are no monsters");
        table = new("spawn 1545 0 hand", "spawn 1055 0 spell 2 set");
        check(table.Do("activate hand 0") && table.Do("select-flip 0 st 2") && table.Duel.Spells[0, 2] is null, "C23: Bait Doll can take an own Set card");
        table = new("spawn 1011 0 hand", "spawn 901 1 grave");
        check(table.Do("activate hand 0") && table.Do("select-hand 0") && table.Duel.Banished(1).Count == 1, "C23: Gravedigger Ghoul removes one monster when there is only one");
    }

    static void Traps(Action<bool, string> check)
    {
        // Type Zero Magic Crusher: an effect its owner uses.
        var table = new Table("spawn 1324 0 spell 0 set", "spawn 1054 0 hand", "spawn 901 0 hand");
        table.NextTurn(); table.NextTurn();
        table.Answer = asked => asked.Kind == EffectDecisionKind.OptionalEffect ? Yes() : null;
        check(table.Do("activate set 0") && table.Do("select-hand 0") && table.Duel.Life[1] == 7500 && table.Grave(0, 1054) == 1, "C23: Type Zero Magic Crusher discards a Spell for 500 as it is flipped");
        check(!table.Do("activate set 0") && table.Do("spawn 1054 0 hand") && table.Do("activate set 0") &&
            table.Do($"select-hand {table.Duel.HandFor(0).ToList().FindIndex(card => card.Id == 1054)}") && table.Duel.Life[1] == 7000, "C23: and again while it is face-up, with a Spell in the hand");

        // Fairy Box flipped in answer to an attack already tosses for it.
        table = new("spawn 1424 0 spell 0 set", "spawn 901 0 monster 0 attack", "spawn 903 1 monster 0 attack");
        table.NextTurn();
        table.Answer = asked => asked.Kind is EffectDecisionKind.CoinCall ? Yes()
            : asked is { Kind: EffectDecisionKind.ActivateCard, Prompt.Event: ActivationPromptEvent.BattleDeclared } ? Yes(asked.Choices![0]) : null;
        table.Do("battle begin");
        check(table.Do("attack 0 0") && table.Asked.Any(asked => asked is { Kind: EffectDecisionKind.ActivateCard, Prompt.Event: ActivationPromptEvent.BattleDeclared }) &&
            table.Asked.Count(asked => asked.Kind == EffectDecisionKind.CoinCall) == 1, "C23: Fairy Box is offered at the attack, and tosses for it");

        // Ring of Destruction: both at 0 is a draw.
        table = new("spawn 939 0 spell 0 set", "spawn 903 1 monster 0 attack", "damage 6500 0", "damage 6500 1");
        table.NextTurn(); table.NextTurn();
        check(table.Do("activate set 0") && table.Do("select-flip 1 0") && table.Duel is { IsDraw: true, Winner: null }, "C23: Ring of Destruction is a draw when it takes both");

        table = new("spawn 1532 0 spell 0 set", "spawn 901 1 monster 0 attack", "spawn 1054 0 grave", "spawn 1054 0 grave", "spawn 1054 0 grave", "spawn 1054 0 grave");
        table.NextTurn(); table.NextTurn();
        table.Do("activate set 0");
        check(!table.Do("activate set 0"), "C23: Skull Lair counts monsters only");
        table = new("spawn 1534 0 spell 0 set", "spawn 901 0 monster 0 attack");
        table.NextTurn(); table.NextTurn();
        check(!table.Do("activate set 0") && table.Do("spawn 901 0 grave") && table.Do("activate set 0"), "C23: Deal of Phantom needs a monster in the Graveyard");
        table = new("spawn 1150 0 spell 0 set", "spawn 901 0 monster 0 attack");
        table.NextTurn(); table.NextTurn();
        check(!table.Do("activate set 0") && table.Do("spawn 901 1 monster 0 set") && table.Do("activate set 0"), "C23: Ceasefire needs a Set monster or one with an effect");

        // Time Machine: not when the battle destroyed both.
        foreach (var (defender, offered) in new[] { ("901", false), ("902", true) })
        {
            table = new("spawn 950 0 spell 0 set", $"spawn {defender} 0 monster 0 attack", "spawn 901 1 monster 0 attack");
            table.NextTurn();
            table.Do("battle begin"); table.Asked.Clear();
            table.Do("attack 0 0");
            check(table.Asked.Any(asked => asked.Kind == EffectDecisionKind.ActivateCard && asked.Source.Id == 950) == offered,
                offered ? "C23: Time Machine is offered for the one monster a battle destroyed" : "C23: but not when it destroyed both");
        }

        // Shift: the opponent's Trap that targets one monster takes another of this side.
        table = new("spawn 1534 0 spell 0 set", "spawn 901 0 grave", "spawn 1317 1 spell 0 set", "spawn 901 1 monster 0 attack", "spawn 902 1 monster 1 attack");
        table.NextTurn(); table.NextTurn();
        table.Answer = asked => asked is { Kind: EffectDecisionKind.ActivateCard, Source.Id: 1317 } ? Yes(asked.Choices![0]) : null;
        check(table.Do("activate set 0") && table.Do("select-flip 1 0") && table.Do("select-flip 1 1") &&
            table.Duel.AttackValue(1, 0) == 1500 && table.Duel.AttackValue(1, 1) == 1100, "C23: Shift moves the opponent's card to another monster");
    }

    static void Monsters(Action<bool, string> check)
    {
        // Electromagnetic Bagworm: control through its owner's next turn.
        var table = new Table("spawn 1255 0 monster 0 set", "spawn 904 1 monster 0 attack");
        table.NextTurn(); table.NextTurn();
        check(table.Do("flip 0") && (table.Duel.PendingCardChoice is null || table.Do("select-flip 1 0")) && table.OnField(0, 904), "C23: Bagworm takes the Machine");
        table.NextTurn();
        check(table.OnField(0, 904), "C23: it stays through the opponent's turn");
        table.NextTurn();
        check(table.OnField(0, 904), "C23: and through its new controller's next one");
        table.NextTurn();
        check(!table.OnField(0, 904) && table.OnField(1, 904), "C23: at whose end it goes back");

        table = new("spawn 845 0 monster 0 attack", "spawn 901 0 monster 1 attack", "spawn 901 0 monster 2 attack", "spawn 737 0 grave", "spawn 756 0 grave", "spawn 800 0 grave");
        check(table.Do("activate monster 0") && table.OnField(0, 737) && table.OnField(0, 756) && table.OnField(0, 800) && !table.OnField(0, 845),
            "C23: Valkyrion splits with two other monsters on its field");
    }

    static void GroundCollapse(Action<bool, string> check)
    {
        var table = new Table("spawn 1320 0 hand", "spawn 901 1 monster 0 attack");
        table.Answer = asked => asked.Kind == EffectDecisionKind.ChooseMonsterZone ? Yes(option: table.Asked.Count(one => one.Kind == asked.Kind) == 1 ? 3 : 7) : null;
        check(table.Do("activate hand 0") && table.Duel.BlockedMonsterZones.Order().SequenceEqual([(0, 3), (1, 2)]), "C23: Ground Collapse closes the zones its player picks, on either side");
        var asked = table.Asked.Where(one => one.Kind == EffectDecisionKind.ChooseMonsterZone).ToArray();
        check(asked is [{ AttributeMask: 0b11110_11111, DefaultOption: 6 }, { AttributeMask: 0b11110_10111, Text: null }], "C23: only free zones are offered, never the same twice");
        table = new("spawn 1320 0 hand", "spawn 901 1 monster 0 attack");
        check(table.Do("activate hand 0") && table.Duel.BlockedMonsterZones.Order().SequenceEqual([(1, 1), (1, 2)]), "C23: without a pick, the opponent's first free zones");
    }

    static void DeFusion(Action<bool, string> check)
    {
        static Card Material(ushort id, bool fusion = false) =>
            new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | (fusion ? 2u << 18 : 0) | (50u << 9));
        Duel Fused(int side0Life = 8000)
        {
            Card poly = new(1003, 1003, "Polymerization", "", 22u << 20), split = new(1546, 1546, "De-Fusion", "", (22u << 20) | (5u << 17));
            var d = Duel.FromPartialObservation(0, [poly, Material(3), split], [Material(15), null, null, null, null], new Card?[5], side0Life, side0FusionDeck: [Material(68, fusion: true)]);
            var q = d.CreatePrimitiveActionQueue();
            d.Submit(new BeginFusionSelectionIntent(DuelZone.Hand, 0), out _);
            d.Submit(new FusionSummonIntent(0, [.. d.PendingFusionSummon!.Options[0].SuggestedMaterials.Select(m => new FusionMaterialRef(m.Zone, m.Index))], false), out _);
            for (int tick = 0; tick < 200 && q.IsBusy; tick++) q.Tick();
            return d;
        }
        var duel = Fused();
        var queue = duel.CreatePrimitiveActionQueue();
        int slot = Enumerable.Range(0, 5).First(z => duel.Monsters[0, z]?.Id == 68);
        check(duel.TryQueueActivation(duel.HandFor(0).ToList().FindIndex(card => card.Id == 1546), false, out string refused), "C23: De-Fusion on an own Fusion Monster (" + refused + ")");
        int positions = 0;
        for (int tick = 0; tick < 400 && (queue.IsBusy || duel.PendingCardChoice is not null); tick++)
        {
            if (duel.PendingCardChoice is { } choice) duel.TrySubmitCardChoice(choice, 0, slot, out _);
            if (queue.PendingDecision is { } decision)
            {
                if (decision.Kind == EffectDecisionKind.SummonPosition) positions++;
                queue.SubmitDecision(decision.Id, EffectDecisionAnswer.Accept);
            }
            queue.Tick();
        }
        check(duel.PendingCardSelection is null && positions == 2 && duel.FusionDeck(0).Count == 1 &&
            Enumerable.Range(0, 5).Select(z => duel.Monsters[0, z]?.Id).OfType<ushort>().Order().SequenceEqual(new ushort[] { 3, 15 }),
            "C23: the materials that made it come back without a pick, the position of each asked");
    }
}

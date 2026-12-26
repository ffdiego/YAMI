using YAMI.Core;

/// <summary>I02: the CPU decides by reading the duel only; the move goes through Duel.Submit.</summary>
internal static class AiDecisionChecks
{
    public static void Run(Action<bool, string> check)
    {
        var deck = OnlineSnapshotChecks.SyntheticDeck();
        var duel = Duel.FromDecks(deck, deck, 4242);
        CpuDuelController[] sides = [new(0), new(1)];
        int decisions = 0, unchanged = 0, intents = 0;
        for (int i = 0; i < 3000 && !duel.GameOver; i++)
        {
            int owner = CpuDuelController.PendingOwner(duel) ?? duel.ActivePlayer;
            // A second controller for the same side: deciding must not touch the duel the first one plays.
            var probe = new CpuDuelController(owner);
            string before = DuelStateHash.Compute(duel);
            var decision = probe.Decide(duel);
            decisions++;
            if (DuelStateHash.Compute(duel) == before) unchanged++;
            if (decision.Choices.Count > 0) intents++;
            if (!OnlineSnapshotChecks.CpuStep(duel, sides)) break;
        }
        check(duel.GameOver && decisions > 20 && unchanged == decisions && intents == decisions,
            $"I02 Decide reads the duel only and always proposes an intent on its turn ({decisions} decisions)");
    }
}

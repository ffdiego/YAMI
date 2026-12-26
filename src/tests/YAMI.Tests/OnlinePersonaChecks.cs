using YAMI.AI;
using YAMI.Core;
using YAMI.Online;

/// <summary>O07: the server's personas decide the reactions from the match seed, the same for every client.</summary>
internal static class OnlinePersonaChecks
{
    public static void Run(Action<bool, string> check)
    {
        var deck = OnlineSnapshotChecks.SyntheticDeck();
        var byId = deck.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        Card Resolve(ushort id) => byId[id];
        LocalMatch.Outcome Play(string? first, string? second, int seed) =>
            LocalMatch.RunCpu(new("A", deck, [], first), new("B", deck, [], second), seed, Resolve);

        var a = Play("joey", "joey", 1979);
        var b = Play("joey", "joey", 1979);
        var cues = a.Clients[0].ReceivedCues;
        check(a.Failure is null && cues.Count > 0 && cues.All(c => c.Seat == 0) &&
            a.Clients[0].Start.Seats.Select(seat => seat.Persona).SequenceEqual(["joey", null]) &&
            a.Clients[1].ReceivedCues.SequenceEqual(cues) && b.Clients[0].ReceivedCues.SequenceEqual(cues) &&
            a.Clients[0].Start.Cues!.SequenceEqual(b.Clients[1].Start.Cues!),
            $"O07 the same seed gives both sides the same persona cues, only one player with a persona ({cues.Count} cues)");

        var plain = Play(null, null, 1979);
        check(plain.Failure is null && plain.Clients.All(c => c.ReceivedCues.Count == 0 && c.Start.Cues!.Count == 0) &&
            DuelStateHash.Compute(plain.Session.Duel) == DuelStateHash.Compute(a.Session.Duel),
            "O07 personas change no rule: the same duel with and without them");

        // Several seeds: Yugi speaks less than Joey, and one duel may have little for him.
        var mixed = Play("yugi", "joey", 1979);
        check(mixed.Failure is null && mixed.Clients[0].ReceivedCues.Count > 0 && mixed.Clients[0].ReceivedCues.All(c => c.Seat == 0) &&
            mixed.Clients[0].Start.Seats.Select(seat => seat.Persona).SequenceEqual(["yugi", null]),
            "O07 with two personas the first seat's stays");
        var kaiba = Play(null, "kaiba", 1979);
        check(kaiba.Failure is null && kaiba.Clients[0].ReceivedCues.Count > 0 && kaiba.Clients.All(c => c.ReceivedCues.SequenceEqual(kaiba.Clients[0].ReceivedCues)) &&
            DuelStateHash.Compute(kaiba.Session.Duel) == DuelStateHash.Compute(a.Session.Duel),
            "O07 Kaiba reacts online as well, and changes no rule");

        // The client side: a cued persona answers only for its seat and the command presenting.
        var shown = new CuedPersona(["joey", "joey"]) { Seat = 1 };
        shown.Add([new PersonaCue(5, 1, PersonaTrigger.Damage, 12, 0x10000049), new PersonaCue(5, 0, PersonaTrigger.Damage, 6, 0x10000048),
            new PersonaCue(0, 1, PersonaTrigger.Result, Sound: 4)]);
        bool none = shown.Damage(true, 8000, 3000) is null;
        shown.Current = 5;
        check(none && shown.Damage(true, 8000, 3000) == new PersonaReaction(12, 0x10000049) &&
            shown.Result(1, 3) == new PersonaResult(1, 1, 0x1000005e) && shown.OpponentActivation(0, 21) is null,
            "O07 a cued persona plays the server's answer for its seat and command, never a local draw");
    }
}

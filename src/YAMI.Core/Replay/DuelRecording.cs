using System.Text.Json;

namespace YAMI.Core;

/// <summary>One side of a recorded duel: the Deck's name and its cards, in the order they were given to the duel.</summary>
public sealed record RecordedSide(string Deck, ushort[] Main, ushort[] Fusion);

/// <summary>How the recorded duel ended, to tell a replay that went another way.</summary>
public sealed record RecordedResult(int? Winner, bool Draw, int Turn, int[] Life)
{
    public static RecordedResult Of(Duel duel) => new(duel.Winner, duel.IsDraw, duel.Turn, [.. duel.Life]);
    public bool Same(RecordedResult other) => (Winner, Draw, Turn) == (other.Winner, other.Draw, other.Turn) && Life.SequenceEqual(other.Life);
}

/// <summary>
/// A duel as it can be played again (U2): the Decks, the seed, who started and every move both sides made
/// (<see cref="AdmittedIntent"/>). The rules rebuild the rest, so a rule that changes can make an old one go another way.
/// </summary>
public sealed record DuelRecording(DateTime Played, RecordedSide[] Sides, int Seed, int FirstPlayer, AdmittedIntent[] Moves, RecordedResult Result)
{
    public const int CurrentFormat = 1;
    public int Format { get; init; } = CurrentFormat;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string Write() => JsonSerializer.Serialize(this, Json);

    /// <exception cref="InvalidDataException">It is not a replay this version reads.</exception>
    public static DuelRecording Read(string text)
    {
        DuelRecording? recording;
        try { recording = JsonSerializer.Deserialize<DuelRecording>(text, Json); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException) { throw new InvalidDataException("Not a replay of this game.", ex); }
        if (recording is not { Sides: [{ Main: not null, Fusion: not null }, { Main: not null, Fusion: not null }], Moves: not null, Result.Life.Length: 2 } ||
            recording.FirstPlayer is < 0 or > 1)
            throw new InvalidDataException("Not a replay of this game.");
        if (recording.Format != CurrentFormat) throw new InvalidDataException("This replay is from another version of the game.");
        return recording;
    }
}

/// <summary>Writes down a duel while it is played.</summary>
public sealed class DuelRecorder
{
    private readonly Duel duel;
    private readonly RecordedSide[] sides;
    private readonly int seed;
    private readonly List<AdmittedIntent> moves = [];

    public DuelRecorder(Duel duel, int seed, RecordedSide first, RecordedSide second)
    {
        (this.duel, this.seed, sides) = (duel, seed, [first, second]);
        duel.IntentAdmitted += moves.Add;
    }

    /// <summary>The finished duel; null while it goes on.</summary>
    public DuelRecording? Finish(DateTime played) => !duel.GameOver ? null
        : new(played, sides, seed, duel.FirstPlayer, [.. moves], RecordedResult.Of(duel));
}

/// <summary>Plays a recording again: the duel is new, and the moves enter it one by one as it asks for them.</summary>
public sealed class DuelReplay
{
    private readonly DuelRecording recording;
    public DuelRecording Recording => recording;
    private int next;

    /// <exception cref="InvalidDataException">A card of the Decks is not in the catalog.</exception>
    public DuelReplay(DuelRecording recording, IReadOnlyList<Card> catalog)
    {
        this.recording = recording;
        var byId = catalog.GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.First());
        IReadOnlyList<Card> Cards(ushort[] ids) =>
            [.. ids.Select(id => byId.TryGetValue(id, out var card) ? card : throw new InvalidDataException($"The replay has an unknown card, #{id}."))];
        var (first, second) = (recording.Sides[0], recording.Sides[1]);
        try
        {
            Duel = Duel.FromDecks(Cards(first.Main), Cards(second.Main), recording.Seed, Cards(first.Fusion), Cards(second.Fusion));
            Duel.UseCpuPlayer(1); // recordings are of duels against Joey
        }
        catch (ArgumentException ex) { throw new InvalidDataException(ex.Message, ex); }
        if (!Duel.GameOver) Duel.ChooseFirstPlayer(recording.FirstPlayer);
        Duel.IntentAdmitted += Admitted;
    }

    public Duel Duel { get; }
    /// <summary>The move the duel gets next; null when they are over.</summary>
    public AdmittedIntent? Next => next < recording.Moves.Length ? recording.Moves[next] : null;
    /// <summary>Why it stopped before its end: the duel no longer goes as it was recorded.</summary>
    public string? Diverged { get; private set; }

    /// <summary>Gives the duel its next move, if it is waiting for one.</summary>
    /// <param name="turnDraw">False where the host makes the turn's draw itself; the replay then waits for it.</param>
    public bool Step(bool turnDraw = true)
    {
        if (Diverged is not null || Duel.GameOver) return Check();
        if (Duel.Actions.IsBusy && Duel.Actions.PendingDecision is null) return false;
        if (Next is not { } move) { Diverged = "The recorded moves ended before the duel."; return false; }
        if (move.Intent is TurnDrawIntent && !turnDraw) return false;
        if (Duel.Submit(move.Intent, out string message, move.Origin)) return true;
        Diverged ??= message;
        return false;
    }

    private bool Check()
    {
        if (Duel.GameOver && !Duel.Actions.IsBusy && (Next is not null || !RecordedResult.Of(Duel).Same(recording.Result)))
            Diverged ??= "The duel ended in another way.";
        return false;
    }

    private void Admitted(AdmittedIntent move)
    {
        if (Next is { } expected && expected.Side == move.Side && expected.Intent.GetType() == move.Intent.GetType()) next++;
        else Diverged ??= "The duel asked for another move.";
    }
}

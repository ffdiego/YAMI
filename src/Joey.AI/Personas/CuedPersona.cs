namespace Joey.AI;

/// <summary>
/// The persona of one seat whose answers were decided elsewhere (the online server, O07): each question returns the cue
/// for the command now presenting (<see cref="Current"/>), or nothing. It never draws locally, so every player and
/// spectator shows the same reaction. The opening and result complete the server's sample with the persona's own rule.
/// </summary>
/// <param name="personas">The persona id of each seat, as the match announced them.</param>
public sealed class CuedPersona(IReadOnlyList<string?> personas) : IDuelPersona
{
    private readonly Dictionary<(long, int, PersonaTrigger), PersonaCue> cues = [];

    public string Id => Seat >= 0 && Seat < personas.Count ? personas[Seat] ?? "" : "";

    /// <summary>The seat whose persona this is shown for (the far side of the viewer).</summary>
    public int Seat { get; set; }

    /// <summary>The queue sequence of the command being presented.</summary>
    public long Current { get; set; }

    public void Add(IEnumerable<PersonaCue> received)
    {
        foreach (var cue in received) cues[(cue.Command, cue.Seat, cue.Trigger)] = cue;
    }

    public void BeginDuel() { }

    private PersonaCue? Cue(PersonaTrigger trigger) =>
        cues.TryGetValue((trigger is PersonaTrigger.Opening or PersonaTrigger.Result ? 0 : Current, Seat, trigger), out var cue)
            ? cue : null;

    private PersonaReaction? Reaction(PersonaTrigger trigger) => Cue(trigger)?.AsReaction();

    public PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn) =>
        Reaction(PersonaTrigger.OwnActivation);
    public PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass) => Reaction(PersonaTrigger.OwnActivationAfter);
    public PersonaReaction? OpponentActivationBefore(int cardClass) => Reaction(PersonaTrigger.OpponentActivationBefore);
    public PersonaReaction? OpponentActivation(ushort resourceId, int cardClass) => Reaction(PersonaTrigger.OpponentActivation);
    public PersonaReaction? Set(bool own, int turn) => Reaction(PersonaTrigger.Set);
    public PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType) =>
        Cue(PersonaTrigger.Summon)?.AsSummon() ?? default;
    public PersonaReaction? FlipEffect(bool own, bool battle) => Reaction(PersonaTrigger.FlipEffect);
    public PersonaReaction? Destroyed(bool own, int printedAttack, int level) => Reaction(PersonaTrigger.Destroyed);
    public PersonaReaction? PositionChange(bool own, bool toDefense) => Reaction(PersonaTrigger.PositionChange);
    public PersonaReaction? Damage(bool own, int life, int damage) => Reaction(PersonaTrigger.Damage);

    /// <summary>Whether the seat has a persona the server played (an opening sample came).</summary>
    public bool Plays => Cue(PersonaTrigger.Opening) is not null;

    public int OpeningVariant() =>
        Completing(Cue(PersonaTrigger.Opening))?.OpeningVariant() ?? 0;

    public PersonaResult Result(int nativeResult, uint variantCount) =>
        Completing(Cue(PersonaTrigger.Result))?.Result(nativeResult, variantCount) ?? new(nativeResult, 0, 0);

    private IDuelPersona? Completing(PersonaCue? cue) =>
        cue is null ? null : PersonaCatalog.Create(Id, _ => 0, () => cue.Sound);
}

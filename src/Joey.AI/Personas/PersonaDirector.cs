using Joey.Core;

namespace Joey.AI;

/// <summary>
/// The online server's personas (O07): one per seat that declared a persona this build can play, each with its own
/// presentation RNG seeded from the match seed (never the rules RNG). As the queue's gate it holds nothing (the same
/// execution as <see cref="ImmediatePresentationGate"/>); it only watches the commands and asks each persona at the
/// points the App asks (<see cref="PersonaTriggers"/>), collecting the answers as <see cref="PersonaCue"/>s.
/// </summary>
public sealed class PersonaDirector : ICommandPresentationGate
{
    private readonly IDuelPersona?[] seats = new IDuelPersona?[2];
    private readonly List<PersonaCue> cues = [];
    private readonly PersonaCue[] start;
    private Duel? duel;
    private long previewCommand;
    private DuelActionPresentation? preview;
    private bool previewFaceDown;

    public PersonaDirector(IReadOnlyList<string?> personas, int seed)
    {
        var first = new List<PersonaCue>();
        for (int seat = 0; seat < seats.Length; seat++)
        {
            var random = new Random(unchecked(seed * 31 + 0x55C140 + seat));
            seats[seat] = PersonaCatalog.Create(seat < personas.Count ? personas[seat] : null,
                _ => (uint)random.Next(), () => (uint)random.Next());
            if (seats[seat] is null) continue;
            // The opening and result busts draw at the start: the client completes them with its bank's variant count.
            first.Add(new(0, seat, PersonaTrigger.Opening, Sound: (uint)random.Next()));
            first.Add(new(0, seat, PersonaTrigger.Result, Sound: (uint)random.Next()));
        }
        start = [.. first];
    }

    /// <summary>The duel whose queue this gate watches; set before the queue runs.</summary>
    public void Attach(Duel watched) => duel = watched;

    /// <summary>The opening and result samples of each persona.</summary>
    public IReadOnlyList<PersonaCue> StartCues => start;

    public bool HasPersonas => seats.Any(s => s is not null);

    /// <summary>The cues collected since the last call.</summary>
    public IReadOnlyList<PersonaCue> TakeCues()
    {
        var taken = cues.ToArray();
        cues.Clear();
        return taken;
    }

    public bool CanAdvance => true;

    public void OnStarting(QueuedDuelCommand command)
    {
        if (duel is null) return;
        preview = duel.DescribeActionPresentation(command.Command);
        previewCommand = command.Sequence;
        previewFaceDown = PersonaTriggers.SourceFaceDown(duel, preview);
        for (int seat = 0; seat < seats.Length; seat++)
        {
            if (seats[seat] is not { } persona) continue;
            long at = command.Sequence;
            switch (command.Command)
            {
                case FlipCommand flip when flip.Target.Side == seat && PersonaTriggers.FlipSummoned(duel, flip) is { } card:
                    Add(PersonaCue.Of(at, seat, persona.Summon(true, card.Id, card.Attack, eventType: 3)));
                    break;
                case ChangePositionCommand change when persona.PositionChange(change.Side == seat, change.Defense) is { } r:
                    cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.PositionChange, r));
                    break;
                case DestroyCommand destroy when PersonaTriggers.DestroyedMonster(duel, destroy) is { } card &&
                    persona.Destroyed(destroy.Target.Side == seat, card.Attack, card.Level) is { } r:
                    cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.Destroyed, r));
                    break;
            }
            if (PersonaTriggers.SummonEvent(duel, command.Command, out var summoned, out int type))
                Add(PersonaCue.Of(at, seat, persona.Summon(command.Command.Side == seat, summoned.Id, summoned.Attack, type)));
            if (command.Command is DamageCommand { IsDamage: true } damage &&
                persona.Damage(damage.Side == seat, duel.Life[damage.Side], damage.Amount) is { } hurt)
                cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.Damage, hurt));
        }
    }

    public bool CanComplete(QueuedDuelCommand command, CommandResult result)
    {
        if (duel is null || result.Outcome != CommandOutcome.Applied || previewCommand != command.Sequence ||
            preview is not { } action) return true;
        preview = null;
        long at = command.Sequence;
        for (int seat = 0; seat < seats.Length; seat++)
        {
            if (seats[seat] is not { } persona) continue;
            bool own = action.Source.Side == seat;
            if (PersonaTriggers.ActivationReacts(action, previewFaceDown))
            {
                if (own)
                {
                    if (persona.OwnActivationAfter(action.Card.Id, action.Card.ClassCode) is { } after)
                        cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.OwnActivationAfter, after));
                    if (persona.OwnActivation(action.Card.Id, action.Card.ClassCode, PersonaTriggers.SpellSubtype(action.Card),
                            PersonaTriggers.OpponentBattlePhase(duel, action.Source.Side), duel.ActivePlayer == seat) is { } before)
                        cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.OwnActivation, before));
                }
                else
                {
                    if (persona.OpponentActivationBefore(action.Card.ClassCode) is { } early)
                        cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.OpponentActivationBefore, early));
                    if (persona.OpponentActivation(action.Card.Id, action.Card.ClassCode) is { } other)
                        cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.OpponentActivation, other));
                }
            }
            if (PersonaTriggers.SetReacts(action) && persona.Set(own, PersonaTriggers.SetTurn(duel)) is { } set)
                cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.Set, set));
            if (PersonaTriggers.FlipEffectReacts(duel, action, command.Command, out bool battle) &&
                persona.FlipEffect(own, battle) is { } flip)
                cues.Add(PersonaCue.Of(at, seat, PersonaTrigger.FlipEffect, flip));
        }
        return true;
    }

    private void Add(PersonaCue cue)
    {
        if (cue.SummonKind != PersonaSummonKind.None) cues.Add(cue);
    }
}

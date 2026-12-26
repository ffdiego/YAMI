namespace YAMI.AI;

/// <summary>Which persona question a cue answers (one method of <see cref="IDuelPersona"/>).</summary>
public enum PersonaTrigger
{
    OwnActivation, OwnActivationAfter, OpponentActivation, Set, Summon, FlipEffect, Destroyed, PositionChange, Damage,
    Opening, Result, OpponentActivationBefore
}

/// <summary>
/// A persona's answer decided elsewhere (the online server, O07), for the persona of <paramref name="Seat"/>, keyed by the
/// queue sequence of the command that asked (0 for the opening and the result). A trigger with no cue means "no reaction".
/// Opening and Result carry the bust RNG sample in <paramref name="Sound"/>: the variant count comes from the client's
/// bank, so the client completes the choice with the persona's own rule.
/// </summary>
public sealed record PersonaCue(long Command, int Seat, PersonaTrigger Trigger, int Reaction = 0, uint Sound = 0,
    uint SecondarySound = 0, PersonaSummonKind SummonKind = PersonaSummonKind.None, int Signature = 0,
    uint ImmediateSound = 0, bool UsesPresentationRandom = false)
{
    public static PersonaCue Of(long command, int seat, PersonaTrigger trigger, PersonaReaction reaction) =>
        new(command, seat, trigger, reaction.Reaction, reaction.Sound, reaction.SecondarySound);

    public static PersonaCue Of(long command, int seat, PersonaSummonReaction summon) =>
        new(command, seat, PersonaTrigger.Summon, summon.ReactionNumber, summon.PrimarySound, summon.SecondarySound,
            summon.Kind, summon.Signature, summon.ImmediateSound, summon.UsesPresentationRandom);

    public PersonaReaction AsReaction() => new(Reaction, Sound, SecondarySound);

    public PersonaSummonReaction AsSummon() =>
        new(SummonKind, Reaction, Signature, Sound, SecondarySound, ImmediateSound, UsesPresentationRandom);
}

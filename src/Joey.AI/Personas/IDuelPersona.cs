namespace Joey.AI;

/// <summary>A reaction the persona asks the presentation to play: the bust (reactionNN; 0 is voice only) and the voice
/// descriptor, with an optional second voice (00416A00). Sound 0 means no reaction.</summary>
public readonly record struct PersonaReaction(int Reaction, uint Sound, uint SecondarySound = 0)
{
    /// <summary>From here on it is not a bust: a scene that stops the duel for one card, Kaiba's Blue-Eyes or Yugi's Swords of Revealing Light,
    /// plus which of the lines is said. Without the pictures, the voice alone.</summary>
    public const int ActivationScene = 100;
    /// <summary>Yugi's summons: 0 to 2, and 3 more when it was not with one Tribute.</summary>
    public const int SummonScene = 110;
}

public enum PersonaSummonKind { None, SoundOnly, Reaction, Signature }

/// <summary>The persona's answer to a summon. Signature is the cut-in index (1 or 2, Joey's summon.txt and
/// summon2.txt); the presentation maps it to its own assets. ImmediateSound is played with no picture and no wait.</summary>
public readonly record struct PersonaSummonReaction(
    PersonaSummonKind Kind, int ReactionNumber, int Signature,
    uint PrimarySound, uint SecondarySound, uint ImmediateSound,
    bool UsesPresentationRandom);

/// <summary>The result bust: native result code (1 win, 2 lose, 3 draw), the variant and its voice.</summary>
public readonly record struct PersonaResult(int Code, int Variant, uint Sound);

/// <summary>
/// The character that reacts at the table: Joey, Kaiba or Yugi, each from its own game. The persona decides
/// which reaction, opening and result to request; the presentation only plays the request, with its own timing.
/// "Own" means the event happened on the persona's side. Each method draws from the injected presentation RNG only on
/// the branch that consumes the sample (Joey's Result always draws, as the App did), never from the rules RNG. Keep the
/// draw points: moving one shifts every later reaction of a replay.
/// </summary>
public interface IDuelPersona
{
    /// <summary>The persona's id, as in the online lobby ("joey", "kaiba", "yugi").</summary>
    string Id { get; }

    /// <summary>A new duel starts: forget what the persona remembers of the last one.</summary>
    void BeginDuel();

    /// <summary>The persona activates a Spell or Trap from the hand or a Set card: the reaction before it is revealed. Joey's choice of a Trap
    /// voice depends on the opponent's Battle Phase, Kaiba's and Yugi's on whose turn it is.</summary>
    PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn);

    /// <summary>The card-specific reaction after the persona's own activation, or null.</summary>
    PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass);

    /// <summary>The opponent activates a Spell or Trap: the reaction before the reveal (Yugi's; the others have none).</summary>
    PersonaReaction? OpponentActivationBefore(int cardClass) => null;

    /// <summary>The opponent activates a Spell or Trap: the reaction after the reveal.</summary>
    PersonaReaction? OpponentActivation(ushort resourceId, int cardClass);

    /// <summary>A card Set by the given side; turn is the duel's zero-based turn.</summary>
    PersonaReaction? Set(bool own, int turn);

    /// <summary>A Normal (eventType = Tribute count) or Flip (eventType 3) Summon, by printed ATK.</summary>
    PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType);

    /// <summary>A flip effect resolves; battle when the monster was flipped by an attack.</summary>
    PersonaReaction? FlipEffect(bool own, bool battle);

    /// <summary>A monster destroyed by an effect, by printed ATK and Level.</summary>
    PersonaReaction? Destroyed(bool own, int printedAttack, int level);

    /// <summary>A manual position change.</summary>
    PersonaReaction? PositionChange(bool own, bool toDefense);

    /// <summary>Damage to the given side; life is that side's Life Points before the damage.</summary>
    PersonaReaction? Damage(bool own, int life, int damage);

    /// <summary>The opening bust variant.</summary>
    int OpeningVariant();

    /// <summary>The result bust; variantCount comes from the presentation's bank.</summary>
    PersonaResult Result(int nativeResult, uint variantCount);
}

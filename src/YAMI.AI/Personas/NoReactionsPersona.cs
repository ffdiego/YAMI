namespace YAMI.AI;

/// <summary>
/// A persona that never reacts during the duel (the App's <c>--disable-ai-reactions</c>): every reaction question
/// answers "none", so no bust, voice or pause. It only stands in for the reaction questions; the opening and result
/// busts keep asking the seat's real persona.
/// </summary>
public sealed class NoReactionsPersona : IDuelPersona
{
    public static readonly NoReactionsPersona Instance = new();

    public string Id => "";
    public void BeginDuel() { }
    public PersonaReaction? OwnActivation(ushort resourceId, int cardClass, int spellSubtype, bool opponentBattlePhase, bool ownTurn) => null;
    public PersonaReaction? OwnActivationAfter(ushort resourceId, int cardClass) => null;
    public PersonaReaction? OpponentActivation(ushort resourceId, int cardClass) => null;
    public PersonaReaction? Set(bool own, int turn) => null;
    public PersonaSummonReaction Summon(bool own, int resourceId, int printedAttack, int eventType) => default;
    public PersonaReaction? FlipEffect(bool own, bool battle) => null;
    public PersonaReaction? Destroyed(bool own, int printedAttack, int level) => null;
    public PersonaReaction? PositionChange(bool own, bool toDefense) => null;
    public PersonaReaction? Damage(bool own, int life, int damage) => null;
    public int OpeningVariant() => 0;
    public PersonaResult Result(int nativeResult, uint variantCount) => new(nativeResult, 0, 0);
}

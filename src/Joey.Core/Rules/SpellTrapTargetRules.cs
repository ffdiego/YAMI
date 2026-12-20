namespace Joey.Core;

public sealed record DuelSpellTrapTarget(int Player, int Zone, Card Card)
{
    public bool IsFieldZone => Zone == SpellTrapTargetRules.FieldZone;
}

public static class SpellTrapTargetRules
{
    public const ushort MysticalSpaceTyphoon = 1079;
    public const ushort RemoveTrap = 1004;
    public const ushort Spiritualism = 1539;
    public const int FieldZone = 5;

    // Mystical Space Typhoon, Remove Trap, Spiritualism and De-Spell are card classes (Joey.Cards); the constants stay for
    // decks. Supports only keeps Remove Trap in the sandbox fixture hand (as SpellTrapWipeRules.Supports does for the wipes);
    // the legacy targeted resolver below is unreachable (A10).
    public static bool Supports(ushort resourceId) => resourceId is RemoveTrap;

    public static bool SupportsQueued(ushort resourceId) => false;
    internal static bool ReturnsToHand(ushort resourceId) => resourceId == Spiritualism;
    internal static bool AcceptsSide(ushort resourceId, int caster, int targetSide) =>
        !ReturnsToHand(resourceId) || caster != targetSide;

    // Native 0057B530 accepts occupied slots 5–10. 0057B270
    // narrows that range to face-up class 21 for Remove Trap.
    internal static bool Accepts(ushort resourceId, Card card, bool faceDown) =>
        resourceId == Spiritualism && card.ClassCode is 21 or 22 ||
        resourceId == RemoveTrap && card.ClassCode == 21 && !faceDown;
}

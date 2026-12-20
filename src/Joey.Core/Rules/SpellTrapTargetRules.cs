namespace Joey.Core;

public static class SpellTrapTargetRules
{
    public const ushort MysticalSpaceTyphoon = 1079;
    public const ushort RemoveTrap = 1004;
    public const ushort Spiritualism = 1539;
    public const int FieldZone = 5;

    // Mystical Space Typhoon, Remove Trap, Spiritualism and De-Spell are card classes (Joey.Cards); the constants stay for
    // decks. Supports only keeps Remove Trap in the sandbox fixture hand (as SpellTrapWipeRules.Supports does for the wipes).
    public static bool Supports(ushort resourceId) => resourceId is RemoveTrap;
}

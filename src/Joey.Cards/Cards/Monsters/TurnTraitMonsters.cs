namespace Joey.Cards;

// "During your Standby Phase, if this is the only monster on your side of the field, it is changed to Defense Position."
[CardId(1113)]
public sealed class DarkZebra : MonsterCard
{
    public override bool TurnsToDefenseWhenAlone => true;
}

// "If this card is face-up on the field, it is returned to the owner's hand at the end of your turn."
[CardId(22)]
public sealed class TheWickedWormBeast : MonsterCard
{
    public override bool ReturnsToHandAtEndOfTurn => true;
}

/// <summary>"You can substitute this card for any 1 Fusion-Material Monster. The other Fusion-Material Monster(s) must be
/// the correct one(s)." The four resources of 00568580.</summary>
public abstract class FusionSubstituteMonster : MonsterCard
{
    public sealed override bool FusionSubstitute => true;
}

[CardId(108)] public sealed class GoddessWithTheThirdEye : FusionSubstituteMonster;
[CardId(257)] public sealed class BeastkingOfTheSwamps : FusionSubstituteMonster;
[CardId(268)] public sealed class VersagoTheDestroyer : FusionSubstituteMonster;
[CardId(641)] public sealed class MysticalSheep1 : FusionSubstituteMonster;

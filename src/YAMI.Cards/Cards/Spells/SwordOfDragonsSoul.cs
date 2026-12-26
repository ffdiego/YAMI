namespace YAMI.Cards;

// "This card can only be used to equip by a Warrior-Type monster to increase its ATK by 700 points.
// Any Dragon-Type monster battling a monster equipped with this card is automatically destroyed at
// the end of a Battle Phase, regardless of ATK/DEF. (Damage calculations are applied normally)."
[CardId(1182)]
public sealed class SwordOfDragonsSoul : CardBehavior
{
    public override EquipmentEffect? Equipment { get; } = new(700, RequiredType: 15);

    private const int Dragon = 1;

    public override bool DestroysBattleOpponentAtBattlePhaseEnd(CardInfo opponent) => opponent.MonsterType == Dragon;
}

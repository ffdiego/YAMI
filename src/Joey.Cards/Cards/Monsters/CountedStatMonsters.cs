namespace Joey.Cards;

/// <summary>A monster whose own ATK/DEF follow a count of cards (the resource switch at the start of 0056DD30).</summary>
public abstract class CountedStatMonster : MonsterCard
{
    protected abstract (int Attack, int Defense) OwnBonus(int owner, StatBoard board);

    public sealed override (int Attack, int Defense) StatBonus(int owner, StatBoard board, StatTarget monster, StatTarget? self) =>
        monster == self ? OwnBonus(owner, board) : default;
}

// "Increase the ATK of this monster by 500 points for every "Lava Battleguard" on your side of the field."
[CardId(11)]
public sealed class SwampBattleguard : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (500 * board.CountFaceUp(m => m.Side == owner && m.Card.Id == 553), 0);
}

// "Increase the ATK of this monster by 500 points for every "Swamp Battleguard" on your side of the field."
[CardId(553)]
public sealed class LavaBattleguard : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (500 * board.CountFaceUp(m => m.Side == owner && m.Card.Id == 11), 0);
}

// 100 ATK for each face-up Plant on the field.
[CardId(234)]
public sealed class WodanTheResidentOfTheForest : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) => (100 * board.CountType(13), 0);
}

// 100 ATK for each face-up Machine on the field, itself included.
[CardId(406)]
public sealed class MachineKing : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) => (100 * board.CountType(7), 0);
}

// 300 ATK and DEF for each face-up "Harpie Lady" on the field (0056DFE6 counts resources 0x3D and 0x4E1).
[CardId(385)]
public sealed class HarpiesPetDragon : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board)
    {
        int bonus = 300 * board.CountFaceUp(m => m.Card.Id is 61 or 1249);
        return (bonus, bonus);
    }
}

// 100 ATK for each Monster Card in its controller's Graveyard.
[CardId(367)]
public sealed class ShadowGhoul : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (100 * board.Graveyard(owner).Count(card => card.IsMonster), 0);
}

// 300 ATK for each "Dark Magician" and "Magician of Black Chaos" in either Graveyard (0056E1D9).
[CardId(759)]
public sealed class DarkMagicianGirl : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (300 * board.Graveyard(0).Concat(board.Graveyard(1)).Count(card => card.Id is 34 or 721 or 1210 or 2034), 0);
}

// 500 ATK for each Dragon on the opponent's side of the field and in their Graveyard.
[CardId(808)]
public sealed class BusterBlader : CountedStatMonster
{
    private const int Dragon = 1;

    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (500 * (board.CountFaceUp(m => m.Side != owner && m.Card.MonsterType == Dragon) +
            board.Graveyard(1 - owner).Count(card => card.MonsterType == Dragon)), 0);
}

// 300 ATK and DEF for each card in its controller's hand.
[CardId(515)]
public sealed class MukaMuka : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (300 * board.HandCount(owner), 300 * board.HandCount(owner));
}

// It loses 400 ATK and DEF for each card in its controller's hand.
[CardId(1111)]
public sealed class FlashAssailant : CountedStatMonster
{
    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (-400 * board.HandCount(owner), -400 * board.HandCount(owner));
}

// It loses 1000 ATK while the opponent controls a monster, face-down included (0056E351); destroyed by a Normal Summon.
[CardId(1118)]
public sealed class BoarSoldier : CountedStatMonster
{
    public override bool CannotBeSpecialSummoned => true;
    public override bool DestroyedByNormalSummon => true;

    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) =>
        (board.MonstersOf(1 - owner) > 0 ? -1000 : 0, 0);
}

// It loses 200 ATK for each monster the opponent controls (0056E392); destroyed by a Normal Summon.
[CardId(1413)]
public sealed class NuviaTheWicked : CountedStatMonster
{
    public override bool DestroyedByNormalSummon => true;

    protected override (int Attack, int Defense) OwnBonus(int owner, StatBoard board) => (-200 * board.MonstersOf(1 - owner), 0);
}

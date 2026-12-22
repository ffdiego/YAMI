namespace Joey.Cards;

/// <summary>What a continuous ATK/DEF effect may read while the values are being calculated (native 0056DD30): every
/// monster on the field, the hands, the Graveyards and whose Battle Phase it is.</summary>
public sealed class StatBoard(IReadOnlyList<StatTarget> monsters, Func<int, int> handCount,
    Func<int, IEnumerable<CardInfo>> graveyard, int activePlayer, bool battlePhase)
{
    public IReadOnlyList<StatTarget> Monsters => monsters;
    public int ActivePlayer => activePlayer;
    public bool BattlePhase => battlePhase;
    public int HandCount(int side) => handCount(side);
    public IEnumerable<CardInfo> Graveyard(int side) => graveyard(side);

    public int CountFaceUp(Func<StatTarget, bool> matches) => monsters.Count(monster => !monster.FaceDown && matches(monster));

    /// <summary>Monsters of that Type, face-up, on both sides (00569BF0, by the Type each one is treated as).</summary>
    public int CountType(int type) => CountFaceUp(monster => monster.Card.MonsterType == type);

    /// <summary>Monster Card Zones in use, face-down included (00569D50).</summary>
    public int MonstersOf(int side) => monsters.Count(monster => monster.Side == side);
}

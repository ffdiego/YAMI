namespace YAMI.Core;

// Dimensionhole (1319): native primary 0058F2D0 moves the chosen own monster with 00579790 → 005747E0 (destination 0x0B,
// mode 0x23 carrying its face and position bits). The return routine was not found in the decompilation cache, so the
// return is the card text read conservatively: at the controller's next Standby Phase, to the same zone and position,
// without counting as a summon; the zone stays in use meanwhile. Seen in the original (28/12/2026): the notice of the Spell,
// then the monster travels from the removed cards to its zone, with no summon effect.
public sealed partial class Duel
{
    private readonly List<(int Side, int Slot, Card Card, bool Defense, bool FaceDown, int DueTurn, Card? Source)> heldMonsters = [];

    /// <summary>A removed monster that comes back at the next Standby Phase.</summary>
    public bool IsHeld(Card card) => heldMonsters.Any(held => ReferenceEquals(held.Card, card));

    /// <summary>The card whose effect gives a removed monster back to the side now (Dimensionhole), or null.</summary>
    public Card? HeldMonsterReturnedBy(int side) => heldMonsters.FirstOrDefault(held => held.Side == side && held.DueTurn <= Turn).Source;

    internal void HoldMonster(int side, int slot, Card card, bool defense, bool faceDown, Card? source) =>
        heldMonsters.Add((side, slot, card, defense, faceDown, Turn + 1, source));

    private CommandResult ReturnHeldMonster(ReturnHeldMonsterCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Rejected, "The held monster's return is no longer due for this turn.");
        int index = heldMonsters.FindIndex(held => held.Side == command.Side && held.DueTurn <= Turn);
        if (index < 0) return new(CommandOutcome.Skipped, "No held monster is due.");
        var (side, slot, card, defense, faceDown, _, _) = heldMonsters[index];
        heldMonsters.RemoveAt(index);
        if (heldMonsters.Any(held => held.Side == command.Side && held.DueTurn <= Turn))
            followups.Enqueue(new ReturnHeldMonsterCommand(command.Side, command.ExpectedTurn));
        int owner = OwnerOr(card, side);
        int at = banished[owner].FindIndex(c => ReferenceEquals(c, card));
        if (at < 0 || Monsters[side, slot] is not null)
            return new(CommandOutcome.Skipped, "The removed monster is no longer removed from play.");
        banished[owner].RemoveAt(at);
        Monsters[side, slot] = card;
        DefensePosition[side, slot] = defense;
        MonsterFaceDown[side, slot] = faceDown;
        MonsterWasFlipped[side, slot] = false;
        MonsterSummonTurn[side, slot] = 0;
        MonsterReturned?.Invoke(new(side, slot, card, defense, faceDown, owner));
        return new(CommandOutcome.Applied);
    }
}

using Joey.Cards;
using Joey.Core;

namespace Joey.AI;

/// <summary>
/// The rest of the functions behind the cards of Joey's own turn, those that only count what is on the table. Addresses are
/// of the function that says whether he wants the card; the rules decide separately whether he may play it and the card's
/// class still picks the target. Evidence: RE/docs/research/ai-turn-order-2026-12-22.md.
/// </summary>
internal sealed class NativeCpuBoardWishes(Duel duel, int side)
{
    private readonly int enemy = 1 - side;

    /// <summary>Null: not one of these cards.</summary>
    public bool? Wants(Card card) => card.Id switch
    {
        1429 => Alone(card.Id, card), // 005B4890, Card of Safe Return
        // 005B4B90, Windstorm of Etaqua: a monster that turning would bring from above to below his strongest ATK.
        1177 => Theirs.Any(m => m.FaceUp && (m.Defense ? m.Def > OwnShownAttack && m.Atk < OwnShownAttack : m.Atk > OwnShownAttack && m.Def < OwnShownAttack)),
        954 => Alone(card.Id, card) && duel.HandFor(side).Any(held => CardRegistry.For(held.Id) is MonsterCard { SummonedFromHandOnlyWith: not null }), // 005B4C90, Toon World
        970 => Theirs.Any(m => !m.Defense && m.Atk < OwnBestAttack), // 005B4D40, Mesmeric Control
        1538 => Alone(card.Id, card) && Theirs.Any(m => !m.Defense), // 005B4DF0, The Dark Door
        1320 => 5 - Theirs.Count >= 2, // 005B4E30, Ground Collapse: free zones to close
        1311 => duel.Life[enemy] <= 500 || duel.Life[side] > 1500, // 005B4E60, Burning Land
        1427 => Alone(card.Id, card) && duel.HandFor(side).Count > 5, // 005B4EC0, Infinite Cards
        1230 or 347 => Alone(1230, card) && Alone(347, card) && Balance < 0, // 005B4F10, Nightmare's Steelcage, Swords of Revealing Light
        1352 => Alone(card.Id, card) && Theirs.Any(m => m.FaceUp && m.Type == 10), // 005B4F70, Insect Barrier
        1067 => Balance < 0, // 005B5100, Final Destiny
        1059 => Theirs.Count < Own.Count, // 005B5230, Share the Pain
        1213 => Own.Count > 1, // 005B5270, Mystic Box
        1168 => Theirs.Any(m => m.FaceUp && m.Atk >= 1800), // 005B5290, Mr. Volcano
        // 005B5720, Block Attack: an attacker he cannot beat now, but could in Defense Position.
        1043 => Own.Where(m => !m.Defense).Select(m => m.Atk).Append(0).Max() is var strongest && Theirs.Any(m => !m.Defense && m.Atk >= strongest && m.Def < strongest),
        967 => OwnShownAttack <= EnemyShown && Own.Where(m => m.FaceUp).Select(m => m.Def).Append(0).Max() > EnemyShown, // 005B5830, Shield & Sword
        656 => duel.Life[side] < duel.Life[enemy] && OwnBestAttack >= 1500, // 005B5950, Megamorph
        657 => Enumerable.Range(0, 5).Any(z => duel.Monsters[side, z]?.Id == 81 && !duel.MonsterFaceDown[side, z]), // 005B5A00, Metalmorph: Red-Eyes B. Dragon
        1112 => MayFight && ReadyToAttack(card) && Theirs.Any(m => (m.Defense ? m.Def : m.Atk) is >= 1000 and < 2000), // 005B5C60, Karate Man
        419 => MayFight && (Theirs.Count == 0 || Balance < 0), // 005B5DA0, Cyber-Stein
        _ => null,
    };

    /// <param name="Type">What it counts as now (DNA Surgery changes it).</param>
    private sealed record Seen(int Atk, int Def, bool Defense, bool FaceUp, int Type);

    private IReadOnlyList<Seen> Row(int player) => [.. Enumerable.Range(0, 5).Where(z => duel.Monsters[player, z] is not null).Select(z =>
        new Seen(duel.AttackValue(player, z), duel.DefenseValue(player, z), duel.DefensePosition[player, z], !duel.MonsterFaceDown[player, z],
            duel.BattleProspectOf(player, z).Stats.TypeCode))];

    private IReadOnlyList<Seen> Own => Row(side);
    private IReadOnlyList<Seen> Theirs => Row(enemy);
    private int OwnShownAttack => Own.Where(m => m.FaceUp).Select(m => m.Atk).Append(0).Max();
    private int EnemyShown => Theirs.Where(m => m.FaceUp).Select(m => Math.Max(m.Atk, m.Def)).Append(0).Max();
    private int OwnBestAttack => Own.Select(m => m.Atk).Append(-1).Max();
    private int Balance => new NativeCpuField(duel, side).Balance;
    private bool MayFight => duel.MayPlanBattle(side);
    private bool ReadyToAttack(Card monster) => Enumerable.Range(0, 5).Any(z => ReferenceEquals(duel.Monsters[side, z], monster) && duel.CouldAttackInBattle(z));

    /// <summary>005B4890: no other copy on his field, Set ones included.</summary>
    private bool Alone(ushort id, Card played) => Copies(id) == 0 || played.Id == id && Copies(id) == 1 && !duel.HandFor(side).Any(held => ReferenceEquals(held, played));

    private int Copies(ushort id) => Enumerable.Range(0, 5).Count(z => duel.Spells[side, z]?.Id == id);
}

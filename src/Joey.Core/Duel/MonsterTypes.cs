using Joey.Cards;

namespace Joey.Core;

public sealed partial class Duel
{
    private Func<int, int?>? typeChooser;

    /// <summary>Installs who picks the Type for a type-choosing effect (a replay supplies the original's pick); null leaves it to the duel.</summary>
    public void UseTypeChooser(Func<int, int?>? chooser) => typeChooser = chooser;

    /// <summary>The Type a face-up monster is treated as: its own, unless a face-up card says otherwise.</summary>
    internal int EffectiveMonsterType(int side, Card monster)
    {
        int type = monster.ClassCode;
        foreach (var source in FieldRuleSources().Where(SourceInEffect))
            foreach (var effect in source.Behavior.FieldRules)
            {
                if (effect.Rule != FieldRule.TreatMonstersAsType) continue;
                if (effect.Affects == RuleScope.EquippedMonster
                        ? !equipment.Any(link => ReferenceEquals(link.Card, source.Card) && ReferenceEquals(link.TargetCard, monster)) ||
                          CardEffectsNegated(source.Card, source.Owner)
                        : !Affects(effect, source.Owner, side)) continue;
                int treated = effect.MonsterType > 0 ? effect.MonsterType : Modifier<ChosenTypeModifier>(source.Card)?.Type ?? 0;
                if (treated > 0) type = treated;
            }
        return type;
    }

    private Func<int, int, int, int?>? attributeChooser;

    /// <summary>Installs who picks Attributes (side, count, mask → picked mask), e.g. a replay or the App window;
    /// null leaves the pick to the native CPU rule.</summary>
    public void UseAttributeChooser(Func<int, int, int, int?>? chooser) => attributeChooser = chooser;

    internal static bool ValidAttributeMask(int picked, int count, int mask) =>
        (picked & ~mask) == 0 && System.Numerics.BitOperations.PopCount((uint)picked) == count;

    private int? SuppliedAttributeMask(ChooseAttributes choose, int count) =>
        attributeChooser?.Invoke(choose.Chooser, count, choose.Mask) is { } picked && ValidAttributeMask(picked, count, choose.Mask)
            ? picked : null;

    // Native 005A99C0, CPU branch: two passes over the opponent's monsters (005B0090) add each one's Attribute when it is
    // still offered; the rest is filled from a random start (005BDDB0(6)) with the next offered Attribute. Inferred: the
    // monsters are visited face-up, strongest ATK first.
    private int CpuAttributeMask(int chooser, int count, int mask)
    {
        int offered = mask, chosen = 0, left = count;
        int opponent = 1 - chooser;
        var monsters = Enumerable.Range(0, 5)
            .Where(z => Monsters[opponent, z] is not null && !MonsterFaceDown[opponent, z])
            .Select(z => Monsters[opponent, z]!).OrderByDescending(m => CardEffects.Info(m).Attack).Take(2);
        foreach (var monster in monsters)
        {
            int bit = ChooseAttributes.Bit(CardEffects.Info(monster).Attribute);
            if (left > 0 && (offered & bit) != 0) { chosen |= bit; offered ^= bit; left--; }
        }
        while (left > 0)
        {
            int start = effectRandom.Next(6);
            for (int i = 0; i < 6; i++)
            {
                int bit = 1 << ((start + i) % 6);
                if ((offered & bit) == 0) continue;
                chosen |= bit; offered ^= bit; break;
            }
            left--;
        }
        return chosen;
    }

    private int ChooseMonsterType(ChooseFieldMonsterType choose)
    {
        if (typeChooser?.Invoke(choose.Chooser) is { } picked && picked is >= 1 and <= 20) return picked;
        // Default: the Type most common among the face-up monsters, Insect (10) when there are none.
        var counts = new Dictionary<int, int>();
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[side, slot] is { } m && !MonsterFaceDown[side, slot]) counts[m.ClassCode] = counts.GetValueOrDefault(m.ClassCode) + 1;
        return counts.Count == 0 ? 10 : counts.OrderByDescending(pair => pair.Value).First().Key;
    }
}

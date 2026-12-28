using YAMI.Cards;

namespace YAMI.Core;

public sealed partial class Duel
{
    private Func<int, int?>? typeChooser;

    /// <summary>Installs who picks the Type for a type-choosing effect (a replay supplies the original's pick); null leaves it to the duel.</summary>
    public void UseTypeChooser(Func<int, int?>? chooser) => typeChooser = chooser;

    /// <summary>The Type a face-up monster is treated as: its own, unless a face-up card says otherwise.</summary>
    internal int EffectiveMonsterType(int side, Card monster, Card? except = null)
    {
        int type = monster.ClassCode;
        foreach (var source in FieldRuleSources().Where(SourceInEffect))
            foreach (var effect in source.Behavior.FieldRules)
            {
                if (effect.Rule != FieldRule.TreatMonstersAsType || ReferenceEquals(source.Card, except)) continue;
                if (effect.Affects == RuleScope.EquippedMonster
                        ? !equipment.Any(link => ReferenceEquals(link.Card, source.Card) && ReferenceEquals(link.TargetCard, monster)) ||
                          CardEffectsNegated(source.Card, source.Owner)
                        : !Affects(effect, source.Owner, side)) continue;
                int treated = effect.MonsterType > 0 ? effect.MonsterType : Modifier<ChosenTypeModifier>(source.Card)?.Type ?? 0;
                if (treated > 0) type = treated;
            }
        return type;
    }

    /// <summary>The Attribute a face-up monster is treated as: its own, unless a live Equip Card linked to it stores another
    /// (Scroll of Bewitchment).</summary>
    internal CardAttribute EffectiveAttribute(int side, Card monster)
    {
        var attribute = (CardAttribute)(monster.Properties >> 29 & 7);
        foreach (var link in equipment)
            if (ReferenceEquals(link.TargetCard, monster) && ReferenceEquals(Spells[link.Owner, link.SourceZone], link.Card) &&
                !SpellFaceDown[link.Owner, link.SourceZone] && !CardEffectsNegated(link.Card, link.Owner) &&
                Modifier<ChosenAttributeModifier>(link.Card) is { } chosen)
                attribute = chosen.Attribute;
        return attribute;
    }

    /// <summary>A face-up monster as card code sees it: the Type and Attribute it is treated as.</summary>
    internal CardInfo TreatedInfo(int side, Card monster) =>
        CardEffects.Info(monster) with { MonsterType = EffectiveMonsterType(side, monster), Attribute = EffectiveAttribute(side, monster) };

    /// <summary>The Type (1-20) and Attribute (1-6) a face-up monster is treated as, whether its own or not.</summary>
    public (int Type, int Attribute) TreatedIdentity(int side, int zone) => Monsters[side, zone] is { } monster && !MonsterFaceDown[side, zone]
        ? (EffectiveMonsterType(side, monster), (int)EffectiveAttribute(side, monster)) : default;

    /// <summary>The Type or Attribute chosen for this Spell or Trap Card (DNA Surgery, Scroll of Bewitchment), 0 for none.</summary>
    public (int Type, int Attribute) ChosenIdentity(Card card) =>
        (Modifier<ChosenTypeModifier>(card)?.Type ?? 0, (int)(Modifier<ChosenAttributeModifier>(card)?.Attribute ?? 0));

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

    /// <summary>The Types of the type-4 window (icon_syuzoku.bmp, class codes 1-20).</summary>
    public const int MonsterTypeCount = 20;

    // Native 005A9870, CPU branch: DNA Surgery takes Insect when the CPU owns Insect Barrier and Warrior when it owns
    // Kinetic Soldier (005B0540: the hand 0056D2C0, then other zones; here hand and field), Regulation of Tribe the Type
    // of the opponent's monster 005B0090 picks (inferred: the strongest face-up one). 0 = none (index −1).
    private int CpuMonsterType(ChooseFieldMonsterType choose)
    {
        int side = choose.Chooser, type = 0;
        bool Owns(int id) => hands[side].Any(card => card.Id == id) ||
                             Enumerable.Range(0, 5).Any(z => Monsters[side, z]?.Id == id || Spells[side, z]?.Id == id);
        foreach (var (id, picked) in choose.CpuOwnedPicks)
            if (Owns(id)) type = picked;
        if (choose.CpuOpponentsStrongest)
        {
            int opponent = 1 - side;
            var strongest = Enumerable.Range(0, 5)
                .Where(z => Monsters[opponent, z] is not null && !MonsterFaceDown[opponent, z])
                .Select(z => Monsters[opponent, z]!).OrderByDescending(m => CardEffects.Info(m).Attack).FirstOrDefault();
            if (strongest is not null) type = EffectiveMonsterType(opponent, strongest);
        }
        return type;
    }
}

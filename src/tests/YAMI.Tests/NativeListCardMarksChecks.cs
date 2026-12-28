using YAMI.LookAndFeel;

/// <summary>V69: what a list draws around its cards (0043B57C..0043B940) and the hand card shown by an effect (0040AD90, 00418B60).</summary>
internal static class NativeListCardMarksChecks
{
    public static void Run(Action<bool, string> check)
    {
        CardPoint slot = new(397, 314);
        check(NativeListCardMarks.BandCenter(slot) == new CardPoint(397, 270), "V69: the band is 8 px over the card");

        var one = NativeListCardMarks.IconsOf(NativeListCardNote.FusionDeck, slot).Single();
        check(one.Sprite.EndsWith("list_fusion.bmp") && (one.X, one.Y) == (389, 262), "V69: a single icon is centred on the band");
        var gate = NativeListCardMarks.IconsOf(NativeListCardNote.Banished | NativeListCardNote.CannotBeRevived | NativeListCardNote.FusionGate, slot).ToArray();
        check(gate.Select(icon => icon.Sprite[(icon.Sprite.LastIndexOf('_') + 1)..]).SequenceEqual(["exception.bmp", "summon.bmp", "gate.bmp"]) &&
              gate.Select(icon => icon.X).SequenceEqual([373, 389, 405]), "V69: several icons stand side by side, in the order of the bits");
        check(!NativeListCardMarks.IconsOf(NativeListCardNote.None, slot).Any(), "V69: no icon for a card of no known place");

        var kept = NativeListCardMarks.IconsOf(NativeListCardNote.Banished | NativeListCardNote.HeldByLightforceSword, slot).ToArray();
        check(kept.Length == 2 && kept[1].Sprite.EndsWith("list_fusatu.bmp") &&
              NativeListCardMarks.IconsOf(NativeListCardNote.HeldByDimensionhole, slot).Single().Sprite.EndsWith("list_hole.bmp"),
              "V70: a card kept by Lightforce Sword or Dimensionhole says which one keeps it");

        var numbers = NativeListCardMarks.Numbers(1700, 0, slot, 6).ToArray();
        check(numbers[0] == (NativeListCardMarks.SeparatorGlyph, 394, 354) &&
              numbers.Skip(1).Take(4).SequenceEqual([(0, 388, 354), (0, 382, 354), (7, 376, 354), (1, 370, 354)]) &&
              numbers[5..].SequenceEqual([(0, 418, 354)]), "V69: ATK/DEF under the card, each from its right edge");

        check(NativeHandCardShow.Updates(turns: false) == 32 && NativeHandCardShow.Updates(turns: true) == 48, "V69: a card is shown for 32 Updates, and 8 more to turn each way");
        check(new[] { 0, 4, 8, 40, 44, 48 }.Select(NativeHandCardShow.Turned).SequenceEqual([0, 4, 8, 8, 4, 0]), "V69: it turns up, stays, and turns back");
    }
}

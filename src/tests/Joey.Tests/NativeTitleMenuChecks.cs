using Joey.LookAndFeel;

internal static class NativeTitleMenuChecks
{
    public static void Run(Action<bool, string> check)
    {
        var menu = new NativeTitleMenu();
        var hover = Enumerable.Range(0, 30).Select(_ => { int frame = menu.Frame(1, hovered: true); menu.Advance(1); return frame; }).ToArray();
        check(hover.Where((_, i) => i % 3 == 0).SequenceEqual([4, 4, 4, 4, 4, 3, 2, 1, 2, 3]) && menu.Frame(1, hovered: false) == 0, "V53 a hovered button follows 005DBD78, three updates a frame");
        menu.Choose(3);
        var blink = Enumerable.Range(0, 64).Select(_ => (Frame: menu.Frame(3, false), Row: menu.Advance(1))).ToArray();
        check(blink[0].Frame == 6 && blink[15].Frame == 6 && blink[16].Frame == 5 && blink[32].Frame == 6 && blink[..63].All(one => one.Row == -1) && blink[63].Row == 3 &&
            menu.Now == NativeTitleMenu.Stage.Open, "V53 the chosen button blinks for 64 updates before it acts");
        menu.Switch(duel: true);
        menu.Advance(8);
        check(menu.SwitchWeight == 0x40 && menu.Frame(0, hovered: true) == 0 && menu.Advance(24) == -1 && menu is { Now: NativeTitleMenu.Stage.Open, Duel: true, Updates: 0 },
            "V53 the two strips cross-fade in 32 updates");
        check(NativeTitleMenu.Star(true, 0) == ("d_lv_u2.bmp", 0, 0) && NativeTitleMenu.Star(true, 32) == ("d_lv_u2.bmp", -8, 128) && NativeTitleMenu.Star(true, 64) == ("d_lv_u2.bmp", 0, 256) &&
            NativeTitleMenu.Star(true, 256) == ("d_lv0.bmp", 0, 256) && NativeTitleMenu.Star(false, 16) == ("d_lv_d1.bmp", 1, 192) && NativeTitleMenu.Star(false, 64) == ("d_lv_d2.bmp", 16, 0) &&
            NativeTitleMenu.LabelOffset(0) == 128 && NativeTitleMenu.LabelOffset(64) == 0, "V53 the star won hops and the star lost falls");
    }
}

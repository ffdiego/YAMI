using YAMI.LookAndFeel;

internal static class NativeTitleMenuChecks
{
    public static void Run(Action<bool, string> check)
    {
        var menu = new NativeTitleMenu();
        var hover = Enumerable.Range(0, 30).Select(_ => { int frame = menu.Frame(1, hovered: true); menu.Advance(1); return frame; }).ToArray();
        check(hover.Where((_, i) => i % 3 == 0).SequenceEqual([4, 4, 4, 4, 4, 3, 2, 1, 2, 3]) && menu.Frame(1, hovered: false) == 0, "V53 a hovered button follows 005DBD78, three updates a frame");
        menu.Choose(3);
        var blink = Enumerable.Range(0, 16).Select(_ => (Frame: menu.Frame(3, false), Row: menu.Advance(1))).ToArray();
        check(blink[0].Frame == 6 && blink[3].Frame == 6 && blink[4].Frame == 5 && blink[8].Frame == 6 && blink[..15].All(one => one.Row == -1) && blink[15].Row == 3 &&
            menu.Now == NativeTitleMenu.Stage.Open, "V53 the chosen button blinks for 16 updates before it acts");
        menu.Switch(duel: true);
        menu.Advance(2);
        check(menu.SwitchWeight == 0x40 && menu.Frame(0, hovered: true) == 0 && menu.Advance(6) == -1 && menu is { Now: NativeTitleMenu.Stage.Open, Duel: true, Count: 0 },
            "V53 the two strips cross-fade in 8 updates");
        menu.Enter(duel: false);
        check(menu.LightLeft(letters: false) == 560 && menu.LightLeft(letters: true) == 505 && menu is { LogoWeight: 0, ButtonsWeight: 0 }, "V74 the light starts at the right of the plate, a little ahead over the letters");
        menu.Advance(16);
        check(menu.LightLeft(letters: false) == 125, "V74 it crosses the plate from right to left");
        menu.Advance(16);
        check(menu.LightLeft(letters: false) is null && menu.LogoWeight == 0, "V74 the light goes in 32 updates");
        menu.Advance(8);
        check(menu is { LogoWeight: 0x80, ButtonsWeight: 0 }, "V74 then the name takes its colours");
        menu.Advance(8);
        check(menu is { LogoWeight: 0x100, ButtonsWeight: 0 } && menu.Advance(1) == -1 && menu.ButtonsWeight == 0x10, "V74 and the buttons come in");
        menu.Advance(15);
        check(menu is { Now: NativeTitleMenu.Stage.Open, Count: 0, ButtonsWeight: 0x100, LogoWeight: 0x100 }, "V74 the title takes clicks after 64 updates");
        check(NativeTitleMenu.Star(true, 0) == ("d_lv_u2.bmp", 0, 0) && NativeTitleMenu.Star(true, 32) == ("d_lv_u2.bmp", -8, 128) && NativeTitleMenu.Star(true, 64) == ("d_lv_u2.bmp", 0, 256) &&
            NativeTitleMenu.Star(true, 256) == ("d_lv0.bmp", 0, 256) && NativeTitleMenu.Star(false, 16) == ("d_lv_d1.bmp", 1, 192) && NativeTitleMenu.Star(false, 64) == ("d_lv_d2.bmp", 16, 0) &&
            NativeTitleMenu.LabelOffset(0) == 128 && NativeTitleMenu.LabelOffset(64) == 0, "V53 the star won hops and the star lost falls");
    }
}

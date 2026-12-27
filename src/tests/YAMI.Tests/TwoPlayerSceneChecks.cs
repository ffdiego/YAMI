using YAMI.Core;
using System.Text;
using YAMI.LookAndFeel;

/// <summary>2-Player Duel screen (004207D0/00421630) against the connect.txt layout of the English DAT.</summary>
internal static class TwoPlayerSceneChecks
{
    // j\lan_duel\connect.txt of data.dat, comments dropped (Shift-JIS in the original).
    const string ConnectTxt = "2p_duel#?.bmp\nshatter_?.bmp\t\t260550\n\nnull.bmp\t\t\t260550\ninput_name_?.bmp\t298258\n" +
        "null.bmp\t\t\t053170\nnull.bmp\t\t\t139016\nswitch.bmp\t\t\t130270\n\nnull.bmp\t\t\t260320\nsel_conect_?.bmp\t291350\n" +
        "host_on_?.bmp\t\t092418\nguest_on_?.bmp\t\t311418\n\nnull.bmp\t\t\t260000\nwait_conect_?.bmp\t325187\n" +
        "no_user_?.bmp\t\t325187\nhost_name.bmp\t\t144098\n";

    public static void Run(Action<bool, string> check)
    {
        var layout = NativeTwoPlayerScene.Layout.Parse(Encoding.Latin1.GetBytes(ConnectTxt));
        check(layout.Entries.Count == NativeTwoPlayerScene.Layout.Count && layout[1] == new NativeTwoPlayerScene.Entry(@"j\lan_duel\shatter_e.bmp", 260, 550) &&
            layout[14] == new NativeTwoPlayerScene.Entry(@"j\lan_duel\host_name.bmp", 144, 98) && layout[0].X == 0,
            "2P connect.txt gives fifteen entries in file order");
        var scene = new NativeTwoPlayerScene(layout, "Joey", "DarkMagician", (154, 154), (30, 149), (262, 32));
        check(scene.ShutterY == -550 && scene.State == NativeTwoPlayerScene.Phase.Name, "2P the shutter starts at -550 on name entry");
        var lever = scene.Draws().Single(d => d.Resource.EndsWith("switch.bmp"));
        check(lever is { SourceY: 108, SourceHeight: 41, Y: 378 }, "2P the lever starts down (frame 4 of 005DABB8)");
        var cues = scene.Update(new(145, 300, Click: true));
        check(cues.Any(c => c.Kind == TwoPlayerCueKind.SaveName) && scene.State == NativeTwoPlayerScene.Phase.ShutterIn,
            "2P clicking the lever accepts the name");
        var ys = new List<int>();
        while (scene.State == NativeTwoPlayerScene.Phase.ShutterIn) { scene.Update(new(0, 0)); ys.Add(scene.ShutterY); }
        check(ys.Count == 32 && ys[0] == -550 && ys[^1] is > -322 and <= -320 && ys.Zip(ys.Skip(1)).All(p => p.Second >= p.First),
            $"2P the shutter eases down to -320 in 32 Updates ({ys[^1]})");
        cues = scene.Update(new(352 + 10, -320 + 418 + 10, Click: true));
        check(scene.IsHost && scene.State == NativeTwoPlayerScene.Phase.Slide, "2P a click on HOST picks the host side");
        while (scene.State == NativeTwoPlayerScene.Phase.Slide) cues = scene.Update(new(0, 0));
        check(cues.Any(c => c.Kind == TwoPlayerCueKind.Host) && scene.State == NativeTwoPlayerScene.Phase.Connect && scene.ShutterY is >= -2 and <= 0,
            "2P the shutter opens and the host asks for its session");
        scene.Opened();
        check(scene.Draws().Any(d => d.Resource.EndsWith("wait_conect_e.bmp")), "2P the host waits for an opponent");
        scene.Update(new(0, 0, Cancel: true));
        while (scene.State == NativeTwoPlayerScene.Phase.Slide) scene.Update(new(0, 0));
        check(scene.State == NativeTwoPlayerScene.Phase.Select && scene.ShutterY is >= -320 and <= -318, "2P cancel slides the shutter back to Host/Guest");

        NativeTwoPlayerScene Lent() => new(layout, "DarkMagician", "DarkMagician", (154, 154), (30, 149), (262, 32));
        NativeTwoPlayerScene typed = Lent(), kept = Lent(), emptied = Lent();
        typed.Update(new(0, 0, Typed: "Mai"));
        kept.Update(new(0, 0, Confirm: true));
        emptied.Update(new(0, 0, Backspaces: 1));
        bool wasEmpty = emptied.PlayerName.Length == 0;
        emptied.Update(new(0, 0, Confirm: true));
        check(typed.PlayerName == "Mai" && kept is { PlayerName: "DarkMagician", State: NativeTwoPlayerScene.Phase.ShutterIn } && wasEmpty && emptied is { PlayerName: "DarkMagician", State: NativeTwoPlayerScene.Phase.ShutterIn },
            "2-player: a lent name gives way to what is typed, and fills a name left empty");
        check(CardNames.InOneWord("Bubonic Vermin") == "BubonicVermin" && CardNames.InOneWord("Gaia's #2 dragon-lord") == "Gaias2DragonLord" &&
            CardNames.Lend([new Card(1, 10, "Dark Magician", "", 0) { }], Random.Shared, 5) is null, "2-player: a card's name in one word");

        var guest = new NativeTwoPlayerScene(layout, "Mai", "DarkMagician", (154, 154), (30, 149), (262, 32));
        guest.Update(new(0, 0, Confirm: true));
        while (guest.State == NativeTwoPlayerScene.Phase.ShutterIn) guest.Update(new(0, 0));
        guest.Update(new(260 + 311 + 5, -320 + 418 + 5, Click: true));
        while (guest.State == NativeTwoPlayerScene.Phase.Slide) guest.Update(new(0, 0));
        guest.Opened();
        check(!guest.IsHost && guest.Draws().Any(d => d.Resource.EndsWith("no_user_e.bmp")), "2P a guest with no game sees 'no games available'");
        guest.SetGames(["Joey", "Yugi"]);
        cues = guest.Update(new(260 + 144 + 5, guest.ShutterY + 98 + 32 + 5, Click: true));
        check(cues.Contains(new(TwoPlayerCueKind.Join, 1)) && guest.State == NativeTwoPlayerScene.Phase.Connected,
            "2P a click on the second row joins that game");
        guest.JoinRefused();
        check(guest.State == NativeTwoPlayerScene.Phase.Browse, "2P a refused join goes back to the list");
    }
}

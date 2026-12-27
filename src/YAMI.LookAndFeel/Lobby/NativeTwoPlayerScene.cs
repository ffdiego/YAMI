using System.Text;

namespace YAMI.LookAndFeel;

/// <summary>One input sample of the 2-Player Duel screen, read by one native Update.</summary>
public readonly record struct TwoPlayerInput(int MouseX, int MouseY, bool Click = false, bool Cancel = false,
    bool Up = false, bool Down = false, bool Left = false, bool Right = false, bool Confirm = false,
    string? Typed = null, int Backspaces = 0);

/// <summary>What an Update asks of its host: a sound, a network request, or leaving the screen.</summary>
public enum TwoPlayerCueKind { Cursor, Decide, Return, SaveName, Host, Browse, Join, Disconnect, Exit }

/// <param name="Game">The list row of <see cref="TwoPlayerCueKind.Join"/>.</param>
public readonly record struct TwoPlayerCue(TwoPlayerCueKind Kind, int Game = -1);

/// <summary>How a draw is blitted: whole surface (vtable +0x0C), keyed with a source rectangle (+0x08),
/// the list cursor (+0x4C), or a GDI text line (red Arial/Courier, see <see cref="NativeTwoPlayerScene"/>).</summary>
public enum TwoPlayerDrawKind { Surface, Keyed, Cursor, NameText, ListText }

/// <param name="SourceY">First row of the source (keyed draws with a source rectangle).</param>
/// <param name="SourceHeight">Rows of the source; 0 means the whole surface.</param>
/// <param name="Text">The text of a text draw; for <see cref="TwoPlayerDrawKind.ListText"/>, X/Y is the centre.</param>
public readonly record struct TwoPlayerDraw(TwoPlayerDrawKind Kind, string Resource, int X, int Y,
    int SourceY = 0, int SourceHeight = 0, string Text = "");

/// <summary>
/// The 2-Player Duel screen of the original (j\lan_duel). Update is 004207D0 and Draw 00421630, both reached from the
/// object's per-frame slot 00421630, with the init 00420310 (vtable 005DBC9C). Layout: <c>j\lan_duel\connect.txt</c>,
/// fifteen entries in file order (<see cref="Layout"/>). States (field +0x9C):
/// <list type="number">
/// <item>Name entry. The OK lever (entry 6, its whole sprite is the hit box) or Decide accepts a non-empty name
///   (decide sound) and saves it as the player name (00412B10; the registry value PlayerName).</item>
/// <item>The shutter comes down from y −550 (entry 1) to −320 (entry 7) in 32 Updates, eased by the cosine table
///   00A52EE8; the lever goes up in its first 8 Updates (frame table 005DABB8).</item>
/// <item>Host or Guest: the mouse over an icon (entries 9/10, shutter-relative) lights it; a click or Decide picks it.</item>
/// <item>The shutter slides to 0 (entry 11) in 32 Updates, or back to −320 after a failure or a cancel.</item>
/// <item>The host opens its session (004437F0 in the original; here a hosted game on the server), the guest looks
///   for sessions (00443790; here the list of hosted games). A failure slides the shutter back up.</item>
/// <item>Guest: the list of games, one row per cursor height (entry 14) with the cursor on the row under the mouse;
///   no game shows "There are no games available" (entry 13). Click or Decide joins the row.</item>
/// <item>Connected: the host shows "Wait for a 2-Player Duel opponent to connect" (entry 12) until a guest arrives.</item>
/// </list>
/// Cancel (the right button or Escape, 005664A0(0x14)) leaves the screen from states 1 and 3 (return sound) and
/// slides the shutter back up from 6 and 7. Text is GDI (00545200): COLORREF 0x0000FF (red), no shadow; the name in
/// font 0 (Courier New) at 14 px (0044E420), the list in font 1 (Arial) at 18 px, weight 700.
/// </summary>
public sealed class NativeTwoPlayerScene
{
    public enum Phase { Name = 1, ShutterIn = 2, Select = 3, Slide = 4, Connect = 5, Browse = 6, Connected = 7 }

    /// <summary>The name box keeps at most 20 characters (0044E900 refuses a character at length 0x14).</summary>
    public const int MaxNameLength = 20;

    /// <summary>Text colour of every GDI line of the screen (COLORREF 0x000000FF).</summary>
    public const uint TextColorRef = 0x000000FF;
    public const int NameFontSize = 14, ListFontSize = 18, ListFontWeight = 700;

    // 005DABB8: rows of switch.bmp, one lever frame between consecutive values (frame 4 = down, 0 = up).
    public static readonly int[] LeverRows = [0, 36, 64, 88, 108, 149];

    public sealed record Entry(string Name, int X, int Y);

    /// <summary>connect.txt in file order; <c>?</c> stands for the language letter. A line without an xxxYYY
    /// position sits at (0, 0).</summary>
    public sealed record Layout(IReadOnlyList<Entry> Entries)
    {
        public const int Background = 0, Shutter = 1, NameShutter = 2, InputName = 3, InputPosition = 4,
            InputRange = 5, Switch = 6, SelectShutter = 7, SelectConnection = 8, HostOn = 9, GuestOn = 10,
            OpenShutter = 11, WaitConnect = 12, NoUser = 13, Cursor = 14, Count = 15;

        public Entry this[int index] => Entries[index];

        public static Layout Parse(byte[] text, char language = 'e')
        {
            var entries = new List<Entry>();
            foreach (string line in Encoding.Latin1.GetString(text).Split('\n'))
            {
                string[] words = line.Split("//")[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0) continue;
                string name = @"j\lan_duel\" + words[0].Replace('?', language);
                if (words.Length > 1 && words[1].Length == 6 && words[1].All(char.IsAsciiDigit))
                    entries.Add(new(name, int.Parse(words[1][..3]), int.Parse(words[1][3..])));
                else entries.Add(new(name, 0, 0));
            }
            if (entries.Count < Count) throw new InvalidDataException($"connect.txt has {entries.Count} entries, expected {Count}.");
            return new(entries);
        }
    }

    private readonly Layout layout;
    private readonly int[] cosine;
    private readonly (int Width, int Height) iconSize, switchSize, cursorSize;
    private readonly StringBuilder name;
    private readonly string lentName;
    /// <summary>The name shown is the lent one, untouched: what is typed takes its place.</summary>
    private bool lent;
    private int ticks;          // +0xA4
    private int direction;      // +0xA0: −1 slides the shutter back up
    private List<string> games = [];

    /// <param name="lentName">Goes in when the name is left empty; while it is the one shown, typing replaces it.</param>
    /// <param name="iconSize">host_on/guest_on size (the hit box of each icon).</param>
    /// <param name="switchSize">switch.bmp size (the hit box of the lever).</param>
    /// <param name="cursorSize">host_name.bmp size (one list row).</param>
    public NativeTwoPlayerScene(Layout layout, string playerName, string lentName, (int Width, int Height) iconSize,
        (int Width, int Height) switchSize, (int Width, int Height) cursorSize, int[]? cosine = null)
    {
        this.layout = layout;
        this.lentName = lentName;
        this.iconSize = iconSize;
        this.switchSize = switchSize;
        this.cursorSize = cursorSize;
        this.cosine = cosine ?? NativeCosineCapture.GenerateTable();
        name = new(playerName.Length > MaxNameLength ? playerName[..MaxNameLength] : playerName);
        lent = PlayerName == lentName;
        ShutterY = -layout[Layout.Shutter].Y;
    }

    public Phase State { get; private set; } = Phase.Name;
    public string PlayerName => name.ToString();
    /// <summary>+0xCC: the shutter's top edge (negative while it is up).</summary>
    public int ShutterY { get; private set; }
    /// <summary>+0xD4: the icon under the mouse in state 3, then the choice: 1 host, 0 guest, −1 none.</summary>
    public int Choice { get; private set; } = -1;
    public bool IsHost => Choice == 1;
    /// <summary>+0xD0: the list row under the mouse, −1 for none.</summary>
    public int ListHover { get; private set; } = -1;
    public IReadOnlyList<string> Games => games;
    /// <summary>Where the logical mouse goes after keyboard navigation (00420590), or null.</summary>
    public (int X, int Y)? Warp { get; private set; }

    /// <summary>The server's session (or its list) is open: the host waits, the guest browses.</summary>
    public void Opened()
    {
        if (State != Phase.Connect) return;
        Enter(IsHost ? Phase.Connected : Phase.Browse);
    }

    /// <summary>The connection failed or closed: the shutter goes back up to Host/Guest.</summary>
    public void ConnectionLost()
    {
        if (State is not (Phase.Connect or Phase.Browse or Phase.Connected)) return;
        SlideBack();
    }

    /// <summary>A new list of hosted games (host names, oldest first).</summary>
    public void SetGames(IEnumerable<string> hostNames)
    {
        games = [.. hostNames];
        if (ListHover >= games.Count) ListHover = -1;
    }

    /// <summary>The joined game was gone: back to the list.</summary>
    public void JoinRefused()
    {
        if (State == Phase.Connected && !IsHost) Enter(Phase.Browse);
    }

    public IReadOnlyList<TwoPlayerCue> Update(TwoPlayerInput input)
    {
        var cues = new List<TwoPlayerCue>();
        Warp = null;
        switch (State)
        {
            case Phase.Name:
                if (lent && (input.Backspaces > 0 || input.Typed is { Length: > 0 })) { name.Clear(); lent = false; }
                for (int i = 0; i < input.Backspaces && name.Length > 0; i++) name.Length--;
                foreach (char c in input.Typed ?? "")
                    if (c >= ' ' && c < 0x7F && name.Length < MaxNameLength) name.Append(c);
                if (input.Up) Warp = InputWarp();
                else if (input.Down) Warp = SwitchWarp();
                var lever = layout[Layout.Switch];
                bool onLever = Inside(input, lever.X, lever.Y, switchSize);
                if (input.Confirm || input.Click && onLever)
                {
                    // The original does nothing with an empty name.
                    if (string.IsNullOrWhiteSpace(PlayerName)) name.Clear().Append(lentName);
                    cues.Add(new(TwoPlayerCueKind.SaveName));
                    cues.Add(new(TwoPlayerCueKind.Decide));
                    Enter(Phase.ShutterIn);
                    break;
                }
                if (input.Cancel) { cues.Add(new(TwoPlayerCueKind.Return)); cues.Add(new(TwoPlayerCueKind.Exit)); }
                break;
            case Phase.ShutterIn:
            {
                int from = layout[Layout.Shutter].Y, to = layout[Layout.SelectShutter].Y;
                ShutterY = ((0x10000 - cosine[(ticks & 0x3F) * 8]) * (from - to) >> 17) - from;
                if (++ticks > 31) Enter(Phase.Select);
                break;
            }
            case Phase.Select:
                if (input.Left) { Warp = IconWarp(Layout.HostOn); cues.Add(new(TwoPlayerCueKind.Cursor)); }
                else if (input.Right) { Warp = IconWarp(Layout.GuestOn); cues.Add(new(TwoPlayerCueKind.Cursor)); }
                Choice = -1;
                for (int icon = 0; icon < 2; icon++)
                {
                    var entry = layout[Layout.HostOn + icon];
                    if (!Inside(input, entry.X + layout[Layout.Shutter].X, entry.Y + ShutterY, iconSize)) continue;
                    Choice = icon == 0 ? 1 : 0;
                    if (input.Click || input.Confirm)
                    {
                        cues.Add(new(TwoPlayerCueKind.Decide));
                        direction = 0;
                        Enter(Phase.Slide);
                        return cues;
                    }
                }
                if (input.Cancel) { cues.Add(new(TwoPlayerCueKind.Return)); cues.Add(new(TwoPlayerCueKind.Exit)); }
                break;
            case Phase.Slide:
            {
                int up = layout[Layout.SelectShutter].Y, down = layout[Layout.OpenShutter].Y;
                int from = direction < 0 ? down : up, to = direction < 0 ? up : down;
                ShutterY = ((0x10000 - cosine[ticks * 8 & 0x1FF]) * (from - to) >> 17) - from;
                if (++ticks > 31)
                {
                    var next = direction < 0 ? Phase.Select : Phase.Connect;
                    direction = 0;
                    Enter(next);
                    if (next == Phase.Connect) cues.Add(new(IsHost ? TwoPlayerCueKind.Host : TwoPlayerCueKind.Browse));
                }
                break;
            }
            case Phase.Connect:
                if (input.Cancel) { cues.Add(new(TwoPlayerCueKind.Disconnect)); cues.Add(new(TwoPlayerCueKind.Return)); SlideBack(); }
                break;
            case Phase.Browse:
            {
                if (input.Cancel)
                {
                    cues.Add(new(TwoPlayerCueKind.Disconnect));
                    cues.Add(new(TwoPlayerCueKind.Return));
                    SlideBack();
                    break;
                }
                if (input.Down && ListHover + 1 < games.Count) { Warp = RowWarp(ListHover + 1); cues.Add(new(TwoPlayerCueKind.Cursor)); }
                else if (input.Up && ListHover - 1 >= 0) { Warp = RowWarp(ListHover - 1); cues.Add(new(TwoPlayerCueKind.Cursor)); }
                ListHover = RowAt(input);
                if (ListHover >= 0 && (input.Click || input.Confirm))
                {
                    cues.Add(new(TwoPlayerCueKind.Join, ListHover));
                    cues.Add(new(TwoPlayerCueKind.Decide));
                    Enter(Phase.Connected);
                }
                break;
            }
            case Phase.Connected:
                if (input.Cancel) { cues.Add(new(TwoPlayerCueKind.Disconnect)); cues.Add(new(TwoPlayerCueKind.Return)); SlideBack(); }
                break;
        }
        return cues;
    }

    /// <summary>00421630 in order: background, shutter, name, lever frame, lit icon, list or message, then the title
    /// of the state (input_name in state 1, sel_conect in state 3).</summary>
    public IReadOnlyList<TwoPlayerDraw> Draws()
    {
        var draws = new List<TwoPlayerDraw>
        {
            new(TwoPlayerDrawKind.Surface, layout[Layout.Background].Name, 0, 0),
            new(TwoPlayerDrawKind.Surface, layout[Layout.Shutter].Name, layout[Layout.Shutter].X, ShutterY),
            new(TwoPlayerDrawKind.NameText, "", layout[Layout.InputPosition].X, layout[Layout.InputPosition].Y, Text: PlayerName),
        };
        int frame = State switch
        {
            Phase.Name => 4,
            Phase.ShutterIn => 3 - Math.Min(ticks / 2, 3),
            _ => 0,
        };
        var lever = layout[Layout.Switch];
        draws.Add(new(TwoPlayerDrawKind.Keyed, lever.Name, lever.X, lever.Y + LeverRows[frame], LeverRows[frame],
            LeverRows[frame + 1] - LeverRows[frame]));
        int shutterX = layout[Layout.Shutter].X;
        if (Choice >= 0)
        {
            var icon = layout[Choice == 0 ? Layout.GuestOn : Layout.HostOn];
            draws.Add(new(TwoPlayerDrawKind.Surface, icon.Name, icon.X + shutterX, icon.Y + ShutterY));
        }
        if (State > Phase.Slide)
        {
            if (Choice == 0)
            {
                var cursor = layout[Layout.Cursor];
                for (int row = 0; row < games.Count; row++)
                {
                    int y = cursor.Y + ShutterY + row * cursorSize.Height;
                    if (row == ListHover && State == Phase.Browse)
                        draws.Add(new(TwoPlayerDrawKind.Cursor, cursor.Name, cursor.X + shutterX, y));
                    draws.Add(new(TwoPlayerDrawKind.ListText, "", cursor.X + shutterX + cursorSize.Width / 2,
                        y + cursorSize.Height / 2, Text: games[row]));
                }
                if (games.Count == 0)
                    draws.Add(new(TwoPlayerDrawKind.Keyed, layout[Layout.NoUser].Name, layout[Layout.NoUser].X, layout[Layout.NoUser].Y));
            }
            else if (State == Phase.Connected)
                draws.Add(new(TwoPlayerDrawKind.Keyed, layout[Layout.WaitConnect].Name, layout[Layout.WaitConnect].X,
                    layout[Layout.WaitConnect].Y));
        }
        int title = State switch { Phase.Name => Layout.InputName, Phase.Select => Layout.SelectConnection, _ => -1 };
        if (title >= 0) draws.Add(new(TwoPlayerDrawKind.Surface, layout[title].Name, layout[title].X, layout[title].Y));
        return draws;
    }

    /// <summary>The clip of the name text (entry 5 is the input range, width × height).</summary>
    public (int X, int Y, int Width, int Height) NameBox =>
        (layout[Layout.InputPosition].X, layout[Layout.InputPosition].Y, layout[Layout.InputRange].X, layout[Layout.InputRange].Y);

    private void Enter(Phase phase)
    {
        State = phase;
        ticks = 0;
        if (phase == Phase.Browse) ListHover = -1;
        if (phase == Phase.Select) Warp = IconWarp(Layout.HostOn);
    }

    private void SlideBack()
    {
        direction = -1;
        games = [];
        ListHover = -1;
        State = Phase.Slide;
        ticks = 0;
    }

    private int RowAt(TwoPlayerInput input)
    {
        var cursor = layout[Layout.Cursor];
        int x = cursor.X + layout[Layout.Shutter].X;
        if (input.MouseX < x || input.MouseX >= x + cursorSize.Width) return -1;
        for (int row = 0; row < games.Count; row++)
        {
            int y = cursor.Y + ShutterY + row * cursorSize.Height;
            if (input.MouseY >= y && input.MouseY < y + cursorSize.Height) return row;
        }
        return -1;
    }

    private static bool Inside(TwoPlayerInput input, int x, int y, (int Width, int Height) size) =>
        input.MouseX >= x && input.MouseX < x + size.Width && input.MouseY >= y && input.MouseY < y + size.Height;

    // 00420590 case 0: the end of the input range.
    private (int, int) InputWarp() =>
        (layout[Layout.InputPosition].X + layout[Layout.InputRange].X, layout[Layout.InputPosition].Y + layout[Layout.InputRange].Y);

    // 00420590 case 1: the centre of the lever.
    private (int, int) SwitchWarp() =>
        (layout[Layout.Switch].X + switchSize.Width / 2, layout[Layout.Switch].Y + switchSize.Height / 2);

    // 00420590 cases 2/3: the centre of an icon.
    private (int, int) IconWarp(int entry) =>
        (layout[entry].X + layout[Layout.Shutter].X + iconSize.Width / 2, layout[entry].Y + ShutterY + iconSize.Height / 2);

    // 00420590 default: the centre of a list row.
    private (int, int) RowWarp(int row) =>
        (layout[Layout.Cursor].X + layout[Layout.Shutter].X + cursorSize.Width / 2,
            layout[Layout.Cursor].Y + ShutterY + row * cursorSize.Height + cursorSize.Height / 2);
}

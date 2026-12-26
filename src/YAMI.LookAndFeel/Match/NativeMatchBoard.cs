namespace YAMI.LookAndFeel;

/// <summary>One sprite of the Match board, centred at X/Y relative to the board's own top-left corner.</summary>
public readonly record struct MatchBoardMark(int Sprite, int X, int Y);

/// <summary>
/// U2: the board that comes down on chains after each duel of a Match (vtable <c>005DAFAC</c>, Update/Draw
/// <c>00444CD0</c>, <c>00444870</c>, marks <c>004446D0</c>), as a model without raylib. Results are the original's
/// values: 1 the player won, 2 lost, 3 drew.
/// </summary>
public sealed class NativeMatchBoard
{
    public const string Manifest = @"j\duel\match\match.txt";
    const string Folder = @"j\duel\match\";
    // The manifest's lines, in order.
    public const int Board = 0, PlayerWin = 1, OpponentWin = 2, PlayerLose = 3, OpponentLose = 4, Drawn = 5, ChainLeft = 9, ChainRight = 10;
    /// <summary>The stamp of a result: the three lines after the marks.</summary>
    public static int Stamp(int result) => 5 + result;
    public const int StageUpdates = 32, CenterX = 400, CenterY = 300;

    /// <summary>Columns of the three duels and rows of Joey and the player, from <c>match.txt</c>.</summary>
    public sealed class Layout
    {
        private readonly string[] names;
        private readonly int[] values;
        private Layout(string[] names, int[] values) => (this.names, this.values) = (names, values);

        public string Name(int sprite) => names[sprite];
        public IReadOnlyList<string> Names => names;

        public static Layout Parse(string text, char language = 'e')
        {
            var entries = NativeDialogManifest.Parse(text);
            if (entries.Count <= ChainRight) throw new InvalidDataException($"{Manifest}: {entries.Count} entries.");
            return new([.. entries.Select(entry => (Folder + entry.Name.Replace('?', language)).ToLowerInvariant())], [.. entries.Select(entry => entry.Value)]);
        }

        /// <summary>The marks of one finished duel, Joey's row first.</summary>
        public IEnumerable<MatchBoardMark> Marks(int duel, int result)
        {
            int x = values[PlayerWin] + values[PlayerLose] % 1000 * duel, y = values[OpponentWin] + values[PlayerLose] / 1000 * duel;
            int down = values[Drawn] % 1000, left = values[Drawn] / 1000;
            return result switch
            {
                1 => [new(OpponentLose, x, y), new(PlayerWin, x - left, y + down)],
                2 => [new(OpponentWin, x, y), new(PlayerLose, x - left, y + down)],
                _ => [new(Drawn, x - left / 2, y + down / 2)], // one mark over both rows
            };
        }

        /// <summary>A chain's top-left corner, relative to the board's.</summary>
        public (int X, int Y) Chain(int sprite) => (values[sprite] / 1000, -(values[sprite] % 1000));
    }

    public enum Stage { Drop, Marking, Stamping, Held, Leaving, Finished }

    private readonly int height, outcome;
    private readonly int[] cosine;
    private readonly Func<uint> random;
    private int counter;

    /// <param name="height">Of the board's image: it comes from that far above its place.</param>
    /// <param name="outcome">The Match's result, or 0 while it goes on.</param>
    /// <param name="random">The UI's random stream, for the shake.</param>
    public NativeMatchBoard(int height, int outcome, Func<uint> random, int[]? cosine = null)
    {
        (this.height, this.outcome, this.random) = (height, outcome, random);
        this.cosine = cosine ?? NativeCosineCapture.GenerateTable();
        Drop();
    }

    public Stage State { get; private set; }
    /// <summary>0..256: the board and its chains fade in while they come down.</summary>
    public int Level { get; private set; }
    public int OffsetX { get; private set; }
    public int OffsetY { get; private set; }
    /// <summary>The last duel's marks are drawn a quarter brighter.</summary>
    public bool Lit { get; private set; }
    /// <summary>Scale of the stamp in 1/256; 0 while there is none.</summary>
    public int StampScale { get; private set; }
    /// <summary>How far the stamp has risen from the centre.</summary>
    public int StampRise { get; private set; }

    /// <summary>One native Update.</summary>
    public void Update(bool click)
    {
        switch (State)
        {
            case Stage.Drop:
                if (++counter < StageUpdates) { Drop(); break; }
                Next(Stage.Marking);
                (Level, OffsetY, Lit) = (256, 0, true);
                break;
            case Stage.Marking:
                counter++;
                Lit = counter < StageUpdates && (counter & 4) == 0;
                if (counter < StageUpdates) break;
                if (outcome != 0) Next(Stage.Stamping);
                else if (click) Next(Stage.Finished);
                break;
            case Stage.Stamping:
                if (++counter < StageUpdates) { Stamping(counter * 8); break; }
                Stamping(256);
                Next(Stage.Held);
                break;
            case Stage.Held:
                // The original lifts the board only after a win; a loss leaves it there.
                if (click) Next(outcome == 1 ? Stage.Leaving : Stage.Finished);
                break;
            case Stage.Leaving:
                if (++counter < StageUpdates) Level = Wave(counter * 4);
                else Next(Stage.Finished);
                break;
        }
    }

    private void Next(Stage stage) => (State, counter) = (stage, 0);

    private int Wave(int index) => cosine[index & 511] >> 8;

    private void Drop()
    {
        Level = Wave(counter * 4 - 128);
        OffsetY = -((256 - Level) * height >> 8);
    }

    /// <summary>The stamp shrinks into place, the blow shakes the board, then the two part.</summary>
    private void Stamping(int at)
    {
        StampScale = at < 64 ? 0x180 - (cosine[(at * 2 - 128) & 511] >> 9) : 256;
        (OffsetX, OffsetY) = at is >= 64 and < 128 ? ((int)(random() % 17) - 8, (int)(random() % 17) - 8) : (0, 0);
        StampRise = Math.Max(0, at - 128);
        if (StampRise > 0) OffsetY = StampRise / 2;
    }
}

/// <summary>The three squares of a Match by each side's Life Points (<c>0047C906</c>, <c>duel\life\match.txt</c>).</summary>
public sealed class NativeMatchMarks
{
    public const string Manifest = @"j\duel\life\match.txt";
    const string Folder = @"j\duel\life\";
    private readonly string[] names;
    private readonly int[] rows;
    private NativeMatchMarks(string[] names, int[] rows) => (this.names, this.rows) = (names, rows);

    public int X { get; private init; }
    public int NearY { get; private init; }
    public int FarY { get; private init; }
    public IReadOnlyList<string> Names => names;

    public static NativeMatchMarks Parse(string text)
    {
        var entries = NativeDialogManifest.Parse(text);
        if (entries.Count < 9) throw new InvalidDataException($"{Manifest}: {entries.Count} entries.");
        int place = entries[0].Value, cuts = entries[1].Value;
        return new([.. entries.Select(entry => (Folder + entry.Name).ToLowerInvariant())], [0, cuts / 10000, cuts / 100 % 100, cuts % 100])
        { X = place / 1_000_000, FarY = place / 1000 % 1000, NearY = place % 1000 };
    }

    /// <summary>The rows of a strip that belong to a duel: every strip has the three squares.</summary>
    public (int Top, int Bottom) Rows(int duel) => (rows[duel], rows[duel + 1]);

    /// <summary>The strip for one duel's square.</summary>
    /// <param name="result">1 won, 2 lost, 3 drawn by the player; 0 for a duel without a result.</param>
    /// <param name="current">The duel being played: its square blinks.</param>
    /// <param name="updates">The scene's update counter.</param>
    public string Strip(bool near, int result, bool current, long updates) =>
        names[result != 0 ? result * 2 + (near ? 1 : 2) : current ? (int)(updates >> 4 & 1) + 1 : 0];
}

/// <summary>
/// The door of the CARD SWAP screen (<c>00476E80</c>): while the Decks do not have the number of cards they started with,
/// a door with an arrow covers the shaft on the right. The old one slides out in 10 updates, the new one in after 15.
/// </summary>
public sealed class NativeSwapDoor
{
    public const int Y = 295, Right = 800, TravelUpdates = 10, EntryDelay = 15, SettledUpdates = EntryDelay + TravelUpdates;
    private readonly int[] cosine;
    private int counter = SettledUpdates;

    public NativeSwapDoor(int[]? cosine = null) => this.cosine = cosine ?? NativeCosineCapture.GenerateTable();

    /// <summary>-1 the Side Deck lacks cards, 1 the Deck does, 0 neither: no door.</summary>
    public int Direction { get; private set; }
    /// <summary>The door on its way out.</summary>
    public int Leaving { get; private set; }

    public void Show(int direction)
    {
        if (direction == Direction) return;
        (Leaving, Direction, counter) = (Direction, direction, 0);
    }

    public void Advance(int updates) => counter = Math.Min(SettledUpdates, counter + Math.Max(0, updates));

    public int EnteringX(int width) => Right - Covered(counter - EntryDelay, width);
    public int LeavingX(int width) => Right - width + Covered(counter, width);

    private int Covered(int updates, int width) =>
        (int)((long)cosine[(Math.Clamp(updates * 128 / TravelUpdates, 0, 128) - 128) & 511] * width >> 16);
}

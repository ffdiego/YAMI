using YAMI.LookAndFeel.Enhanced.Sprites;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;

// GPU resources are owned here; originals stay in the archive and are never written out.
sealed class DatGraphics : IDisposable
{
    public const string DuelBoard = @"j\duel\field\fie_normal.bmp";
    public const string DuelBack = @"card\card_ura.bmp";
    public const string MiniCardBack = @"mini\card_ura.bmp";
    public const string AttackSword = @"j\duel\effect\atk_icon.bmp";
    public const string AttackSwordPartial = @"j\duel\effect\atk_icon2.bmp";
    public const string AttackImpact = @"j\duel\effect\atk_eff.yga";
    public const string SetAuraBlue = @"j\duel\effect\eff_set_b.bmp";
    public const string SetAuraYellow = @"j\duel\effect\eff_set_y.bmp";
    // Native manifest order, confirmed in SQLite v3.
    public static readonly string[] SetSprites = NativePlacementAssets.SetBank();
    public const string DuelDetailBackground = @"j\duel\detail\detail.bmp";
    public const string DuelDetailManifest = @"j\duel\detail\detail.txt";
    public const string DuelDetailLine = @"j\duel\detail\line.bmp";
    public const string DuelDetailScrollbar = @"j\duel\detail\scroll_bar.bmp";
    public static readonly string[] CursorActionSprites =
        Enum.GetValues<NativeCursorAction>()
            .Select(NativeDuelCursor.ActionSprite).ToArray();
    public const string ShuffleFrameEnglish = @"j\duel\effect\deck_shuf_waku_e.yga";
    public const string ShuffleManifest = @"j\duel\effect\shuffle.txt";
    public static readonly string[] ShuffleSprites = Enumerable.Range(1, 5)
        .Select(i => $@"j\duel\effect\deck_shuf{i}.bmp").ToArray();
    public const string DuelStartEnglish = @"j\duel\effect\duel_start_e.bmp";
    public const string DuelWinEnglish = @"j\duel\effect\duel_win_e.yga";
    public const string DuelLoseEnglish = @"j\duel\effect\duel_lose_e.yga";
    public const string DuelDrawEnglish = @"j\duel\effect\duel_draw_e.yga";
    public static readonly string[] DuelResultsEnglish = [DuelWinEnglish, DuelLoseEnglish, DuelDrawEnglish];
    // Native LP resources indexed in data.dat; the exact bar layer order and
    // font color remain provisional pending frame-paired visual comparison.
    public const string LifeBackgroundNear = @"j\duel\life\lp_jibu1.bmp";
    public const string LifeBackgroundFar = @"j\duel\life\lp_aite1.bmp";
    public const string LifeFillNear = @"j\duel\life\lp_jibu2.bmp";
    public const string LifeFillFar = @"j\duel\life\lp_aite2.bmp";
    // 0047C660: LP digits are lifepoint.txt entry 0, green-keyed, 10 glyphs.
    public const string LifeNumberFont = @"j\duel\life\lp_123.bmp";
    public const string LifePointManifest = @"j\duel\life\lifepoint.txt";
    // 0041A070 / 0041A3B0 select resource #8 from number.txt.
    public const string CardStatusNumberFont = NativeCardStatusDigits.FontResource;
    public static readonly string[] LifeFloatingFonts =
    [
        @"j\duel\font\damage00.bmp", @"j\duel\font\damage01.bmp"
    ];
    // 004194D0 selects these three original medium-number atlas bitmaps.
    // Manifest columns are 11 for normal (including slash), 10 for color variants.
    public static readonly string[] FieldAttributeFonts =
    [
        NativeFieldAttributeFonts.Normal,
        NativeFieldAttributeFonts.Increased,
        NativeFieldAttributeFonts.Decreased
    ];
    public const string LifeNumberManifest = @"j\duel\font\number.txt";
    public static readonly string[] LifeSprites =
    [
        LifeBackgroundNear, LifeBackgroundFar, LifeFillNear, LifeFillFar,
        LifeNumberFont
    ];
    public const string SpecialSummonManifest = @"j\duel\effect\sp_summon.txt";
    public static readonly string[] SpecialSummonAttackSprites =
        Enumerable.Range(1, NativeSpecialSummonFrame.SpiralFrameCount)
            .Select(frame => $@"j\duel\effect\sp_sum_a{frame}.yga").ToArray();
    public static readonly string[] SpecialSummonDefenseSprites =
        Enumerable.Range(1, NativeSpecialSummonFrame.SpiralFrameCount)
            .Select(frame => $@"j\duel\effect\sp_sum_d{frame}.yga").ToArray();
    private const string ExplosionManifest = @"j\duel\effect\explosion.txt";
    public static readonly string[] ExplosionSprites = Enumerable.Range(1, 7)
        .Select(index => $@"j\duel\effect\expl{index}.yga").ToArray();
    private static readonly string[] PhaseCodes = ["dr", "st", "m1", "ba", "m2", "en"];
    public static readonly string[] PhaseButtons = PhaseButtonImages('s');
    public static readonly string[] PhaseFlipToBlue = PhaseButtonImages('b');
    public static readonly string[] PhaseFlipToRed = PhaseButtonImages('r');
    public static readonly string[] PhaseBannersBlue = PhaseBannerImages('b');
    public static readonly string[] PhaseBannersRed = PhaseBannerImages('r');
    public static readonly string[] BattleBannersBlue = BattleBannerImages('b');
    public static readonly string[] BattleBannersRed = BattleBannerImages('r');

    private static string[] BattleBannerImages(char side) => Enumerable.Range(1, NativePhaseNotice.BattleFrameCount)
        .Select(frame => $@"j\duel\phase_name\e_ba_{side}{frame}.bmp").ToArray();

    private static string[] PhaseBannerImages(char side) => PhaseCodes
        .Select(phase => $@"j\duel\phase_name\e_{phase}_{side}.bmp").ToArray();

    private static bool IsPhaseBanner(string name) =>
        PhaseBannersBlue.Contains(name, StringComparer.OrdinalIgnoreCase) ||
        PhaseBannersRed.Contains(name, StringComparer.OrdinalIgnoreCase) ||
        BattleBannersBlue.Contains(name, StringComparer.OrdinalIgnoreCase) ||
        BattleBannersRed.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static string[] PhaseButtonImages(char variant) => PhaseCodes
        .Select(phase => $@"j\duel\phase\pha_{variant}_{phase}.bmp").ToArray();

    readonly DatResourceManager cache = new();
    public DatResourceManager Resources => cache;
    Archive? archive;
    /// <summary>The other games' <c>data.dat</c>, for the entries under their character's folder (<see cref="DuelCharacter.Prefix"/>).</summary>
    readonly List<(DuelCharacter Character, Archive Archive)> others = [];
    public void Add(DuelCharacter character, Archive other)
    {
        other.Overlay = archive?.Overlay;
        others.Add((character, other));
    }

    Archive Source(string name)
    {
        foreach (var (character, other) in others)
            if (character.Owns(name)) return other;
        return archive ?? throw new InvalidOperationException("No DAT open");
    }

    public MenuResources? Menu { get; private set; }
    public CardListResources CardList { get; private set; } = null!;
    public CardArtwork Artwork { get; private set; } = null!;
    public NativeLifePointLayout? LifePointLayout { get; private set; }
    public int?[] LifeFloatingGlyphColumns { get; } = new int?[2];
    public void LoadArtwork(List<Card> cards) => Artwork = CardArtwork.Load(archive!, cards);

    public static string[] ReadGeneralFusionBank(Archive archive)
    {
        var bank = NativeFusionResources.Parse(
            System.Text.Encoding.Latin1.GetString(archive.Read(NativeFusionResources.Manifest)),
            archive.Entries.Select(entry => entry.Name));
        NativeFusionResources.ValidateObservedBank(bank);
        return bank;
    }

    readonly Dictionary<string, NativeSelectionManifest?> selectionManifests =
        new(StringComparer.OrdinalIgnoreCase);

    public NativeSelectionManifest? SelectionManifest(int mode, int side, int perspective)
    {
        string path = NativeSelectionWindow.ManifestPath(mode,
            NativeSelectionManifest.SideVariant(side, perspective));
        if (selectionManifests.TryGetValue(path, out var cached)) return cached;
        try
        {
            var source = archive ?? throw new InvalidOperationException("No DAT open");
            var manifest = NativeSelectionManifest.Parse(
                System.Text.Encoding.Latin1.GetString(source.Read(path)),
                source.Entries.Select(entry => entry.Name));
            // Validate the actual two DAT images before replacing the legacy
            // UI. No guessed names, sizes, or dimensions enter the layout.
            foreach (var background in new[] { manifest.WithoutScroll, manifest.WithScroll })
            {
                var info = BitmapInfo.Read(source.Read(background.Resource));
                if (info.Width <= 0 || info.Height <= 0)
                    throw new InvalidDataException("Invalid selection background: " + background.Resource);
                // Check the actual decoded corner before creating a live
                // selection. Unsupported or changed banks keep the existing
                // legacy UI fallback instead of throwing during Draw.
                if (NativeSelectionBackgroundPixels.IsBackground(background.Resource))
                {
                    var image = ReadImage(background.Resource);
                    Raylib.UnloadImage(image);
                }
            }
            selectionManifests.Add(path, manifest);
            return manifest;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[selection] legacy fallback for " + path + ": " + ex.Message);
            selectionManifests.Add(path, null);
            return null;
        }
    }
    // Evict between frames, after the previous Raylib batch has been submitted.
    public void BeginFrame() => cache.BeginFrame();
    bool duelFixedQueued;

    /// <summary>Queues the duel UI and effect sprites. Loaded once, kept until the app closes.</summary>
    public void QueueDuelFixed()
    {
        if (duelFixedQueued) return;
        duelFixedQueued = true;
        string[] names = [DuelBoard, DuelBack, MiniCardBack, AttackSword, AttackSwordPartial, AttackImpact,
            SetAuraBlue, SetAuraYellow, DuelDetailBackground, DuelDetailLine, DuelDetailScrollbar,
            DuelStartEnglish, ShuffleFrameEnglish, NativePlacementAssets.Rainbow,
            NativeDuelCursor.DefaultPointer, NativeDuelCursor.AlternatePointer,
            .. SetSprites, .. CursorActionSprites, .. ShuffleSprites, .. DuelResultsEnglish,
            .. LifeSprites, .. LifeFloatingFonts, .. SpecialSummonAttackSprites, .. SpecialSummonDefenseSprites,
            .. ExplosionSprites, .. PhaseButtons, .. PhaseFlipToBlue, .. PhaseFlipToRed,
            .. PhaseBannersBlue, .. PhaseBannersRed, .. BattleBannersBlue, .. BattleBannersRed,
            .. ActivationSpriteNames.All];
        foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase))
            cache.Enqueue(DatResourceManager.Group.Fixed, () => _ = Texture(name));
        cache.Enqueue(DatResourceManager.Group.Fixed, () => _ = CornerKeyedBitmapTexture(NativePileCount.FontResource));
        foreach (string font in FieldAttributeFonts)
            cache.Enqueue(DatResourceManager.Group.Fixed, () =>
            {
                _ = FieldAttributeTexture(font, NativeFieldAttributeFrame.ActiveOpacity);
                _ = FieldAttributeTexture(font, NativeFieldAttributeFrame.InactiveOpacity);
            });
    }

    /// <summary>Releases the previous duel's cards and queues the artwork (miniature and, for the cards that <paramref name="needsLarge"/>
    /// picks, full size) of the given ones. Nothing loads here: <see cref="DatResourceManager.Pump"/> does it, over frames.</summary>
    public void BeginDuel(IEnumerable<Card> cards, Func<Card, bool> needsLarge)
    {
        cache.BeginDuel();
        QueueDuelFixed();
        foreach (string name in cards.SelectMany(card => new[] { needsLarge(card) ? Artwork.For(card) : null, Artwork.MiniFor(card) })
                     .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
            cache.Enqueue(DatResourceManager.Group.Duel, () => _ = Texture(name), "duel preload");
    }

    public void EndDuel() => cache.EndDuel();

    public Archive Open(string path, ResourceOverlay? overlay = null)
    {
        archive = new Archive(path) { Overlay = overlay };
        Menu = MenuResources.Load(archive);
        CardList = CardListResources.Load(archive);
        string fonts = System.Text.Encoding.Latin1.GetString(archive.Read(LifeNumberManifest));
        try
        {
            LifePointLayout = NativeLifePointLayout.Parse(NativeDialogManifest.Parse(
                System.Text.Encoding.Latin1.GetString(archive.Read(LifePointManifest))));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException or FormatException)
        {
            Console.Error.WriteLine("[life] lifepoint.txt unavailable: " + ex.Message);
            LifePointLayout = null;
        }
        for (int i = 0; i < LifeFloatingFonts.Length; i++)
            LifeFloatingGlyphColumns[i] = NativeLifeHud.TryFontColumns(
                fonts, System.IO.Path.GetFileName(LifeFloatingFonts[i].Replace('\\', '/')));
        return archive;
    }
    public Texture2D Texture(string name) => Texture(name, NativeFieldAttributeFrame.ActiveOpacity);

    /// <summary>A raw resource from the open DAT.</summary>
    public byte[] ReadBytes(string name) => Source(name).Read(name);

    /// <summary>A Latin-1 text resource (manifest) from the open DAT.</summary>
    public string ReadText(string name) => System.Text.Encoding.Latin1.GetString(ReadBytes(name));

    /// <summary>
    /// Cache-key suffix of an entry the Enhanced overlay replaces while the overlay is paused (F4 classic view):
    /// both variants stay cached under their own keys, so toggling never unloads a texture still in use.
    /// </summary>
    string Variant(string name) => archive?.Overlay is { Paused: true } overlay && (overlay.Replaces(name) || CardBack is not null && IsCardBack(name)) ? "#classic" : "";

    /// <summary>--enhanced: the back of a card in high definition, of any size, in place of the game's two.</summary>
    public PackFile? CardBack { get; set; }
    static bool IsCardBack(string name) => name.Equals(DuelBack, StringComparison.OrdinalIgnoreCase) || name.Equals(MiniCardBack, StringComparison.OrdinalIgnoreCase);

    /// <summary>The larger back there is, for either size.</summary>
    Image LargestCardBack()
    {
        if (CardBack is { } file && archive?.Overlay is not { Paused: true })
        {
            var image = Raylib.LoadImageFromMemory(file.Extension, file.Read());
            if (Raylib.IsImageValid(image) && image.Width >= 200) return image;
            Raylib.UnloadImage(image);
            Console.Error.WriteLine($"[enhanced] {file.Name} is not a picture of a card back; using the original.");
            CardBack = null;
        }
        return ReadImage(DuelBack);
    }

    /// <summary>--enhanced: the card images, front and back, have rounded corners (<see cref="CardCorners"/>), and the table's
    /// small digits are drawn from shapes (<see cref="DigitArt"/>).</summary>
    public bool RoundCards { get; set; }
    bool Rounds(string name) => RoundCards && (name.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase) || name.StartsWith(@"mini\", StringComparison.OrdinalIgnoreCase));

    NarrowLettering? lettering;
    bool FineDigits(string name) => RoundCards && DigitArt.Has(name) && archive?.Overlay?.FindHighResolution(name) is null && (lettering ??= new()).Available;

    /// <summary>A strip of digits drawn from shapes. It reports the native size, as <see cref="UploadHighResolution"/> does.</summary>
    unsafe Texture2D? UploadDigits(string name, int fieldIntensity)
    {
        var native = ReadImage(name);
        var (width, height) = (native.Width, native.Height);
        Raylib.UnloadImage(native);
        var canvas = DigitArt.Draw(name, width, height, 4, fieldIntensity == NativeFieldAttributeFrame.ActiveOpacity ? 1 : fieldIntensity / 256f, lettering!);
        Texture2D texture;
        fixed (byte* pixels = canvas.Rgba())
            texture = Raylib.LoadTextureFromImage(new Image { Data = pixels, Width = canvas.Width, Height = canvas.Height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 });
        if (texture.Id == 0) return null;
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        (texture.Width, texture.Height) = (width, height);
        return texture;
    }

    /// <summary>A card image in finer pixels, for its corners to be round and not a missing pixel. It reports the native
    /// size, as <see cref="UploadHighResolution"/> does. The small back is made from the large one.</summary>
    unsafe Texture2D UploadRounded(string name, Image native)
    {
        int width = native.Width, height = native.Height;
        var image = IsCardBack(name) ? LargestCardBack() : Raylib.ImageCopy(native);
        int scale = width > 100 ? Math.Max(2, image.Width / width) : 4;
        try
        {
            Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
            Raylib.ImageResize(ref image, width * scale, height * scale);
            CardCorners.Round(new Span<byte>(image.Data, image.Width * image.Height * 4), image.Width, image.Height);
            var texture = Raylib.LoadTextureFromImage(image);
            Raylib.GenTextureMipmaps(ref texture);
            Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
            (texture.Width, texture.Height) = (width, height);
            return texture;
        }
        finally { Raylib.UnloadImage(image); }
    }

    // Separate cache entry: the same bitmap can also be drawn opaque.
    public Texture2D CornerKeyedBitmapTexture(string name)
    {
        if(!name.EndsWith(".bmp",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Corner key applies only to BMP surfaces.",nameof(name));
        return Texture(name,NativeFieldAttributeFrame.ActiveOpacity,cornerKey:true);
    }

    /// <summary>A bitmap that is transparent where the other one, of the same size, is white (the crying bust, 0041774E).</summary>
    public Texture2D MaskedBitmapTexture(string name, string mask)
    {
        string cacheKey = $"{name}#mask{Variant(name)}";
        if (cache.TryGet(cacheKey, out var cached)) return cached;
        var image = ReadImage(name, cornerKey: false);
        var hole = ReadImage(mask, cornerKey: false);
        Texture2D texture;
        try
        {
            if (image.Width != hole.Width || image.Height != hole.Height) throw new InvalidDataException($"The mask {mask} does not fit {name}.");
            Raylib.ImageColorInvert(ref hole);
            Raylib.ImageAlphaMask(ref image, hole);
            texture = Raylib.LoadTextureFromImage(image);
        }
        finally { Raylib.UnloadImage(image); Raylib.UnloadImage(hole); }
        if (texture.Id == 0) throw new InvalidDataException($"Cannot upload texture {name}");
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        cache.Add(cacheKey, texture);
        return texture;
    }

    /// <summary>A light crossing a shape from right to left, to be added to what is behind (kaiba_pc.exe 0040E00E): the light's picture where the
    /// shape's is not black.</summary>
    /// <param name="along">0 to 256.</param>
    public unsafe Texture2D ShapedLight(string light, string shape, int along)
    {
        string cacheKey = $"{light}#light{along}";
        if (cache.TryGet(cacheKey, out var cached)) return cached;
        var shine = ReadImage(light);
        var form = ReadImage(shape);
        Texture2D texture;
        try
        {
            Raylib.ImageFormat(ref shine, PixelFormat.UncompressedR8G8B8A8);
            Raylib.ImageFormat(ref form, PixelFormat.UncompressedR8G8B8A8);
            var from = new ReadOnlySpan<byte>(shine.Data, shine.Width * shine.Height * 4);
            var to = new Span<byte>(form.Data, form.Width * form.Height * 4);
            int left = form.Width - (shine.Width + form.Width) * along / 256;
            for (int y = 0; y < form.Height; y++)
                for (int x = 0; x < form.Width; x++)
                {
                    int at = (y * form.Width + x) * 4, u = x - left;
                    int seen = Math.Max(to[at], Math.Max(to[at + 1], to[at + 2]));
                    bool lit = u >= 0 && u < shine.Width && y < shine.Height;
                    for (int c = 0; c < 3; c++) to[at + c] = lit ? (byte)(from[(y * shine.Width + u) * 4 + c] * seen / 255) : (byte)0;
                    to[at + 3] = 255;
                }
            texture = Raylib.LoadTextureFromImage(form);
        }
        finally { Raylib.UnloadImage(shine); Raylib.UnloadImage(form); }
        if (texture.Id == 0) throw new InvalidDataException($"Cannot upload texture {light}");
        cache.Add(cacheKey, texture);
        return texture;
    }

    /// <summary>A light over a shape, to be added to what is behind (joey_pc.exe 00489170): as large as the light's picture, which starts
    /// <paramref name="left"/> pixels into the shape; the shape's colour by the light's.</summary>
    public unsafe Texture2D LightOver(string light, string shape, int left)
    {
        string cacheKey = $"{shape}#light{left}";
        if (cache.TryGet(cacheKey, out var cached)) return cached;
        var shine = ReadImage(light);
        var form = ReadImage(shape);
        Texture2D texture;
        try
        {
            Raylib.ImageFormat(ref shine, PixelFormat.UncompressedR8G8B8A8);
            Raylib.ImageFormat(ref form, PixelFormat.UncompressedR8G8B8A8);
            var lit = new Span<byte>(shine.Data, shine.Width * shine.Height * 4);
            var shaped = new ReadOnlySpan<byte>(form.Data, form.Width * form.Height * 4);
            for (int y = 0; y < shine.Height; y++)
                for (int x = 0; x < shine.Width; x++)
                {
                    int at = (y * shine.Width + x) * 4, u = x + left;
                    bool inside = u >= 0 && u < form.Width && y < form.Height;
                    for (int c = 0; c < 3; c++) lit[at + c] = inside ? (byte)(lit[at + c] * shaped[(y * form.Width + u) * 4 + c] / 255) : (byte)0;
                    lit[at + 3] = 255;
                }
            texture = Raylib.LoadTextureFromImage(shine);
        }
        finally { Raylib.UnloadImage(shine); Raylib.UnloadImage(form); }
        if (texture.Id == 0) throw new InvalidDataException($"Cannot upload texture {light}");
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        cache.Add(cacheKey, texture);
        return texture;
    }

    /// <summary>A corner-keyed bitmap whose surface was darkened in place by 004F64E0 (per-pixel 0062EE04 table at
    /// level intensity / 16, RGB565): e.g. the losing hand of the rock-paper-scissors scene (V50).</summary>
    public unsafe Texture2D DimmedCornerKeyedBitmapTexture(string name, int intensity)
    {
        string cacheKey = $"{name}#corner-key#dim{intensity}{Variant(name)}";
        if (cache.TryGet(cacheKey, out var cached)) return cached;
        var image = ReadImage(name, cornerKey: true);
        Texture2D texture;
        try
        {
            ScaleIntensity(image, intensity);
            texture = Raylib.LoadTextureFromImage(image);
        }
        finally { Raylib.UnloadImage(image); }
        if (texture.Id == 0) throw new InvalidDataException($"Cannot upload texture {name}");
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        cache.Add(cacheKey, texture);
        return texture;
    }

    /// <summary>004F64E0: every opaque pixel of an RGBA8 image through the 0062EE04 table at level intensity / 16
    /// (RGB565 surfaces).</summary>
    public static unsafe void ScaleIntensity(Image image, int intensity)
    {
        var pixels = new Span<byte>(image.Data, checked(image.Width * image.Height * 4));
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] == 0) continue;
            ushort scaled = NativeIntensityPixel.ScalePacked(
                NativeFieldAttributePixels.Pack(pixels[i], pixels[i + 1], pixels[i + 2]),
                NativeSurfaceFormat.Rgb565, intensity >> 4);
            int r = scaled >> 11, g = (scaled >> 5) & 63, b = scaled & 31;
            pixels[i] = (byte)((r << 3) | (r >> 2));
            pixels[i + 1] = (byte)((g << 2) | (g >> 4));
            pixels[i + 2] = (byte)((b << 3) | (b >> 2));
        }
    }

    readonly Dictionary<string, (int Width, bool[] Opaque)> keyedMasks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Opaque pixels of a corner-keyed bitmap, for hit tests on the drawn shape (e.g. 00440D70).</summary>
    public unsafe (int Width, bool[] Opaque) CornerKeyedMask(string name)
    {
        string maskKey = name + Variant(name);
        if (keyedMasks.TryGetValue(maskKey, out var mask)) return mask;
        var image = ReadImage(name, cornerKey: true);
        try
        {
            var pixels = new ReadOnlySpan<byte>(image.Data, checked(image.Width * image.Height * 4));
            var opaque = new bool[image.Width * image.Height];
            for (int i = 0; i < opaque.Length; i++) opaque[i] = pixels[i * 4 + 3] != 0;
            mask = (image.Width, opaque);
        }
        finally { Raylib.UnloadImage(image); }
        keyedMasks[maskKey] = mask;
        return mask;
    }

    public Texture2D FieldAttributeTexture(string name, int intensity)
    {
        if (!FieldAttributeFonts.Contains(name, StringComparer.OrdinalIgnoreCase) ||
            intensity is not (NativeFieldAttributeFrame.ActiveOpacity or NativeFieldAttributeFrame.InactiveOpacity))
            throw new ArgumentException("Unsupported field attribute texture variant.");
        return Texture(name, intensity);
    }

    /// <summary>The pixels of a .yga sprite with their own alpha, for a drawing put together on the CPU.</summary>
    public NativeYgaSprite ReadSprite(string name) => NativeYgaSprite.Decode(
        ReadBytes(name),
        static (data, size) => Archive.Decode(data, size), YgaTransparencyMode.SourceAlpha);

    private Texture2D Texture(string name, int fieldIntensity, bool cornerKey = false)
    {
        string cacheKey = cornerKey ? name + "#corner-key" :
            fieldIntensity == NativeFieldAttributeFrame.ActiveOpacity ? name : name + "#field-160";
        cacheKey += Variant(name) + (Rounds(name) ? "#round" : FineDigits(name) ? "#fine" : "");
        if (cache.TryGet(cacheKey, out var cached)) return cached;
        if (FineDigits(name) && UploadDigits(name, fieldIntensity) is Texture2D digits)
        {
            cache.Add(cacheKey, digits);
            return digits;
        }
        Texture2D texture;
        if (name.EndsWith(".yga", StringComparison.OrdinalIgnoreCase))
        {
            var sprite = NativeYgaSprite.Decode(
                ReadBytes(name),
                static (data, size) => Archive.Decode(data, size),
                // The frame's inside is black at alpha 102 (nibble 6): a dark see-through panel, not a hole.
                name.Equals(ShuffleFrameEnglish, StringComparison.OrdinalIgnoreCase) ? YgaTransparencyMode.NativeSurface : YgaTransparencyMode.SourceAlpha);
            texture = UploadYga(sprite);
        }
        else
        {
            var image = ReadImage(name, fieldIntensity, cornerKey);
            try
            {
                if (archive!.Overlay?.FindHighResolution(name) is { } hd &&
                    UploadHighResolution(name, image, hd, fieldIntensity) is Texture2D upscaled)
                {
                    cache.Add(cacheKey, upscaled);
                    return upscaled;
                }
                if (Rounds(name))
                {
                    var rounded = UploadRounded(name, image);
                    if (rounded.Id == 0) throw new InvalidDataException($"Cannot upload texture {name}");
                    cache.Add(cacheKey, rounded);
                    return rounded;
                }
                texture = Raylib.LoadTextureFromImage(image);
            }
            finally { Raylib.UnloadImage(image); }
        }
        if (texture.Id == 0) throw new InvalidDataException($"Cannot upload texture {name}");
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        cache.Add(cacheKey, texture);
        return texture;
    }

    readonly HashSet<string> rejectedHighResolution = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// --enhanced: an upscaled PNG drawn in place of the prepared native image. Its alpha is the native mask
    /// (unless the PNG brings its own), field-atlas intensity is reapplied, and mipmaps are built. The texture
    /// then reports the native dimensions, so every draw keeps its native rectangles: raylib normalizes the
    /// source rectangle by Texture2D.Width/Height, and the GPU samples the denser image.
    /// </summary>
    unsafe Texture2D? UploadHighResolution(string name, Image native, PackFile file, int fieldIntensity)
    {
        var hd = Raylib.LoadImageFromMemory(file.Extension, file.Read());
        try
        {
            int? factor = Raylib.IsImageValid(hd)
                ? HighResolutionSprite.Factor(native.Width, native.Height, hd.Width, hd.Height) : null;
            if (factor is not int k)
            {
                if (rejectedHighResolution.Add(name))
                    Console.Error.WriteLine($"[enhanced] {file.Name}: {hd.Width}x{hd.Height} is not a uniform 2x+ " +
                        $"multiple of {native.Width}x{native.Height}; using the original.");
                return null;
            }
            Raylib.ImageFormat(ref hd, PixelFormat.UncompressedR8G8B8A8);
            if (hd.Width != native.Width * k || hd.Height != native.Height * k)
                Raylib.ImageResize(ref hd, native.Width * k, native.Height * k);
            var pixels = new Span<byte>(hd.Data, hd.Width * hd.Height * 4);
            if (!HighResolutionSprite.HasTransparency(pixels))
            {
                var copy = Raylib.ImageCopy(native);
                try
                {
                    Raylib.ImageFormat(ref copy, PixelFormat.UncompressedR8G8B8A8);
                    var mask = new ReadOnlySpan<byte>(copy.Data, copy.Width * copy.Height * 4);
                    if (HighResolutionSprite.HasTransparency(mask))
                        HighResolutionSprite.ApplyNativeAlpha(mask, copy.Width, copy.Height, pixels, hd.Width, hd.Height);
                }
                finally { Raylib.UnloadImage(copy); }
            }
            if (FieldAttributeFonts.Contains(name, StringComparer.OrdinalIgnoreCase) &&
                fieldIntensity == NativeFieldAttributeFrame.InactiveOpacity)
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    ushort scaled = NativeIntensityPixel.ScalePacked(
                        NativeFieldAttributePixels.Pack(pixels[i], pixels[i + 1], pixels[i + 2]),
                        NativeSurfaceFormat.Rgb565, fieldIntensity >> 4);
                    int r = scaled >> 11, g = (scaled >> 5) & 63, b = scaled & 31;
                    pixels[i] = (byte)((r << 3) | (r >> 2));
                    pixels[i + 1] = (byte)((g << 2) | (g >> 4));
                    pixels[i + 2] = (byte)((b << 3) | (b >> 2));
                }
            if (Rounds(name)) CardCorners.Round(pixels, hd.Width, hd.Height);
            var texture = Raylib.LoadTextureFromImage(hd);
            if (texture.Id == 0) return null;
            Raylib.GenTextureMipmaps(ref texture);
            Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
            Raylib.SetTextureWrap(texture, TextureWrap.Clamp); // smoothed, an edge would take a little of the opposite one
            upscaledBy[texture.Id] = k;
            texture.Width = native.Width;
            texture.Height = native.Height;
            return texture;
        }
        finally { Raylib.UnloadImage(hd); }
    }

    // By how much each upscaled sheet is larger than it says.
    readonly Dictionary<uint, int> upscaledBy = [];

    /// <summary>One frame of a sheet, for a frame that must meet what lies around it: the whole sheet and the frame's place in it, or, from an
    /// upscaled sheet, the frame alone. Smoothed, a frame read from its sheet takes a little of the frames beside it at the edges.</summary>
    public (Texture2D Texture, Rectangle Source) Frame(string name, int x, int y, int width, int height)
    {
        var sheet = Texture(name);
        if (!upscaledBy.TryGetValue(sheet.Id, out int k)) return (sheet, new(x, y, width, height));
        string key = $"{name}#frame-{x}-{y}{Variant(name)}";
        if (!cache.TryGet(key, out var frame))
        {
            var pixels = Raylib.LoadImageFromTexture(sheet with { Width = sheet.Width * k, Height = sheet.Height * k, Mipmaps = 1 });
            try
            {
                Raylib.ImageCrop(ref pixels, new(x * k, y * k, width * k, height * k));
                frame = Raylib.LoadTextureFromImage(pixels);
            }
            finally { Raylib.UnloadImage(pixels); }
            Raylib.GenTextureMipmaps(ref frame);
            Raylib.SetTextureFilter(frame, TextureFilter.Trilinear);
            Raylib.SetTextureWrap(frame, TextureWrap.Clamp);
            (frame.Width, frame.Height) = (width, height);
            cache.Add(key, frame);
        }
        return (frame, new(0, 0, width, height));
    }

    /// <summary>
    /// The prepared native image of a BMP sprite (the game's own key and RGB565 rules), with transparent
    /// pixels bled from their nearest opaque colour and made opaque: the input of tools/upscale.
    /// </summary>
    public unsafe void ExportUpscaleInput(string name, string path)
    {
        var image = ReadImage(name);
        try
        {
            // A green corner is a key the general reading does not take away: some draws key those by the corner (CornerKeyedBitmapTexture).
            var corner = Raylib.GetImageColor(image, 0, 0);
            if (corner is { R: < 8, G: > 247, B: < 8, A: 255 })
            {
                Raylib.UnloadImage(image);
                image = ReadImage(name, cornerKey: true);
            }
            Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
            HighResolutionSprite.Bleed(new Span<byte>(image.Data, image.Width * image.Height * 4), image.Width, image.Height);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!Raylib.ExportImage(image, path)) throw new IOException("Cannot write " + path);
        }
        finally { Raylib.UnloadImage(image); }
    }
    // Derived assets are owned and disposed with the usual texture cache.
    public unsafe Texture2D AffectTexture(string background,string mask)
    {
        string key=mask+"#affect-atlas"+Variant(background)+Variant(mask);
        if(cache.TryGet(key,out var cached))return cached;
        byte[] Pixels(string path,int width,int height)
        {
            var image=ReadImage(path);
            try
            {
                if(image.Width!=width || image.Height!=height)
                    throw new InvalidDataException("Unexpected Affect bitmap: "+path);
                Raylib.ImageFormat(ref image,PixelFormat.UncompressedR8G8B8A8);
                if(image.Data==null || image.Format!=PixelFormat.UncompressedR8G8B8A8)
                    throw new InvalidDataException("Cannot decode Affect pixels: "+path);
                return new ReadOnlySpan<byte>(image.Data,checked(width*height*4)).ToArray();
            }
            finally { Raylib.UnloadImage(image); }
        }
        var rgba=NativeAffectPixels.BuildAtlas(
            Pixels(background,NativeAffectPixels.LoopWidth,NativeAffectPixels.LoopHeight),
            Pixels(mask,NativeAffectPixels.Width,NativeAffectPixels.Height));
        fixed(byte* pixels=rgba)
        {
            var image=new Image { Data=pixels,Width=NativeAffectPixels.Width,
                Height=NativeAffectPixels.Height*NativeAffectPixels.Phases,Mipmaps=1,
                Format=PixelFormat.UncompressedR8G8B8A8 };
            var texture=Raylib.LoadTextureFromImage(image);
            if(texture.Id==0)throw new InvalidDataException("Cannot upload Affect atlas.");
            Raylib.SetTextureFilter(texture,TextureFilter.Point);
            cache.Add(key,texture);
            return texture;
        }
    }

    private static unsafe Texture2D UploadYga(NativeYgaSprite sprite)
    {
        fixed (byte* pixels = sprite.Rgba)
        {
            var image = new Image
            {
                Data = pixels, Width = sprite.Width, Height = sprite.Height,
                Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8
            };
            return Raylib.LoadTextureFromImage(image);
        }
    }

    public unsafe Image ReadImage(string name, int fieldIntensity = NativeFieldAttributeFrame.ActiveOpacity, bool cornerKey = false)
    {
        byte[] bytes = ReadBytes(name);
        BitmapInfo info;
        try { info = BitmapInfo.Read(bytes); }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"Invalid BMP {name}: {ex.Message}", ex);
        }
        var image = Raylib.LoadImageFromMemory(".bmp", bytes);
        if (image.Width != info.Width || image.Height != info.Height)
        {
            Raylib.UnloadImage(image);
            throw new InvalidDataException($"Cannot decode BMP {name}");
        }
        if (cornerKey)
        {
            try
            {
                Raylib.ImageFormat(ref image,PixelFormat.UncompressedR8G8B8A8);
                if(image.Data==null || image.Format!=PixelFormat.UncompressedR8G8B8A8)
                    throw new InvalidDataException("Cannot convert keyed bitmap to RGBA8: "+name);
                BitmapCornerColorKey.Prepare(new Span<byte>(image.Data,checked(image.Width*image.Height*4)));
            }
            catch
            {
                Raylib.UnloadImage(image);
                throw;
            }
            return image;
        }
        if (FieldAttributeFonts.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
                if (image.Data == null || image.Format != PixelFormat.UncompressedR8G8B8A8)
                    throw new InvalidDataException("Cannot convert field attribute atlas to RGBA8: " + name);
                NativeFieldAttributePixels.Prepare(
                    new Span<byte>(image.Data, checked(image.Width * image.Height * 4)), fieldIntensity);
            }
            catch
            {
                Raylib.UnloadImage(image);
                throw;
            }
            return image;
        }
        if (NativeSelectionBackgroundPixels.IsBackground(name))
        {
            try
            {
                Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
                if (image.Data == null || image.Format != PixelFormat.UncompressedR8G8B8A8)
                    throw new InvalidDataException("Cannot convert selection background to RGBA8: " + name);
                NativeSelectionBackgroundPixels.Prepare(name,
                    new Span<byte>(image.Data, checked(image.Width * image.Height * 4)));
            }
            catch
            {
                Raylib.UnloadImage(image);
                throw;
            }
            return image;
        }
        if (NativeCardSelectionFrame.IsFrame(name) ||
            name is CardListResources.Frame || name.StartsWith(@"j\deck_c\overwrite\", StringComparison.OrdinalIgnoreCase) ||
            name.Equals(AttackSword, StringComparison.OrdinalIgnoreCase) ||
            name.Equals(AttackSwordPartial, StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith(NativeDisabledChainResources.Prefix, StringComparison.OrdinalIgnoreCase) || // diagnostic green key for V23 BMPs
            NativeFusionResources.IsOrbitalBitmap(name) || // diagnostic green key for general fusion review
            NativeCoinResources.IsCoinFaceBitmap(name) || // diagnostic green key; native compositor pending
            IsPhaseBanner(name) || SetSprites.Contains(name, StringComparer.OrdinalIgnoreCase) ||
            name.Equals(LifeNumberFont, StringComparison.OrdinalIgnoreCase) ||
            LifeFloatingFonts.Contains(name, StringComparer.OrdinalIgnoreCase) ||
            name.Equals(DuelStartEnglish, StringComparison.OrdinalIgnoreCase) ||
            ShuffleSprites.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
            Raylib.ImageColorReplace(ref image, new Color(0, 255, 0, 255), Color.Blank);
        }
        return image;
    }
    public void Validate()
    {
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        var fusionBank = ReadGeneralFusionBank(archive!);
        for (int index = 0; index < fusionBank.Length; index++)
        {
            string name = fusionBank[index];
            if (name.EndsWith(".yga", StringComparison.OrdinalIgnoreCase))
            {
                var sprite = NativeYgaSprite.Decode(archive!.Read(name), static (data, size) => Archive.Decode(data, size));
                NativeFusionResources.ValidateObservedSize(index, sprite.Width, sprite.Height);
            }
            else
            {
                var image = ReadImage(name);
                try { NativeFusionResources.ValidateObservedSize(index, image.Width, image.Height); }
                finally { Raylib.UnloadImage(image); }
            }
        }
        Console.WriteLine($"Decoded {fusionBank.Length} general Fusion resources from the DAT.");
        var names = new[] { MenuResources.Background, MenuResources.Normal, MenuResources.Highlight,
            CardListResources.Frame, CardListResources.Left, CardListResources.Right, CardListResources.Digits,
            CardListResources.All, CardListResources.AllSelected, CardListResources.Joey, CardListResources.JoeySelected,
            @"j\list\list_bg.bmp", @"j\list\e_cardlistmoji2.bmp", @"j\list\e_back1.bmp", @"j\list\e_back2.bmp", @"j\duel\field\fie_normal.bmp" }
            .Concat(archive!.Entries.Where(e => e.Name.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase) && e.Name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)).Select(e => e.Name));
        names = names.Concat(PhaseBannersBlue).Concat(PhaseBannersRed).Concat(BattleBannersBlue).Concat(BattleBannersRed)
            .Concat(PhaseButtons).Concat(PhaseFlipToBlue).Concat(PhaseFlipToRed)
            .Concat(SetSprites).Append(NativePlacementAssets.Rainbow).Concat(LifeSprites).Concat(LifeFloatingFonts)
            .Concat(FieldAttributeFonts).Concat(ShuffleSprites)
            .Concat(archive.Entries.Where(e => NativeSelectionBackgroundPixels.IsBackground(e.Name)).Select(e => e.Name))
            .Append(DuelDetailBackground).Append(DuelDetailLine)
            .Append(DuelDetailScrollbar).Append(DuelStartEnglish)
            .Append(AttackSword).Append(AttackSwordPartial)
            .Append(DuelBack).Append(MiniCardBack)
            .Concat(archive.Entries.Where(e => e.Name.StartsWith(@"mini\", StringComparison.OrdinalIgnoreCase) &&
                e.Name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)).Select(e => e.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        int count = fusionBank.Length;
        foreach (string name in names)
        {
            var image = ReadImage(name);
            try
            {
                if (name.Equals(MiniCardBack, StringComparison.OrdinalIgnoreCase) &&
                    (image.Width != DuelCardLayout.MiniWidth || image.Height != DuelCardLayout.MiniHeight))
                    throw new InvalidDataException($"Unexpected native miniature back dimensions: {name}");
                if (PhaseButtons.Contains(name) && (image.Width != 80 || image.Height != 150))
                    throw new InvalidDataException($"Unexpected phase button atlas: {name}");
                if ((PhaseFlipToBlue.Contains(name) || PhaseFlipToRed.Contains(name)) &&
                    (image.Width != DuelSurfaceLayout.PhaseWidth * NativePhaseTurnFlip.FrameCount ||
                     image.Height != DuelSurfaceLayout.PhaseHeight))
                    throw new InvalidDataException($"Unexpected phase turn atlas: {name}");
                if (FieldAttributeFonts.Contains(name, StringComparer.OrdinalIgnoreCase) &&
                    Raylib.GetImageColor(image, 0, 0).A != 0)
                    throw new InvalidDataException("Field attribute color key is not transparent: " + name);
                if (NativeSelectionBackgroundPixels.IsBackground(name) &&
                    Raylib.GetImageColor(image, 0, 0).A != 0)
                    throw new InvalidDataException("Selection background key is not transparent: " + name);
                if (name == CardListResources.Frame && Raylib.GetImageColor(image, 20, 20).A != 0)
                    throw new InvalidDataException("Card selection frame color key is not transparent");
                if ((name is AttackSword or AttackSwordPartial || IsPhaseBanner(name)) && Raylib.GetImageColor(image, 0, 0).A != 0)
                    throw new InvalidDataException($"Duel sprite color key is not transparent: {name}");
            }
            finally { Raylib.UnloadImage(image); }
            count++;
        }
        // Also validate actual original activation sprites, with no GPU/window
        // required. The paths and 164px dimensions come from visual RE.
        foreach (string name in ActivationSpriteNames.All)
        {
            var sprite = NativeYgaSprite.Decode(archive.Read(name),
                static (data, size) => Archive.Decode(data, size));
            if (sprite.Width != 164 || sprite.Height != 164)
                throw new InvalidDataException($"Activation YGA dimensions differ: {name}");
            count++;
        }
        _ = NativeYgaSprite.Decode(archive.Read(AttackImpact), static (data, size) => Archive.Decode(data, size));
        count++;
        foreach (string name in CursorActionSprites.Append(NativeDuelCursor.DefaultPointer)
                     .Append(NativeDuelCursor.AlternatePointer))
        {
            var sprite = NativeYgaSprite.Decode(archive.Read(name),
                static (data, size) => Archive.Decode(data, size),
                YgaTransparencyMode.SourceAlpha);
            if (sprite.Width <= 0 || sprite.Height <= 0)
                throw new InvalidDataException($"Invalid cursor YGA: {name}");
            count++;
        }
        foreach (string name in SpecialSummonAttackSprites.Concat(SpecialSummonDefenseSprites)
                     .Concat(DuelResultsEnglish).Append(ShuffleFrameEnglish))
        {
            var spiral = NativeYgaSprite.Decode(archive.Read(name),
                static (data, size) => Archive.Decode(data, size));
            if (spiral.Width <= 0 || spiral.Height <= 0)
                throw new InvalidDataException($"Invalid effect YGA: {name}");
            count++;
        }
        var explosionEntries = System.Text.Encoding.ASCII.GetString(archive.Read(ExplosionManifest))
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!explosionEntries.Select(name => @"j\duel\effect\" + name)
            .SequenceEqual(ExplosionSprites, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected explosion manifest order");
        int[] explosionSizes = [164, 90, 114, 140, 160, 162, 196];
        for (int i = 0; i < ExplosionSprites.Length; i++)
        {
            var sprite = NativeYgaSprite.Decode(archive.Read(ExplosionSprites[i]),
                static (data, size) => Archive.Decode(data, size));
            if (sprite.Width != explosionSizes[i] || sprite.Height != explosionSizes[i])
                throw new InvalidDataException($"Unexpected explosion YGA dimensions: {ExplosionSprites[i]}");
            count++;
        }
        Console.WriteLine($"Decoded {count} BMP/YGA resources, including activation and explosion sprites; {Artwork.Count} card mappings.");
    }
    public void Dispose()
    {
        cache.Dispose();
        archive?.Dispose();
        foreach (var (_, other) in others) other.Dispose();
    }
}

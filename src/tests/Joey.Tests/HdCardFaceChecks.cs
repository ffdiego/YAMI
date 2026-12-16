using Joey.Cards;
using Joey.Core;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Joey.LookAndFeel.Enhanced.Sprites;
using Joey.Tools;

/// <summary>Enhanced look and feel: HD artwork mapping and the DAT-derived card face (no GPU needed).</summary>
static class HdCardFaceChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(HdArtCli.Normalize("Red-Eyes B. Dragon") == HdArtCli.Normalize("Red Eyes B Dragon") &&
              HdArtCli.Normalize("Harpie's Brother") == "harpiesbrother",
            "hd-art map normalizes punctuation, spacing and case of card names");
        check(HdArtworkStore.Passcode(255) == 37043180 && HdArtworkStore.Passcode(1903) is null,
            "Embedded HD artwork map pairs Dimensional Warrior with D.D. Warrior's passcode; unmatched stays unmapped");
        check(new HdArtworkStore(Path.Combine(Path.GetTempPath(), "joey-no-hd-art-" + Guid.NewGuid().ToString("N")))
                .ArtworkPath(new Card(0, 255, "Dimensional Warrior", "", 0)) is null,
            "A card without a cached HD image falls back to the DAT artwork");

        string root = Path.Combine(Path.GetTempPath(), "joey-overlay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data", "J", "duel"));
        try
        {
            string dat = Path.Combine(root, "fixture.dat");
            DatToolChecks.WriteDat(dat, [
                (@"j\duel\board.bmp", new byte[] { 1, 2, 3 }, 3u),
                (@"j\duel\board.txt", new byte[] { 4 }, 1u),
            ]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "BOARD.bmp"), [9, 9]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "board.txt"), [8]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "extra.bmp"), [7]);
            var overlay = new Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel
                { SpriteOverlayDirectory = Path.Combine(root, "data") }.CreateResourceOverlay();
            using var archive = new Archive(dat) { Overlay = overlay };
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "board.png"), [6]);
            check(overlay.HighResolutionPathFor(@"j\duel\board.bmp") is null,
                "The overlay indexes its directory once, at creation");
            overlay = new Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel
                { SpriteOverlayDirectory = Path.Combine(root, "data") }.CreateResourceOverlay();
            archive.Overlay = overlay;
            check(overlay.HighResolutionPathFor(@"j\duel\board.bmp")?.EndsWith("board.png") == true &&
                  overlay.HighResolutionPathFor(@"j\duel\board.txt") is null,
                "An upscaled PNG at a BMP sprite's path is found, never for other resources");
            check(archive.Read(@"j\duel\board.bmp").SequenceEqual(new byte[] { 9, 9 }) &&
                  archive.Read(@"j\duel\board.txt").SequenceEqual(new byte[] { 4 }) &&
                  overlay.Replaced(archive).SequenceEqual([@"j\duel\board.bmp"]),
                "Enhanced data/ overlay replaces a sprite of the same path (any case), not manifests or new paths");
            overlay.Paused = true;
            check(archive.Read(@"j\duel\board.bmp").SequenceEqual(new byte[] { 1, 2, 3 }),
                "A paused overlay reads the DAT's own bytes");
        }
        finally { Directory.Delete(root, true); }

        check(HighResolutionSprite.Factor(570, 600, 2280, 2400) == 4 && HighResolutionSprite.Factor(25, 33, 51, 66) == 2 &&
              HighResolutionSprite.Factor(570, 600, 2280, 2000) is null && HighResolutionSprite.Factor(570, 600, 570, 600) is null,
            "Upscaled sprite needs a uniform whole factor of 2 or more (±1 px)");
        // 3x1: opaque red, transparent, transparent blue key -> both transparent pixels take red.
        byte[] row = [255, 0, 0, 255, 0, 255, 0, 0, 0, 0, 255, 0];
        HighResolutionSprite.Bleed(row, 3, 1);
        check(row.SequenceEqual(new byte[] { 255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 255 }),
            "Upscale input bleeds the nearest opaque colour into transparent pixels and becomes opaque");
        // Native 2x1 (opaque, transparent) at 4x: alpha ramps from 255 to 0 across the edge.
        byte[] native = [9, 9, 9, 255, 9, 9, 9, 0];
        var hd = new byte[8 * 4 * 4];
        HighResolutionSprite.ApplyNativeAlpha(native, 2, 1, hd, 8, 4);
        check(hd[3] == 255 && hd[7 * 4 + 3] == 0 && hd[3 * 4 + 3] is > 0 and < 255,
            "Upscaled sprite alpha is the native mask, bilinearly resampled");

        // Warrior (class 15), Level 4, ATK 1200 / DEF 1000, EARTH (5).
        uint warrior = 5u << 29 | 4u << 25 | 15u << 20 | 120u << 9 | 100u;
        var face = CardFaceModel.From(new Card(0, 255, "Dimensional Warrior", "Text.\r\n", warrior));
        check(face.Frame == CardFrame.Effect && face.TypeLine == "[Warrior/Effect]" && face.Level == 4 &&
              face.Attribute == CardAttribute.Earth && face.Attack == 1200 && face.Defense == 1000 &&
              face.Description == "Text.",
            "Card face decodes an Effect Warrior from the DAT properties and the subtype catalog");
        // Equip Spell: class 22, subtype 3 (bits 17-19).
        var equip = CardFaceModel.From(new Card(0, 1, "Equip", "", 22u << 20 | 3u << 17));
        check(equip.Frame == CardFrame.Spell && !equip.IsMonster && equip.SpellSubtype == 3 && equip.TypeLine is null,
            "Card face keeps a Spell's subtype and prints no Type line");

        CardTemplateChecks(check);
    }

    static void CardTemplateChecks(Action<bool, string> check)
    {
        check(CardTemplateCli.Images.SequenceEqual(CardTemplate.Images) && CardTemplateCli.Fonts.SequenceEqual(CardTemplate.Fonts) &&
              CardTemplateCli.DefaultCache == CardTemplate.DefaultDirectory,
            "card-template fetch and the Enhanced renderer agree on the template files and cache");
        check(CardTemplate.FrameImage(CardFrame.Effect) == "card-effect.png" &&
              CardTemplate.AttributeImage(CardFaceModel.From(new Card(0, 1, "Equip", "", 22u << 20 | 3u << 17))) == "attribute-spell-en.png" &&
              CardTemplate.SubtypeIcon(5) == "icon-quick-play.png" && CardTemplate.SubtypeIcon(0) is null,
            "Template frame, Attribute and Spell/Trap icon follow the DAT-decoded face");
        check(!new CardTemplate(Path.Combine(Path.GetTempPath(), "joey-no-template-" + Guid.NewGuid().ToString("N"))).IsComplete,
            "Without a fetched template the faces keep the procedural frame");

        // sfnt with one 'head' table (zlib-compressed in the WOFF) and one stored 'hhea' table.
        byte[] head = new byte[54], hhea = new byte[36];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(18), 1000);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(4), 800);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(6), -200);
        var deflated = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(deflated, System.IO.Compression.CompressionLevel.Optimal, true))
            zlib.Write(head);
        byte[] headZ = deflated.ToArray();
        var woff = new MemoryStream();
        void U32(uint v) { var b = new byte[4]; System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b, v); woff.Write(b); }
        void U16(ushort v) { var b = new byte[2]; System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(b, v); woff.Write(b); }
        U32(0x774F4646); U32(0x4F54544F); U32(0); U16(2); U16(0);
        for (int i = 0; i < 7; i++) U32(0);
        int dataStart = 44 + 2 * 20, hheaAt = dataStart + ((headZ.Length + 3) & ~3);
        U32(0x68656164); U32((uint)dataStart); U32((uint)headZ.Length); U32((uint)head.Length); U32(0x11111111);
        U32(0x68686561); U32((uint)hheaAt); U32((uint)hhea.Length); U32((uint)hhea.Length); U32(0x22222222);
        woff.Write(headZ);
        woff.Write(new byte[hheaAt - dataStart - headZ.Length]);
        woff.Write(hhea);
        byte[] sfnt = CardTemplateCli.WoffToSfnt(woff.ToArray());
        var metrics = TemplateFont.Metrics(sfnt);
        check(sfnt.AsSpan(0, 4).SequenceEqual("OTTO"u8) && sfnt.Length == 12 + 2 * 16 + 56 + 36 &&
              metrics == (0.8f, -0.2f),
            "WOFF fonts unwrap to sfnt (inflated and stored tables, sorted directory) with their em metrics");
        bool rejected = false;
        try { CardTemplateCli.WoffToSfnt(new byte[44]); }
        catch (InvalidDataException) { rejected = true; }
        check(rejected, "A file that is not WOFF 1.0 is rejected");

        // A 4×4 square with a 2×2 hole (even-odd), rasterized at 1 px per unit.
        var polygons = SvgPathRaster.Polygons("M0,0 L4,0 L4,4 L0,4 Z M1,1 L3,1 L3,3 L1,3 Z");
        byte[] coverage = SvgPathRaster.Coverage(polygons, 4, 4, 1);
        check(coverage[0] == 255 && coverage[5] == 0 && coverage[10] == 0 && coverage[15] == 255 &&
              SvgPathRaster.Polygons("M0,0 C1,0 1,1 0,1 Z")[0].Count == 13,
            "ATK/DEF rule SVG: even-odd fill keeps holes, curves are flattened");

        string root = Path.Combine(Path.GetTempPath(), "joey-overlay-replaces-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "j"));
        try
        {
            File.WriteAllBytes(Path.Combine(root, "j", "a.png"), [1]);
            var overlay = new Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel { SpriteOverlayDirectory = root }.CreateResourceOverlay();
            overlay.Paused = true;
            check(overlay.Replaces(@"j\a.bmp") && !overlay.Replaces(@"j\b.bmp") && overlay.HighResolutionPathFor(@"j\a.bmp") is null,
                "F4 classic view: a paused overlay still reports which entries it replaces, but serves none");
        }
        finally { Directory.Delete(root, true); }
    }
}

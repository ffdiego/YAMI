using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Joey.Cards;
using Joey.Core;
using Joey.LookAndFeel.Enhanced.Sprites;
using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// High-definition card faces built in code: frame, name, Attribute, level stars, Type line,
/// description and ATK/DEF come from the DAT (<see cref="CardFaceModel"/>); only the square
/// artwork comes from <see cref="HdArtworkStore"/>. Each face is composed once into a mipmapped
/// texture of <see cref="Width"/>×<see cref="Height"/> (a 59×86 mm card at 8 px/mm).
///
/// Composition switches render targets, so it never happens inside the App's canvas pass:
/// <see cref="TryDraw"/> only draws ready faces and queues the others, and the App calls
/// <see cref="ComposePending"/> before it begins the frame. A card without HD artwork returns
/// false, and the App keeps drawing the original DAT image. Every drawing step is virtual.
/// The JPEG of a queued face (about 8 ms each) is decoded on background
/// threads, <see cref="DecodeAhead"/> at a time; only the upload and the composition run on the drawing thread.
/// </summary>
public class CardFaceRenderer : IDisposable
{
    public const int Width = 472, Height = 688;
    /// <summary>Pixels per millimetre of the printed card.</summary>
    protected const float Mm = Width / 59f;

    readonly HdArtworkStore store;
    readonly CardTemplate? template;
    TemplateAssets? templateAssets;
    bool templateReady;
    readonly Dictionary<ushort, Entry> faces = [];
    readonly Queue<Card> pending = new();
    readonly HashSet<ushort> queued = [], missing = [];
    readonly Dictionary<ushort, long> requested = [];
    readonly ConcurrentQueue<(Card Card, Image Artwork)> decoded = new();
    readonly HashSet<ushort> decoding = [];
    bool disposed;

    /// <summary>Artwork being decoded, or decoded and waiting to be composed.</summary>
    public const int DecodeAhead = 3;
    long frame;
    CardFaceFonts? fonts;

    sealed class Entry(RenderTexture2D target)
    {
        public RenderTexture2D Target = target;
        public long LastUsed;
    }

    /// <summary>The names and descriptions printed on the faces made from now on.</summary>
    public CardTexts Texts { get; set; } = CardTexts.None;

    public CardFaceRenderer(HdArtworkStore store, CardTemplate? template = null)
    {
        this.store = store;
        this.template = template;
    }

    /// <summary>The printed-card template's resources, or null when its cache is incomplete (procedural frame).</summary>
    protected TemplateAssets? Template => templateReady ? templateAssets : null;

    /// <summary>Has the template been read, or found missing? Called every frame from the start, it is ready long before the first card.</summary>
    bool PrepareTemplate(Func<bool> spent)
    {
        if (templateReady || template is null) return true;
        templateAssets ??= new(template, T * Scale);
        if (!templateAssets.Advance(spent, out bool failed)) return false;
        templateReady = true;
        if (failed)
        {
            templateAssets.Dispose();
            templateAssets = null;
            Console.Error.WriteLine("[enhanced] no complete card template in the packs " +
                "(Joey.Tools card-template fetch); keeping the procedural card frame.");
        }
        return true;
    }

    /// <summary>The card's face can be composed: there is artwork for it.</summary>
    public bool HasArtwork(Card card) => !missing.Contains(card.Id) && store.Artwork(card) is not null;

    /// <summary>Face pixels per template pixel (the template frames are 1394×2031).</summary>
    protected const float T = Width / (float)CardTemplate.FrameWidth;

    /// <summary>Most composed faces kept on the GPU (about 1.7 MB each with mipmaps).</summary>
    public int Capacity { get; init; } = 160;
    /// <summary>The faces are composed this many times larger than <see cref="Width"/>×<see cref="Height"/>.</summary>
    public int Scale { get; init; } = 1;
    /// <summary>Faces queued, being decoded or waiting to be composed.</summary>
    public int Pending => queued.Count;
    /// <summary>The face will come: the App may show that it is loading.</summary>
    public bool IsLoading(Card card) => queued.Contains(card.Id);
    public int Composed => faces.Count;
    protected CardFaceFonts Fonts => fonts ??= CardFaceFonts.Load();

    /// <summary>
    /// Draws the composed face like <c>DrawTexturePro</c> would draw a card texture. Returns false
    /// (and queues the composition) when the face is not ready or the card has no HD artwork.
    /// </summary>
    public virtual bool TryDraw(Card card, Rectangle destination, Vector2 origin, float rotation, Color tint)
    {
        if (faces.TryGetValue(card.Id, out var entry))
        {
            entry.LastUsed = frame;
            Raylib.DrawTexturePro(entry.Target.Texture, new Rectangle(0, 0, entry.Target.Texture.Width, -entry.Target.Texture.Height),
                destination, origin, rotation, tint);
            return true;
        }
        Request(card);
        return false;
    }

    /// <summary>The composed face as a texture, upside down as every render target; asks for it when it is not ready.</summary>
    public bool TryTexture(Card card, out Texture2D texture)
    {
        bool ready = faces.TryGetValue(card.Id, out var entry);
        if (ready) entry!.LastUsed = frame; else Request(card);
        texture = ready ? entry!.Target.Texture : default;
        return ready;
    }

    /// <summary>Queues a face without drawing it (the next page of a list).</summary>
    public void Request(Card card)
    {
        if (faces.ContainsKey(card.Id) || missing.Contains(card.Id)) return;
        requested[card.Id] = frame;
        if (queued.Add(card.Id)) pending.Enqueue(card);
    }

    /// <summary>Composes queued faces; call outside any BeginTextureMode/BeginDrawing pair.</summary>
    public void ComposePending(TimeSpan budget)
    {
        var clock = Stopwatch.StartNew();
        StartDecoding();
        int composed = 0;
        if (!PrepareTemplate(() => clock.Elapsed >= budget)) { frame++; return; }
        while ((composed == 0 || clock.Elapsed < budget) && decoded.TryDequeue(out var ready))
        {
            var (card, artwork) = ready;
            decoding.Remove(card.Id);
            queued.Remove(card.Id);
            requested.Remove(card.Id);
            var target = artwork.Width > 0 && !faces.ContainsKey(card.Id) ? Compose(card, artwork) : null;
            if (artwork.Width > 0) Raylib.UnloadImage(artwork);
            if (target is RenderTexture2D face) faces[card.Id] = new Entry(face) { LastUsed = frame };
            else if (!faces.ContainsKey(card.Id)) missing.Add(card.Id);
            composed++;
            StartDecoding();
        }
        frame++;
        Evict();
    }

    /// <summary>Keeps the decoders busy with the cards on screen first; what an earlier page asked for waits.</summary>
    void StartDecoding()
    {
        while (decoding.Count < DecodeAhead && pending.Count > 0)
        {
            Card? next = null;
            foreach (var card in pending)
                if (next is null || requested.GetValueOrDefault(card.Id) > requested.GetValueOrDefault(next.Id)) next = card;
            var keep = pending.Where(card => card.Id != next!.Id).ToArray();
            pending.Clear();
            foreach (var card in keep) pending.Enqueue(card);
            decoding.Add(next!.Id);
            var chosen = next;
            var file = store.Artwork(chosen);
            if (file is null) { decoded.Enqueue((chosen, default)); continue; }
            Task.Run(() =>
            {
                Image image = default;
                try { image = Raylib.LoadImageFromMemory(file.Extension, file.Read()); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException) { Console.Error.WriteLine("[enhanced] " + ex.Message); }
                finally
                {
                    if (Volatile.Read(ref disposed)) { if (image.Width > 0) Raylib.UnloadImage(image); }
                    else decoded.Enqueue((chosen, image));
                }
            });
        }
    }

    RenderTexture2D? Compose(Card card, Image artwork)
    {
        var art = Raylib.LoadTextureFromImage(artwork);
        if (!Raylib.IsTextureValid(art)) return null;
        Raylib.GenTextureMipmaps(ref art);
        Raylib.SetTextureFilter(art, TextureFilter.Trilinear);
        var assets = Template;
        if (assets is null) _ = Fonts;
        var target = Raylib.LoadRenderTexture(Width * Scale, Height * Scale);
        Raylib.BeginTextureMode(target);
        Raylib.ClearBackground(Color.Blank);
        // Blend colour normally but accumulate alpha, so translucent text keeps the face opaque.
        Rlgl.SetBlendFactorsSeparate(0x0302, 0x0303, 1, 0x0303, 0x8006, 0x8006);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        Rlgl.DisableBackfaceCulling();
        if (Scale != 1) Raylib.BeginMode2D(new Camera2D { Zoom = Scale });
        if (assets is not null) DrawTemplateFace(assets, CardFaceModel.From(card, Texts), art);
        else DrawFace(CardFaceModel.From(card, Texts), art);
        if (Scale != 1) Raylib.EndMode2D();
        Raylib.EndBlendMode();
        Rlgl.EnableBackfaceCulling();
        CutCorners();
        Raylib.EndTextureMode();
        Raylib.UnloadTexture(art);
        Raylib.GenTextureMipmaps(ref target.Texture);
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Trilinear);
        return target;
    }

    Texture2D? cornerTexture;

    /// <summary>Takes the four corners out of the face being composed: only its alpha, so the edge keeps its colour.</summary>
    unsafe void CutCorners()
    {
        int width = Width * Scale, height = Height * Scale, size = (int)MathF.Ceiling(CardCorners.Radius(width));
        if (cornerTexture is not Texture2D corner)
        {
            var image = Raylib.GenImageColor(size, size, Color.Blank);
            var pixels = new Span<byte>(image.Data, size * size * 4);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[(y * size + x) * 4 + 3] = (byte)MathF.Round(255 * (1 - CardCorners.Coverage(x, y, width, height)));
            cornerTexture = corner = Raylib.LoadTextureFromImage(image);
            Raylib.UnloadImage(image);
        }
        Rlgl.SetBlendFactorsSeparate(0, 1, 0, 0x0303, 0x8006, 0x8006); // colour stays; alpha × (1 - corner)
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        foreach (bool right in new[] { false, true })
            foreach (bool bottom in new[] { false, true })
                Raylib.DrawTextureRec(corner, new(0, 0, right ? -size : size, bottom ? -size : size),
                    new(right ? width - size : 0, bottom ? height - size : 0), Color.White);
        Raylib.EndBlendMode();
    }

    void Evict()
    {
        if (faces.Count <= Capacity) return;
        foreach (var (id, entry) in faces.Where(f => f.Value.LastUsed < frame - 1)
                     .OrderBy(f => f.Value.LastUsed).Take(faces.Count - Capacity).ToList())
        {
            Raylib.UnloadRenderTexture(entry.Target);
            faces.Remove(id);
        }
    }

    public void Dispose()
    {
        Volatile.Write(ref disposed, true);
        while (decoded.TryDequeue(out var ready)) if (ready.Artwork.Width > 0) Raylib.UnloadImage(ready.Artwork);
        foreach (var entry in faces.Values) Raylib.UnloadRenderTexture(entry.Target);
        faces.Clear();
        if (cornerTexture is Texture2D corner) Raylib.UnloadTexture(corner);
        cornerTexture = null;
        fonts?.Dispose();
        fonts = null;
        templateAssets?.Dispose();
        templateAssets = null;
        templateReady = false;
        GC.SuppressFinalize(this);
    }

    // ------------------------------------------------------------------ composition

    /// <summary>A rectangle in printed-card millimetres.</summary>
    protected static Rectangle R(float x, float y, float width, float height) =>
        new(x * Mm, y * Mm, width * Mm, height * Mm);

    protected static Vector2 P(float x, float y) => new(x * Mm, y * Mm);

    protected virtual void DrawFace(CardFaceModel card, Texture2D art)
    {
        DrawFrame(card);
        DrawNameBar(card);
        DrawAttribute(card);
        if (card.IsMonster) DrawLevel(card);
        else DrawSpellTrapLine(card);
        DrawArtwork(card, art);
        DrawTextBox(card);
    }

    protected virtual (Color Top, Color Bottom) FrameColors(CardFrame frame) => frame switch
    {
        CardFrame.Normal => (new(232, 196, 118, 255), new(188, 142, 66, 255)),
        CardFrame.Effect => (new(222, 130, 70, 255), new(170, 84, 38, 255)),
        CardFrame.Fusion => (new(166, 122, 194, 255), new(116, 78, 148, 255)),
        CardFrame.Ritual => (new(112, 152, 218, 255), new(68, 104, 172, 255)),
        CardFrame.Token => (new(196, 196, 196, 255), new(138, 138, 138, 255)),
        CardFrame.Spell => (new(42, 164, 134, 255), new(18, 112, 92, 255)),
        _ => (new(198, 84, 144, 255), new(146, 48, 104, 255)),
    };

    protected virtual Color AttributeColor(CardFaceModel card) => card.Frame switch
    {
        CardFrame.Spell => new(28, 150, 118, 255),
        CardFrame.Trap => new(186, 46, 118, 255),
        _ => card.Attribute switch
        {
            CardAttribute.Light => new(226, 190, 46, 255),
            CardAttribute.Dark => new(104, 36, 136, 255),
            CardAttribute.Water => new(36, 104, 196, 255),
            CardAttribute.Fire => new(206, 46, 36, 255),
            CardAttribute.Earth => new(118, 82, 48, 255),
            CardAttribute.Wind => new(46, 156, 64, 255),
            _ => new(90, 90, 90, 255),
        },
    };

    protected virtual void DrawFrame(CardFaceModel card)
    {
        var (top, bottom) = FrameColors(card.Frame);
        Raylib.DrawRectangle(0, 0, Width, Height, new Color(28, 22, 18, 255));
        var inner = R(1.2f, 1.2f, 56.6f, 83.6f);
        Raylib.DrawRectangleGradientV((int)inner.X, (int)inner.Y, (int)inner.Width, (int)inner.Height, top, bottom);
        // Fine diagonal grain, as on printed frames.
        var grain = new Color(255, 255, 255, 14);
        for (float d = -Height; d < Width; d += 0.9f * Mm)
            Raylib.DrawLineEx(new(inner.X + d, inner.Y), new(inner.X + d + inner.Height, inner.Y + inner.Height),
                0.12f * Mm, grain);
        Raylib.DrawRectangleLinesEx(inner, 0.25f * Mm, Shade(top, 1.25f));
    }

    protected virtual void DrawNameBar(CardFaceModel card)
    {
        var (top, _) = FrameColors(card.Frame);
        var bar = R(3.6f, 3.4f, 51.8f, 7.4f);
        Raylib.DrawRectangleRec(bar, Shade(top, 0.92f));
        Raylib.DrawRectangleLinesEx(bar, 0.3f * Mm, Shade(top, 0.55f));
        Raylib.DrawRectangleLinesEx(Inset(bar, 0.3f * Mm), 0.15f * Mm, Shade(top, 1.3f));
        bool light = card.Frame is CardFrame.Spell or CardFrame.Trap;
        var text = light ? new Color(250, 250, 250, 255) : new Color(16, 12, 10, 255);
        FitLine(Fonts.Title, card.Name, new Rectangle(bar.X + 1.2f * Mm, bar.Y, 42.2f * Mm, bar.Height),
            5.2f * Mm, text, light ? new Color(0, 0, 0, 150) : new Color(255, 255, 255, 70));
    }

    static readonly Dictionary<CardAttribute, (string Kanji, string Latin)> attributeMarks = new()
    {
        [CardAttribute.Light] = ("光", "LIGHT"), [CardAttribute.Dark] = ("闇", "DARK"),
        [CardAttribute.Water] = ("水", "WATER"), [CardAttribute.Fire] = ("炎", "FIRE"),
        [CardAttribute.Earth] = ("地", "EARTH"), [CardAttribute.Wind] = ("風", "WIND"),
    };

    protected virtual void DrawAttribute(CardFaceModel card)
    {
        var center = P(51.0f, 7.1f);
        float radius = 3.05f * Mm;
        var color = AttributeColor(card);
        Raylib.DrawCircleV(center, radius, new Color(24, 18, 14, 255));
        Raylib.DrawCircleV(center, radius * 0.9f, Shade(color, 0.7f));
        Raylib.DrawCircleV(center, radius * 0.8f, color);
        Raylib.DrawCircleV(center - new Vector2(radius * 0.22f, radius * 0.25f), radius * 0.45f,
            new Color(255, 255, 255, 40));
        var (kanji, latin) = card.Frame switch
        {
            CardFrame.Spell => ("魔", "SPELL"),
            CardFrame.Trap => ("罠", "TRAP"),
            _ => attributeMarks.GetValueOrDefault(card.Attribute, ("?", "?")),
        };
        if (Fonts.Kanji is Font font) Centered(font, kanji, center, radius * 1.2f, Color.White);
        else Centered(Fonts.Bold, latin, center, radius * (latin.Length > 4 ? 0.5f : 0.62f), Color.White);
    }

    protected virtual void DrawLevel(CardFaceModel card)
    {
        for (int i = 0; i < Math.Min(card.Level, 12); i++)
            DrawStar(P(51.8f - i * 4.25f, 13.4f), 1.9f * Mm);
    }

    protected virtual void DrawStar(Vector2 center, float radius)
    {
        Raylib.DrawCircleV(center, radius, new Color(60, 14, 6, 255));
        Raylib.DrawCircleV(center, radius * 0.88f, new Color(212, 70, 30, 255));
        Raylib.DrawCircleV(center - new Vector2(0, radius * 0.25f), radius * 0.55f, new Color(240, 120, 60, 90));
        FillStar(center, radius * 0.78f, radius * 0.33f, new Color(252, 214, 72, 255));
    }

    protected static void FillStar(Vector2 center, float outer, float inner, Color color)
    {
        var points = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = -MathF.PI / 2 + i * MathF.PI / 5;
            float r = i % 2 == 0 ? outer : inner;
            points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * r;
        }
        for (int i = 0; i < 10; i++) Raylib.DrawTriangle(center, points[i], points[(i + 1) % 10], color);
    }

    protected virtual void DrawSpellTrapLine(CardFaceModel card)
    {
        string label = card.Frame == CardFrame.Spell ? "[SPELL CARD" : "[TRAP CARD";
        bool icon = card.SpellSubtype is >= 1 and <= 6;
        var font = Fonts.Title;
        float size = 3.5f * Mm, right = 54.0f * Mm, y = 11.5f * Mm, icon_ = icon ? size * 1.3f : 0;
        float closeWidth = Measure(font, "]", size), labelWidth = Measure(font, label, size);
        float x = right - closeWidth - icon_ - labelWidth;
        var ink = new Color(16, 12, 10, 255);
        Raylib.DrawTextEx(font, label, new(x, y), size, 0, ink);
        if (icon) DrawSubtypeIcon(card.SpellSubtype, new Vector2(x + labelWidth + icon_ / 2, y + size * 0.52f), size * 0.42f);
        Raylib.DrawTextEx(font, "]", new(right - closeWidth, y), size, 0, ink);
    }

    /// <summary>1 Counter, 2 Field, 3 Equip, 4 Continuous, 5 Quick-Play, 6 Ritual (00402700).</summary>
    protected virtual void DrawSubtypeIcon(int subtype, Vector2 c, float r)
    {
        var red = new Color(178, 24, 36, 255);
        Raylib.DrawCircleV(c, r * 1.08f, new Color(16, 12, 10, 255));
        Raylib.DrawCircleV(c, r * 0.92f, new Color(250, 244, 230, 255));
        float t = r * 0.26f;
        switch (subtype)
        {
            case 1: // Counter: a returning arrow.
                Raylib.DrawRing(c, r * 0.45f, r * 0.45f + t, 40, 320, 24, red);
                Raylib.DrawTriangle(c + new Vector2(r * 0.15f, -r * 0.85f), c + new Vector2(r * 0.75f, -r * 0.35f),
                    c + new Vector2(r * 0.85f, -r * 0.95f), red);
                break;
            case 2: // Field: a compass cross.
                Raylib.DrawRing(c, r * 0.4f, r * 0.4f + t * 0.8f, 0, 360, 24, red);
                Raylib.DrawRectangleV(c - new Vector2(t / 2, r * 0.75f), new Vector2(t, r * 1.5f), red);
                Raylib.DrawRectangleV(c - new Vector2(r * 0.75f, t / 2), new Vector2(r * 1.5f, t), red);
                break;
            case 3: // Equip: a plus sign.
                Raylib.DrawRectangleV(c - new Vector2(t / 2, r * 0.65f), new Vector2(t, r * 1.3f), red);
                Raylib.DrawRectangleV(c - new Vector2(r * 0.65f, t / 2), new Vector2(r * 1.3f, t), red);
                break;
            case 4: // Continuous: an infinity sign.
                Raylib.DrawRing(c - new Vector2(r * 0.33f, 0), r * 0.18f, r * 0.18f + t * 0.8f, 0, 360, 20, red);
                Raylib.DrawRing(c + new Vector2(r * 0.33f, 0), r * 0.18f, r * 0.18f + t * 0.8f, 0, 360, 20, red);
                break;
            case 5: // Quick-Play: a lightning bolt.
                Raylib.DrawTriangle(c + new Vector2(r * 0.25f, -r * 0.75f), c + new Vector2(-r * 0.35f, r * 0.1f),
                    c + new Vector2(r * 0.1f, r * 0.1f), red);
                Raylib.DrawTriangle(c + new Vector2(-r * 0.1f, -r * 0.05f), c + new Vector2(-r * 0.25f, r * 0.75f),
                    c + new Vector2(r * 0.35f, -r * 0.05f), red);
                break;
            case 6: // Ritual: a flame.
                Raylib.DrawCircleV(c + new Vector2(0, r * 0.2f), r * 0.38f, red);
                Raylib.DrawTriangle(c + new Vector2(0, -r * 0.75f), c + new Vector2(-r * 0.36f, r * 0.1f),
                    c + new Vector2(r * 0.36f, r * 0.1f), red);
                break;
        }
    }

    protected virtual void DrawArtwork(CardFaceModel card, Texture2D art)
    {
        var box = R(6.6f, 16.0f, 45.8f, 45.8f);
        Raylib.DrawRectangleRec(box, new Color(30, 26, 24, 255));
        var light = Inset(box, 0.35f * Mm);
        Raylib.DrawRectangleLinesEx(light, 0.2f * Mm, new Color(255, 255, 255, 60));
        var window = Inset(box, 0.65f * Mm);
        // Cover-fit: crop the longer side of the artwork around its centre.
        float side = Math.Min(art.Width, art.Height);
        var source = new Rectangle((art.Width - side) / 2, (art.Height - side) / 2, side, side);
        Raylib.DrawTexturePro(art, source, window, Vector2.Zero, 0, Color.White);
    }

    protected virtual void DrawTextBox(CardFaceModel card)
    {
        var box = R(3.6f, 62.6f, 51.8f, 20.4f);
        Raylib.DrawRectangleGradientV((int)box.X, (int)box.Y, (int)box.Width, (int)box.Height,
            new Color(240, 232, 208, 255), new Color(222, 208, 176, 255));
        Raylib.DrawRectangleLinesEx(box, 0.25f * Mm, new Color(70, 52, 34, 255));
        var ink = new Color(18, 14, 10, 255);
        float left = box.X + 1.0f * Mm, width = box.Width - 2.0f * Mm, y = box.Y + 0.7f * Mm;
        float bottom = box.Y + box.Height - 0.7f * Mm;
        if (card.IsMonster)
        {
            if (card.TypeLine is string type)
            {
                Raylib.DrawTextEx(Fonts.Bold, type, new(left, y), 2.75f * Mm, 0, ink);
                y += 3.3f * Mm;
            }
            float rule = bottom - 3.3f * Mm;
            Raylib.DrawLineEx(new(left, rule), new(left + width, rule), 0.16f * Mm, ink);
            string stats = $"ATK/{card.Attack}  DEF/{card.Defense}";
            float statSize = 2.75f * Mm;
            Raylib.DrawTextEx(Fonts.Bold, stats, new(left + width - Measure(Fonts.Bold, stats, statSize),
                rule + 0.35f * Mm), statSize, 0, ink);
            bottom = rule - 0.3f * Mm;
        }
        var body = card.Frame == CardFrame.Normal ? Fonts.Italic : Fonts.Body;
        Paragraph(body, card.Description, new Rectangle(left, y, width, bottom - y), 2.6f * Mm, 1.25f * Mm, ink);
    }

    // ------------------------------------------------------------------ printed-card template

    /// <summary>A template-space (1394×2031) point on the face.</summary>
    protected static Vector2 TP(float x, float y) => new(x * T, y * T);

    protected static void DrawImage(Texture2D texture, float x, float y, float width, float height) =>
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(x * T, y * T, width * T, height * T), Vector2.Zero, 0, Color.White);

    /// <summary>
    /// The layout of kooriookami/yugioh-card's English cards (packages/src/yugioh-card, en-style): frame, name,
    /// Attribute, level stars or [Spell Card]/[Trap Card] label, artwork under the frame mask, Type line,
    /// justified card text and the ATK/DEF line.
    /// </summary>
    protected virtual void DrawTemplateFace(TemplateAssets assets, CardFaceModel card, Texture2D art)
    {
        DrawImage(assets.Texture(CardTemplate.FrameImage(card.Frame)), 0, 0, CardTemplate.FrameWidth, CardTemplate.FrameHeight);
        // Artwork 1054² at (170, 375), cover-fit to the top; the mask (1162², at 117, 322) frames it.
        float side = Math.Min(art.Width, art.Height);
        Raylib.DrawTexturePro(art, new Rectangle((art.Width - side) / 2, 0, side, side),
            new Rectangle(170 * T, 375 * T, 1054 * T, 1054 * T), Vector2.Zero, 0, Color.White);
        DrawImage(assets.Texture("card-mask.png"), 117, 322, 1162, 1162);

        string? attribute = CardTemplate.AttributeImage(card);
        bool light = card.Frame is CardFrame.Spell or CardFrame.Trap;
        TemplateText.Fit(assets.Name, card.Name, TP(116, 52), (attribute is null ? 1161 : 1033) * T, 158 * T, 1 * T,
            light ? Color.White : Color.Black, lineHeight: 1.15f);
        if (attribute is not null) DrawImage(assets.Texture(attribute), 1163, 96, 128, 128);

        if (card.IsMonster)
        {
            int right = card.Level < 13 ? 147 : 101;
            for (int i = 0; i < Math.Min(card.Level, 12); i++)
                DrawImage(assets.Texture("level.png"), CardTemplate.FrameWidth - right - i * 92 - 88, 247, 88, 88);
        }
        else DrawTemplateSpellTrapLabel(assets, card);

        var ink = Color.Black;
        float top = 1527, height = 385;
        if (card.IsMonster)
        {
            if (card.TypeLine is string type)
            {
                TemplateText.Fit(assets.Race, type, TP(111, 1527), 1172 * T, 56 * T, 1 * T, ink, lineHeight: 1.02f);
                top = 1584;
                height -= 56 * 1.02f;
            }
            height -= 60;
            DrawImage(assets.Texture("atk-def.svg"), 109, 1844, 1174, 52);
            TemplateText.Fit(assets.Stats, card.Attack.ToString(System.Globalization.CultureInfo.InvariantCulture),
                TP(999, 1839), 400 * T, 62 * T, 2 * T, ink, alignRight: true, lineHeight: 1.4f);
            TemplateText.Fit(assets.Stats, card.Defense.ToString(System.Globalization.CultureInfo.InvariantCulture),
                TP(1282, 1839), 400 * T, 62 * T, 2 * T, ink, alignRight: true, lineHeight: 1.4f);
        }
        var body = card.Frame == CardFrame.Normal ? assets.Italic : assets.Body;
        TemplateText.Paragraph(body, card.Description, new Rectangle(111 * T, top * T, 1172 * T, height * T),
            42 * T, 36 * T, 1.02f, ink);
    }

    /// <summary>"[Spell Card]" / "[Trap Card]" right-aligned at 145 from the edge, the subtype icon before "]", halfway between the
    /// name and the artwork.</summary>
    protected virtual void DrawTemplateSpellTrapLabel(TemplateAssets assets, CardFaceModel card)
    {
        const float Size = 74, Middle = 294, Spacing = 1;
        var font = assets.Race;
        float top = Middle - TemplateText.CapitalMiddle(font, Size, 1.15f);
        string? icon = CardTemplate.SubtypeIcon(card.SpellSubtype);
        float close = TemplateText.Measure(font, "]", Size * T, Spacing * T) / T;
        float x = CardTemplate.FrameWidth - 145 - close;
        TemplateText.Draw(font, "]", TP(x, top), Size * T, 1, Spacing * T, Color.Black, 1.15f);
        if (icon is not null)
        {
            x -= 72;
            DrawImage(assets.Texture(icon), x, Middle - 36, 72, 72);
            x -= 10;
        }
        string label = "[" + (card.Frame == CardFrame.Spell ? "Spell Card" : "Trap Card");
        x -= TemplateText.Measure(font, label, Size * T, Spacing * T) / T;
        TemplateText.Draw(font, label, TP(x, top), Size * T, 1, Spacing * T, Color.Black, 1.15f);
    }

    // ------------------------------------------------------------------ helpers

    protected static Color Shade(Color color, float factor) => new(
        (byte)Math.Clamp(color.R * factor, 0, 255), (byte)Math.Clamp(color.G * factor, 0, 255),
        (byte)Math.Clamp(color.B * factor, 0, 255), color.A);

    protected static Rectangle Inset(Rectangle r, float by) =>
        new(r.X + by, r.Y + by, r.Width - 2 * by, r.Height - 2 * by);

    protected static float Measure(Font font, string text, float size) => Raylib.MeasureTextEx(font, text, size, 0).X;

    /// <summary>One line, vertically centred, shrunk until it fits the width.</summary>
    protected static void FitLine(Font font, string text, Rectangle box, float size, Color color, Color shadow)
    {
        float width = Measure(font, text, size);
        if (width > box.Width) size *= box.Width / width;
        var at = new Vector2(box.X, box.Y + (box.Height - size) / 2);
        if (shadow.A > 0) Raylib.DrawTextEx(font, text, at + new Vector2(size * 0.04f, size * 0.04f), size, 0, shadow);
        Raylib.DrawTextEx(font, text, at, size, 0, color);
    }

    protected static void Centered(Font font, string text, Vector2 center, float size, Color color)
    {
        var extent = Raylib.MeasureTextEx(font, text, size, 0);
        Raylib.DrawTextEx(font, text, center - extent / 2, size, 0, color);
    }

    /// <summary>Word-wrapped text, shrunk from <paramref name="size"/> down to <paramref name="minimum"/> to fit.</summary>
    protected static void Paragraph(Font font, string text, Rectangle box, float size, float minimum, Color color)
    {
        List<string> lines;
        float lineHeight;
        while (true)
        {
            lines = Wrap(font, text, size, box.Width);
            lineHeight = size * 1.12f;
            if (lines.Count * lineHeight <= box.Height || size <= minimum) break;
            size = Math.Max(minimum, size * 0.94f);
        }
        float y = box.Y;
        foreach (string line in lines)
        {
            if (y + size > box.Y + box.Height + size * 0.2f) break;
            Raylib.DrawTextEx(font, line, new(box.X, y), size, 0, color);
            y += lineHeight;
        }
    }

    protected static List<string> Wrap(Font font, string text, float size, float width)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(font, candidate, size) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = candidate;
            }
            lines.Add(line);
        }
        return lines;
    }
}

/// <summary>System fonts of the card faces (never bundled). Missing faces fall back to raylib's font.</summary>
public sealed class CardFaceFonts : IDisposable
{
    public Font Title { get; private init; }
    public Font Body { get; private init; }
    public Font Bold { get; private init; }
    public Font Italic { get; private init; }
    /// <summary>A Japanese font for the Attribute kanji, when the system has one.</summary>
    public Font? Kanji { get; private init; }
    readonly List<Font> owned = [];

    public static CardFaceFonts Load()
    {
        var fonts = new List<Font>();
        Font Pick(int size, params string[] names)
        {
            if (SystemFonts.Load(size, SystemFonts.Latin, names) is Font font) { fonts.Add(font); return font; }
            return Raylib.GetFontDefault();
        }
        var title = Pick(72, "LiberationSerif-Bold.ttf", "timesbd.ttf", "Times New Roman Bold.ttf",
            "NotoSerif-Bold.ttf", "DejaVuSerif-Bold.ttf");
        var body = Pick(48, "LiberationSans-Regular.ttf", "arial.ttf", "Arial.ttf", "NotoSans-Regular.ttf",
            "DejaVuSans.ttf");
        var bold = Pick(48, "LiberationSans-Bold.ttf", "arialbd.ttf", "Arial Bold.ttf", "NotoSans-Bold.ttf",
            "DejaVuSans-Bold.ttf");
        var italic = Pick(48, "LiberationSans-Italic.ttf", "ariali.ttf", "Arial Italic.ttf",
            "NotoSans-Italic.ttf", "DejaVuSans-Oblique.ttf");
        int[] kanji = [.. "光闇水炎地風魔罠?".Select(c => (int)c)];
        var japanese = SystemFonts.Load(96, kanji, "YuGothB.ttc", "meiryob.ttc", "msgothic.ttc",
            "NotoSansCJKjp-Bold.otf", "NotoSansCJK-Bold.ttc", "DroidSansJapanese.ttf", "DroidSansFallbackFull.ttf",
            "ヒラギノ角ゴシック W6.ttc");
        if (japanese is Font j) fonts.Add(j);
        var result = new CardFaceFonts { Title = title, Body = body, Bold = bold, Italic = italic, Kanji = japanese };
        result.owned.AddRange(fonts);
        return result;
    }

    public void Dispose()
    {
        foreach (var font in owned) Raylib.UnloadFont(font);
        owned.Clear();
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using Joey.Core;
using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// The printed-card template of a ygoprodeck-style card maker (frames, Attribute badges, level star,
/// Spell/Trap icons, ATK/DEF rule and fonts of kooriookami/yugioh-card), from the packs' <c>cards/template/</c>. The files are
/// downloaded by <c>Joey.Tools card-template fetch</c> and never versioned. Coordinates are those of the 1394×2031 frames.
/// </summary>
public class CardTemplate(ResourcePacks packs)
{
    /// <summary>Where the template is before it is packed. Same default as Joey.Tools CardTemplateCli.DefaultCache.</summary>
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YugiRE", "card-template");

    public const int FrameWidth = 1394, FrameHeight = 2031;

    /// <summary>Same list as Joey.Tools CardTemplateCli.Images.</summary>
    public static readonly string[] Images =
    [
        "card-normal.png", "card-effect.png", "card-fusion.png", "card-ritual.png", "card-token.png",
        "card-spell.png", "card-trap.png", "card-mask.png", "level.png", "atk-def.svg",
        "icon-counter.png", "icon-field.png", "icon-equip.png", "icon-continuous.png", "icon-quick-play.png",
        "icon-ritual.png",
        "attribute-light-en.png", "attribute-dark-en.png", "attribute-water-en.png", "attribute-fire-en.png",
        "attribute-earth-en.png", "attribute-wind-en.png", "attribute-spell-en.png", "attribute-trap-en.png",
    ];

    /// <summary>The back of a card, printed as in the West. Without it, the one of the game is used.</summary>
    public const string Back = "card-back.png";

    /// <summary>Same list as CardTemplateCli.Fonts (stored as .otf or .ttf).</summary>
    public static readonly string[] Fonts = ["ygo-en-name", "ygo-en", "ygo-en-italic", "ygo-en-race", "ygo-atk-def"];

    /// <summary>Where the files come from: two templates of the same packs are the same.</summary>
    public ResourcePacks Packs { get; } = packs;

    public PackFile? Image(string name) => Packs.Find(ResourcePack.CardTemplate + name);
    public PackFile? Font(string name) => Image(name + ".otf") ?? Image(name + ".ttf");

    /// <summary>Every image and font is present; otherwise the faces keep their procedural frame.</summary>
    public bool IsComplete => Images.All(name => Image(name) is not null) && Fonts.All(name => Font(name) is not null);

    /// <summary>1 Counter, 2 Field, 3 Equip, 4 Continuous, 5 Quick-Play, 6 Ritual (00402700).</summary>
    public static string? SubtypeIcon(int subtype) => subtype switch
    {
        1 => "icon-counter.png", 2 => "icon-field.png", 3 => "icon-equip.png",
        4 => "icon-continuous.png", 5 => "icon-quick-play.png", 6 => "icon-ritual.png",
        _ => null,
    };

    public static string FrameImage(CardFrame frame) => "card-" + frame.ToString().ToLowerInvariant() + ".png";

    public static string? AttributeImage(CardFaceModel card) => card.Frame switch
    {
        CardFrame.Spell => "attribute-spell-en.png",
        CardFrame.Trap => "attribute-trap-en.png",
        _ => card.Attribute is Joey.Cards.CardAttribute.None ? null
            : "attribute-" + card.Attribute.ToString().ToLowerInvariant() + "-en.png",
    };
}

/// <summary>
/// Even-odd coverage of an SVG path made of M/L/C/Z commands (absolute coordinates), as the template's
/// atk-def.svg is drawn: curves are flattened and every output pixel is sampled 4×4. CPU only.
/// </summary>
public static class SvgPathRaster
{
    static readonly Regex Tokens = new(@"[MLCZmlcz]|-?\d*\.?\d+(?:[eE][-+]?\d+)?", RegexOptions.Compiled);

    /// <summary>Closed polygons of the path, in SVG units.</summary>
    public static List<List<(float X, float Y)>> Polygons(string pathData)
    {
        var result = new List<List<(float, float)>>();
        List<(float X, float Y)>? current = null;
        char command = 'M';
        var numbers = new Queue<float>();
        var tokens = Tokens.Matches(pathData).Select(m => m.Value).ToList();
        int i = 0;
        float Next()
        {
            if (i >= tokens.Count || char.IsLetter(tokens[i][0])) throw new FormatException("SVG path is missing a number.");
            return float.Parse(tokens[i++], CultureInfo.InvariantCulture);
        }
        while (i < tokens.Count)
        {
            if (char.IsLetter(tokens[i][0])) command = tokens[i++][0];
            switch (command)
            {
                case 'M':
                    current = [(Next(), Next())];
                    result.Add(current);
                    command = 'L';
                    break;
                case 'L':
                    (current ?? throw new FormatException("SVG path draws before M.")).Add((Next(), Next()));
                    break;
                case 'C':
                {
                    var list = current ?? throw new FormatException("SVG path draws before M.");
                    var p0 = list[^1];
                    float x1 = Next(), y1 = Next(), x2 = Next(), y2 = Next(), x3 = Next(), y3 = Next();
                    for (int step = 1; step <= 12; step++)
                    {
                        float t = step / 12f, u = 1 - t;
                        list.Add((u * u * u * p0.X + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3,
                            u * u * u * p0.Y + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3));
                    }
                    break;
                }
                case 'Z' or 'z':
                    current = null;
                    break;
                default:
                    throw new FormatException($"Unsupported SVG path command {command}.");
            }
        }
        return result;
    }

    /// <summary>Coverage (0-255) of a width×height raster of the path scaled by <paramref name="scale"/>.</summary>
    public static byte[] Coverage(List<List<(float X, float Y)>> polygons, int width, int height, float scale)
    {
        const int Samples = 4;
        var coverage = new int[width * height];
        var crossings = new List<float>();
        for (int sy = 0; sy < height * Samples; sy++)
        {
            float y = (sy + 0.5f) / Samples / scale;
            crossings.Clear();
            foreach (var polygon in polygons)
                for (int k = 0; k < polygon.Count; k++)
                {
                    var a = polygon[k];
                    var b = polygon[(k + 1) % polygon.Count];
                    if ((a.Y <= y) == (b.Y <= y)) continue;
                    crossings.Add((a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) * scale);
                }
            crossings.Sort();
            int row = sy / Samples * width;
            for (int k = 0; k + 1 < crossings.Count; k += 2)
                for (int sx = Math.Max(0, (int)MathF.Ceiling(crossings[k] * Samples - 0.5f));
                     sx < width * Samples && (sx + 0.5f) / Samples < crossings[k + 1]; sx++)
                    coverage[row + sx / Samples]++;
        }
        return [.. coverage.Select(c => (byte)(c * 255 / (Samples * Samples)))];
    }

    /// <summary>An RGBA image of the SVG document's paths in <paramref name="color"/>, scaled by <paramref name="scale"/>.</summary>
    public static unsafe Image LoadImage(string svg, float scale, Color color)
    {
        float Dimension(string name) => float.Parse(
            Regex.Match(svg, name + @"=""([\d.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        int width = (int)MathF.Ceiling(Dimension("width") * scale), height = (int)MathF.Ceiling(Dimension("height") * scale);
        var polygons = Regex.Matches(svg, @"\sd=""([^""]*)""").SelectMany(m => Polygons(m.Groups[1].Value)).ToList();
        byte[] alpha = Coverage(polygons, width, height, scale);
        var image = Raylib.GenImageColor(width, height, Color.Blank);
        var pixels = new Span<byte>(image.Data, width * height * 4);
        for (int i = 0; i < alpha.Length; i++)
        {
            pixels[i * 4] = color.R;
            pixels[i * 4 + 1] = color.G;
            pixels[i * 4 + 2] = color.B;
            pixels[i * 4 + 3] = (byte)(alpha[i] * color.A / 255);
        }
        return image;
    }
}

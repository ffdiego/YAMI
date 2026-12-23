using System.Numerics;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E10: a band of light crossing a card that is activated or summoned, and a few specks around activations, summons, blows
// and destructions. Drawn with additive light over the finished table, without shaders. Nothing in the duel waits for it.
static partial class Game
{
    const float SweepSeconds = 0.42f;
    /// <summary>The band of an activation waits for the original's flash, which would hide it.</summary>
    const float FlashSeconds = 0.2f;

    static readonly SparkField sparkField = new(new Random());
    static readonly List<(Rectangle Card, float Age)> lightSweeps = [];
    static Texture2D? softSpot, softBand;

    /// <summary>On with --enhanced unless the player says otherwise; F4 turns it off with the rest.</summary>
    static bool LightsOn => playerOptions.Lights ?? enhanced is not null && enhancedView;

    static void AddLight(LightBurst kind, Rectangle card)
    {
        if (!LightsOn || !presentation.Style.PlayAnimations || !Raylib.IsWindowReady()) return;
        sparkField.Add(kind, new(card.X + card.Width / 2, card.Y + card.Height / 2), new(card.Width, card.Height));
        if (kind is LightBurst.Activation or LightBurst.Summon) lightSweeps.Add((card, kind == LightBurst.Activation ? -FlashSeconds : 0));
    }

    /// <summary>They follow the duel's speed, and stand still with it.</summary>
    static float LightSeconds() => visualReviewPaused ? 0
        : (float)((replayFrameElapsed?.TotalSeconds ?? Raylib.GetFrameTime()) * presentation.Style.UpdatesPerSecond / 60);

    static void ResetLights()
    {
        shockwaves.Clear();
        sparkField.Clear();
        lightSweeps.Clear();
    }

    static void DrawLights()
    {
        if (!LightsOn) { ResetLights(); return; }
        if (sparkField.Count == 0 && lightSweeps.Count == 0) return;
        float seconds = LightSeconds();
        sparkField.Advance(seconds);
        for (int i = lightSweeps.Count - 1; i >= 0; i--)
        {
            var (card, age) = lightSweeps[i];
            if (age + seconds >= SweepSeconds) lightSweeps.RemoveAt(i); else lightSweeps[i] = (card, age + seconds);
        }

        var band = softBand ??= SoftTexture(64, 1, (x, _) => Bell(x));
        foreach (var (card, age) in lightSweeps)
        {
            if (age < 0) continue;
            float progress = age / SweepSeconds, width = card.Width * 0.7f, height = card.Height * 1.8f;
            var middle = new Vector2(card.X + card.Width * (progress * 2.4f - 0.7f), card.Y + card.Height / 2);
            BeginLogicalScissor((int)card.X, (int)card.Y, (int)card.Width, (int)card.Height);
            Raylib.BeginBlendMode(BlendMode.Additive);
            Raylib.DrawTexturePro(band, new Rectangle(0, 0, band.Width, band.Height), new Rectangle(middle.X, middle.Y, width, height),
                new Vector2(width / 2, height / 2), 24, new Color(255, 250, 225, (int)(130 * MathF.Sin(progress * MathF.PI))));
            Raylib.EndBlendMode();
            Raylib.EndScissorMode();
        }
        var spot = softSpot ??= SoftTexture(32, 32, (x, y) => Bell(MathF.Min(1, MathF.Sqrt(x * x + y * y))));
        Raylib.BeginBlendMode(BlendMode.Additive);
        foreach (var spark in sparkField.Sparks())
        {
            float size = spark.Size * 1.7f;
            Raylib.DrawTexturePro(spot, new Rectangle(0, 0, spot.Width, spot.Height), new Rectangle(spark.At.X, spark.At.Y, size, size),
                new Vector2(size / 2, size / 2), 0, new Color(spark.Red, spark.Green, spark.Blue, (byte)(170 * spark.Brightness)));
        }
        Raylib.EndBlendMode();
    }

    static float Bell(float distance) => MathF.Pow(MathF.Cos(Math.Clamp(distance, -1, 1) * MathF.PI / 2), 2);

    /// <summary>White with the given opacity; the coordinates go from -1 to 1.</summary>
    static Texture2D SoftTexture(int width, int height, Func<float, float, float> opacity)
    {
        var image = Raylib.GenImageColor(width, height, Color.Blank);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                Raylib.ImageDrawPixel(ref image, x, y, new Color(255, 255, 255, (int)(255 * opacity((x + 0.5f) / width * 2 - 1, height == 1 ? 0 : (y + 0.5f) / height * 2 - 1))));
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
        return texture;
    }
}

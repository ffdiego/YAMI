using System.Numerics;

namespace Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E11: an activated Spell or Trap leaves its zone towards the player, is shown, and goes back.</summary>
public static class ActivationShowcase
{
    public const int Rise = 14, Hold = 18, Return = 12, Updates = Rise + Hold + Return;

    /// <summary>0 in its zone, 1 in front of the player.</summary>
    public static float Lift(float update) => update <= 0 || update >= Updates ? 0
        : update < Rise ? Ease(update / Rise)
        : update <= Rise + Hold ? 1
        : 1 - Ease((update - Rise - Hold) / Return);

    /// <summary>Smooth at both ends.</summary>
    public static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}

/// <summary>
/// E11: the two monsters of a battle, large, before the destroyed one leaves the table. They come in from the sides, the
/// attacker strikes, and what the battle destroyed breaks; the rules decided that already, never the ATK shown here.
/// </summary>
public static class BattleShowcase
{
    public const int Enter = 14, Strike = 26, Hurt = 34, Break = 38, Leave = 74, Updates = 86;
    // E15: from Strike to Hurt the blow is seen alone; then the Life Points lost, and what breaks.
    /// <summary>What a Set defender adds: it is seen lying face-down, turns over, and is seen face-up.</summary>
    public const int Reveal = 34, TurnStart = 6, TurnEnd = 26;

    public static int Length(bool reveals) => Updates + (reveals ? Reveal : 0);

    /// <summary>The time the other functions take: it stands still while the defender turns over.</summary>
    public static float Clock(float update, bool reveals) => !reveals || update <= Enter ? update : Math.Max(Enter, update - Reveal);

    /// <summary>0 a Set defender lies face-down, 1 face-up.</summary>
    public static float FaceUp(float update, bool reveals) =>
        reveals ? ActivationShowcase.Ease((update - Enter - TurnStart) / (TurnEnd - TurnStart)) : 1;

    /// <summary>1 outside the screen, 0 in place.</summary>
    public static float Outside(float update) => 1 - ActivationShowcase.Ease(update / Enter);

    /// <summary>How far the attacker has gone towards the other card: back a little, then the blow, then home.</summary>
    public static float Lunge(float update) =>
        update < Enter ? 0
        : update < Strike - 6 ? -0.25f * ActivationShowcase.Ease((update - Enter) / (Strike - 6 - Enter))
        : update < Strike ? -0.25f + 1.25f * ((update - Strike + 6) / 6) * ((update - Strike + 6) / 6)
        : 1 - ActivationShowcase.Ease((update - Strike) / 14);

    /// <summary>The flash of the blow, 0 to 1.</summary>
    public static float Flash(float update) => update < Strike ? 0 : Math.Max(0, 1 - (update - Strike) / 8);

    /// <summary>How long the pieces have been flying, 0 to 1.</summary>
    public static float Broken(float update) => Math.Clamp((update - Break) / (Leave - Break), 0, 1);

    /// <summary>The scene over the table, 0 to 1.</summary>
    public static float Presence(float update) =>
        Math.Clamp(update / 8, 0, 1) * (1 - ActivationShowcase.Ease((update - Leave) / (Updates - Leave)));
}

/// <summary>One piece of a broken card: its part of the image (0 to 1), where its middle is from the card's middle in card
/// sizes, and its turn.</summary>
public readonly record struct CardShard(float X, float Y, float Width, float Height, Vector2 From, float Degrees, float Opacity);

/// <summary>A card in pieces that fly away from the blow, spinning, and fade.</summary>
public sealed class CardShards
{
    public const int Columns = 6, Rows = 8;
    private readonly (Vector2 Speed, float Spin)[] pieces;

    /// <param name="away">Where the blow pushes, along the screen.</param>
    public CardShards(Random random, Vector2 away)
    {
        pieces = new (Vector2, float)[Columns * Rows];
        for (int i = 0; i < pieces.Length; i++)
        {
            var middle = Middle(i);
            var outward = new Vector2(middle.X, middle.Y * 1.4f) * (1.2f + random.NextSingle());
            pieces[i] = (outward + away * (0.35f + 0.5f * random.NextSingle()), (random.NextSingle() - 0.5f) * 420);
        }
    }

    /// <param name="time">0 whole, 1 gone.</param>
    public IEnumerable<CardShard> At(float time)
    {
        time = Math.Clamp(time, 0, 1);
        float travelled = 1 - (1 - time) * (1 - time);
        for (int i = 0; i < pieces.Length; i++)
            yield return new(i % Columns / (float)Columns, i / Columns / (float)Rows, 1f / Columns, 1f / Rows,
                Middle(i) + pieces[i].Speed * travelled, pieces[i].Spin * travelled, 1 - time * time);
    }

    private static Vector2 Middle(int piece) =>
        new((piece % Columns + 0.5f) / Columns - 0.5f, (piece / Columns + 0.5f) / Rows - 0.5f);
}

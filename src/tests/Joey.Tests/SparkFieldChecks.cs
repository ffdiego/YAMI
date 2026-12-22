using System.Numerics;
using Joey.LookAndFeel.Enhanced.Motion;

/// <summary>E10: the specks stay few, on their card, and go away by themselves.</summary>
static class SparkFieldChecks
{
    public static void Run(Action<bool, string> check)
    {
        var center = new Vector2(400, 300);
        var card = new Vector2(50, 72);
        bool around = true, gone = true;
        foreach (var kind in Enum.GetValues<LightBurst>())
        {
            var field = new SparkField(new Random(7));
            field.Add(kind, center, card);
            around &= field.Count is > 10 and < 60 && field.Sparks().All(s => MathF.Abs(s.At.X - 400) <= 25.01f && MathF.Abs(s.At.Y - 300) <= 36.01f && s.Brightness == 1);
            field.Advance(0);
            field.Advance(0.1f);
            around &= field.Sparks().All(s => Vector2.Distance(s.At, center) < 80 && s.Brightness is > 0 and < 1);
            for (int i = 0; i < 60; i++) field.Advance(1 / 60f);
            gone &= field.Count == 0;
        }
        check(around, "E10 the specks start on the card and spread around it");
        check(gone, "E10 the specks are gone within a second");
        var many = new SparkField(new Random(7));
        for (int i = 0; i < 40; i++) many.Add(LightBurst.Shatter, center, card);
        check(many.Count == SparkField.Capacity, "E10 there is a ceiling on the specks");
    }
}

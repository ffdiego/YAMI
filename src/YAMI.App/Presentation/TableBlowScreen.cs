using System.Numerics;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E14: the blow of a Tribute Summon on the table. Every card is drawn through its own jump and lean: only the drawing
// moves, never the zone, so each one ends exactly where it was. Nothing in the duel waits for it. On and off with the light effects (E10).
static partial class Game
{
    static readonly List<TableBlow> tableBlows = [];
    /// <summary>Tributes of the monster about to land.</summary>
    static int landingTributes;

    static void BeginTableBlow(int player, int zone)
    {
        int tributes = landingTributes;
        landingTributes = 0;
        if (tributes == 0 || !LightsOn || !presentation.Style.PlayAnimations) return;
        var at = DuelCardLayout.Center(DuelCardZone.Monster, player == ViewPlayer, zone);
        tableBlows.Clear(); // one fist at a time
        tableBlows.Add(new(new(at.X, at.Y), tributes, Random.Shared.Next()));
        duelAudio?.PlayFile(DuelSoundAssets.TributeImpact);
    }

    static void AdvanceTableBlows()
    {
        if (!LightsOn) tableBlows.Clear();
        float seconds = LightSeconds();
        foreach (var blow in tableBlows) blow.Advance(seconds);
        tableBlows.RemoveAll(blow => blow.Over);
    }

    /// <summary>What is drawn until it is disposed jumps with the card whose middle is here.</summary>
    readonly struct Shaken : IDisposable
    {
        private readonly bool moved;
        private readonly Matrix4x4 still;

        /// <param name="degrees">How the card lies.</param>
        /// <param name="pile">A pile jumps as one, and less; it has a shadow of its own.</param>
        public Shaken(CardPoint middle, float degrees = 0, bool pile = false)
        {
            if (tableBlows.Count == 0) return;
            Vector2 at = new(middle.X, middle.Y);
            var jolt = tableBlows[0].At(at);
            if (jolt == default) return;
            if (pile) jolt = jolt with { Hop = jolt.Hop * 0.5f, Lean = jolt.Lean * 0.45f, Turn = 0 };
            const float width = NativeDuelLayout.MonsterCardWidth, height = NativeDuelLayout.MonsterCardHeight;
            float up = LeaningCard.Height(jolt, width, height, degrees);
            if (!pile) DrawCardShadow(at + TurningCard.ShadowSlope * up, width, height, degrees, 100 * MathF.Min(1, up / 7));
            moved = true;
            // The drawing's own units: the canvas's pixels, after the shift of the table and the zoom.
            Rlgl.DrawRenderBatchActive();
            still = Rlgl.GetMatrixProjection();
            Rlgl.SetMatrixProjection(Matrix4x4.Multiply(still, LeaningCard.Projection(jolt, new Vector2(at.X + canvasShift, at.Y) * canvasZoom, canvasZoom, up, height)));
        }

        public void Dispose()
        {
            if (!moved) return;
            Rlgl.DrawRenderBatchActive();
            Rlgl.SetMatrixProjection(still);
        }
    }
}

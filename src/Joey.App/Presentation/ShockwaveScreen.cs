using System.Numerics;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E14: the shockwave of a Tribute Summon. Every card on the table is drawn through the matrix of its own jolt: only the drawing
// moves, never the zone, so each one ends exactly where it was. Nothing in the duel waits for it. On and off with the light effects (E10).
static partial class Game
{
    static readonly List<Shockwave> shockwaves = [];
    /// <summary>Tributes of the monster about to land.</summary>
    static int landingTributes;

    static void BeginShockwave(int player, int zone)
    {
        int tributes = landingTributes;
        landingTributes = 0;
        if (tributes == 0 || !LightsOn || !presentation.Style.PlayAnimations) return;
        var at = DuelCardLayout.Center(DuelCardZone.Monster, player == ViewPlayer, zone);
        shockwaves.Add(new(new(at.X, at.Y), tributes));
    }

    static void AdvanceShockwaves()
    {
        if (!LightsOn) shockwaves.Clear();
        float seconds = LightSeconds();
        foreach (var wave in shockwaves) wave.Advance(seconds);
        shockwaves.RemoveAll(wave => wave.Over);
    }

    /// <summary>What is drawn until it is disposed trembles with the card whose middle is here.</summary>
    readonly struct Shaken : IDisposable
    {
        private readonly bool moved;
        public Shaken(CardPoint middle)
        {
            Vector2 at = new(middle.X, middle.Y), offset = default;
            float degrees = 0, lift = 0;
            foreach (var wave in shockwaves)
            {
                var jolt = wave.At(at);
                (offset, degrees, lift) = (offset + jolt.Offset, degrees + jolt.Degrees, lift + jolt.Lift);
            }
            moved = offset != default || degrees != 0;
            if (!moved) return;
            Rlgl.PushMatrix();
            Rlgl.Translatef(at.X + offset.X, at.Y + offset.Y, 0);
            Rlgl.Rotatef(degrees, 0, 0, 1);
            Rlgl.Scalef(1 + lift, 1 + lift, 1);
            Rlgl.Translatef(-at.X, -at.Y, 0);
        }
        public void Dispose() { if (moved) Rlgl.PopMatrix(); }
    }
}

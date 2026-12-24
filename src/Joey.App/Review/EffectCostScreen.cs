using System.Diagnostics;
using System.Numerics;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// --measure-effects: what the light effects (E10) and the blow on the table (E14) cost on this machine. The frame rate is let go, so that a
// frame takes as long as the slower of processor and graphics card needs, and the same table is drawn with each effect at its
// worst, without a pause. Use it with --duel-script=RE/scripts/fixtures/effects-table.txt, in the window size that matters.
static partial class Game
{
    sealed record EffectLoad(string Name, bool Sparks, bool Wave)
    {
        public List<double> Milliseconds { get; } = [];
    }

    static readonly EffectLoad[] effectLoads =
        [new("table only", false, false), new("light, 320 specks", true, false), new("blow on the table", false, true), new("both", true, true)];
    static bool measuringEffects;
    static int effectLoad = -1;
    static readonly Stopwatch effectPhase = new(), effectFrame = new();
    const double EffectWarmSeconds = 1, EffectSeconds = 4;

    /// <summary>Once per frame of the measuring run; true when it is over.</summary>
    static bool AdvanceEffectMeasure()
    {
        double frame = effectFrame.Elapsed.TotalMilliseconds;
        effectFrame.Restart();
        // The scenario is set up by its script first.
        if (effectLoad < 0 && (screen != "duel" || queuedDuel?.IsBusy != false || Raylib.GetTime() < 6)) return false;
        if (effectLoad >= 0 && effectPhase.Elapsed.TotalSeconds > EffectWarmSeconds) effectLoads[effectLoad].Milliseconds.Add(frame);
        if (effectLoad < 0 || effectPhase.Elapsed.TotalSeconds > EffectWarmSeconds + EffectSeconds)
        {
            if (++effectLoad == effectLoads.Length) { ReportEffectCost(); return true; }
            Raylib.SetTargetFPS(0);
            ResetLights();
            effectPhase.Restart();
        }
        var load = effectLoads[effectLoad];
        playerOptions = playerOptions with { Lights = load.Sparks || load.Wave };
        if (load.Sparks)
            for (int zone = 0; sparkField.Count < SparkField.Capacity - 44; zone++)
                AddLight(LightBurst.Shatter, ToRectangle(DuelCardLayout.BoardPortrait(DuelCardLayout.Center(DuelCardZone.Monster, zone % 2 == 0, zone / 2 % 5))));
        if (load.Wave && tableBlows.Count == 0)
        {
            var center = DuelCardLayout.Center(DuelCardZone.Monster, true, 1);
            tableBlows.Add(new(new Vector2(center.X, center.Y), 2, 1));
        }
        return false;
    }

    static void ReportEffectCost()
    {
        double plain = effectLoads[0].Milliseconds.Average();
        Console.WriteLine($"[effects] window {Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()}, canvas zoom {canvasZoom:0.##}; milliseconds per frame, frame rate let go");
        foreach (var load in effectLoads)
        {
            var sorted = load.Milliseconds.Order().ToArray();
            double mean = sorted.Average();
            Console.WriteLine($"[effects] {load.Name,-20} mean {mean:0.00}  slowest 1% {sorted[(int)(sorted.Length * 0.99)]:0.00}  adds {mean - plain:+0.00;-0.00;0.00} ({(mean - plain) / (1000.0 / 60) * 100:0.0}% of a 60 Hz frame)  {1000 / mean:0} frames/s");
        }
    }
}

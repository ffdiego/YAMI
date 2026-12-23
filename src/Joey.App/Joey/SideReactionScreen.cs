using System.Numerics;
using Joey.AI;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E7: the opponent's reactions beside the duel, in a small panel by his side of the table. Nothing waits for them. The persona chooses them as always
// (LiveActivationReaction.cs); only where and when they are seen changes. The signature cut-ins of a summon stay as they are: they are scenes.
static partial class Game
{
    static readonly ReactionTurn<LiveReaction> sideReactions = new();
    static readonly PresentationTickClock sideReactionClock = new();
    static int sideReactionUpdates;
    /// <summary>Updates since the reaction ended: the panel goes away in them.</summary>
    static int? sideReactionLeaving;
    static bool sideVoiceStarted;
    static RenderTexture2D? sidePanel;

    /// <summary>Never in a run that measures the original's timing: there a reaction holds the queue.</summary>
    static bool ReactionsBeside => (playerOptions.ReactionsBeside ?? enhanced is not null && enhancedView) && replayFrameElapsed is null && presentation.Style.PlayAnimations;

    static void OfferSideReaction(LiveReaction reaction)
    {
        if (sideReactions.Offer(reaction, reaction.Bank is not null, Raylib.GetTime())) BeginSideReaction();
    }

    static void BeginSideReaction()
    {
        if (sideVoiceStarted) duelAudio?.StopOpeningVoice();
        (sideReactionUpdates, sideReactionLeaving, sideVoiceStarted) = (0, null, false);
        sideReactionClock.Reset();
    }

    static void StopSideReactions()
    {
        if (sideReactions.Current is not null && sideVoiceStarted) duelAudio?.StopOpeningVoice();
        sideReactions.Clear();
        (sideReactionUpdates, sideReactionLeaving, sideVoiceStarted) = (0, null, false);
    }

    static void AdvanceSideReaction(TimeSpan elapsed)
    {
        if (sideReactions.Current is not { } live) return;
        if (sideVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
        if (visualReviewPaused) return;
        for (int updates = sideReactionClock.Advance(elapsed, presentation.Style); updates > 0; updates--)
        {
            sideReactionUpdates++;
            if (sideReactionLeaving is { } gone)
            {
                sideReactionLeaving = gone + 1;
                if (gone + 1 < ReactionFrame.Out) continue;
                EndSideReaction();
                return;
            }
            // As in AdvanceLiveActivationReaction: the voice lasts what its file says, with or without a sound device.
            bool complete = live.Updates >= live.Frames && (!sideVoiceStarted || duelAudio?.OpeningVoiceComplete != false);
            if (live.Bank is null)
            {
                if (live.Updates == 0) SpeakBeside(live.Request.Sound);
                else if (complete) { EndSideReaction(); return; }
                live.Updates++;
                continue;
            }
            if (live.Playback.Step(complete).RequestedSound is { } request)
            {
                SpeakBeside(request);
                if (request != live.Request.Sound) (live.Updates, live.Frames) = (0, VoiceFrameCount(request));
            }
            if (live.Playback.Counter > 8) live.Updates++;
            if (!live.Playback.Active) sideReactionLeaving = 0;
        }
    }

    static void EndSideReaction()
    {
        bool another = sideReactions.Next(Raylib.GetTime());
        if (another) BeginSideReaction();
        else StopSideReactions();
    }

    static void SpeakBeside(uint request) =>
        sideVoiceStarted = presentation.Style.PlayJoeyVoice && duelAudio?.PlayActivationReactionVoice(request) == true;

    /// <summary>Between frames, with no other render target bound: the face as it is now. It is put together in whole pixels of the original,
    /// whose layers have hard edges, and smoothed as one picture when it is drawn.</summary>
    static void ComposeSidePanel()
    {
        if (screen != "duel" || sideReactions.Current is not { Bank: { } bank, Playback: { Counter: > 0 } playback } live) return;
        var face = ReactionFrame.Face(bank.Reaction);
        int scale = Math.Max(1, (int)MathF.Ceiling(ReactionFrame.Width * canvasZoom / face.Width));
        if (sidePanel is not { } made || made.Texture.Width != face.Width * scale || made.Texture.Height != face.Height * scale)
        {
            UnloadSidePanel();
            made = Raylib.LoadRenderTexture(face.Width * scale, face.Height * scale);
            Raylib.SetTextureFilter(made.Texture, TextureFilter.Bilinear);
            sidePanel = made;
        }
        var target = made;
        Raylib.BeginTextureMode(target);
        Raylib.ClearBackground(new Color(12, 14, 20, 255));
        Raylib.BeginMode2D(new Camera2D { Zoom = scale, Target = new(bank.Origin.X + face.X, bank.Origin.Y + face.Y) });
        DrawReactionBust(bank, playback.Counter, liveReactionScene, live.VoiceUpdates);
        Raylib.EndMode2D();
        Raylib.EndTextureMode();
    }

    static void UnloadSidePanel()
    {
        if (sidePanel is { } made) Raylib.UnloadRenderTexture(made);
        sidePanel = null;
    }

    static void DrawSideReaction()
    {
        if (sideReactions.Current is not { Bank: not null, Playback.Counter: > 0 } || sidePanel is not { } panel) return;
        using var canvas = new CanvasShift(-canvasShift);
        // By the opponent's Spells and Traps, towards the border of the screen: his monsters stay in sight.
        const int top = 68, margin = 8;
        float update = sideReactionUpdates + (float)UpdateFraction(sideReactionClock);
        float outside = ReactionFrame.Outside(update, sideReactionLeaving is { } gone ? ReactionFrame.Out - gone - (float)UpdateFraction(sideReactionClock) : null);
        var at = new Vector2(logicalWidth - margin - ReactionFrame.Width + outside * (ReactionFrame.Width + 2 * margin), top);
        var corners = ReactionFrame.Corners(at);
        // Someone looking at the cards under it sees through it.
        bool over = Raylib.CheckCollisionPointRec(mouse, new(at.X, at.Y, ReactionFrame.Width, ReactionFrame.Height));
        byte alpha = over ? (byte)70 : (byte)255;
        var middle = new Vector2(at.X + ReactionFrame.Width / 2f, at.Y + ReactionFrame.Height / 2f);
        Vector2[] Grown(float by) => [.. corners.Select(corner => corner + new Vector2(MathF.Sign(corner.X - middle.X), MathF.Sign(corner.Y - middle.Y)) * by)];
        DrawSideQuad([.. Grown(3).Select(corner => corner + new Vector2(4, 5))], null, new Color(0, 0, 0, alpha * 90 / 255));
        DrawSideQuad(Grown(3), null, new Color(14, 16, 24, (int)alpha));
        DrawSideQuad(Grown(2), null, new Color(248, 246, 238, (int)alpha));
        DrawSideQuad(corners, panel.Texture, new Color(255, 255, 255, (int)alpha));
    }

    /// <summary>The corners from the top left, clockwise on the screen. The picture keeps its place under a slanted outline.</summary>
    static void DrawSideQuad(Vector2[] corners, Texture2D? texture, Color tint)
    {
        float left = corners.Min(c => c.X), top = corners.Min(c => c.Y), width = corners.Max(c => c.X) - left, height = corners.Max(c => c.Y) - top;
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(texture?.Id ?? Rlgl.GetTextureIdDefault());
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        foreach (int i in new[] { 0, 3, 2, 1 })
        {
            // A render target is upside down.
            if (texture is not null) Rlgl.TexCoord2f((corners[i].X - left) / width, 1 - (corners[i].Y - top) / height);
            else Rlgl.TexCoord2f(0, 0);
            Rlgl.Vertex2f(corners[i].X, corners[i].Y);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}

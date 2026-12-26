using System.Numerics;
using YAMI.AI;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E7: the opponent's reactions beside the duel, in a small panel somewhere on their side of the table where it hides no card (E22). Nothing waits for them. The persona chooses them as always
// (LiveActivationReaction.cs); only where and when they are seen changes. Kaiba's and Yugi's scenes for one card (CharacterCutInScreen.cs) come here
// too; Joey's two summon cut-ins stay as they are.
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
        // The word for a card of his own does not wait for a remark to end: it would be too late.
        if (reaction.CutIn is not null) StopSideReactions();
        if (sideReactions.Offer(reaction, reaction.HasPicture, Raylib.GetTime())) BeginSideReaction();
    }

    static void BeginSideReaction()
    {
        if (sideVoiceStarted) duelAudio?.StopOpeningVoice();
        (sideReactionUpdates, sideReactionLeaving, sideVoiceStarted, sidePlace, sidePlaceUpdate, sidePlaceSettled) = (0, null, false, null, 0, 0);
        sideReactionClock.Reset();
    }

    static void StopSideReactions()
    {
        if (sideReactions.Current is not null && sideVoiceStarted) duelAudio?.StopOpeningVoice();
        sideReactions.Clear();
        (sideReactionUpdates, sideReactionLeaving, sideVoiceStarted, sidePlace, sidePlaceUpdate, sidePlaceSettled) = (0, null, false, null, 0, 0);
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
            if (live.CutIn is { } cutIn)
            {
                // The scene's own steps, from where he stands in place; the dim around them is left out.
                if (++live.Updates >= cutIn.Steps.Count || cutIn.Steps[live.Updates].Counter < 0) sideReactionLeaving = 0;
                else if (cutIn.Steps[live.Updates].Sound is > 0 and var line && line != CharacterCutIn.StartSound) SpeakBeside(line);
                continue;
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

    static void SpeakBeside(uint request)
    {
        sideVoiceStarted = presentation.Style.PlayJoeyVoice && PlayOpponentVoice(request);
        if (reactionLog) Console.WriteLine($"[voice] {request:x} {(sideVoiceStarted ? "plays" : "silent")} at {Raylib.GetTime():0.00}");
    }

    /// <summary>Between frames, with no other render target bound: the face as it is now. It is put together in whole pixels of the original,
    /// whose layers have hard edges, and smoothed as one picture when it is drawn.</summary>
    static void ComposeSidePanel()
    {
        if (screen != "duel" || sideReactions.Current is not { HasPicture: true } live || live.Bank is not null && live.Playback.Counter == 0) return;
        var face = live.Bank is { } bust ? ReactionFrame.Face(bust.Character.Id, bust.Reaction) : ReactionFrame.Face(live.CutIn!.Value.Scene.Character.Id, live.Request.Reaction);
        var origin = live.Bank?.Origin ?? default;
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
        Raylib.BeginMode2D(new Camera2D { Zoom = scale, Target = new(origin.X + face.X, origin.Y + face.Y) });
        if (live.Bank is { } bank) DrawReactionBust(bank, live.Playback.Counter, liveReactionScene, live.VoiceUpdates);
        else DrawCutInFace(live.CutIn!.Value, live.Updates, face);
        Raylib.EndMode2D();
        Raylib.EndTextureMode();
    }

    static void UnloadSidePanel()
    {
        if (sidePanel is { } made) Raylib.UnloadRenderTexture(made);
        sidePanel = null;
    }

    /// <summary>What a reaction should not hide, in the table's own coordinates.</summary>
    static List<System.Drawing.RectangleF> CardsOnTheTable()
    {
        var covered = new List<System.Drawing.RectangleF>();
        void Add(Rectangle at) => covered.Add(new(at.X, at.Y, at.Width, at.Height));
        for (int player = 0; player < 2; player++)
        {
            bool near = player == ViewPlayer;
            int hand = VisibleHand(player).Count;
            for (int slot = 0; slot < hand; slot++) Add(DrawnHandBounds(player, slot, hand));
            for (int zone = 0; zone < 5; zone++)
            {
                if (duel.Monsters[player, zone] is not null) Add(ZoneBounds(player, zone, false));
                if (duel.Spells[player, zone] is not null) Add(ZoneBounds(player, zone, true));
            }
            if (duel.FieldSpells[player] is not null) Add(FieldZoneBounds(player));
            if (VisibleGraveCount(player) > 0) Add(ToRectangle(NativeDuelLayout.GraveBounds(near)));
            if (VisibleDeckCount(player) > 0) Add(ToRectangle(NativeDuelLayout.DeckBounds(near)));
            if (duel.FusionDeck(player).Count > 0) Add(ToRectangle(NativeDuelLayout.FusionDeckBounds(near)));
            if (near) Add(BanishedPileBounds(near));
        }
        return covered;
    }

    static ReactionPlace? sidePlace;
    /// <summary>Since when it is there, and until when nobody looks for a better place.</summary>
    static int sidePlaceUpdate, sidePlaceSettled;

    /// <summary>A place drawn by lot among those that hide no card, on the side of who reacts. If one lands under the picture later, it jumps somewhere else.</summary>
    static ReactionPlace SideReactionPlace(int side)
    {
        const int settle = 15; // no jumping about faster than this
        const float touched = 0.08f; // of the picture: a card's edge under it is no reason to jump
        var covered = CardsOnTheTable();
        covered.AddRange(cardsShownLarge);
        if (sidePlace is { } place && (sideReactionLeaving is not null || sideReactionUpdates < sidePlaceSettled || place.Cost(covered) <= touched * ReactionFrame.Width * ReactionFrame.Height * place.Size * place.Size)) return place;
        // The bricks on the right of a wide screen are as good a place as the table.
        var table = new System.Drawing.RectangleF(DuelLayout.NativeTableLeft, 0, Math.Max(DuelLayout.TableWidth, logicalWidth - canvasShift - DuelLayout.NativeTableLeft), DuelLayout.Height);
        var better = Enumerable.Range(0, DatGraphics.PhaseButtons.Length).Select(i => DuelSurfaceLayout.PhaseButton(i)).Select(at => new System.Drawing.RectangleF(at.X, at.Y, at.Width, at.Height)).ToArray();
        var next = ReactionPlace.Choose(ReactionPlace.Half(table, near: side == ViewPlayer), covered, (sidePlace ?? lastSidePlace)?.Middle, Random.Shared, better);
        sidePlaceSettled = sideReactionUpdates + settle;
        if (sidePlace is { } here && next.Cost(covered) > 0 && here.Cost(covered) <= next.Cost(covered) * 1.5f) return here;
        (sidePlace, sidePlaceUpdate) = (next, sideReactionUpdates);
        lastSidePlace = next;
        return next;
    }
    static ReactionPlace? lastSidePlace;

    static void DrawSideReaction()
    {
        if (sideReactions.Current is not { HasPicture: true } current || current.Bank is not null && current.Playback.Counter == 0 || sidePanel is not { } panel) return;
        var place = SideReactionPlace(current.Side);
        float fraction = (float)UpdateFraction(sideReactionClock), since = sideReactionUpdates - sidePlaceUpdate + fraction;
        float size = place.Size * ReactionFrame.Growth(since, sideReactionLeaving is { } gone ? ReactionFrame.Out - gone - fraction : null);
        if (size <= 0.02f) return;
        var corners = ReactionFrame.Corners(place.Middle, size, place.Tilt);
        // Someone looking at the cards under it sees through it.
        bool over = Raylib.CheckCollisionPointRec(mouse, new(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Max(c => c.X) - corners.Min(c => c.X), corners.Max(c => c.Y) - corners.Min(c => c.Y)));
        byte alpha = over ? (byte)70 : (byte)255;
        // The border is a little more than the picture all around.
        Vector2[] Grown(float by) => [.. corners.Select((corner, i) => corner + by * (Vector2.Normalize(corner - corners[(i + 1) % 4]) + Vector2.Normalize(corner - corners[(i + 3) % 4])))];
        DrawSideQuad([.. Grown(3).Select(corner => corner + new Vector2(4, 5))], null, new Color(0, 0, 0, alpha * 90 / 255));
        DrawSideQuad(Grown(3), null, new Color(14, 16, 24, (int)alpha));
        DrawSideQuad(Grown(2), null, new Color(248, 246, 238, (int)alpha));
        DrawSideQuad(corners, panel.Texture, new Color(255, 255, 255, (int)alpha));
    }

    /// <summary>The corners from the top left, clockwise on the screen. The picture turns with its outline, which cuts its edges.</summary>
    static void DrawSideQuad(Vector2[] corners, Texture2D? texture, Color tint)
    {
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(texture?.Id ?? Rlgl.GetTextureIdDefault());
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        var seen = ReactionFrame.Corners(new(ReactionFrame.Width / 2f, ReactionFrame.Height / 2f), 1, 0);
        foreach (int i in new[] { 0, 3, 2, 1 })
        {
            // A render target is upside down.
            if (texture is not null) Rlgl.TexCoord2f(seen[i].X / ReactionFrame.Width, 1 - seen[i].Y / ReactionFrame.Height);
            else Rlgl.TexCoord2f(0, 0);
            Rlgl.Vertex2f(corners[i].X, corners[i].Y);
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }
}

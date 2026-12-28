using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    enum ActivationStage { Travel, Reveal, Showcase, Glow }

    static readonly PresentationSequence<ActivationStage> activation = new();
    static readonly PresentationTickClock activationClock = new();
    static int[] effectCosine = NativeCosineCapture.GenerateTable();
    static string effectCosineSource = "native-equivalent-generated";
    static Card? activationCard;
    static CardBounds activationBounds, activationOrigin;
    static int activationCategory;
    static bool activationNearSide, activationInDefense;
    static bool activationReactionPending;
    static bool ActivationBusy => activation.Current is not null;

    static CardBounds ToCardBounds(Rectangle rect) =>
        new((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);

    static void BeginCardActivation(Card card, Rectangle zone, Rectangle? origin = null, bool nearSide = true,
        bool revealFromField = false)
    {
        activationNearSide = nearSide;
        ShowActivatedDetail(card);
        BeginActivation(ToCardBounds(zone), 0, card, origin, revealFromField);
    }

    static void BeginSpellActivation(int centerX, int centerY, int category, bool inDefense = false)
    {
        const int width = 66, height = 88;
        BeginActivation(new(centerX - width / 2, centerY - height / 2, width, height), category);
        activationInDefense = inDefense;
    }

    static void BeginMonsterActivation(int side, int slot)
    {
        var center = NativeDuelLayout.MonsterCenter(slot, side == ViewPlayer);
        BeginSpellActivation(center.X, center.Y, category: 1, inDefense: slot is >= 0 and < 5 && duel.DefensePosition[side, slot]);
    }

    /// <summary>The white card of the glow lies down with a monster in Defense Position (004503E0).</summary>
    static CardBounds ActivationPlate() =>
        DuelCardLayout.InTransit(DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(activationBounds)), activationNearSide, activationInDefense, false).Bounds;

    static void BeginActivation(CardBounds zone, int category, Card? card = null, Rectangle? origin = null,
        bool revealFromField = false)
    {
        StopSpellActivation();
        if (!presentation.Style.PlayAnimations) return;
        activationCard = card;
        activationBounds = zone;
        activationCategory = category;
        activationInDefense = false;
        if (origin is { } from)
        {
            activationOrigin = ToCardBounds(from);
            // A Spell from the hand: 0xCF + 0x72 run 2 updates longer than the App's travel + reaction + glow in all 22
            // samples of the eight probes (77/78 and 154/155 against 75 and 151), the summon's later effect start.
            activation.Enqueue(ActivationStage.Travel, NativePlacementTravel.ObservedEffectStartOffset(set: false));
        }
        else if (revealFromField && card is not null)
            activation.Enqueue(ActivationStage.Reveal, NativePlacementTravel.DescriptorCommitUpdates);
        if (card is { IsMonster: false } && ExtraAnimations) activation.Enqueue(ActivationStage.Showcase, ActivationShowcase.Updates);
        activation.Enqueue(ActivationStage.Glow, NativeActivationTimeline.QueueUpdates);
    }

    static void StopSpellActivation()
    {
        activation.Clear();
        activationClock.Reset();
        activationCard = null;
        activationReactionPending = false;
    }

    static void AdvanceSpellActivation(TimeSpan elapsed)
    {
        if (!ActivationBusy) return;
        if (activationClock.Advance(elapsed,presentation.Style)==0 ||
            activation.Current is not { } step) return;
        if (step.Kind == ActivationStage.Glow && activationReactionPending)
        {
            activationReactionPending = false;
            BeginPlayerActivationReaction();
            return;
        }
        // One observable Update per Draw. In CF the move cue precedes the
        // first travel update; 72 requests magic_active on its first Update.
        // Do not cross stages in one catch-up batch or consume their cues.
        if (activation.ElapsedUpdates==0 && step.Kind == ActivationStage.Glow)
            AddLight(LightBurst.Activation, ToRectangle(ActivationPlate()));
        if (activation.ElapsedUpdates==0)
            PlayDuelSound(step.Kind switch
            {
                ActivationStage.Travel => DuelSoundCue.CardMove,
                ActivationStage.Reveal => DuelSoundCue.CardOpen,
                ActivationStage.Showcase => DuelSoundCue.CardMove,
                _ => DuelSoundCue.Activation
            });
        if (step.Kind == ActivationStage.Showcase && activation.ElapsedUpdates == ActivationShowcase.Rise)
            AddLight(LightBurst.Summon, new(showcaseCenter.X - LargeCardWidth / 2, showcaseCenter.Y - LargeCardHeight / 2, LargeCardWidth, LargeCardHeight));
        activation.Advance(1);
        if (!ActivationBusy) activationCard = null;
    }

    static bool ActivationInFlight(Rectangle zone) =>
        activationCard is not null && ActivationBusy &&
        (liveActivationReaction is null || playerActivationReaction) &&
        activationBounds == ToCardBounds(zone);

    static void DrawSpellActivation()
    {
        if (activation.Current is not { } step ||
            liveActivationReaction is not null && !playerActivationReaction) return;

        var scratch = activationBounds;
        if (activationCard is { } card)
        {
            // A spent spell can already be in the graveyard. This is only its visual copy.
            var portrait = DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(scratch));
            if (step.Kind == ActivationStage.Travel)
            {
                // CF uses the same 00418B60 interpolation as hand placement.
                var pose=SmoothTravel(activation.ElapsedUpdates,ActivationTravelClock,update=>
                    NativePlacementTravel.Sample(activationOrigin,portrait,activationNearSide,false,false,update,effectCosine));
                DrawPlacementTravelCard(card,pose);
            }
            else if (step.Kind == ActivationStage.Reveal)
            {
                var pose=SmoothTravel(activation.ElapsedUpdates,ActivationTravelClock,update=>
                    NativePlacementTravel.SampleFieldReveal(portrait,activationNearSide,update,effectCosine));
                DrawPlacementTravelCard(card,pose);
            }
            else if (step.Kind == ActivationStage.Showcase) DrawActivationShowcase(card, portrait, activationNearSide);
            else DrawDuelCard(card, DuelCardLayout.InTransit(portrait, activationNearSide, false, false));
        }
        if (step.Kind != ActivationStage.Glow || activationReactionPending ||
            playerActivationReaction) return;

        // The effect ends after 17 samples; 72 keeps the queue for 3 more updates.
        int counter = activation.ElapsedUpdates * NativeActivationTimeline.UpdateIncrement;
        if (counter >= NativeActivationTimeline.ActiveUntilExclusive) return;
        var frame = NativeActivationFrame.FromCounter(counter, activationCategory, effectCosine);
        DrawActivationSprite(frame.Lower);
        // 00450260 fills a card-sized scratch with 0xFFFFFF; 004505D0 draws it centred
        // with intensity cos >> 9. Linear alpha here; the native blend is not verified.
        var scratchCard = ActivationPlate();
        Raylib.DrawRectangle(scratchCard.X, scratchCard.Y, scratchCard.Width, scratchCard.Height,
            new Color(255, 255, 255, Math.Clamp(frame.Scratch.Opacity, 0, 255)));
        DrawActivationSprite(frame.Upper);
    }

    static void DrawActivationSprite(NativeActivationPass pass)
    {
        if (pass.Opacity <= 0 || pass.ScaleFixed16 <= 0) return;
        var texture = graphics.Texture(ActivationSpriteNames.At(pass.ResourceIndex));
        float scale = pass.ScaleFixed16 / 65536.0f;
        float width = texture.Width * scale, height = texture.Height * scale;
        Raylib.DrawTexturePro(texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(activationBounds.X + activationBounds.Width / 2f,
                activationBounds.Y + activationBounds.Height / 2f, width, height),
            new Vector2(width / 2, height / 2),
            pass.RotationIndex * (360.0f / 512.0f),
            new Color(255, 255, 255, Math.Clamp(pass.Opacity, 0, 255)));
        // Raylib's alpha blend differs from the original CPU raster's two
        // integer divisions and color-key semantics. Visual parity unverified.
    }
}

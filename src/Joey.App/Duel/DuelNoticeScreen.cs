using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Native 0x73 (00406F70 -> 00450730): the card whose automatic effect starts comes up large in the middle of the board, with the
    // activation glow, although it is not on the field: Graverobber before its damage, Crush Card before a draw it watches, Lightforce
    // Sword giving its card back. The queue waits 35 updates (NativeCommandPacing.AutomaticEffectNoticeUpdates); the effect takes 33.
    static Card? noticeCard;
    static NativeAlternativeActivationTimeline noticeTimeline = new();
    static readonly PresentationTickClock noticeClock = new();

    static void BeginAutomaticNotice(Card? card)
    {
        if (card is null || !presentation.Style.PlayAnimations) return;
        noticeCard = card;
        noticeTimeline = new();
        noticeClock.Reset();
    }

    static void StopAutomaticNotice() => noticeCard = null;

    static void AdvanceAutomaticNotice(TimeSpan elapsed)
    {
        if (noticeCard is null) return;
        for (int updates = noticeClock.Advance(elapsed, presentation.Style); updates > 0 && noticeTimeline.Active; updates--)
            if (noticeTimeline.AdvanceNativeUpdate() is not null) PlayDuelSound(DuelSoundCue.Activation);
        if (!noticeTimeline.Active) noticeCard = null;
    }

    static void DrawAutomaticNotice()
    {
        if (noticeCard is not { } card || noticeTimeline.Sample(LargeCardWidth, LargeCardHeight, card.IsMonster ? 1 : 0, effectCosine) is not { } frame) return;
        if (frame.CardBounds is { Width: > 0 } bounds && frame.CardIntensity > 0)
        {
            var (texture, upsideDown) = LargeCard(card);
            Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, upsideDown ? -texture.Height : texture.Height),
                ToRectangle(bounds), default, 0, new Color(255, 255, 255, Math.Clamp(frame.CardIntensity, 0, 255)));
        }
        if (frame.Glow is not { } glow) return;
        DrawAltGlow(glow.Lower);
        var scratch = frame.ScratchBounds;
        Raylib.DrawRectangle(scratch.X, scratch.Y, scratch.Width, scratch.Height, new Color(255, 255, 255, Math.Clamp(glow.Scratch.Opacity, 0, 255)));
        DrawAltGlow(glow.Upper);
    }
}

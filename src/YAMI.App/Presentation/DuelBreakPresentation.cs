using YAMI.Core;
using YAMI.LookAndFeel;
using System.Text;

static partial class Game
{
    static string? liveBreakShine;
    static readonly List<BreakDestruction> breakTails = [];
    static readonly PresentationTickClock breakTailClock = new();

    static void ConfigureLiveBreak(Archive archive)
    {
        liveBreakShine = null;
        try
        {
            var resource = NativeBreakResources.Parse(
                Encoding.Latin1.GetString(archive.Read(NativeBreakResources.Manifest)),
                archive.Entries.Select(e=>e.Name));
            var info = BitmapInfo.Read(archive.Read(resource));
            if (info.Width != NativeBreakResources.ShineWidth || info.Height != NativeBreakResources.ShineHeight)
                throw new InvalidDataException("Unexpected Break bitmap dimensions.");
            liveBreakShine = resource;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            Console.Error.WriteLine("[break] retaining explosion fallback: " + ex.Message);
        }
    }

    static BreakDestruction? TryCreateLiveBreak(DuelMonsterDestruction monster) =>
        TryCreateLiveBreak(monster.Cause, monster.Card,
            NativeLiveBreak.MonsterTarget(monster.Player,monster.Zone,monster.FaceDown,monster.Defense));

    static BreakDestruction? TryCreateLiveBreak(DuelSpellTrapDestruction removal) =>
        TryCreateLiveBreak(removal.Cause, removal.Card, NativeLiveBreak.FieldTarget(removal.Player,
            removal.Zone == SpellTrapTargetRules.FieldZone ? 10 : 5 + removal.Zone, removal.FaceDown));

    static BreakDestruction? TryCreateLiveBreak(RemovalCause cause, Card card, NativeBreakFieldTarget target)
    {
        // Default visual policy supported by the native producer split.
        // Individual exceptional routes can override later, with evidence.
        if (cause != RemovalCause.EffectDestruction || liveBreakShine is not { } shine) return null;
        bool hidden = (target.Descriptor & 0x8000) == 0;
        string? resource = hidden ? DatGraphics.MiniCardBack : graphics.Artwork.MiniFor(card);
        if (resource is null) return null;
        return new(card,target,ViewPlayer,resource,shine,new());
    }

    enum HandMoveVisual { None, Travel, Break }

    /// <summary>What the original shows for a card that enters or leaves a hand. From the hand to the Graveyard it has one routine, whatever the
    /// reason (00575AF0: 0x8E, a travel), and another for a card destroyed there (0x79, which breaks it in place). A resolved Spell leaves from
    /// its zone and a removed card has its own travel. Back to the Deck or to the other hand it travels too (filmed 28/12/2026).</summary>
    static HandMoveVisual HandMoveShown(DuelHandTransfer move) => move switch
    {
        { From: DuelZone.Hand, Cause: RemovalCause.EffectDestruction } => HandMoveVisual.Break,
        { From: DuelZone.Hand, Cause: RemovalCause.Resolved } => HandMoveVisual.None,
        { From: DuelZone.Hand, To: DuelZone.Graveyard or DuelZone.Deck or DuelZone.Hand } or { From: not DuelZone.Hand, To: DuelZone.Hand } => HandMoveVisual.Travel,
        _ => HandMoveVisual.None
    };

    static void QueueHandBreak(DuelHandTransfer move, CardBounds place)
    {
        // Filmed in the original (replaycomrelinquishe 327): as large as in the hand, and the opponent's as a card back.
        if (TryCreateLiveBreak(RemovalCause.EffectDestruction, move.Card, NativeLiveBreak.FieldTarget(move.Player, 0, faceDown: move.Player != ViewPlayer)) is { } effect)
            QueueCardEffect(effect with { Place = place }, NativeLiveBreak.BlockingUpdates);
    }

    /// <summary>A card destroyed in a Deck (Chain Destruction: 0x79 with region 0D) breaks on the pile, as a card back.</summary>
    static void QueueDeckBreak(int side, Card card)
    {
        var place = PileTravelBounds(NativeDuelLayout.DeckBounds(side == ViewPlayer), VisibleDeckCount(side) + 1);
        if (TryCreateLiveBreak(RemovalCause.EffectDestruction, card, NativeLiveBreak.FieldTarget(side, 0, faceDown: true)) is { } effect)
            QueueCardEffect(effect with { Place = place }, NativeLiveBreak.BlockingUpdates);
    }

    static void DrawPendingBreakCard(BreakDestruction broken)
    {
        if (broken.Place is not null) return;
        var target = broken.Target;
        int zone = target.FieldZone;
        var cardZone = zone < 5 ? DuelCardZone.Monster : zone < 10 ? DuelCardZone.Spell : DuelCardZone.Field;
        DrawDuelCard(broken.Card,DuelCardLayout.OnBoard(cardZone,target.Side==broken.Perspective,zone%5,
            (target.Descriptor&0x4000)!=0,(target.Descriptor&0x8000)==0));
    }

    static void AdvanceBreakTails(TimeSpan elapsed)
    {
        if (breakTails.Count == 0) return;
        if (!presentation.Style.PlayAnimations)
        {
            breakTails.Clear();
            breakTailClock.Reset();
            return;
        }
        int updates = breakTailClock.Advance(elapsed,presentation.Style);
        foreach (var tail in breakTails)
            for (int i=0;i<updates && tail.Timeline.Active;i++)
                tail.Timeline.AdvanceNativeUpdate();
        breakTails.RemoveAll(tail=>!tail.Timeline.Active);
    }

    static void DrawLiveBreak(BreakDestruction broken)
    {
        var card = graphics.Texture(broken.CardPath);
        // Match the live board's orientation for the captured perspective.
        // Native break-bank orientation vs the original still requires a
        // paired capture (the isolated review exposes the raw bit convention).
        var center = broken.Place is { } place ? DuelCardLayout.FrameCenter(place) : broken.Target.Center(broken.Perspective);
        if (NativeBreakFieldReview.Sample(broken.Timeline,center,broken.Target.Descriptor,broken.Perspective,
            broken.Place?.Width ?? card.Width,broken.Place?.Height ?? card.Height,effectCosine) is { } frame)
            DrawBreakFrame(frame,broken.CardPath,broken.ShinePath,
                broken.CardPath==DatGraphics.MiniCardBack?null:broken.Card,broken.Place);
    }
}

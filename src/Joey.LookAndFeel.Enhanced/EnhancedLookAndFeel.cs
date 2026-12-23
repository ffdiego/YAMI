using Joey.Core;
using Joey.LookAndFeel.Enhanced.Board;
using Joey.LookAndFeel.Enhanced.CardFaces;

namespace Joey.LookAndFeel.Enhanced;

/// <summary>
/// Opt-in look and feel that is NOT the native presentation (App flag <c>--enhanced</c>).
/// Command order is unchanged; cues run at <see cref="FastLookAndFeel"/>'s doubled speed by default
/// (maintainer's choice, 11/12/2026), and resources are replaced. The App renders the 800×600 scene at up to <see cref="MaxCanvasScale"/>
/// times the logical resolution so that high-definition resources reach the screen, and asks
/// <see cref="CreateCardFaces"/> for the card faces. Subclass and override either to customize.
/// </summary>
public class EnhancedLookAndFeel : DuelLookAndFeel
{
    public override string Name => "Enhanced";
    public override double Speed => SpeedOverride;
    /// <summary>Speed multiplier over Classic; 2.0 matches <see cref="FastLookAndFeel"/>.</summary>
    public double SpeedOverride { get; init; } = 2.0;
    public override bool PlayJoeyVoice => !MuteJoey;

    /// <summary>App flag --mute-joey together with --enhanced.</summary>
    public bool MuteJoey { get; init; }

    /// <summary>Largest supersampling factor of the logical 800×600 canvas (1 keeps the native canvas).</summary>
    public virtual float MaxCanvasScale => 4f;

    /// <summary>Directory with the cropped artwork downloaded by <c>Joey.Tools hd-art fetch</c>.</summary>
    public virtual string ArtworkDirectory { get; init; } = HdArtworkStore.DefaultDirectory;

    /// <summary>
    /// Loose sprites that take precedence over data.dat entries of the same path (default <c>data/</c> in the
    /// working directory, App flag <c>--data-overlay=DIR</c>). Files are the decoded entries, as
    /// <c>Joey.Tools dat extract</c> writes them; see <see cref="OverridesResource"/>.
    /// </summary>
    public virtual string SpriteOverlayDirectory { get; init; } = "data";

    /// <summary>Which DAT entries the overlay may replace: sprites (BMP and YGA).</summary>
    public virtual bool OverridesResource(string name) =>
        name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".yga", StringComparison.OrdinalIgnoreCase);

    public virtual ResourceOverlay CreateResourceOverlay() => new(SpriteOverlayDirectory, OverridesResource);

    /// <summary>
    /// Printed-card frames, icons and fonts downloaded by <c>Joey.Tools card-template fetch</c> (App flag
    /// <c>--card-template=DIR</c>). Without a complete template the faces keep their procedural frame.
    /// </summary>
    public virtual string CardTemplateDirectory { get; init; } = CardTemplate.DefaultDirectory;

    /// <summary>E13: the high-definition cards can be read, so there are layouts that show them large.</summary>
    public override IReadOnlyList<DuelLayout> Layouts { get; } =
        [new ClassicDuelLayout(), new TallCardDuelLayout(), new FullCardDuelLayout(), new FloatingCardDuelLayout(), new LargeTextDuelLayout()];

    /// <summary>The same faces at twice the size, for the one card shown as tall as the screen.</summary>
    public virtual CardFaceRenderer CreateLargeCardFaces() =>
        new(new HdArtworkStore(ArtworkDirectory), new CardTemplate(CardTemplateDirectory)) { Scale = 2, Capacity = 12 };

    /// <summary>The card face renderer; the App owns and disposes the returned instance.</summary>
    public virtual CardFaceRenderer CreateCardFaces() =>
        new(new HdArtworkStore(ArtworkDirectory), new CardTemplate(CardTemplateDirectory));
}

using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;

// E11: scenes the original does not have. They hold the queue as a reaction of Joey does, so they are never on in a
// replay-timing run.
static partial class Game
{
    const int LargeCardWidth = 200, LargeCardHeight = 290;
    static readonly Vector2 showcaseCenter = new(525, 296); // the middle of the table

    static bool ExtraAnimations => (playerOptions.ExtraAnimations ?? enhanced is not null && enhancedView) && replayFrameElapsed is null;

    sealed class BattlePair(Card attacker, int side, Card defender)
    {
        public Card Attacker { get; } = attacker;
        public int Side { get; } = side;
        public Card Defender { get; } = defender;
    }

    sealed record BattleScene(BattlePair Pair, bool AttackerLost, bool DefenderLost, CardShards AttackerShards, CardShards DefenderShards) : CardEffect;

    /// <summary>The battle in progress, until its scene is queued.</summary>
    static BattlePair? battlePair;

    static void RememberBattle(int side, int source, int target)
    {
        battlePair = ExtraAnimations && target is >= 0 and < 5 && duel.Monsters[side, source] is { } attacker &&
            duel.Monsters[1 - side, target] is { } defender ? new(attacker, side, defender) : null;
    }

    /// <summary>Before the first monster a battle destroyed leaves the table: both cards, and what became of them.</summary>
    static void QueueBattleScene(DuelMonsterDestruction lost)
    {
        if (battlePair is not { } pair || lost.Cause != RemovalCause.BattleDestruction ||
            !ReferenceEquals(lost.Card, pair.Attacker) && !ReferenceEquals(lost.Card, pair.Defender)) return;
        battlePair = null;
        bool Gone(Card card) => ReferenceEquals(lost.Card, card) || duel.MarkedByBattle(card);
        float towardsRight = pair.Side == ViewPlayer ? 1 : -1;
        QueueCardEffect(new BattleScene(pair, Gone(pair.Attacker), Gone(pair.Defender),
            new(Random.Shared, new(-towardsRight, 0)), new(Random.Shared, new(towardsRight, 0))), BattleShowcase.Updates);
    }

    /// <summary>A large card's image: the HD face when there is one, else the original's.</summary>
    static (Texture2D Texture, bool UpsideDown) LargeCard(Card card) =>
        ActiveCardFaces is { } faces && faces.TryTexture(card, out var face) ? (face, true)
            : (graphics.Texture(DuelArtworkPolicy.Require(card, graphics.Artwork.For(card), false)), false);

    static void DrawFloatingCard(Card card, Vector2 center, float scale, float degrees, float opacity)
    {
        var (texture, upsideDown) = LargeCard(card);
        float width = LargeCardWidth * scale, height = LargeCardHeight * scale;
        var shadow = new Rectangle(center.X + 26 * scale, center.Y + 34 * scale, width, height);
        Raylib.DrawRectanglePro(shadow, new Vector2(width / 2, height / 2), degrees, new Color(0, 0, 0, (int)(90 * opacity * scale)));
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, upsideDown ? -texture.Height : texture.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2, height / 2), degrees, new Color(255, 255, 255, (int)(255 * opacity)));
    }

    static void DrawActivationShowcase(Card card, CardBounds zone, bool nearSide)
    {
        float update = activation.ElapsedUpdates + (float)UpdateFraction(ActivationTravelClock), lift = ActivationShowcase.Lift(update);
        var from = new Vector2(zone.X + zone.Width / 2f, zone.Y + zone.Height / 2f);
        Raylib.DrawRectangle(0, 0, 800, 600, new Color(0, 0, 0, (int)(90 * lift)));
        float small = zone.Width / (float)LargeCardWidth;
        // The opponent's card turns to the player on its way.
        DrawFloatingCard(card, Vector2.Lerp(from, showcaseCenter, lift), small + (1 - small) * lift, nearSide ? 0 : 180 * (1 - lift), 1);
    }

    static void DrawBattleScene(BattleScene scene, float update)
    {
        float presence = BattleShowcase.Presence(update), outside = BattleShowcase.Outside(update);
        Raylib.DrawRectangle(0, 0, 800, 600, new Color(0, 0, 0, (int)(150 * presence)));
        const float scale = 0.95f, apart = 132;
        float attackerSide = scene.Pair.Side == ViewPlayer ? -1 : 1; // the player's card on the left
        var shake = BattleShowcase.Flash(update) * 7 * new Vector2(MathF.Sin(update * 2.7f), MathF.Cos(update * 3.9f));
        Vector2 Place(float side, float forward) => showcaseCenter + shake + new Vector2(side * (apart + outside * 460) - side * forward * 74, 0);
        void Draw(Card card, Vector2 at, bool lost, CardShards shards)
        {
            float broken = BattleShowcase.Broken(update);
            if (!lost || broken <= 0) { DrawFloatingCard(card, at, scale, 0, lost ? 1 : presence); return; }
            DrawCardShards(card, at, scale, shards.At(broken));
        }
        // The attacker is over the other card when it strikes.
        Draw(scene.Pair.Defender, Place(-attackerSide, 0), scene.DefenderLost, scene.DefenderShards);
        Draw(scene.Pair.Attacker, Place(attackerSide, BattleShowcase.Lunge(update)), scene.AttackerLost, scene.AttackerShards);
        if (BattleShowcase.Flash(update) is > 0 and var flash)
            Raylib.DrawRectangle(0, 0, 800, 600, new Color(255, 250, 235, (int)(85 * flash)));
    }

    static void DrawCardShards(Card card, Vector2 center, float scale, IEnumerable<CardShard> shards)
    {
        var (texture, upsideDown) = LargeCard(card);
        float width = LargeCardWidth * scale, height = LargeCardHeight * scale;
        foreach (var shard in shards)
        {
            float top = upsideDown ? 1 - shard.Y - shard.Height : shard.Y;
            var source = new Rectangle(shard.X * texture.Width, top * texture.Height, shard.Width * texture.Width,
                shard.Height * texture.Height * (upsideDown ? -1 : 1));
            var size = new Vector2(shard.Width * width, shard.Height * height);
            Raylib.DrawTexturePro(texture, source, new Rectangle(center.X + shard.From.X * width, center.Y + shard.From.Y * height, size.X, size.Y),
                size / 2, shard.Degrees, new Color(255, 255, 255, (int)(255 * shard.Opacity)));
        }
    }
}

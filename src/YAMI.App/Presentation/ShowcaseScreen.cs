using System.Numerics;
using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.Motion;
using YAMI.LookAndFeel.Enhanced.Sprites;
using YAMI.LookAndFeel.Enhanced.Motion.Strikes;
using Raylib_cs;

// E11 and E12: scenes the original does not have. They hold the queue as a reaction of Joey does, so they are never on in a
// replay-timing run.
static partial class Game
{
    const int LargeCardWidth = 200, LargeCardHeight = 290;
    static readonly Vector2 showcaseCenter = new(525, 296); // the middle of the table

    static bool ExtraAnimations => (playerOptions.ExtraAnimations ?? enhanced is not null && enhancedView) && replayFrameElapsed is null;

    /// <summary>E12: battles are told by the large cards alone. The swords only mark who may attack and whom.</summary>
    static bool BattlesIn3D => ExtraAnimations && presentation.Style.PlayAnimations;

    sealed record BattleSceneCard(Card Card, int Side, bool Defense, int Power, bool Lost, CardShards Shards);

    sealed record BattleScene(BattleSceneCard Attacker, BattleSceneCard? Defender, bool Reveals, IReadOnlyList<DamageCommand> Damage, BattleStrike Strike) : CardEffect
    {
        public int Length => BattleShowcase.Length(Reveals);
    }

    /// <summary>The declared attack, from the attacker to its target, until its scene: someone may answer it.</summary>
    static BattleAim? battleAim;
    /// <param name="Target">The opponent's zone, or -1 for a direct attack.</param>
    sealed record BattleAim(int Side, int Source, int Target);
    /// <summary>The attacked Set monster, face-up for the rules but not on the table yet.</summary>
    static HiddenAttackTarget? sceneHiddenTarget;
    /// <summary>The Life Points this player loses were shown by the scene; the table does not show the number again.</summary>
    static readonly bool[] damageShownInScene = new bool[2];

    /// <summary>Monsters that broke in the scene and only wait for the rules to remove them.</summary>
    static readonly HashSet<Card> brokenInScene = new(ReferenceEqualityComparer.Instance);

    static bool BrokenInScene(int player, int zone) => brokenInScene.Count > 0 && duel.Monsters[player, zone] is { } card && brokenInScene.Contains(card);

    /// <summary>In its zone for the rules, but not drawn there: a Fusion still on its way, or a monster already broken.</summary>
    static bool MonsterHidden(int player, int zone) => FusionResultHidden(player, zone) || BrokenInScene(player, zone);

    static void ResetBattleScene()
    {
        brokenInScene.Clear();
        battleAim = null;
        sceneHiddenTarget = null;
        damageShownInScene.AsSpan().Clear();
    }

    static void KeepDefenderHidden(RevealBattleDefenderCommand command)
    {
        if (BattlesIn3D && MonsterSlot(command.Defender) is >= 0 and var slot) sceneHiddenTarget = CaptureHiddenAttackTarget(command.Side, slot);
    }

    /// <summary>Its effect takes the place of the battle (Blast Sphere): no scene will reveal it, so it turns up on the table.</summary>
    static void ShowDefenderInPlace(ShowCardEffectCommand command)
    {
        if (sceneHiddenTarget is not { } hidden || command.Source.Side != hidden.Player || MonsterSlot(command.Source) != hidden.Zone) return;
        sceneHiddenTarget = null;
        battleAim = null;
    }

    static int MonsterSlot(CardTarget monster) => Enumerable.Range(0, 5).FirstOrDefault(slot =>
        duel.TryCaptureCardTarget(monster.Side, DuelZone.Monster, slot, out var at) && at == monster, -1);

    /// <summary>The attack is marked as soon as it is declared. The Classic view shows it only after the answers, as the original.</summary>
    static void AimBattle(DuelCommand declaration)
    {
        if (!BattlesIn3D) return;
        battleAim = declaration switch
        {
            DeclareTargetedAttackCommand attack => new(attack.Side, MonsterSlot(attack.Attacker), MonsterSlot(attack.Defender)),
            DeclareDirectAttackCommand attack => new(attack.Side, MonsterSlot(attack.Attacker), -1),
            _ => null,
        };
        if (battleAim is { Source: < 0 }) battleAim = null;
    }

    static void DrawBattleAim()
    {
        // An attack that was stopped leaves no scene.
        if (queuedDuel?.IsBusy != true) { battleAim = null; sceneHiddenTarget = null; brokenInScene.Clear(); }
        if (battleAim is not { } aim) return;
        if (duel.Monsters[aim.Side, aim.Source] is not { } attacker) { battleAim = null; return; }
        bool near = aim.Side == ViewPlayer;
        int opacity = 200 + (int)(55 * MathF.Sin((float)Raylib.GetTime() * 6));
        void Sword(CardPoint from, CardPoint to) =>
            DrawEffectStamp(DatGraphics.AttackSword, from, NativeAttackFrame.AimRotation(to.X - from.X, to.Y - from.Y), 0x10000, opacity);
        Sword(NativeAttackFrame.SwordAnchor(aim.Source, near), aim.Target >= 0 ? NativeDuelLayout.MonsterCenter(aim.Target, !near) : NativeAttackFrame.DirectTarget(near));
        if (queuedDuel.PendingDecision is null) return;

        // The question covers the middle of the table: the two cards are shown over it, the player's on the left.
        const float scale = 0.48f;
        const int middle = 138, apart = 104;
        int side = near ? -1 : 1, center = (int)showcaseCenter.X;
        DrawFloatingCard(attacker, new(center + side * apart, middle), scale, 0, 1);
        if (aim.Target >= 0 && duel.Monsters[1 - aim.Side, aim.Target] is { } target)
        {
            var at = new Vector2(center - side * apart, middle);
            float degrees = duel.DefensePosition[1 - aim.Side, aim.Target] ? 90 : 0;
            if (duel.MonsterFaceDown[1 - aim.Side, aim.Target] && near) DrawTurningSceneCard(target, at, scale, 0, degrees);
            else DrawFloatingCard(target, at, scale, degrees, 1);
        }
        Sword(new(center, middle), new(center - side * 100, middle));
    }

    static void QueueBattleScene(BattleCalculationObservation battle)
    {
        battleAim = null;
        float right = battle.Attacker.Target.Side == ViewPlayer ? 1 : -1;
        BattleSceneCard? Fighter(BattleActorObservation actor, bool lost, float away) => duel.Monsters[actor.Target.Side, actor.Slot] is { } card
            ? new(card, actor.Target.Side, actor.Defense, actor.Defense ? actor.DefenseValue : actor.Attack, lost, new(Random.Shared, new(away, 0))) : null;
        var defender = battle.Defender is { } attacked ? Fighter(attacked, battle is { DefenderRemoved: true, FlipFollows: false }, right) : null;
        if (Fighter(battle.Attacker, battle.AttackerRemoved, -right) is not { } attacker || battle.Defender is not null && defender is null) { sceneHiddenTarget = null; return; }
        var scene = new BattleScene(attacker, defender, sceneHiddenTarget is not null, [.. battle.PlannedDamage.Concat(battle.DamageBeforeFlip).Where(damage => damage.Amount > 0)],
            BattleStrikes.For(attacker.Card.ClassCode, Random.Shared.Next()));
        QueueCardEffect(scene, scene.Length);
    }

    static void AdvanceBattleScene(BattleScene scene, int from, int updates)
    {
        bool Reached(int moment) => updates > 0 && BattleShowcase.Clock(from, scene.Reveals) < moment && BattleShowcase.Clock(from + updates, scene.Reveals) >= moment;
        if (scene.Reveals && from < BattleShowcase.Enter + BattleShowcase.TurnEnd && from + updates >= BattleShowcase.Enter + BattleShowcase.TurnEnd) sceneHiddenTarget = null;
        if (Reached(BattleShowcase.Strike - 6)) PlayDuelSound(DuelSoundCue.Attack);
        if (Reached(BattleShowcase.Hurt))
            foreach (var damage in scene.Damage)
            {
                damageShownInScene[damage.Side] = true;
                lifeDisplays[damage.Side].PrepareHeldChange(-damage.Amount, damage.AffectedCombatantSlot ?? -1);
                if (ReferenceEquals(damage, scene.Damage[0])) PlayDuelSound(DuelSoundCue.Damage);
            }
        if (Reached(BattleShowcase.Break))
        {
            foreach (var fighter in new[] { scene.Attacker, scene.Defender })
                if (fighter is { Lost: true }) brokenInScene.Add(fighter.Card);
            if (brokenInScene.Count > 0) PlayDuelSound(DuelSoundCue.Break);
        }
    }

    /// <summary>A large card's image: the HD face when there is one, else the original's.</summary>
    static (Texture2D Texture, bool UpsideDown) LargeCard(Card card) =>
        ActiveCardFaces is { } faces && faces.TryTexture(card, out var face) ? (face, true)
            : (graphics.Texture(DuelArtworkPolicy.Require(card, graphics.Artwork.For(card), false)), false);

    /// <summary>A card of the table's size, for the effects that move or stretch it: the HD face when there is one, else the original's
    /// miniature; null is the back. Until the face is made, the miniature stands for it.</summary>
    static (Texture2D Texture, bool UpsideDown) TableCard(Card? card) => card is not null && ActiveCardFaces is { } faces && faces.TryTexture(card, out var face) ? (face, true)
        : (graphics.Texture(card is null ? DatGraphics.MiniCardBack : graphics.Artwork.MiniFor(card) ?? DatGraphics.MiniCardBack), false);

    /// <param name="part">Of the picture, from 0 to 1; null is all of it.</param>
    static void DrawTableCard(Card? card, Rectangle at, Vector2 origin, float degrees, Color tint, Rectangle? part = null)
    {
        var (texture, upsideDown) = TableCard(card);
        var seen = part ?? new(0, 0, 1, 1);
        float top = upsideDown ? 1 - seen.Y - seen.Height : seen.Y;
        Raylib.DrawTexturePro(texture, new(seen.X * texture.Width, top * texture.Height, seen.Width * texture.Width, (upsideDown ? -1 : 1) * seen.Height * texture.Height), at, origin, degrees, tint);
    }

    /// <summary>The whole screen, wherever the table is.</summary>
    static void CoverCanvas(Color color) => Raylib.DrawRectangle(-canvasShift, 0, logicalWidth, 600, color);

    /// <summary>The shape of a card, with its corners, around this middle.</summary>
    static void DrawCardShadow(Vector2 center, float width, float height, float degrees, float opacity)
    {
        Rlgl.PushMatrix();
        Rlgl.Translatef(center.X, center.Y, 0);
        Rlgl.Rotatef(degrees, 0, 0, 1);
        Raylib.DrawRectangleRounded(new(-width / 2, -height / 2, width, height), graphics.RoundCards ? 2 * CardCorners.Radius(width) / width : 0, 6,
            new Color(0, 0, 0, (int)opacity));
        Rlgl.PopMatrix();
    }

    /// <summary>The cards shown large in this frame, which the opponent's reactions keep clear of.</summary>
    static readonly List<System.Drawing.RectangleF> cardsShownLarge = [];

    static void NoteLargeCard(Vector2 center, float width, float height, float degrees)
    {
        if (MathF.Abs(MathF.Sin(degrees * MathF.PI / 180)) > 0.7f) (width, height) = (height, width);
        if (Math.Min(width, height) > 70) cardsShownLarge.Add(new(center.X - width / 2, center.Y - height / 2, width, height)); // larger than on the table
    }

    static void DrawFloatingCard(Card card, Vector2 center, float scale, float degrees, float opacity, bool shadow = true)
    {
        if (opacity > 0.5f) NoteLargeCard(center, LargeCardWidth * scale, LargeCardHeight * scale, degrees);
        var (texture, upsideDown) = LargeCard(card);
        float width = LargeCardWidth * scale, height = LargeCardHeight * scale;
        if (shadow) DrawCardShadow(center + new Vector2(26, 34) * scale, width, height, degrees, 90 * opacity * scale);
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, upsideDown ? -texture.Height : texture.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2, height / 2), degrees, new Color(255, 255, 255, (int)(255 * opacity)));
    }

    static void DrawActivationShowcase(Card card, CardBounds zone, bool nearSide)
    {
        float update = activation.ElapsedUpdates + (float)UpdateFraction(ActivationTravelClock), lift = ActivationShowcase.Lift(update);
        var from = new Vector2(zone.X + zone.Width / 2f, zone.Y + zone.Height / 2f);
        CoverCanvas(new Color(0, 0, 0, (int)(90 * lift)));
        float small = zone.Width / (float)LargeCardWidth;
        // The opponent's card turns to the player on its way.
        DrawFloatingCard(card, Vector2.Lerp(from, showcaseCenter, lift), small + (1 - small) * lift, nearSide ? 0 : 180 * (1 - lift), 1);
    }

    /// <summary>E16: a monster that took Tributes is shown over its zone and slammed onto it; the others keep the original's flight.</summary>
    static bool SlamsDown(CardFlight card) => ExtraAnimations && landingTributes > 0 && card is { Spell: false, Hidden: false };

    static void DrawTributeLanding(CardFlight card)
    {
        float update = travelUpdate + (float)UpdateFraction(liveReaction is null ? travelClock : null);
        static Vector2 Middle(Rectangle place) => new(place.X + place.Width / 2, place.Y + place.Height / 2);
        var landing = new TributeLanding(Middle(card.Origin), Middle(card.Destination), card.Origin.Width / LargeCardWidth, DuelCardLayout.MiniWidth / (float)LargeCardWidth, landingTributes);
        CoverCanvas(new Color(0, 0, 0, (int)(70 * TributeLanding.Dark(update))));
        bool near = card.Player == ViewPlayer;
        float degrees = (near ? 0 : 180 * (1 - TributeLanding.Upright(update))) + TributeLanding.Lean(update), scale = landing.Scale(update);
        var (at, size, dark) = landing.Shadow(update);
        DrawCardShadow(at, LargeCardWidth * size, LargeCardHeight * size, degrees, 130 * dark);
        if (!near && TributeLanding.FaceUp(update) is < 1 and var faceUp) DrawTurningSceneCard(card.Card, landing.Center(update), scale, faceUp, degrees);
        else DrawFloatingCard(card.Card, landing.Center(update), scale, degrees, 1, shadow: false);
    }

    static void DrawBattleScene(BattleScene scene, float elapsed)
    {
        float update = BattleShowcase.Clock(elapsed, scene.Reveals), presence = BattleShowcase.Presence(update), outside = BattleShowcase.Outside(update);
        if (sceneHiddenTarget is { } hidden) DrawHiddenAttackTarget(hidden);
        CoverCanvas(new Color(0, 0, 0, (int)(150 * presence)));
        const float scale = 0.95f, apart = 132;
        float attackerSide = scene.Attacker.Side == ViewPlayer ? -1 : 1; // the player's card on the left
        var shake = BattleShowcase.Flash(update) * 7 * new Vector2(MathF.Sin(update * 2.7f), MathF.Cos(update * 3.9f));
        Vector2 Place(float side, float forward) => showcaseCenter + new Vector2(side * (apart + outside * 460) - side * forward * 74, 0);
        void Draw(BattleSceneCard fighter, Vector2 at)
        {
            float broken = BattleShowcase.Broken(update), degrees = fighter.Defense ? 90 : 0;
            if (fighter.Lost && broken > 0) { DrawCardShards(fighter.Card, at + shake, scale, fighter.Shards.At(broken), degrees); return; }
            float faceUp = ReferenceEquals(fighter, scene.Defender) ? BattleShowcase.FaceUp(elapsed, scene.Reveals) : 1;
            if (faceUp < 1) DrawTurningSceneCard(fighter.Card, at, scale, faceUp, degrees);
            else DrawFloatingCard(fighter.Card, at + shake, scale, degrees, fighter.Lost ? 1 : presence);
            if (faceUp >= 1) DrawBattlePower(fighter, at, scale, presence * (1 - outside));
        }
        // The attacker is over the other card when it strikes; without one it strikes at the opponent himself.
        var target = Place(-attackerSide, 0);
        if (scene.Defender is { } defender) Draw(defender, target);
        var striking = Place(attackerSide, BattleShowcase.Lunge(update) * scene.Strike.Lunge * (scene.Defender is null ? 2.4f : 1));
        Draw(scene.Attacker, striking);
        var card = new Vector2(LargeCardWidth, LargeCardHeight) * scale;
        DrawStrike(scene.Strike, update, new(striking - new Vector2(attackerSide * card.X * 0.42f, 0), target, card));
        if (BattleShowcase.Flash(update) is > 0 and var flash)
            CoverCanvas(new Color(255, 250, 235, (int)(85 * flash)));
        foreach (var damage in scene.Damage)
            DrawSceneDamage(damage.Amount, damage.Side == scene.Attacker.Side ? Place(attackerSide, 0) : target, update);
    }

    /// <summary>The Set defender turning over where it lies, seen as on the table.</summary>
    static void DrawTurningSceneCard(Card card, Vector2 at, float scale, float faceUp, float degrees)
    {
        float width = LargeCardWidth * scale, height = LargeCardHeight * scale;
        NoteLargeCard(at, width, height, degrees);
        if (faceUp > 0 && TryDrawTurningCard(card, at, width, height, faceUp, degrees, degrees, always: true)) return;
        if (duelTheme.CardBack is not Texture2D back) return;
        DrawCardShadow(at + new Vector2(26, 34) * scale, width, height, degrees, 85);
        Raylib.DrawTexturePro(back, new(0, 0, back.Width, back.Height), new(at.X, at.Y, width, height), new(width / 2, height / 2), degrees, Color.White);
    }

    /// <summary>The ATK or DEF that counts in this battle, with the digits of the Life Points.</summary>
    static void DrawBattlePower(BattleSceneCard fighter, Vector2 at, float scale, float opacity)
    {
        if (opacity <= 0) return;
        const float size = 0.85f;
        var font = graphics.Texture(DatGraphics.LifeNumberFont);
        int glyph = NativeLifeHud.GlyphWidth(font.Width, NativeLifeHud.DigitGlyphCount);
        int[] digits = NativeLifeHud.DecimalGlyphs(fighter.Power);
        string label = fighter.Defense ? "DEF" : "ATK";
        var tint = new Color(255, 255, 255, (int)(255 * opacity));
        float labelWidth = MeasureLabel(label, 20) + 8, left = at.X - (labelWidth + digits.Length * glyph * size) / 2;
        float top = at.Y + (fighter.Defense ? LargeCardWidth : LargeCardHeight) * scale / 2 + 10;
        Label(label, (int)left + 1, (int)(top + font.Height * size / 2 - 9), 20, new Color(0, 0, 0, (int)(200 * opacity)));
        Label(label, (int)left, (int)(top + font.Height * size / 2 - 10), 20, tint);
        for (int i = 0; i < digits.Length; i++)
            Raylib.DrawTexturePro(font, new(digits[i] * glyph, 0, glyph, font.Height),
                new(left + labelWidth + i * glyph * size, top, glyph * size, font.Height * size), Vector2.Zero, 0, tint);
    }

    /// <summary>The Life Points lost, over the card of the player who loses them.</summary>
    static void DrawSceneDamage(int amount, Vector2 at, float update)
    {
        if (update < BattleShowcase.Hurt || graphics.LifeFloatingGlyphColumns[0] is not int columns) return;
        var font = graphics.Texture(DatGraphics.LifeFloatingFonts[0]);
        int width = NativeLifeHud.GlyphWidth(font.Width, columns);
        float time = update - BattleShowcase.Hurt, size = 2.6f + 1.6f * MathF.Max(0, 1 - time / 7);
        float opacity = 1 - ActivationShowcase.Ease((update - BattleShowcase.Leave) / (BattleShowcase.Updates - BattleShowcase.Leave));
        var glyphs = NativeFloatingLifeDigits.Sample(-amount, NativeFloatingLifeDigits.StaticFromCounter, width, font.Height, columns, effectCosine);
        float right = MathF.Min(794, at.X + glyphs.Count * width * size / 2), top = at.Y - font.Height * size / 2 - 14 * ActivationShowcase.Ease(time / 40);
        foreach (var glyph in glyphs)
            Raylib.DrawTexturePro(font, new(glyph.GlyphIndex * width, 0, width, font.Height),
                new(right + glyph.XOffsetPixels * size, top, width * size, font.Height * size), Vector2.Zero, 0, new Color(255, 255, 255, (int)(255 * opacity)));
    }

    static void DrawCardShards(Card card, Vector2 center, float scale, IEnumerable<CardShard> shards, float degrees)
    {
        var turn = Matrix3x2.CreateRotation(degrees * MathF.PI / 180);
        var (texture, upsideDown) = LargeCard(card);
        float width = LargeCardWidth * scale, height = LargeCardHeight * scale;
        foreach (var shard in shards)
        {
            float top = upsideDown ? 1 - shard.Y - shard.Height : shard.Y;
            var source = new Rectangle(shard.X * texture.Width, top * texture.Height, shard.Width * texture.Width,
                shard.Height * texture.Height * (upsideDown ? -1 : 1));
            var size = new Vector2(shard.Width * width, shard.Height * height);
            var at = center + Vector2.Transform(new Vector2(shard.From.X * width, shard.From.Y * height), turn);
            Raylib.DrawTexturePro(texture, source, new Rectangle(at.X, at.Y, size.X, size.Y),
                size / 2, degrees + shard.Degrees, new Color(255, 255, 255, (int)(255 * shard.Opacity)));
        }
    }
}

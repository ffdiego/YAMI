using Joey.Core;
using Joey.LookAndFeel;
using Joey.LookAndFeel.Enhanced.Motion;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    static DuelDeckChooser? duelDeckChooser;
    static CpuDuelController? cpuOpponent;
    static bool cpuBlocked;
    static TimeSpan cpuDelay;
    static string duelStartError = "";
    // Replay Mode views the duel from side 1 (00A54E5C&1): the replay timing run sets it so Joey is side 0 there too.
    static int? fixedViewPlayer;
    // Hotseat: one human plays both sides and the view follows the active player. Otherwise the view stays on one side
    // (the local seat online, the side facing the CPU offline) and the human plays at most that side (O04).
    static bool HotSeat => cpuOpponent is null && online is null;
    static int ViewPlayer => fixedViewPlayer ?? (HotSeat ? duel.ActivePlayer : HumanSide ?? 0);
    // The side the human clicks for: none in a replay, or when an online seat is played by a local CPU (--online-cpu).
    static int? HumanSide => HotSeat ? duel.ActivePlayer
        : online is { } match ? (match.LocalCpu ? null : match.Side)
        : watching is not null || demoPlayer is not null ? null
        : 1 - cpuOpponent!.Player;
    static IReadOnlyList<Card> ViewHand => HotSeat ? duel.Hand : duel.HandFor(ViewPlayer);
    static bool HumanChoice => !duel.GameOver && OnlineInputOpen &&
        (HotSeat || CpuDuelController.PendingOwner(duel) is int owner && owner == HumanSide);
    static bool CanPlayTurn => !duel.GameOver && OnlineInputOpen && (HotSeat || duel.ActivePlayer == HumanSide);
    static bool CanPlayMainOrBattle => CanPlayTurn && (HotSeat || !duel.CanDraw);

    sealed record CardFlight(Card Card, bool Hidden, bool Defense, int Player, int Zone, bool Spell,
        Rectangle Origin, Rectangle Destination, bool Field = false);
    static CardFlight? flight;
    // Tribute monsters must disappear before the incoming card's travel.
    // Core already committed the summon; this only delays its visual flight.
    static CardFlight? deferredTributeFlight;
    static readonly PresentationTickClock travelClock = new();
    static int travelUpdate;
    // A hidden defender remains visually face-down until sword contact,
    // although Core has already resolved battle and may have destroyed it.
    sealed record HiddenAttackTarget(Card Card, int Player, int Zone, bool Defense);
    sealed record AttackCue(CardPoint Origin, CardPoint Target, bool NearSide,
        bool AlreadyAimed, HiddenAttackTarget? HiddenTarget);
    static AttackCue? attackCue;
    static readonly PresentationTickClock attackClock = new();
    static int attackUpdates;
    static bool attackTargetWasFaceDown;

    /// <param name="next">The Match whose next duel starts; null begins a new game.</param>
    static void StartCpuDuel(LiveMatch? next = null, bool match = false)
    {
        var seated = persona;
        try
        {
            // DuelDeckChooser: the CPU plays one of Joey's CPU decks; the player a deck from user/decks (or a CPU deck).
            var chooser = duelDeckChooser ?? throw new InvalidDataException("Deck chooser unavailable.");
            var player = next?.Player ?? chooser.ChoosePlayer(Random.Shared, playerOptions.Deck);
            if (next is null) seated = SeatOpponent();
            var cpu = next?.Cpu ?? chooser.ChooseCpu(Random.Shared, joeyProgress.Stars, seated.Id);
            Console.WriteLine($"[deck] player: {player.Source} | CPU: {cpu.Source}, {joeyProgress.Stars} star(s)");
            if (next is null) joeyDuelCounts = !chooser.CpuDeckForced;
            liveMatch = next ?? (match ? new(player, cpu) : null);
            int seed = Random.Shared.Next();
            duel = Duel.FromDecks(player.Deck, cpu.Deck, seed, player.FusionDeck, cpu.FusionDeck);
            duel.UseCpuPlayer(1);
            BeginDuelRecording(seed, player, cpu);
        }
        catch (InvalidDataException ex)
        {
            duelStartError = ex.Message;
            return;
        }
        duelStartError = "";
        cpuOpponent = new(1);
        cpuBlocked = false;
        cpuDelay = TimeSpan.Zero;
        StartDuelPresentation(against: seated);
        QueueDuelOpening();
        QueueOpeningDeal();
        QueueInitialExodiaOpening();
        if (next is null) BeginLiveOpeningBust();
        // The main loop opens rock-paper-scissors once the opening hands the screen to the duel.
        pendingJanken = duel.ExodiaWinner is null;
        message = "Your turn.";
    }

    /// <summary>
    /// Plays a short duel nobody sees while the player is on the title screen. .NET compiles each method the first time it
    /// runs; without this, the first draw and the first decision of the CPU each stopped the real duel for some 70 ms.
    /// It is a duel of its own: the rules and the CPU keep nothing outside it.
    /// </summary>
    static void WarmUpRules()
    {
        var known = playableCards;
        new Thread(() =>
        {
            try
            {
                var deck = StarterDeck.Create(known);
                var fusion = StarterDeck.CreateFusionDeck(known);
                var practice = Duel.FromDecks(deck, deck, 1979, fusion, fusion);
                var queue = practice.Actions;
                practice.UseCpuPlayer(0);
                practice.UseCpuPlayer(1);
                CpuDuelController[] sides = [new(0), new(1)];
                for (int step = 0; step < 200 && practice.Turn <= 10 && !practice.GameOver; step++)
                {
                    if (sides[CpuDuelController.PendingOwner(practice) ?? practice.ActivePlayer].Step(practice).Status != CpuStepStatus.Acted) return;
                    for (int tick = 0; queue is { IsBusy: true } && tick < 1000; tick++)
                    {
                        if (queue.PendingDecision is { } decision)
                        {
                            var (answer, choice) = CpuDuelController.DecideActivation(practice, decision);
                            practice.Submit(new DecisionIntent(decision.Id, answer, choice), out _, ActionOrigin.Cpu);
                        }
                        queue.Tick();
                    }
                }
            }
            catch (Exception ex) { Console.Error.WriteLine("[warm-up] " + ex.Message); } // the real duel would say more
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "rules warm-up" }.Start();
    }

    static int RunCpuDuelHeadless()
    {
        int seed = int.TryParse(Environment.GetEnvironmentVariable("YUGIRE_DUEL_SEED"), out int chosen) ? chosen : 1979;
        Duel match;
        if (Environment.GetEnvironmentVariable("YUGIRE_RANDOM_DECK") == "1")
        {
            var random = new Random(seed);
            var (deck0, fusion0) = RandomDeck.Create(playableCards, random);
            var (deck1, fusion1) = RandomDeck.Create(playableCards, random);
            match = Duel.FromDecks(deck0, deck1, seed, fusion0, fusion1);
        }
        else
        {
            var deck = StarterDeck.Create(playableCards);
            var fusion = StarterDeck.CreateFusionDeck(playableCards);
            match = Duel.FromDecks(deck, deck, seed, fusion, fusion);
        }
        // Regression knob: side 1 plays first, set after the build as the App's rock-paper-scissors does.
        if (Environment.GetEnvironmentVariable("YUGIRE_FIRST_PLAYER") == "1") match.ChooseFirstPlayer(1);
        var queue = match.Actions;
        match.UseCpuPlayer(0);
        match.UseCpuPlayer(1);
        CpuDuelController[] sides = [new(0), new(1)];
        for (int i = 0; i < 5000 && !match.GameOver; i++)
        {
            int owner = CpuDuelController.PendingOwner(match) ?? match.ActivePlayer;
            var step = sides[owner].Step(match);
            Console.WriteLine($"Turn {match.Turn} | P{owner + 1} | {step.Message}");
            if (step.Status != CpuStepStatus.Acted) return 1;
            for (int tick = 0; queue is { IsBusy: true } && tick < 1000; tick++)
            {
                if (queue.PendingDecision is { } decision)
                {
                    var (answer, choice) = CpuDuelController.DecideActivation(match, decision);
                    match.Submit(new DecisionIntent(decision.Id, answer, choice), out _, ActionOrigin.Cpu);
                }
                queue.Tick();
            }
            if (queue is { IsBusy: true })
            {
                Console.Error.WriteLine("Action queue did not finish the CPU step.");
                return 1;
            }
        }
        string result = match.IsDraw ? "Draw" : match.Winner is int winner ? $"P{winner + 1} wins" : "Action limit reached";
        Console.WriteLine($"{result} | Turn {match.Turn} | LP {match.Life[0]}/{match.Life[1]} | Deck {match.DeckCount(0)}/{match.DeckCount(1)} | Seed {seed}");
        return match.GameOver ? 0 : 1;
    }

    /// <param name="onlineQueue">Online, the mirror's queue, already configured by the match client with this App's
    /// gate and without laboratory edits.</param>
    /// <param name="against">Who plays the other side offline; Joey if nobody says.</param>
    static void StartDuelPresentation(ActionQueue? onlineQueue = null, IDuelPersona? against = null)
    {
        if (onlineQueue is null) persona = against ?? offlinePersona;
        PreloadDuelGraphics();
        ResetDuelPresentation();
        queuedDuel = onlineQueue ?? duel.ConfigureActionQueue(new AppActionPresentationGate(), allowLabEdits: true);
    }

    /// <summary>Queues the duel's UI, sounds and the artwork of every card in it. Nothing loads here: the main
    /// loop pumps the queue a little per frame during Joey's opening speech, and finishes it before the duel
    /// itself shows. Skipped in headless runs (no window, no GPU).</summary>
    static void PreloadDuelGraphics()
    {
        if (!Raylib.IsWindowReady() || graphics.Artwork is null) return;
        var cards = new List<Card>();
        for (int player = 0; player < 2; player++)
        {
            cards.AddRange(duel.DeckSnapshot(player));
            cards.AddRange(duel.HandFor(player));
            cards.AddRange(duel.FusionDeck(player));
            cards.AddRange(duel.Graveyard(player));
            cards.AddRange(duel.Banished(player));
        }
        QueueDuelResources();
        // With an HD face the original's large picture is not shown (F4 loads it when asked).
        graphics.BeginDuel(cards, card => ActiveCardFaces?.HasArtwork(card) != true);
        if (ActiveCardFaces is not { } faces) return;
        // The hands first: they are dealt face-up.
        foreach (var card in duel.HandFor(ViewPlayer).Concat(duel.HandFor(1 - ViewPlayer)).Concat(cards)) faces.Request(card);
        openingFaces = [.. duel.HandFor(ViewPlayer)];
        openingFacesSince = Raylib.GetTime();
    }

    /// <summary>What every duel uses, queued on the title screen: loaded a little per frame while the player is in the menus.</summary>
    static void QueueDuelResources()
    {
        // Voices and the start sound first: they are needed before the cards are.
        if (duelAudio is { } audio && duelSoundsQueued.Add(OpponentCharacter.Id))
        {
            foreach (string path in DuelAudioPlayer.DuelPreloadPaths(OpponentCharacter))
                graphics.Resources.Enqueue(DatResourceManager.Group.Fixed, () => audio.Preload(path), "duel preload");
        }
        graphics.QueueDuelFixed();
        QueueReactionTextures();
    }

    /// <summary>The faces the opening deal shows. It waits for them, for a moment at most: Joey's speech and "Duel start" are
    /// usually more than enough.</summary>
    static Card[] openingFaces = [];
    static double openingFacesSince;
    static bool OpeningFacesLoading()
    {
        if (openingFaces.Length == 0) return false;
        if (replayFrameElapsed is null && Raylib.GetTime() - openingFacesSince < 12 && ActiveCardFaces is { } faces && openingFaces.Any(faces.IsLoading)) return true;
        openingFaces = [];
        return false;
    }

    static readonly HashSet<string> duelSoundsQueued = [];

    /// <summary>Per-frame pump of the preload queue. A short budget in the menus and while Joey speaks (nothing there may
    /// hitch); once the duel shows, what is left finishes at once.</summary>
    static void PumpResources()
    {
        var resources = graphics.Resources;
        if (resources.Pending == 0) return;
        if (screen == "duel") resources.Complete();
        else resources.Pump(TimeSpan.FromMilliseconds(screen is "opening-bust" or "janken" ? 2 : 4));
    }

    static void ResetDuelPresentation()
    {
        Array.Clear(lifeDrainUnblocked);
        demoPlayer = null;
        ResetLiveOpeningBust();
        ResetLiveResultBust();
        ResetLiveJanken();
        (watching, finishedRecording) = (null, null);
        screen = "duel";
        labSession = null;
        liveConsoleSession = null;
        labScript = null;
        labConsoleOpen = false;
        consoleHeight = 0;
        consoleCapturedThisFrame = false;
        queuedDuel = null;
        queuedPreviewSource = null;
        queuedSpellDeparture = null;
        ClearDuelSelection();
        StopSpellActivation();
        StopLiveActivationReaction();
        StopSideReactions();
        liveReactionScene = 0;
        persona.BeginDuel();
        ResetCardEffects();
        foreach (var layout in handLayouts) layout.Clear();
        nearHandLift.Clear();
        farHandLift.Clear();
        ResetDuelPhases();
        ResetDuelDetail();
        ResetLiveHelp();
        ResetDuelResultNotice();
        flight = null;
        deferredTributeFlight = null;
        visualReviewPaused = false;
        visualReviewStep = false;
        travelClock.Reset();
        hoverClock.Reset();
        foreach (var timeline in fieldAttributeTimelines)
            timeline?.Reset();
        attackCue = null;
        presentation.Clear();
        previousDuelMessage = "";
    }

    static Rectangle ZoneBounds(int player, int zone, bool spell) =>
        CardZoneBounds(spell ? DuelCardZone.Spell : DuelCardZone.Monster, player, zone);

    static Rectangle FieldZoneBounds(int player) => CardZoneBounds(DuelCardZone.Field, player);

    static Rectangle CardZoneBounds(DuelCardZone zone, int player, int slot = 0)
    {
        var center = DuelCardLayout.Center(zone, player == ViewPlayer, slot);
        return new(center.X - NativeDuelLayout.MonsterCardWidth / 2,
            center.Y - NativeDuelLayout.MonsterCardHeight / 2,
            NativeDuelLayout.MonsterCardWidth, NativeDuelLayout.MonsterCardHeight);
    }

    static void BeginFlight(Card card, int player, int zone, Rectangle origin, bool spell, bool hidden, bool field = false)
    {
        if (!presentation.Style.PlayAnimations) return;
        var planned = new CardFlight(card, hidden, !spell && hidden, player, zone, spell, origin,
            ToRectangle(DuelCardLayout.OnBoard(field ? DuelCardZone.Field : spell ? DuelCardZone.Spell : DuelCardZone.Monster,
                player == ViewPlayer, zone, false, hidden).Bounds), field);
        if (!spell && HasQueuedTributesFor(player))
        {
            deferredTributeFlight = planned;
            return;
        }
        travelUpdate = 0;
        travelClock.Reset();
        flight = planned;
    }

    static void ResumeTributeSummonFlight()
    {
        if (deferredTributeFlight is not { } planned) return;
        deferredTributeFlight = null;
        travelUpdate = 0;
        travelClock.Reset();
        flight = planned;
    }

    static bool InFlight(int player, int zone, bool spell, bool field = false) =>
        flight is { } f && (f.Player, f.Zone, f.Spell, f.Field) == (player, zone, spell, field)
        || deferredTributeFlight is { } pending &&
           (pending.Player, pending.Zone, pending.Spell, pending.Field) == (player, zone, spell, field);

    static void DrawFlight()
    {
        if (flight is not { } f) return;
        static CardBounds Bounds(Rectangle rect) => new((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);
        if (SlamsDown(f)) { DrawTributeLanding(f); return; }
        // The flight waits while a Joey reaction plays (AdvanceCpuDuel): nothing to interpolate then.
        var pose=SmoothTravel(travelUpdate,liveReaction is null ? travelClock : null,update=>
            NativePlacementTravel.Sample(Bounds(f.Origin),Bounds(f.Destination),
                f.Player==ViewPlayer,f.Defense,f.Hidden,update,effectCosine));
        DrawPlacementTravelCard(f.Card,pose);
    }

    static void DrawPlacementTravelCard(Card card, NativePlacementTravelSample pose)
    {
        var cell=pose.Portrait;
        int width=(int)((long)cell.Width*pose.FaceWidthFixed16>>16);
        if(TryDrawTurningCard(card,new(cell.X+cell.Width/2,cell.Y+cell.Height/2),cell.Width,cell.Height,
            pose.FaceProgress/256f,pose.AngleIndex*(360f/512),pose.AngleIndex*(360f/512)))return;
        if(width<=0)return;
        bool mini=NativeCardRaster.IsNativeMiniDestination(cell.Width,cell.Height);
        Texture2D texture;
        if(pose.FaceDown)
        {
            if(mini&&duelTheme.UsesNativeCardBack)texture=graphics.Texture(DatGraphics.MiniCardBack);
            else if(duelTheme.CardBack is Texture2D back)texture=back;
            else return;
        }
        // --enhanced: the HD face with the same squeezed, rotated rectangle as the DAT image below.
        else if(ActiveCardFaces?.TryDraw(card,new Rectangle(cell.X+cell.Width/2,cell.Y+cell.Height/2,width,cell.Height),
            new Vector2(width/2f,cell.Height/2f),pose.AngleIndex*(360f/512),Color.White)==true)return;
        else
        {
            string? name=mini?graphics.Artwork.MiniFor(card):graphics.Artwork.For(card);
            texture=graphics.Texture(DuelArtworkPolicy.Require(card,name,mini));
        }
        // The pose carries native accumulators; the GPU rectangle is the
        // explicit client approximation of 00422A20.
        Raylib.DrawTexturePro(texture,new Rectangle(0,0,texture.Width,texture.Height),
            new Rectangle(cell.X+cell.Width/2,cell.Y+cell.Height/2,width,cell.Height),
            new Vector2(width/2f,cell.Height/2f),pose.AngleIndex*(360f/512),Color.White);
    }

    static HiddenAttackTarget? CaptureHiddenAttackTarget(int defender, int zone)
    {
        if (zone is < 0 or >= NativeDuelLayout.MonsterSlots ||
            !duel.MonsterFaceDown[defender, zone] ||
            duel.Monsters[defender, zone] is not Card card) return null;
        return new(card, defender, zone, duel.DefensePosition[defender, zone]);
    }

    static void BeginAttackCue(int player, int source, int target,
        HiddenAttackTarget? hiddenTarget = null, bool? alreadyAimed = null)
    {
        if (!presentation.Style.PlayAnimations) return;
        bool near = player == ViewPlayer;
        var from = NativeAttackFrame.SwordAnchor(source, near);
        var to = target >= 0 ? NativeDuelLayout.MonsterCenter(target, !near) : NativeAttackFrame.DirectTarget(near);
        if (BattlesIn3D)
        {
            battleAim = new(player, source, target);
            return;
        }
        attackClock.Reset();
        attackUpdates = 0;
        PlayDuelSound(DuelSoundCue.Attack);
        attackTargetWasFaceDown = hiddenTarget is not null ||
            target is >= 0 and < 5 && duel.MonsterFaceDown[1 - player, target] && duel.Monsters[1 - player, target] is not null;
        attackCue = new(from, to, near, alreadyAimed ?? (target >= 0 && (HotSeat || player == HumanSide)), hiddenTarget);
    }

    static bool IsHiddenAttackTargetBeforeImpact(int player, int zone) =>
        HiddenAttackTargetShown is { } target && target.Player == player && target.Zone == zone;

    /// <summary>The defender still drawn face-down: until the sword arrives, or until its scene turns it over.</summary>
    static HiddenAttackTarget? HiddenAttackTargetShown => sceneHiddenTarget ??
        (attackUpdates < NativeAttackFrame.ImpactStartUpdate ? attackCue?.HiddenTarget : null);

    static void DrawHiddenAttackTargetBeforeImpact()
    {
        // The sword reaches the defender at t=0x100 (update 16). The
        // underlying Core monster may already be face-up or destroyed, so
        // cover it with the captured back until contact. CardEffects draws
        // before this overlay; do not leak a queued destruction reveal.
        if (HiddenAttackTargetShown is not { } target || cardEffects.Current?.Kind is BattleScene) return; // the scene draws it under itself
        DrawHiddenAttackTarget(target);
    }

    static void DrawHiddenAttackTarget(HiddenAttackTarget target)
    {
        var geometry = DuelCardLayout.OnBoard(DuelCardZone.Monster,
            target.Player == ViewPlayer, target.Zone, target.Defense, faceDown: true);
        DrawDuelCard(target.Card, geometry);
    }

    static void DrawAttackCue()
    {
        DrawBattleAim();
        if (attackCue is not { } cue || attackUpdates >= NativeAttackFrame.Updates) return;
        NativeAttackFrame At(int update) => NativeAttackFrame.Sample(update, cue.Origin, cue.Target, cue.NearSide,
            effectCosine, cue.AlreadyAimed);
        var frame = At(attackUpdates);
        if (attackUpdates + 1 < NativeAttackFrame.Updates && UpdateFraction(attackClock) is > 0 and var fraction)
            frame = NativeAttackFrame.Between(frame, At(attackUpdates + 1), fraction);
        if (frame.ImpactScaleFixed16 > 0)
            DrawDeclaredAttackStamp(DatGraphics.AttackImpact, frame.Position, 0, frame.ImpactScaleFixed16, frame.Opacity);
        DrawDeclaredAttackStamp(frame.PartialSword ? DatGraphics.AttackSwordPartial : DatGraphics.AttackSword,
            frame.Position, frame.RotationIndex, 0x10000, frame.Opacity);
    }

    // Use the native integer geometry validated by recipe 54 for the declared
    // attack. Texture mapping, rasterization, and blending remain GPU preview
    // paths. No clamping of individual corners at the canvas boundary.
    static void DrawDeclaredAttackStamp(string name, CardPoint center, int rotation, int scale, int opacity)
    {
        var sprite = graphics.Texture(name);
        var projection = NativeRotatedQuad.Project(center,
            new CardBounds(0, 0, sprite.Width, sprite.Height), sprite.Width, sprite.Height,
            rotation, scale, scale, effectCosine);
        if (projection is not { } projected ||
            NativeAttackGpuQuad.FromProjection(projected) is not { } quad) return;
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(sprite.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, (byte)opacity);
        void Vertex(Vector2 position, float u, float v)
        {
            Rlgl.TexCoord2f(u, v);
            Rlgl.Vertex2f(position.X, position.Y);
        }
        // Raylib texture winding, with the corresponding source corners.
        Vertex(quad.TopLeft, 0, 0);
        Vertex(quad.BottomLeft, 0, 1);
        Vertex(quad.BottomRight, 1, 1);
        Vertex(quad.TopRight, 1, 0);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    static void DrawEffectStamp(string name, CardPoint center, int rotation, int scale, int opacity)
    {
        var sprite = graphics.Texture(name);
        var transform = new NativeEffectSpritePass(0, rotation, scale, opacity);
        int width = transform.ScaledPixels(sprite.Width), height = transform.ScaledPixels(sprite.Height);
        if (width == 0 || height == 0) return;
        Raylib.DrawTexturePro(sprite, new Rectangle(0, 0, sprite.Width, sprite.Height),
            new Rectangle(center.X, center.Y, width, height), new Vector2(width / 2, height / 2),
            rotation * (360f / 512), new Color(255, 255, 255, opacity));
    }

    static void DrawAttackAim()
    {
        var origin = NativeAttackFrame.SwordAnchor(attacker, true);
        Vector2 target = mouse;
        int opponent = 1 - ViewPlayer;
        for (int zone = 0; zone < 5; zone++)
        {
            if (duel.Monsters[opponent, zone] is null || !Hit(ZoneBounds(opponent, zone, false))) continue;
            var center = NativeDuelLayout.MonsterCenter(zone, false);
            target = new(center.X, center.Y);
            break;
        }
        // With monsters on the other side, a direct attack is only offered by the 0xDF prompt.
        if (duel.CanAttackDirectly(attacker) && !Enumerable.Range(0, 5).Any(z => duel.Monsters[opponent, z] is not null))
        {
            var direct = NativeAttackFrame.DirectTarget(nearSide: true);
            var sword = graphics.Texture(DatGraphics.AttackSword);
            var hitbox = new Rectangle(direct.X - sword.Width / 2, direct.Y - sword.Height / 2,
                sword.Width, sword.Height);
            bool hovered = Hit(hitbox);
            DrawEffectStamp(DatGraphics.AttackSword, direct, 0, 0x10000, hovered ? 255 : 0xa0);
            if (hovered)
            {
                target = new(direct.X, direct.Y);
                if (Raylib.IsMouseButtonPressed(MouseButton.Left))
                {
                    CommitHumanAttack(-1);
                    return;
                }
            }
        }
        int rotation = NativeAttackFrame.AimRotation(target.X - origin.X, target.Y - origin.Y);
        DrawEffectStamp(DatGraphics.AttackSword, origin, rotation, 0x10000, 255);
    }

    /// <summary>
    /// Native 005A1580 state 0: an attacker that may attack directly past monsters
    /// (0056BFD0) asks the human with dlg 0xDF (yes/no, 005BF9A0). Yes attacks the Life
    /// Points; No goes on to the target selection (state 2, 00413B20). The CPU is never asked.
    /// </summary>
    static void AskDirectAttack(int zone)
    {
        if (!LoadDialogResources()) return; // No native dialog: the target selection stays.
        int turn = duel.Turn;
        ShowYesNoDialog(("direct-attack", turn, zone),
            "This monster can attack to your opponent's LP directly. Would you like to do so?", // 0xDF
            () => attacker == zone && duel.Turn == turn && duel.Phase == DuelPhase.Battle && duel.CanAttack(zone),
            yes =>
            {
                if (yes) CommitHumanAttack(-1);
                else message = "Choose an enemy target.";
            });
    }

    static void CommitHumanAttack(int target)
    {
        duel.Submit(new AttackIntent(attacker, target), out message);
    }

    static void AdvanceCpuDuel(TimeSpan elapsed)
    {
        if (attackCue is { } blow)
        {
            int before = attackUpdates;
            // The 0x33 opcode releases one update after the sword's last sample (33 measured).
            attackUpdates += Math.Min(NativeAttackFrame.Updates + 1, attackClock.Advance(elapsed, presentation.Style));
            if (before < NativeAttackFrame.ImpactStartUpdate && attackUpdates >= NativeAttackFrame.ImpactStartUpdate)
                AddLight(LightBurst.Impact, new Rectangle(blow.Target.X, blow.Target.Y, 0, 0));
            if (attackUpdates >= NativeAttackFrame.Updates + 1) attackCue = null;
        }
        // A Joey reaction in CF case 0 (Set) plays before the card leaves the hand.
        if (flight is { } placement && liveReaction is null && travelClock.Advance(elapsed, presentation.Style) > 0)
        {
            // Native CE/CF: raw event 7, Internal 0F (card_move.wav),
            // immediately before the first travel Update, not on arrival.
            if (travelUpdate == 0) PlayDuelSound(DuelSoundCue.CardMove);
            // Preserve the terminal pose through the observed descriptor
            // commit / summon transition. At most one sample per Draw.
            travelUpdate++;
            if (travelUpdate >= (SlamsDown(placement) ? TributeLanding.Updates : NativePlacementTravel.ObservedEffectStartOffset(placement.Hidden)))
                flight = null;
        }
        // F7 steps presentation, never authorizes a new CPU decision.
        // Without this gate a paused idle duel could still mutate Joey.Core.
        if (visualReviewPaused) return;
        if (labSession is not null || ConsoleCapturesInput || cpuOpponent is null || cpuBlocked || duel.GameOver || MotionBusy || PhaseBusy || queuedDuel?.IsBusy == true || !OnlineInputOpen) return;
        cpuDelay -= elapsed;
        if (cpuDelay > TimeSpan.Zero) return;
        if (watching is { } replay) { AdvanceReplay(replay); return; }
        int? owner = CpuDuelController.PendingOwner(duel);
        if (CpuPlaying(owner ?? duel.ActivePlayer) is not { } cpu) return;
        int handCount = duel.HandFor(cpu.Player).Count;
        // Legacy CPU combat resolves immediately. Capture hidden
        // targets before it can flip/destroy them; only the matching attack
        // uses its snapshot, all other CPU actions discard these references.
        var hiddenBeforeStep = new HiddenAttackTarget?[2, NativeDuelLayout.MonsterSlots];
        for (int player = 0; player < 2; player++)
        for (int zone = 0; zone < NativeDuelLayout.MonsterSlots; zone++)
            hiddenBeforeStep[player, zone] = CaptureHiddenAttackTarget(player, zone);
        var step = cpu.Step(duel);
        if (step.Status == CpuStepStatus.Blocked)
        {
            message = step.Message;
            cpuBlocked = true;
            return;
        }
        if (step.Status != CpuStepStatus.Acted) return;
        cpuDelay = presentation.Style.Duration(step.Action == CpuAction.Attack ? DuelPresentationCue.Battle : DuelPresentationCue.CardMove);
        message = "CPU: " + (step.Action == CpuAction.BeginBattle ? "Battle phase." : step.Message);
        ClearDuelSelection();
        if (step.Action == CpuAction.Attack && queuedDuel?.IsBusy != true &&
            step.SourceZone is int attackerZone && step.TargetZone is int targetZone)
            BeginAttackCue(step.Player, attackerZone, targetZone,
                targetZone is >= 0 and < NativeDuelLayout.MonsterSlots
                    ? hiddenBeforeStep[1 - step.Player, targetZone] : null);
        // Queued activations are presented once by AppActionPresentationGate.
        // The CPU step only admitted the command; its hand has not moved yet.
        if (step.Action is CpuAction.Spell or CpuAction.Equip or CpuAction.Set or CpuAction.Summon or CpuAction.Position &&
            queuedDuel?.IsBusy == true) return;
        if (step.Card is not Card card) return;
        if (step.Action is CpuAction.Set or CpuAction.Summon or
            CpuAction.Spell or CpuAction.Equip or CpuAction.Response)
            ShowPlayedCardDetail(card, hiddenFromPlayer:
                step.Player != ViewPlayer && step.Action == CpuAction.Set);
        if (step.Action is CpuAction.Set or CpuAction.Summon)
        {
            if (step.TargetZone is not int zone || zone < 0) return;
            int index = step.HandIndex.GetValueOrDefault();
            var origin = step.Player == ViewPlayer ? HandBounds(index) : CpuHandBounds(index, handCount);
            handLayouts[step.Player].RemoveAt(index);
            BeginFlight(card, step.Player, zone, origin, !card.IsMonster, step.Action == CpuAction.Set);
            if (step.Action == CpuAction.Set)
                QueueSetEffect(step.Player, zone, spell: !card.IsMonster);
            else
                QueueNormalSummonEffect(card, step.Player, zone);
        }
        else if ((step.SourceZone is not null || step.FieldOwner is not null) &&
                 step.Action is CpuAction.Equip or CpuAction.Spell or CpuAction.Response)
        {
            Rectangle? origin = step.HandIndex is int index ? step.Player == ViewPlayer ? HandBounds(index) : CpuHandBounds(index, handCount) : null;
            var spent = step.AdditionalSpentHandIndices ?? [];
            if (step.HandIndex is int spellIndex) spent = [.. spent, spellIndex];
            foreach (int slot in spent.OrderDescending()) handLayouts[step.Player].RemoveAt(slot);
            int sourcePlayer = step.FieldOwner ?? step.Player;
            var destination = step.FieldOwner is not null ? FieldZoneBounds(sourcePlayer) :
                ZoneBounds(sourcePlayer, step.SourceZone!.Value, true);
            BeginCardActivation(card, destination, origin, nearSide: sourcePlayer == ViewPlayer);
        }
        else if (step.Action == CpuAction.Position && step.SourceZone is int zone && duel.MonsterWasFlipped[step.Player, zone])
        {
            var center = NativeDuelLayout.MonsterCenter(zone, step.Player == ViewPlayer);
            BeginSpellActivation(center.X, center.Y, category: 1);
            ShowActivatedDetail(card);
        }
    }

    static Rectangle CpuHandBounds(int index, int count) =>
        ToRectangle(handLayouts[1 - ViewPlayer].Bounds(index, count, CpuHandDropAt(index)));

    static void DrawCpuHand()
    {
        int opponent = 1 - ViewPlayer;
        var visible = VisibleHand(opponent);
        SynchronizeHand(opponent, visible);
        int count = visible.Count;
        var shown = HandShuffleOrder(opponent, visible);
        for (int i = 0; i < count; i++)
        {
            if (i == hoverCpuHand || IncomingTransferInFlight(opponent, i, visible[i]))
                continue;
            var rect = HandShuffleDisplaced(opponent, DrawnHandBounds(opponent, i, count));
            DrawCpuHandCard(shown[i], rect);
        }
        if (duelDebug) Label($"CPU hand {count}", 266, 76, 13, Gold);
    }

    // The selected Joey card drops below its neighbours and moves to the topmost
    // draw layer, above the side piles too. The back remains hidden even on hover.
    static void DrawCpuHandHover()
    {
        int opponent = 1 - ViewPlayer;
        var visible = VisibleHand(opponent);
        int count = visible.Count;
        if (hoverCpuHand < 0 || hoverCpuHand >= count || IncomingTransferInFlight(opponent, hoverCpuHand, visible[hoverCpuHand]))
            return;
        var rect = DrawnHandBounds(1 - ViewPlayer, hoverCpuHand, count);
        DrawCpuHandCard(visible[hoverCpuHand], rect);
        DrawHandSelectionFrame(rect, nearSide: false);
    }

    // Face-up while an opponent-hand pick is open (005A9B50) or a card shows that hand (0056D3F0 via 005BA060: The Eye of
    // Truth, Ceremonial Bell, Respect Play); always rotated like the rest of that hand.
    static void DrawCpuHandCard(Card card, Rectangle rect)
    {
        if (OpponentHandRevealed || duel.HandRevealed(1 - ViewPlayer))
            DrawArtwork(card, (int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height, degrees: 180);
        else DrawCardBack((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height, degrees: 180);
    }
}

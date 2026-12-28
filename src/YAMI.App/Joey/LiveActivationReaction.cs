using YAMI.AI;
using YAMI.Core;
using YAMI.LookAndFeel;
using Raylib_cs;
using System.Text;

static partial class Game
{
    /// <summary>One reaction in play: the persona's request, its bust (null for reaction 0, the voice-only
    /// object 00403090, and for a manifest that could not be read), the V31 counter and the voice length.</summary>
    sealed record LiveReaction(PersonaReaction Request, NativeReactionBank? Bank,
        NativeReactionPlayback Playback, int VoiceUpdates, int VoiceFrames)
    {
        public int Updates;
        // The frames of the voice now playing: the second voice of 00416A00 replaces them when it is promoted.
        public int Frames = VoiceFrames;
        /// <summary>Not a bust: a scene for one card (Kaiba's Blue-Eyes; Yugi's Swords and summons).</summary>
        public (CharacterCutIn Scene, IReadOnlyList<CutInStep> Steps, int Variant)? CutIn;
        /// <summary>Who reacts. Only the opponent has a persona for now.</summary>
        public int Side { get; init; } = 1 - ViewPlayer;
        public bool HasPicture => Bank is not null || CutIn is not null;
    }

    static bool playerActivationReaction;
    /// <summary>Joey's; <see cref="ReactionBanks"/> are the ones of the opponent at the table.</summary>
    static readonly Dictionary<int, NativeReactionBank?> liveReactionBanks = [];
    static LiveReaction? liveReaction;
    static NativeReactionPlayback? liveActivationReaction => liveReaction?.Playback;
    static readonly PresentationTickClock liveReactionClock = new();
    static bool liveActivationVoiceStarted;
    static uint liveReactionScene;
    static JoeyVoiceLengths? joeyVoiceLengths;
    // 0055C140 is the presentation RNG; the rules RNG must not see these draws.
    static Random reactionRandom = new(0x55C140);

    /// <summary>The character reacting at the table decides which reaction plays (I06); this file only plays it. The
    /// reactions draw from the presentation RNG above, the opening and result busts from Random.Shared.</summary>
    static readonly IDuelPersona offlinePersona = new JoeyPersona(ReactionSample, () => (uint)Random.Shared.Next());
    /// <summary>Online (O07) a <see cref="CuedPersona"/>: the server decided every reaction.</summary>
    static IDuelPersona persona = offlinePersona;
    /// <summary><c>--disable-ai-reactions</c>: no reaction during the duel (opening and result busts stay).</summary>
    static bool aiReactionsDisabled;
    /// <summary>Who answers the reaction questions: the persona, or nobody when reactions are disabled.</summary>
    static IDuelPersona Reacting => aiReactionsDisabled ? NoReactionsPersona.Instance : persona;

    /// <summary>Replay playback: the presentation RNG takes the replay's rules seed (the .ydr header seed), so the same
    /// replay always picks the same reactions. Intentional difference: the original seeds 0055C140 once with
    /// GetTickCount at startup (00411063), so its reactions vary between runs. See docs/architecture/replay-presentation-seed.md.</summary>
    internal static void SeedPresentationForReplay(uint seed)
    {
        reactionRandom = new(unchecked((int)seed));
        lock (reactionDraws) reactionDraws.Clear();
    }
    /// <summary>A11 harness: every presentation RNG draw of a reaction, with the replay timing frame and the selector
    /// (the reaction's group). The original seeds 0055C140 with GetTickCount (00411063), so which reaction of the group
    /// plays, and how long it holds, differs between runs; the comparison leaves those gaps out.</summary>
    internal static readonly List<(int Frame, string Group)> reactionDraws = [];
    internal static int replayTimingFrame = -1;

    static uint ReactionSample(string group)
    {
        if (replayTimingFrame >= 0) lock (reactionDraws) reactionDraws.Add((replayTimingFrame, group));
        return (uint)reactionRandom.Next();
    }

    static NativeReaction07 ReadActivationReaction(Archive archive) =>
        NativeReaction07.Parse(Encoding.Latin1.GetString(archive.Read(NativeReaction07.Manifest)),
            archive.Entries.Select(entry => entry.Name));

    static void ConfigureLiveActivationReaction(Archive archive)
    {
        liveReactionBanks.Clear();
        var names = archive.Entries.Select(entry => entry.Name).ToArray();
        foreach (int reaction in (int[])[1, 2, 4, 5, 6, 7, 8, 10, 12, 13])
        {
            try
            {
                var bank = NativeReactionBank.Parse(reaction,
                    Encoding.Latin1.GetString(archive.Read(NativeReactionBank.Manifest(reaction))), names);
                liveReactionBanks[reaction] = bank;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or
                OverflowException or NotSupportedException)
            {
                liveReactionBanks[reaction] = null;
                Console.Error.WriteLine($"[reaction{reaction:00}] Bust not drawn: " + ex.Message);
            }
        }
    }

    static void ConfigureJoeyVoiceLengths(string? explicitPath, string? dataPath)
    {
        joeyVoiceLengths?.Dispose();
        joeyVoiceLengths = JoeyVoiceLengths.Open(explicitPath, dataPath);
    }

    /// <summary>0x91 and CF: the Joey side (the far side, (~00A54E5C)&amp;1) reacts through 00402BE0 before the card
    /// moves or flips; the other side reacts through 004030F0 after it, before the activation glow.</summary>
    static void BeginLiveActivationReaction(DuelActionPresentation action, bool sourceFaceDown)
    {
        if (!presentation.Style.PlayAnimations || !PersonaTriggers.ActivationReacts(action, sourceFaceDown)) return;

        if (action.Source.Side == ViewPlayer)
        {
            activationReactionPending = true;
            // Yugi looks at a Spell before it is seen.
            if (Reacting.OpponentActivationBefore(action.Card.ClassCode) is { } early) StartLiveReaction(early);
            return;
        }
        // 004030F0 also runs for the Joey side after the reveal: card-specific reactions only.
        if (Reacting.OwnActivationAfter(action.Card.Id, action.Card.ClassCode) is { } after)
        {
            joeyAfterReaction = after;
            activationReactionPending = true;
        }
        if (Reacting.OwnActivation(action.Card.Id, action.Card.ClassCode, PersonaTriggers.SpellSubtype(action.Card),
                PersonaTriggers.OpponentBattlePhase(duel, action.Source.Side), duel.ActivePlayer == action.Source.Side) is { } request)
            StartLiveReaction(request);
    }

    /// <summary>CF case 0 of a Set: 00403C50 -> 00403700 (the persona's Set reaction); the card leaves the hand once
    /// the reaction ends.</summary>
    static void BeginLiveSetReaction(DuelActionPresentation action)
    {
        if (!presentation.Style.PlayAnimations) return;
        if (Reacting.Set(action.Source.Side != ViewPlayer, PersonaTriggers.SetTurn(duel)) is { } request) StartLiveReaction(request);
    }

    // Set by the Flip Summon (0xE6) and position change (0x7F stage 0) voices: the pose waits for the voice.
    static bool flipSummonReactionPending;

    /// <summary>Native 0xE6 (00407BE0) with summon type 3, a Flip Summon: 00403C20 -> 00403310(side, card, 3). Only the
    /// Joey side ((~00A54E5C)&amp;1) reacts: voice 0x4D through 00402E00 (reaction 0, voice only), or a card-specific voice
    /// or bust for the IDs 00403310 lists. The other side gets nothing for type 3. Observed in the jam capture
    /// (BMbYGj): Parasite Paracide (762) holds 0xE6 for 31 updates with voice 0x4D, then flips.</summary>
    static void BeginFlipSummonReaction(FlipCommand flip)
    {
        if (!presentation.Style.PlayAnimations || flip.Target.Side == ViewPlayer ||
            PersonaTriggers.FlipSummoned(duel, flip) is not { } card) return;
        var routed = Reacting.Summon(true, card.Id, card.Attack, eventType: 3);
        if (routed.Kind == PersonaSummonKind.Signature)
        {
            QueueSummonCutIn(NativeJoeyBustAssets.SignatureManifest(routed.Signature));
            return;
        }
        if (routed.Kind is not (PersonaSummonKind.SoundOnly or PersonaSummonKind.Reaction)) return;
        flipSummonReactionPending = StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound));
    }

    /// <summary>Native 0xAD: 00403770(side, card, battle). The Joey side shows reaction05 with voice 0x50, or 0x4F when the
    /// monster was flipped by an attack; the other side shows reaction04 with voice 0x58. Captures: Joey 84-85 updates,
    /// the other side 44-45 (jam BMbYGj, chainlink oWe014).</summary>
    static void BeginFlipEffectReaction(int side, bool battle)
    {
        if (!presentation.Style.PlayAnimations || Reacting.FlipEffect(side != ViewPlayer, battle) is not { } request) return;
        StartLiveReaction(request);
    }

    /// <summary>Native 0x79 (00404B40) stage 3, a monster destroyed by an effect: 00403CB0 -> 00403800(side, card); stage
    /// 4 waits for it. On the Joey side ((~00A54E5C)&amp;1) a printed ATK &gt;= 2000 and Level &gt;= 5 shows reaction04 with
    /// voice 0x58; on the other side a printed ATK &gt;= 0x960 plays voice 0x36 alone. Exodia (xuWoBW, 16/12/2026):
    /// Joey's 1515, 81 and 1242 hold 0x79 for 91 updates, his 1347/1401/1351 for 7. Stages 0-2 (the break object, the
    /// commit) take the first three updates, so the reaction starts on the fourth (14 samples of 91 in the probes, against
    /// 85 when it started with the command).</summary>
    static void BeginDestroyedMonsterReaction(DestroyCommand destroy)
    {
        if (!presentation.Style.PlayAnimations || PersonaTriggers.DestroyedMonster(duel, destroy) is not { } card) return;
        if (Reacting.Destroyed(destroy.Target.Side != ViewPlayer, card.Attack, card.Level) is { } request)
        {
            if (ReactionsBeside) { StartLiveReaction(request); return; }
            pendingDestroyedReaction = request;
            pendingDestroyedUpdates = 0;
            pendingDestroyedClock.Reset();
            destroyedReactionRunning = true;
        }
    }
    static bool destroyedReactionRunning;
    const int NativeDestroyReactionStage = 3;
    static PersonaReaction? pendingDestroyedReaction;
    static int pendingDestroyedUpdates;
    static readonly PresentationTickClock pendingDestroyedClock = new();

    static void AdvancePendingDestroyedReaction(TimeSpan elapsed)
    {
        if (pendingDestroyedReaction is not { } request) return;
        if (!presentation.Style.PlayAnimations) { pendingDestroyedReaction = null; destroyedReactionRunning = false; return; }
        pendingDestroyedUpdates += pendingDestroyedClock.Advance(elapsed, presentation.Style);
        if (pendingDestroyedUpdates < NativeDestroyReactionStage || liveReaction is not null) return;
        pendingDestroyedReaction = null;
        destroyedReactionRunning = StartLiveReaction(request);
    }

    /// <summary>Native 0x7F stage 0 for a manual position change (B high nonzero, B low 0): 00403E10 on the Joey side
    /// plays voice 0x4B (to Attack Position: chainlink #297, 71 updates = Joey_39 + the pose) or 0x4C (to Defense)
    /// and holds before the pose. Voice only, no bust.</summary>
    static void BeginPositionChangeReaction(ChangePositionCommand change)
    {
        if (!presentation.Style.PlayAnimations ||
            Reacting.PositionChange(change.Side != ViewPlayer, change.Defense) is not { } request) return;
        flipSummonReactionPending = StartLiveReaction(request);
    }

    /// <summary>Native 0xE6 for a Normal Summon (type = Tribute count) before the Tributes and the placement: 00403310.
    /// Joey side: the card IDs it lists (Time Wizard, Thousand Dragon, Rocket Warrior, Alligator's Sword, Insect Queen,
    /// Jinzo, ...) react even without Tributes. Other side, type 1/2: reaction01 with voice 0x54 when printed ATK &gt;= 2000,
    /// otherwise the voice alone. Joey side, type 1/2: Printed ATK &gt; 0x739 shows reaction13 (or reaction08 for the alternate IDs) with voice
    /// 0x28/0x2A (one sample of the presentation RNG) then 0x2C (one Tribute) or 0x2B (two), through 00416A00. Jam
    /// BMbYGj: 177 updates = Joey_04 + Joey_08. Red-Eyes (0x51) and 0x2E8 take the summon.txt
    /// signature cut-in instead (V54, SummonCutIn). Also type 4, a face-up Special Summon by a card effect: Red-Eyes
    /// revived by Premature Burial on the Joey side holds the 0xE6 207 updates with the cut-in (exodia probe row 406).</summary>
    static void BeginTributeSummonReaction(DuelCommand command)
    {
        if (!presentation.Style.PlayAnimations || !PersonaTriggers.SummonEvent(duel, command, out var card, out int type)) return;
        bool joeySide = command.Side != ViewPlayer;
        var routed = Reacting.Summon(joeySide, card.Id, card.Attack, type);
        if (routed.Kind == PersonaSummonKind.Signature)
        {
            QueueSummonCutIn(NativeJoeyBustAssets.SignatureManifest(routed.Signature));
            return;
        }
        if (routed.Kind == PersonaSummonKind.Reaction && routed.ReactionNumber != 0 && routed.PrimarySound != 0)
        {
            tributeSummonReactionRunning = StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound, routed.SecondarySound));
        }
        else if (routed.Kind is PersonaSummonKind.SoundOnly or PersonaSummonKind.Reaction && routed.PrimarySound != 0)
        {
            tributeSummonReactionRunning = StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound));
        }
    }
    static bool tributeSummonReactionRunning;

    // Native 043 (00408470): the number of the damage arrives (stage 0), the persona reacts with the Life Points still whole (1), and only then
    // they fall (3). Filmed: demo-1797963508, the last damage, where the banner and its music follow the fall at once.
    static PersonaReaction? pendingDamageReaction;
    static int pendingDamageSide;
    static bool damageReactionRunning;

    static void BeginDamageReaction(DamageCommand damage)
    {
        if (!presentation.Style.PlayAnimations || !damage.IsDamage) return;
        bool own = damage.Side != ViewPlayer;
        // Damage the persona ignores must not cancel its own reaction still waiting for the Life Points to settle.
        var request = Reacting.Damage(own, duel.Life[damage.Side], damage.Amount);
        if (own || request is not null) (pendingDamageReaction, pendingDamageSide) = (request, damage.Side);
    }

    static void AdvancePendingDamageReaction()
    {
        if (pendingDamageReaction is not { } request || LifePresentationBusy && !lifeDisplays[pendingDamageSide].ReactionDue || liveReaction is not null) return;
        pendingDamageReaction = null;
        damageReactionRunning = StartLiveReaction(request);
    }

    static PersonaReaction? joeyAfterReaction;

    static void BeginPlayerActivationReaction()
    {
        if (joeyAfterReaction is { } joeyAfter)
        {
            joeyAfterReaction = null;
            playerActivationReaction = StartLiveReaction(joeyAfter);
            return;
        }
        if (activationCard is not { } card ||
            Reacting.OpponentActivation(card.Id, card.ClassCode) is not { } request)
            return;
        playerActivationReaction = StartLiveReaction(request);
    }

    // 005C0490 waits for the voice to end in real time, so its length costs twice the updates under -speedy (60/s)
    // as in Classic: convert at the profile's rate, not at 30 (chainlink 0xAD +41 under -speedy, 14/12/2026).
    static int VoiceFrameCount(uint sound) => VoiceFrameCount(VoiceMilliseconds(sound));
    static int VoiceFrameCount(double? milliseconds) => milliseconds is { } length && presentation.Style.PlayAnimations
        ? (int)Math.Ceiling(length * presentation.Style.UpdatesPerSecond / 1000) : 0;

    /// <summary><c>--reaction-log</c>: every reaction asked for, with its voice; when a voice starts; when one holds the duel; and the frames
    /// that took long enough to be seen.</summary>
    static readonly bool reactionLog = Environment.GetCommandLineArgs().Contains("--reaction-log");
    static double lastLoggedFrame, slowestFrame;
    static long loggedFrames;
    static bool loggedHold;

    static void LogSlowFrame()
    {
        double now = Raylib.GetTime(), took = (now - lastLoggedFrame) * 1000;
        lastLoggedFrame = now;
        if (screen == "duel" && liveReaction is not null != loggedHold && (loggedHold = !loggedHold)) Console.WriteLine($"[reaction] holds the duel: {liveReaction?.Request.Reaction}");
        if (screen != "duel") return;
        slowestFrame = Math.Max(slowestFrame, took);
        if (took > 100) Console.WriteLine($"[frame] {took:0} ms at {now:0.0} s, reaction {sideReactions.Current?.Request.Reaction}, effect {cardEffects.Current?.Kind.GetType().Name}, over {duel.GameOver}, dialog {deckDialog?.Kind}, command {queuedDuel?.Active?.Command.GetType().Name}, loaded {graphics.Resources.LastLoaded}");
        graphics.Resources.LastLoaded = null;
        if (++loggedFrames % 1800 == 0) Console.WriteLine($"[frame] {loggedFrames} in the duel, the slowest {slowestFrame:0} ms");
    }

    /// <returns>True when the duel waits for it, as in the original; false when it plays beside the duel (E7).</returns>
    static bool StartLiveReaction(PersonaReaction request)
    {
        uint secondary = request.SecondarySound;
        if (reactionLog) Console.WriteLine($"[reaction] {OpponentCharacter.Id} {request.Reaction} voice {request.Sound:x}{(secondary != 0 ? $" then {secondary:x}" : "")} {VoiceMilliseconds(request.Sound):0} ms");
        if (request.Reaction >= CharacterCutIn.Activation && CharacterCutInFor(request) is { } scene)
        {
            if (!ReactionsBeside) { StartCharacterCutIn(scene); return true; }
            OfferSideReaction(scene);
            return false;
        }
        NativeReactionBank? bank = null;
        if (request.Reaction != 0 && ReactionBanks.GetValueOrDefault(request.Reaction) is { } known)
        {
            try
            {
                _ = graphics.Texture(known.BaseResource);
                foreach (string resource in known.Resources.Where(r => !r.Equals(known.BaseResource, StringComparison.OrdinalIgnoreCase)))
                    _ = ReactionLayerTexture(resource);
                bank = known;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
            {
                if (ReactionBanks is Dictionary<int, NativeReactionBank?> banks) banks[request.Reaction] = null;
                Console.Error.WriteLine($"[reaction{request.Reaction:00}] Bust not drawn: " + ex.Message);
            }
        }
        double? ms = VoiceMilliseconds(request.Sound);
        int frames = VoiceFrameCount(ms);
        var reaction = new LiveReaction(request, bank, new(request.Sound, secondary), NativeReactionBank.VoiceUpdates(ms), frames);
        if (ReactionsBeside)
        {
            OfferSideReaction(reaction);
            return false;
        }
        liveReaction = reaction;
        liveReactionClock.Reset();
        return true;
    }

    static readonly HashSet<string> reactionTexturesQueued = [];

    /// <summary>The busts, loaded in the menus with what every duel uses: the first of each kind would otherwise stop the duel for a moment.</summary>
    static void QueueReactionTextures()
    {
        if (aiReactionsDisabled || !reactionTexturesQueued.Add(OpponentCharacter.Id)) return;
        void Load(Action texture) => graphics.Resources.Enqueue(DatResourceManager.Group.Fixed, () =>
        {
            try { texture(); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException) { } // StartLiveReaction reports it
        }, "duel preload");
        foreach (var bank in ReactionBanks.Values.OfType<NativeReactionBank>())
        {
            Load(() => _ = graphics.Texture(bank.BaseResource));
            if (bank.Backdrop is { } behind)
            {
                Load(() => _ = graphics.MaskedBitmapTexture(bank.BaseResource, behind.Mask));
                Load(() => _ = graphics.Texture(behind.Strip));
            }
            foreach (string resource in bank.Resources.Where(r => !r.Equals(bank.BaseResource, StringComparison.OrdinalIgnoreCase)))
                Load(() => _ = ReactionLayerTexture(resource));
        }
        if (CurrentOpponent is { } other)
            foreach (string resource in other.CutIns.Values.SelectMany(scene => scene.Resources).Distinct()) Load(() => _ = SceneTexture(resource));
    }

    static bool AdvanceLiveActivationReaction(TimeSpan elapsed)
    {
        AdvancePendingDestroyedReaction(elapsed);
        AdvanceSideReaction(elapsed);
        if (liveReaction is not { } live) return false;
        var playback = live.Playback;
        // The terminal sample was available for the previous frame's Draw.
        if (!playback.Active)
        {
            StopLiveActivationReaction();
            return false;
        }
        if (liveActivationVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
        if (liveReactionClock.Advance(elapsed, presentation.Style) == 0) return true;
        if (live.CutIn is { } cutIn) return AdvanceCharacterCutIn(live, cutIn.Scene, cutIn.Steps);

        // 005C0490: the voice requested on the first Update has played for its WAV length. The length comes from the
        // header, so the hold is the same with or without an audio device.
        bool complete = live.Updates >= live.Frames &&
            (!liveActivationVoiceStarted || duelAudio?.OpeningVoiceComplete != false);
        if (live.Request.Reaction == 0)
        {
            // 00403090: no counter minimum, only the voice.
            if (live.Updates == 0) RequestReactionVoice(live.Request.Sound);
            else if (complete) { StopLiveActivationReaction(); return false; }
            live.Updates++;
            return true;
        }
        if (playback.Step(complete).RequestedSound is { } request)
        {
            RequestReactionVoice(request);
            if (request != live.Request.Sound) { live.Updates = 0; live.Frames = VoiceFrameCount(request); }
        }
        if (playback.Counter > 8) live.Updates++;
        // The activation stays busy until the reaction's terminal Draw.
        return true;
    }

    static void RequestReactionVoice(uint request)
    {
        if (!presentation.Style.PlayJoeyVoice) return;
        liveActivationVoiceStarted = PlayOpponentVoice(request);
        if (liveActivationVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
    }

    static void DrawLiveActivationReaction()
    {
        DrawSideReaction();
        if (liveReaction is not { Bank: { } bank, Playback: { Counter: > 0 } playback } live) return;
        DrawReactionBust(bank, playback.Counter, liveReactionScene, live.VoiceUpdates);
    }

    /// <summary>00416BC0: the base bitmap clipped to the manifest quad (005203C0 maps the same points on source and
    /// screen), then the sampled layers.</summary>
    static void DrawReactionBust(NativeReactionBank bank, int counter, uint scene, int voiceUpdates)
    {
        var basis = bank.Backdrop is { } backdrop ? graphics.MaskedBitmapTexture(bank.BaseResource, backdrop.Mask) : graphics.Texture(bank.BaseResource);
        if (bank.Backdrop is { } behind)
        {
            // 0041774E: the strip is seen through the mask; here it lies behind the base, whose masked part is transparent.
            var strip = graphics.Texture(behind.Strip);
            int row = NativeReactionBank.BackdropRow(counter, voiceUpdates, basis.Height, strip.Height);
            Raylib.DrawTextureRec(strip, new Rectangle(0, row, basis.Width, basis.Height), new System.Numerics.Vector2(bank.Origin.X, bank.Origin.Y), Color.White);
        }
        DrawClipped(basis, bank, Color.White);
        foreach (var layer in bank.Sample(counter, scene, voiceUpdates, effectCosine))
        {
            var picture = ReactionLayerTexture(layer.Resource);
            var tint = new Color(255, 255, 255, Math.Clamp(layer.Alpha, 0, 255));
            if (layer.Clipped) DrawClipped(picture, bank, tint);
            else if (layer.Size is { } size)
            {
                float width = picture.Width * size / 256f, height = picture.Height * size / 256f;
                Raylib.DrawTexturePro(picture, new(0, 0, picture.Width, picture.Height), new(layer.Position.X - width / 2, layer.Position.Y - height / 2, width, height), default, 0, tint);
            }
            else Raylib.DrawTexture(picture, layer.Position.X, layer.Position.Y, tint);
        }
    }

    /// <summary>A picture of the size of the bust, seen inside its slanted outline.</summary>
    static void DrawClipped(Texture2D basis, NativeReactionBank bank, Color tint)
    {
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(basis.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
        void Vertex(CardPoint corner)
        {
            Rlgl.TexCoord2f((corner.X - bank.Origin.X) / (float)basis.Width, (corner.Y - bank.Origin.Y) / (float)basis.Height);
            Rlgl.Vertex2f(corner.X, corner.Y);
        }
        // Raylib winding: top-left, bottom-left, bottom-right, top-right.
        Vertex(bank.Corners[0]);
        Vertex(bank.Corners[2]);
        Vertex(bank.Corners[3]);
        Vertex(bank.Corners[1]);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    /// <summary>Eyes, mouth, hand and sweat over the base: the surface color key, sampled at (0,0) of the decoded
    /// BMP (004AACDD -> +64h(0,0), 004AC170), as in the opening and result busts. reaction05_te.bmp has 55% of its
    /// pixels on the green key RGB(0,255,12); reaction10_taki and reaction12_kuti1 also have green corners.</summary>
    static Texture2D ReactionLayerTexture(string resource) =>
        resource.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
            ? graphics.CornerKeyedBitmapTexture(resource) : graphics.Texture(resource);

    static void StopLiveActivationReaction()
    {
        flipSummonReactionPending = false;
        damageReactionRunning = false;
        tributeSummonReactionRunning = false;
        destroyedReactionRunning = pendingDestroyedReaction is not null;
        if (liveActivationVoiceStarted) duelAudio?.StopOpeningVoice();
        liveActivationVoiceStarted = false;
        if (liveReaction?.CutIn is not null) cutInMusic = null;
        liveReaction = null;
        playerActivationReaction = false;
        liveReactionClock.Reset();
    }

    static void ValidateActivationReactionTextures(NativeReaction07 bank)
    {
        _ = graphics.Texture(bank.BaseResource);
        foreach (string resource in bank.Resources.Skip(1)) _ = ReactionLayerTexture(resource);
        var basis = graphics.Texture(bank.BaseResource);
        if (basis.Width != NativeReaction07.Width || basis.Height != NativeReaction07.Height)
            throw new InvalidDataException("Unexpected reaction07 base bitmap dimensions.");
    }

    static void DrawActivationReactionLayers(NativeReaction07 bank, uint scene)
    {
        Raylib.DrawTexture(graphics.Texture(bank.BaseResource), bank.Origin.X, bank.Origin.Y, Color.White);
        foreach (var layer in bank.Sample(scene))
            Raylib.DrawTexture(ReactionLayerTexture(layer.Resource), layer.Position.X, layer.Position.Y, Color.White);
    }
}

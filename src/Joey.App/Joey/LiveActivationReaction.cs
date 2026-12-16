using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Text;

static partial class Game
{
    /// <summary>One Joey reaction in play: the selector's request, its bust (null for reaction 0, the voice-only
    /// object 00403090, and for a manifest whose group codes are not ported), the V31 counter and the voice length.</summary>
    sealed record LiveReaction(NativeReactionSelector.Request Request, NativeReactionBank? Bank,
        NativeReactionPlayback Playback, int VoiceUpdates, int VoiceFrames)
    {
        public int Updates;
        // The frames of the voice now playing: the second voice of 00416A00 replaces them when it is promoted.
        public int Frames = VoiceFrames;
    }

    static bool playerActivationReaction;
    static readonly Dictionary<int, NativeReactionBank?> liveReactionBanks = [];
    static LiveReaction? liveReaction;
    static NativeReactionPlayback? liveActivationReaction => liveReaction?.Playback;
    static readonly PresentationTickClock liveReactionClock = new();
    static bool liveActivationVoiceStarted;
    static uint liveReactionScene;
    static JoeyVoiceLengths? joeyVoiceLengths;
    // 0055C140 is the presentation RNG; the rules RNG must not see these draws.
    static Random reactionRandom = new(0x55C140);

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
        if (!presentation.Style.PlayAnimations || action.Card.ClassCode is not (21 or 22)) return;
        bool faceDownSet = action.Source.Zone == DuelZone.SpellTrap && sourceFaceDown;
        if (action.Source.Zone != DuelZone.Hand && !faceDownSet) return;

        if (action.Source.Side == ViewPlayer)
        {
            activationReactionPending = true;
            return;
        }
        // 004030F0 also runs for the Joey side after the reveal: card-specific reactions only.
        if (NativeReactionSelector.JoeyAfter(action.Card.Id) is { } after)
        {
            joeyAfterReaction = after;
            activationReactionPending = true;
        }
        int subtype = (int)((action.Card.Properties >> 17) & 7);
        // 00A577FA: bit 0 is the turn player (flipped by 004048C0 with the turn counter 00A577F8), bits 1..3 the
        // phase (00404920; 3 = Battle Phase). Six picks when Joey answers in the other player's Battle Phase.
        bool sixWay = action.Source.Side != duel.ActivePlayer && duel.Phase == DuelPhase.Battle;
        if (NativeReactionSelector.JoeySide(action.Card.Id, action.Card.ClassCode, subtype, sixWay,
                () => ReactionSample("00402BE0")) is { } request)
            StartLiveReaction(request);
    }

    // 005EB558: the turn (00A577F8) of the last Set reaction; the PE starts it at -8.
    static int lastSetReactionTurn = -8;

    /// <summary>CF case 0 of a Set: 00403C50 -> 00403700. On the Joey side, reaction05 with voice 0x41 when the turn
    /// is at least 8 after the last one (or before it); the card leaves the hand once the reaction ends.</summary>
    static void BeginLiveSetReaction(DuelActionPresentation action)
    {
        if (!presentation.Style.PlayAnimations || action.Source.Side == ViewPlayer) return;
        int turn = duel.Turn - 1;
        if (turn >= lastSetReactionTurn && turn < lastSetReactionTurn + 8) return;
        lastSetReactionTurn = turn;
        StartLiveReaction(new(5, 0x10000041));
    }

    // Set by the Flip Summon (0xE6) and position change (0x7F stage 0) voices: the pose waits for the voice.
    static bool flipSummonReactionPending;

    /// <summary>Native 0xE6 (00407BE0) with summon type 3, a Flip Summon: 00403C20 -> 00403310(side, card, 3). Only the
    /// Joey side ((~00A54E5C)&amp;1) reacts: voice 0x4D through 00402E00 (reaction 0, voice only), or a card-specific voice
    /// or bust for the IDs 00403310 lists. The other side gets nothing for type 3. Observed in the jam capture
    /// (BMbYGj): Parasite Paracide (762) holds 0xE6 for 31 updates with voice 0x4D, then flips.</summary>
    static void BeginFlipSummonReaction(FlipCommand flip)
    {
        if (!presentation.Style.PlayAnimations || flip.Target.Side == ViewPlayer) return;
        int side = flip.Target.Side;
        int slot = Enumerable.Range(0, 5).FirstOrDefault(z =>
            duel.TryCaptureCardTarget(side, DuelZone.Monster, z, out var at) && at == flip.Target, -1);
        if (slot < 0 || !duel.MonsterFaceDown[side, slot] || duel.Monsters[side, slot] is not { } card) return;
        var routed = NativeJoeyCinematicRouting.Summon(true, card.Id, card.Attack, eventType: 3);
        if (routed.Kind == NativeJoeySummonKind.Signature)
        {
            QueueSummonCutIn(routed.SignatureManifest);
            return;
        }
        if (routed.Kind is not (NativeJoeySummonKind.SoundOnly or NativeJoeySummonKind.Reaction)) return;
        StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound));
        flipSummonReactionPending = true;
    }

    /// <summary>Native 0xAD: 00403770(side, card, battle). The Joey side shows reaction05 with voice 0x50, or 0x4F when the
    /// monster was flipped by an attack; the other side shows reaction04 with voice 0x58. Captures: Joey 84-85 updates,
    /// the other side 44-45 (jam BMbYGj, chainlink oWe014).</summary>
    static void BeginFlipEffectReaction(int side, bool battle)
    {
        if (!presentation.Style.PlayAnimations) return;
        StartLiveReaction(side != ViewPlayer ? new(5, battle ? 0x1000004Fu : 0x10000050u) : new(4, 0x10000058));
    }

    /// <summary>Native 0x79 (00404B40) stage 3, a monster destroyed by an effect: 00403CB0 -> 00403800(side, card); stage
    /// 4 waits for it. On the Joey side ((~00A54E5C)&amp;1) a printed ATK &gt;= 2000 and Level &gt;= 5 shows reaction04 with
    /// voice 0x58; on the other side a printed ATK &gt;= 0x960 plays voice 0x36 alone. Exodia (xuWoBW, 16/12/2026):
    /// Joey's 1515, 81 and 1242 hold 0x79 for 91 updates, his 1347/1401/1351 for 7.</summary>
    static void BeginDestroyedMonsterReaction(DestroyCommand destroy)
    {
        if (!presentation.Style.PlayAnimations || destroy.Target.Zone != DuelZone.Monster) return;
        int side = destroy.Target.Side;
        int slot = Enumerable.Range(0, 5).FirstOrDefault(z =>
            duel.TryCaptureCardTarget(side, DuelZone.Monster, z, out var at) && at == destroy.Target, -1);
        if (slot < 0 || duel.Monsters[side, slot] is not { IsMonster: true } card) return;
        if (side != ViewPlayer ? card.Attack >= 2000 && card.Level >= 5 : card.Attack >= 0x960)
        {
            StartLiveReaction(side != ViewPlayer ? new(4, 0x10000058) : new(0, 0x10000036));
            destroyedReactionRunning = true;
        }
    }
    static bool destroyedReactionRunning;

    /// <summary>Native 0x7F stage 0 for a manual position change (B high nonzero, B low 0): 00403E10 on the Joey side
    /// plays voice 0x4B (to Attack Position: chainlink #297, 71 updates = Joey_39 + the pose) or 0x4C (to Defense)
    /// and holds before the pose. Voice only, no bust.</summary>
    static void BeginPositionChangeReaction(ChangePositionCommand change)
    {
        if (!presentation.Style.PlayAnimations || change.Side == ViewPlayer) return;
        StartLiveReaction(new(0, change.Defense ? 0x1000004Cu : 0x1000004Bu));
        flipSummonReactionPending = true;
    }

    /// <summary>Native 0xE6 for a Normal Summon (type = Tribute count) before the Tributes and the placement: 00403310.
    /// Joey side: the card IDs it lists (Time Wizard, Thousand Dragon, Rocket Warrior, Alligator's Sword, Insect Queen,
    /// Jinzo, ...) react even without Tributes. Other side, type 1/2: reaction01 with voice 0x54 when printed ATK &gt;= 2000,
    /// otherwise the voice alone. Joey side, type 1/2: Printed ATK &gt; 0x739 shows reaction13 (or reaction08 for the alternate IDs) with voice
    /// 0x28/0x2A (one sample of the presentation RNG) then 0x2C (one Tribute) or 0x2B (two), through 00416A00. Jam
    /// BMbYGj: 177 updates = Joey_04 + Joey_08. Red-Eyes (0x51) and 0x2E8 take the summon.txt
    /// signature cut-in instead (V54, SummonCutIn).</summary>
    static void BeginTributeSummonReaction(DuelCommand command)
    {
        if (!presentation.Style.PlayAnimations || !duel.TryDescribeTributeSummon(command, out var card, out int tributes)) return;
        bool joeySide = command.Side != ViewPlayer;
        int type = Math.Min(tributes, 2);
        // The RNG sample is drawn only on the branch that consumes it (Joey side, type 1/2, printed ATK > 0x739).
        uint? sample = joeySide && type is 1 or 2 && card.Attack > 0x739 ? ReactionSample("00403310") : null;
        var routed = NativeJoeyCinematicRouting.Summon(joeySide, card.Id, card.Attack, type, sample);
        if (routed.Kind == NativeJoeySummonKind.Signature)
        {
            QueueSummonCutIn(routed.SignatureManifest);
            return;
        }
        if (routed.Kind == NativeJoeySummonKind.Reaction && routed.ReactionNumber != 0 && routed.PrimarySound != 0)
        {
            StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound), routed.SecondarySound);
            tributeSummonReactionRunning = true;
        }
        else if (routed.Kind is NativeJoeySummonKind.SoundOnly or NativeJoeySummonKind.Reaction && routed.PrimarySound != 0)
        {
            StartLiveReaction(new(routed.ReactionNumber, routed.PrimarySound));
            tributeSummonReactionRunning = true;
        }
    }
    static bool tributeSummonReactionRunning;

    // Native 043 stage 1: the reaction starts once the Life Points display settles (00408470).
    static (int Reaction, uint Sound)? pendingDamageReaction;
    static bool damageReactionRunning;

    static void BeginDamageReaction(DamageCommand damage)
    {
        if (!presentation.Style.PlayAnimations || !damage.IsDamage || damage.Side == ViewPlayer) return;
        pendingDamageReaction = NativeJoeyCinematicRouting.Damage(duel.Life[damage.Side], damage.Amount);
    }

    static void AdvancePendingDamageReaction()
    {
        if (pendingDamageReaction is not { } request || LifePresentationBusy || liveReaction is not null) return;
        pendingDamageReaction = null;
        StartLiveReaction(new(request.Reaction, request.Sound));
        damageReactionRunning = true;
    }

    static NativeReactionSelector.Request? joeyAfterReaction;

    static void BeginPlayerActivationReaction()
    {
        if (joeyAfterReaction is { } joeyAfter)
        {
            joeyAfterReaction = null;
            playerActivationReaction = true;
            StartLiveReaction(joeyAfter);
            return;
        }
        if (activationCard is not { } card ||
            NativeReactionSelector.OtherSide(card.ClassCode, () => ReactionSample("004030F0")) is not { } request)
            return;
        playerActivationReaction = true;
        StartLiveReaction(request);
    }

    // 005C0490 waits for the voice to end in real time, so its length costs twice the updates under -speedy (60/s)
    // as in Classic: convert at the profile's rate, not at 30 (chainlink 0xAD +41 under -speedy, 14/12/2026).
    static int VoiceFrameCount(uint sound) => VoiceFrameCount(joeyVoiceLengths?.Milliseconds(sound));
    static int VoiceFrameCount(double? milliseconds) => milliseconds is { } length && presentation.Style.PlayAnimations
        ? (int)Math.Ceiling(length * presentation.Style.UpdatesPerSecond / 1000) : 0;

    static void StartLiveReaction(NativeReactionSelector.Request request, uint secondary = 0)
    {
        NativeReactionBank? bank = null;
        if (request.Reaction != 0 && liveReactionBanks.TryGetValue(request.Reaction, out var known) && known is not null)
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
                liveReactionBanks[request.Reaction] = null;
                Console.Error.WriteLine($"[reaction{request.Reaction:00}] Bust not drawn: " + ex.Message);
            }
        }
        double? ms = joeyVoiceLengths?.Milliseconds(request.Sound);
        int frames = VoiceFrameCount(ms);
        liveReaction = new(request, bank, new(request.Sound, secondary), NativeReactionBank.VoiceUpdates(ms), frames);
        liveReactionClock.Reset();
    }

    static bool AdvanceLiveActivationReaction(TimeSpan elapsed)
    {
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
        liveActivationVoiceStarted = duelAudio?.PlayActivationReactionVoice(request) == true;
        if (liveActivationVoiceStarted) duelAudio?.SetOpeningVoicePaused(visualReviewPaused);
    }

    static void DrawLiveActivationReaction()
    {
        if (liveReaction is not { Bank: { } bank, Playback: { Counter: > 0 } playback } live) return;
        DrawReactionBust(bank, playback.Counter, liveReactionScene, live.VoiceUpdates);
    }

    /// <summary>00416BC0: the base bitmap clipped to the manifest quad (005203C0 maps the same points on source and
    /// screen), then the sampled layers.</summary>
    static void DrawReactionBust(NativeReactionBank bank, int counter, uint scene, int voiceUpdates)
    {
        var basis = graphics.Texture(bank.BaseResource);
        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.SetTexture(basis.Id);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(255, 255, 255, 255);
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
        foreach (var layer in bank.Sample(counter, scene, voiceUpdates))
            Raylib.DrawTexture(ReactionLayerTexture(layer.Resource), layer.Position.X, layer.Position.Y, Color.White);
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
        destroyedReactionRunning = false;
        if (liveActivationVoiceStarted) duelAudio?.StopOpeningVoice();
        liveActivationVoiceStarted = false;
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

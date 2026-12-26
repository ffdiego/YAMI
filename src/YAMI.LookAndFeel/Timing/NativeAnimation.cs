namespace YAMI.LookAndFeel;

/// <summary>
/// Native activation animation counter observed at 00450590, not a wall-time
/// animation. Each native update increases the counter by 16; after the 17th
/// update (272), the active flag clears. Draw cadence is not yet known.
/// </summary>
public sealed class NativeActivationTimeline
{
    public const int UpdateIncrement = 16;
    public const int ActiveUntilExclusive = 257;
    /// <summary>
    /// Visual opcode 72 holds the native queue for 20 updates in every activation
    /// traced under Proton (probe 86, eight cases), three more than the 17 drawn samples.
    /// </summary>
    public const int QueueUpdates = 20;

    public int Counter { get; private set; }
    public bool Active { get; private set; } = true;

    public void Reset()
    {
        Counter = 0;
        Active = true;
    }

    public void AdvanceNativeUpdate()
    {
        if (!Active) return;
        Counter += UpdateIncrement;
        Active = Counter < ActiveUntilExclusive;
    }

    /// <summary>
    /// A single native DRAW sample, not a frame or a duration in milliseconds.
    /// Supply a 512-entry x16.16 native cosine table (DAT_00A52EE8) for fidelity.
    /// Using an independently calculated cosine table is not bit-exact proof.
    /// </summary>
    public NativeActivationFrame Sample(int category, ReadOnlySpan<int> cosineFixed16) =>
        NativeActivationFrame.FromCounter(Counter, category, cosineFixed16);
}

public enum NativeActivationLayer
{
    LowerSprite,
    WhiteScratch,
    UpperSprite
}

/// <summary>
/// A draw pass in original order. The scratch is a card-sized surface the
/// constructor 00450260 fills with 0xFFFFFF (white), not an image file. Rotation is in 1/512-turn units; scale is signed x16.16.
/// </summary>
public readonly record struct NativeActivationPass(
    NativeActivationLayer Layer,
    int ResourceIndex,
    int RotationIndex,
    int ScaleFixed16,
    int Opacity);

/// <summary>
/// The three-pass composition reconstructed at 004505D0 / 00422C00.
/// This describes drawing parameters, not a playable GPU renderer.
/// </summary>
public readonly record struct NativeActivationFrame(
    int Counter,
    NativeActivationPass Lower,
    NativeActivationPass Scratch,
    NativeActivationPass Upper)
{
    public static NativeActivationFrame FromCounter(int counter, int category,
                                                     ReadOnlySpan<int> cosineFixed16)
    {
        if (counter < 0 || counter > 256 || counter % 16 != 0)
            throw new ArgumentOutOfRangeException(nameof(counter),
                "Only a live activation counter (0,16,...256) can be sampled.");
        if (category is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(category),
                "Only the native blue/yellow activation pairs are mapped.");
        if (cosineFixed16.Length != 512)
            throw new ArgumentException("Native cosine table must have 512 entries.", nameof(cosineFixed16));

        int scale = cosineFixed16[(counter - 128) & 511];
        int mainOpacity = Math.Min(scale >> 8, 255);
        int scratchOpacity = scale >> 9;

        return new(counter,
            new(NativeActivationLayer.LowerSprite, category * 2 + 1,
                counter / 2, scale, mainOpacity),
            new(NativeActivationLayer.WhiteScratch, -1, 0, 65536, scratchOpacity),
            new(NativeActivationLayer.UpperSprite, category * 2,
                counter, scale, mainOpacity));
    }
}

[Flags]
public enum NativeExplosionPasses
{
    None = 0,
    Initial = 1,
    Flare = 2,
    Fragments = 4
}

/// <summary>The battle result (opcode 031, 00407A20): 004140B0 puts the battle object in state 7 (or 6 first, a path
/// the chainlink replay never takes); 00414110 state 7 requests the Life Points change with consumption held and the
/// damage sound at counter 0, then adds 8 up to 0x100. The busy query 00413F10 holds the duel in states 4, 6 and 7.
/// Replay: every 031 holds 33 updates. Its card visual (0041CEE0, mode 2, 0x100) is not ported.</summary>
public static class NativeBattleResult
{
    public const int Updates = 0x100 / 8;
    /// <summary>What the 0x31 block holds after the sword: the opcode releases one update after its counter ends
    /// (every 0x31 measured holds 33), and the native 0x0C, 0x35 and 0x30 between 0x33 and 0x31 take one update each
    /// (jam BMbYGj, 13 attacks: 33 + 3 + 33). The three are added to this hold, after its start (sound and LP).</summary>
    public const int HoldUpdates = Updates + 1 + 3;
    /// <summary>Against a face-down target, 0x80 (00407E60: flips it face-up through 0040CD70) holds 12 and 0x75
    /// (the detail panel) 1 more before 0x31 (chainlink oWe014: 82 instead of 69).</summary>
    public const int FaceDownTargetUpdates = 12 + 1;
    /// <summary>004140B0 starts the battle object in state 6 before 7 when there is a defender, the defender's 0x31
    /// flags lack 0x2 (it stays on the field) and its side takes no damage: one more 0x100 counter. Every such 0x31 in
    /// the six other -speedy replays holds 65 instead of 33 (15/12/2026).</summary>
    public const int DefenderUnharmedUpdates = Updates;
}

/// <summary>Native update counts for the phase notice at 00480B40 / 00480C20 / 00480C60.</summary>
public static class NativePhaseNotice
{
    public const int StandardUpdates = 32;
    public const int BattleUpdates = 40;
    public const int BattleFrameCount = 7;

    /// <summary>Updates the notice holds the duel: the panel's busy query (vtable slot 0x14, 004812B0) answers busy
    /// while the turn flip counter (+0x150) is below 0x200 or the notice counter (+0x14C) is below 0x80. The fade from
    /// 0x80 to 0x100 is drawn while the next command already runs (replay timing: 0x50–0x52 hold 17 updates, 0x53 25).</summary>
    public static int HoldUpdates(bool battle) => battle ? 24 : 16;

    // 00481370 slows the counter in [0x40, 0x80); 00480DC5 selects the seven frames.
    public static int? BattleFrame(int elapsedUpdates) =>
        elapsedUpdates is >= 8 and < 22 ? (elapsedUpdates - 8) / 2 : null;

    public static (int Offset, int Opacity) Motion(int elapsedUpdates, bool battle, ReadOnlySpan<int> cosineFixed16)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedUpdates);
        if (cosineFixed16.Length != 512)
            throw new ArgumentException("Expected 512 x16.16 cosine values.", nameof(cosineFixed16));

        int limit = battle ? BattleUpdates : StandardUpdates;
        if (elapsedUpdates >= limit) return (0, 0);
        int counter = !battle || elapsedUpdates < 8 ? elapsedUpdates * 8
            : elapsedUpdates < 24 ? 0x40 + (elapsedUpdates - 8) * 4 : (elapsedUpdates - 8) * 8;
        // 00480D0D–00480D8E and 00480EBE–00480F04.
        if (counter < 0x40) return (cosineFixed16[counter * 2] >> 10, counter * 3);
        if (counter > 0x80) return (0, Math.Min(255, cosineFixed16[counter - 0x80] >> 8));
        return (0, 255);
    }
}

/// <summary>
/// Only the static counters and draw-phase windows are ported. In the native
/// object (00456730 / 004514B0), draw itself can deactivate the effect; the
/// caller must decide update/draw order. We do NOT derive seconds from ticks.
/// </summary>
public sealed class NativeExplosionTimeline
{
    public const int UpdateIncrement = 8;
    public const int Updates = 0xD0 / UpdateIncrement;
    public int Counter { get; private set; }
    public bool Active { get; private set; } = true;

    public void AdvanceNativeUpdate()
    {
        if (Active) Counter += UpdateIncrement;
    }

    public NativeExplosionPasses VisiblePasses() =>
        Active ? PassesAt(Counter) : NativeExplosionPasses.None;

    public static NativeExplosionPasses PassesAt(int counter)
    {
        NativeExplosionPasses result = NativeExplosionPasses.None;
        if (counter < 0x80) result |= NativeExplosionPasses.Initial;
        if (counter > 0x1f && counter < 0x90) result |= NativeExplosionPasses.Flare;
        if (counter > 0x7f && counter < 0xd0) result |= NativeExplosionPasses.Fragments;
        return result;
    }

    public void AfterNativeDraw()
    {
        if (Counter > 0xcf) Active = false;
    }
}

/// <summary>
/// Verified base-object dispatch predicates from 0045D040/0045D170.
/// Native sorting is ascending by key at offset +0x0C; equal-key ordering is
/// undocumented, so clients should not rely on a tie-break for fidelity.
/// </summary>
public static class NativeVisualDispatch
{
    public static bool Participates(bool active, uint objectMask, uint dispatchMask) =>
        active && (objectMask & dispatchMask) != 0;

    public static int CompareLayer(int firstKey, int secondKey) =>
        firstKey.CompareTo(secondKey);
}

/// <summary>
/// How long the original's queue spends on a card-moving command, in Classic updates, from its head to the next head
/// (probe 92/93 on the jam and chainlink replays). A handler takes one pass to start the move, the dispatcher gate
/// (0040CF20) skips the queue while the card travels and still reports busy on the releasing call, and one more pass
/// finishes: the App's travel alone is shorter by those passes. Used as each command's minimum length.
/// </summary>
public static class NativeCommandPacing
{
    /// <summary>0x61 → 00571E30: three stages around the 8-step card travel (static + measured).</summary>
    public const int DrawUpdates = 12;
    /// <summary>0x8E → 00408EE0: a hand card to the Graveyard (discard, End Phase discard); measured, every sample 11.</summary>
    public const int DiscardUpdates = 11;
    /// <summary>0x55, the End Phase notice: 17.</summary>
    public const int EndNoticeUpdates = 17;
    /// <summary>0x02, one update right before every turn advance (0x03): 341 of 341 samples of the eight probes.</summary>
    public const int TurnEndPassUpdates = 1;
    /// <summary>0x79: one card destroyed by an effect; measured, every sample 7.</summary>
    public const int DestroyUpdates = 7;
    /// <summary>0x8F → 00409240: a resolved Spell/Trap travels to the Graveyard; measured, every sample 11.</summary>
    public const int ResolvedSpellToGraveyardUpdates = 11;
    /// <summary>0x8F also carries a field card back into a Deck (Parasite Paracide after 0x86); jam BMbYGj, 3 of 3
    /// samples 11.</summary>
    public const int ReturnToDeckUpdates = 11;
    // 0x62 (00571FC0) sends the top card of the Deck to the Graveyard: 13 updates (esgota-cartas-2 seq 105).
    public const int DeckToGraveyardUpdates = 13;
    /// <summary>Each further card of one 0x62 call: 11 (3 cards 35, 5 cards 57; esgota-cartas-2 RbGchg, 5 samples).</summary>
    public const int DeckToGraveyardNextUpdates = 11;
    /// <summary>0x8E (00408EE0) moving a card from the hand (region 0x0B) or a Graveyard (0x0E) to the banished zone (0x0F):
    /// 42 updates in exodia k5fSE9 (hand once, Graveyard twice). The first Graveyard banish, right after the Main Phase
    /// notice (0x52), lasted 58; those 16 are not explained.</summary>
    public const int BanishUpdates = 42;
    /// <summary>0x73 (a face-up card's automatic effect starts; 35 updates in all 9 samples of the probes), then 0x8E from
    /// the banished zone to the hand (11): Lightforce Sword's card returning in the Standby Phase (exodia k5fSE9, 46).</summary>
    public const int AutomaticEffectNoticeUpdates = 35;
    public const int SetAsideReturnUpdates = AutomaticEffectNoticeUpdates + 11;
    /// <summary>0x8E (00408EE0) moving a card from the Deck (region 0x0D) or a Graveyard (0x0E) to the hand (0x0B), before
    /// it is shown: 11 updates in all 21 samples of the eight probes (13 from the Deck, 8 from a Graveyard).</summary>
    public const int ZoneToHandMoveUpdates = 11;
    /// <summary>0x8F carrying a field card to the hand (region 0x0B): 11 updates in all 8 samples of the probes (Wall of
    /// Illusion's attacker, esgota-cartas, exodia2's two returns before a hand shuffle).</summary>
    public const int FieldToHandUpdates = 11;
    /// <summary>A Graveyard monster becoming an Equip Card (Sword Hunter): 0x90 out of the Graveyard (11), then 0xB2, the
    /// equip (25). perdi RznMX1 621/691, both samples.</summary>
    public const int GraveyardEquipUpdates = 11 + EquipLinkUpdates;
    /// <summary>0xB2, a card attached as equipment (after the 0x08 pick of an Equip Spell, after Premature Burial's
    /// summon): 25 in all 12 samples of the eight probes.</summary>
    public const int EquipLinkUpdates = 25;
    /// <summary>0xB1 marking a chain link negated by the next one: after that link's 0x0B and before the 0x79 of the negated card,
    /// 25 updates in all 6 samples (perdi RznMX1 47, esgota-cartas qgIioY 616/1215, jam DwO58p 674, relinquished Wx9njs 265/578).
    /// The negated link's own 0x0B later carries a 0xB1 of 1.</summary>
    public const int LinkNegatedUpdates = 25;
    /// <summary>A random pick from a hand: 0x21 (34), then 0x08 on the picked card (17), in all 4 samples (Delinquent Duo in
    /// chainlink, esgota-cartas and replaycomrelinquishe; Lightforce Sword in exodia).</summary>
    public const int RandomHandPickUpdates = 34 + 17;
    /// <summary>0x1F (0040AD90) turns the card in the hand and waits until no field object is busy (0041D050); the hand's
    /// own animation sets the length. Near hand (native side 1, the App's view): 34 in all 13 samples of the probes (6
    /// after a Deck search, after 0x75's 1; 7 from a Graveyard, Sinister Serpent). Far hand: 49 in all 9 samples (Deck
    /// searches, after 0x75's 1).</summary>
    public const int NearHandTurnUpdates = 34, FarHandTurnUpdates = 49;
    /// <summary>A hand card looked at by an effect (Crush Card's drawn cards, its hand check): 0x75 (1), then the 0x1F turn.
    /// replaycomrelinquishe Wx9njs: far 50 in 15+ samples, near 35.</summary>
    public static int HandCardShownUpdates(bool nearHand) => 1 + (nearHand ? NearHandTurnUpdates : FarHandTurnUpdates);
    // 0x8E, then 0x1F: a Graveyard card back to the hand. The far hand has no sample; the same 0x1F is assumed.
    public static int GraveyardToHandUpdates(bool nearHand) =>
        ZoneToHandMoveUpdates + (nearHand ? NearHandTurnUpdates : FarHandTurnUpdates);
    // 0x8E, then the searched Deck card shown (0x75, 1) and turned in the hand (0x1F): esgota-cartas 519-521 (far, 50),
    // esgota-cartas-2 (near, 35).
    public static int DeckToHandUpdates(bool nearHand) =>
        ZoneToHandMoveUpdates + 1 + (nearHand ? NearHandTurnUpdates : FarHandTurnUpdates);
    /// <summary>A card Set from the hand: the native head lasts 34 (0xCE monster, 0xCF Spell/Trap; jam BMbYGj and
    /// chainlink oWe014, every sample without a reaction or an effect). The App's flight plus the 22-update Set frame is
    /// 31, and the App takes 2 more updates to the next command (FinishNormalPlacement): a monster Set holds 32. A
    /// Spell/Trap Set is followed by two native 0x0D passes (36 to the next head): it holds 34.</summary>
    public const int MonsterSetUpdates = 32, SpellTrapSetUpdates = 34;
    /// <summary>A Normal Summon from the hand: 0xCE (13, the flight), 0x6F (34, the summon effect of 0044F9F0) and 0x92
    /// (1) before the next operation, 48 in every sample of the eight probes (about 100; a 0x6F of 36 comes with a longer
    /// 0x92). The App's flight (11) plus the 33-update effect is 44, and it takes 2 more updates to the next command: a
    /// summon holds 46.</summary>
    public const int NormalSummonUpdates = 46;
    /// <summary>Before an untributed Normal Summon's 0xCE: 0x0D (A=16), 0x0D (A=17) and 0xE6 (type 0), one update each, in
    /// 89 of the 94 samples of the eight probes (4 after a 0x54 lack the first 0x0D, 1 adds 0x0D (19)). A monster Set has only 0x0D (17), sometimes with 0x0D (19); a Spell/Trap
    /// none.</summary>
    public const int NormalSummonPreludeUpdates = 3;
    /// <summary>Leaving the Battle Phase: 0x0C (1), 0x56 (1), 0x0D (1) and the 0x54 notice (17) = 20 in ~80 samples of the
    /// eight probes; the App takes one update more to the next command: it holds 19. (Entering it, 0x32 + 0x53 25 + 0x56 =
    /// 27, already measures within ±0.6 on average per replay: no hold.)</summary>
    public const int LeaveBattleUpdates = 19;
    /// <summary>0x0C and 0x56 alone, when end-of-battle effects come before the 0x54 notice.</summary>
    public const int BattleEndPassUpdates = 2;
    /// <summary>0x3C: the battle removal snapshot before the damage; jam BMbYGj 15 of 15 and chainlink oWe014 11 of 16
    /// samples 4.</summary>
    public const int BattleRemovalSnapshotUpdates = 4;
    /// <summary>0x72 of a card in the hand (00406B20 stage 0 calls 0044EF40(7) and 0041CF60(side, 0xE, card); stage 1
    /// waits on 0041D050): the card comes out of the hand before the usual 20-update use. Jam BMbYGj, both samples
    /// 36.</summary>
    public const int HandEffectUseUpdates = 36;
    /// <summary>0x72 of a Graveyard card below the top of its pile (00406B20 stage 0 moves it to the top with
    /// 0056C910/0056C9E0, calls 0044EF40(7) and 0041CF60(side, 0xE, card); stage 1 waits on 0041D050): 27 updates
    /// instead of 20. In the eight probes every Graveyard 0x72 lasts 20 or 27 (esgota-cartas qgIioY 4 of 14 at 27:
    /// Witch of the Black Forest and Sangan after Raigeki).</summary>
    public const int GraveyardEffectUseUpdates = 27;
    /// <summary>0x03, the turn advance, before the turn flip (0x01, 64) and the Draw notice (0x50, 17): 1 in every
    /// sample (jam BMbYGj 52, chainlink oWe014 28).</summary>
    public const int TurnAdvanceUpdates = 1;
    /// <summary>0xAE → 0040AFC0: the face-down monsters of one side swap zones (005BDDB0 draws; fewer than two ends at
    /// once); 0xC6 → 00406060: every hand card gets a card object (0041CEE0, mode 5, 0x200). Both wait on 0041D050 in
    /// substate 1. Chainlink -speedy (bsooYP, Cyber Jar), every sample 33. The shuffle itself is not drawn yet.</summary>
    public const int FieldShuffleUpdates = 33, HandShuffleUpdates = 33;
}

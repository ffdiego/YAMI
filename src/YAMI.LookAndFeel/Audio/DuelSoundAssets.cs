namespace YAMI.LookAndFeel;

public enum DuelSoundCue
{
    Start, TurnChange, BattlePhase, CardMove, Activation, Attack,
    Destruction, Tribute, SpecialSummon, Damage, Heal, FusionStart, FusionResult, DiceBounce, CardOpen, Exclusion, Break, Decide, Cursor, Return,
    SpiritMessage, SpiritMessagesComplete
}

/// <summary>Original DAT filenames with provisional semantic associations,
/// NOT a mapping of native descriptor IDs or physical archive order.</summary>
public static class DuelSoundAssets
{
    public const string InternalPrefix=@"joey\english\internal\";
    public const string StreamPrefix=@"joey\english\stream\";
    /// <summary>E25: the blow of a Tribute Summon on the table. Not in Voice.dat: it is heard only when a pack has it.</summary>
    public const string TributeImpact=InternalPrefix+"tribute_impact.wav";

    /// <summary>Effects and music. Not the voices: the mouths follow how long the original ones are.</summary>
    public static bool CanBeReplaced(string path) =>
        path.StartsWith(InternalPrefix,StringComparison.OrdinalIgnoreCase) && !path.StartsWith(InternalPrefix+"joey_",StringComparison.OrdinalIgnoreCase) || path.StartsWith(StreamPrefix,StringComparison.OrdinalIgnoreCase);

    public static string Effect(DuelSoundCue cue) => InternalPrefix+(cue switch
    {
        DuelSoundCue.Start=>"start.wav",
        DuelSoundCue.TurnChange=>"turn_change.wav",
        DuelSoundCue.BattlePhase=>"battle_turn.wav",
        DuelSoundCue.CardMove=>"card_move.wav",
        DuelSoundCue.CardOpen=>"card_open.wav",
        DuelSoundCue.Activation=>"magic_active.wav",
        DuelSoundCue.Attack=>"attack.wav",
        DuelSoundCue.Destruction=>"card_attacked_brake.wav", // 0x07, explosion 004511D0
        DuelSoundCue.Break=>"card_normal_brake.wav", // 0x08, end of the break constructor 00450C30
        DuelSoundCue.Tribute=>"ikenie.wav",
        DuelSoundCue.SpecialSummon=>"reborn.wav",
        DuelSoundCue.Damage=>"damage.wav",
        DuelSoundCue.Heal=>"life_up.wav",
        DuelSoundCue.FusionStart=>"fusion1.wav",
        DuelSoundCue.FusionResult=>"fusion2.wav",
        DuelSoundCue.DiceBounce=>"dice.wav",
        // Native descriptor 0x10000024: entry 0x24 of the 16-byte sound table that
        // precedes 005EFD88 (cursor.wav is 0x00; 0x0E reborn, 0x25 Joey_01 agree).
        DuelSoundCue.Exclusion=>"ignore.wav",
        DuelSoundCue.SpiritMessage=>"uija.wav", // 0x22, a letter of F-I-N-A-L (004580F0)
        DuelSoundCue.SpiritMessagesComplete=>"uija_all.wav", // 0x23, the five of them
        DuelSoundCue.Decide=>"decide.wav", // entry 1 (0x10000001) of the table at 005EFD48; not 0044EF40(1), which is silent
        DuelSoundCue.Cursor=>"cursor.wav", // entry 0 of the table at 005EFD48 (0x10000000)
        DuelSoundCue.Return=>"return.wav", // entry 2 (0x10000002): cancel/back, e.g. leaving the 2-Player screen (004207D0)
        _=>throw new ArgumentOutOfRangeException(nameof(cue))
    });

    // Stream bank 005F0A30: 16-byte entries (name pointer, ...) up to the null sentinel 005F0B10.
    private static readonly string[] streams =
    [
        "_Dummy.wav", "m_menu.wav", "m_jyank.wav", "m_kaban.wav", "m_duel2.wav", "m_duel3.wav", "m_duel1.wav",
        "m_yuri.wav", "m_furi.wav", "m_win.wav", "m_lose.wav", "m_red.wav", "m_sum.wav", "m_get.wav",
    ];

    public static string StreamFile(int index) => StreamPrefix + streams[index];

    /// <summary>The second field of the entry: the menu's and the duel's music start over; the result's and the scenes' play once.</summary>
    public static bool Repeats(string stream) => Array.FindIndex(streams, name => StreamPrefix + name == stream) is >= 1 and <= 8;

    /// <summary>
    /// Duel music by 0044C320: the opponent's Life Points minus the human player's (relative to
    /// 00A54E5C) of 3000 or more select m_furi (stream 8), -3000 or less m_yuri (7); otherwise the duel
    /// mode 005F3294 picks m_duel1 (3), m_duel3 (1) or m_duel2. Observed by ear in the original
    /// (maintainer, 2026-11-30): m_duel2 is the Single Duel, m_duel3 the Match Duel (best of 3, mode 1),
    /// m_yuri plays while winning and m_furi while losing. The App only has Single Duel, so mode 0.
    /// </summary>
    public static string DuelMusic(int playerLife, int opponentLife, int nativeMode = 0) =>
        StreamFile(NativeDuelAudioCues.DuelMusic((ushort)Math.Clamp(opponentLife, 0, ushort.MaxValue),
            (ushort)Math.Clamp(playerLife, 0, ushort.MaxValue), nativeMode).Index);

    /// <summary>The music of the result, asked by the banner itself when it is made (00451B80: stream 9 for the player's victory, 10 for the rest).</summary>
    public static string ResultMusic(bool won) => StreamFile(won ? 9 : 10);

    public static string? Music(string screen) => screen switch
    {
        "menu" or "cards" or "deck" or "card-swap" or "options"=>StreamPrefix+"m_menu.wav",
        "duel"=>StreamFile(4),
        // 0045E670 requests 0x20000002: stream 2 of the bank 005F0A30.
        "janken"=>StreamFile(2),
        "duel-menu" or "replays"=>StreamPrefix+"m_menu.wav",
        // 00420310 requests 0x20000003 for the 2-Player Duel screen: stream 3 of the bank.
        "two-player"=>StreamFile(3),
        _=>null
    };
}

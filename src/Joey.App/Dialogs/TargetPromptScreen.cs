using Joey.Core;
using Joey.LookAndFeel;

static partial class Game
{
    static NativeDialogTable? dialogTable;
    static bool dialogTableMissing;
    // The last field-target prompt the human closed with OK; its picks are open until another prompt replaces it.
    static object? acknowledgedTargetPrompt;

    static NativeDialogTable? LoadDialogTable()
    {
        if (dialogTable is not null || dialogTableMissing || graphics is null) return dialogTable;
        try
        {
            dialogTable = new NativeDialogTable(graphics.ReadBytes(NativeDialogTable.IndexEnglish),
                graphics.ReadBytes(NativeDialogTable.TextEnglish));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            Console.Error.WriteLine("[dialog] no dlg text table: " + ex.Message);
            dialogTableMissing = true;
        }
        return dialogTable;
    }

    static string CardNameByResource(int resourceId) =>
        cards.FirstOrDefault(card => card.Id == resourceId) is { } named ? CardName(named) : "";

    /// <summary>True when the card's native target step shows its own text first (00593440 → 00592BB0).</summary>
    /// <summary>Not native: how to end a pick that may stop short. The original's lists end with the right button too.</summary>
    static void DrawFinishHint() => UiMessage("Right button: stop choosing.", 525, 556);

    /// <summary>What the OK window says before a card's field pick: the card's own text, or the game's general one for the
    /// kind of card, where the original's text is not known. Null keeps 00592BB0's; empty shows nothing.</summary>
    static string? FieldPickText(PendingCardChoice choice) =>
        choice.Prompt is not null || HasNativeTargetPrompt(choice.Source) || LoadDialogTable() is not { } table ? choice.Prompt
            : choice is { PicksSpellTrap: true, PicksMonster: true } ? "Designate 1 card."
            : choice.PicksSpellTrap ? NativeTargetPrompt.Resolve(AnySpellTrapCard, table, CardNameByResource) : table[NativeTargetPrompt.DefaultDialog];

    const int AnySpellTrapCard = 0x46E; // Mystical Space Typhoon's text: any Spell or Trap Card

    static bool HasNativeTargetPrompt(Card source) => NativeTargetPrompt.Uses(source.Id);

    /// <summary>
    /// 00593440 step 0: once candidates exist, 00592BB0 sets the card's dlg text and the type-0 window shows it with
    /// OK; only then (step 1) is the target picked on the field, with no caption. Returns true while that window is
    /// still owed for <paramref name="key"/>. Cards outside 00593440 and runs without the DAT skip it, unless the
    /// card step brings its own native <paramref name="text"/>.
    /// </summary>
    static bool TargetPromptPending(object key, Card source, Func<bool> isCurrent, Action? acknowledged = null,
        string? text = null)
    {
        if (Equals(acknowledgedTargetPrompt, key) || text is "" || (text is null && !HasNativeTargetPrompt(source)) ||
            !LoadDialogResources() || LoadDialogTable() is not { } table) return false;
        // Another window (a chain question, say) is still up: the prompt waits for it, never replaces it.
        if (yesNoDialog is { } open && !Equals(open.Key, key)) return true;
        ShowPromptDialog(key, text ?? NativeTargetPrompt.Resolve(source.Id, table, CardNameByResource), isCurrent, () =>
        {
            acknowledgedTargetPrompt = key;
            acknowledged?.Invoke();
        });
        return true;
    }
}

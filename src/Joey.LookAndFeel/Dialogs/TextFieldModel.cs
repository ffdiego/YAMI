namespace Joey.LookAndFeel;

/// <summary>A one-line text field (U7): the text and the caret, without fonts, keys or a window.</summary>
public sealed class TextFieldModel(int maximumLength)
{
    public string Text { get; private set; } = "";
    /// <summary>Position of the caret, from 0 to the length of the text.</summary>
    public int Caret { get; private set; }

    public void Set(string text)
    {
        Text = Clean(text) is var clean && clean.Length > maximumLength ? clean[..maximumLength] : clean;
        Caret = Text.Length;
    }

    /// <summary>Types or pastes at the caret; line breaks become spaces and what does not fit is dropped.</summary>
    public void Insert(string text)
    {
        string clean = Clean(text);
        int room = maximumLength - Text.Length;
        if (clean.Length > room) clean = clean[..room];
        Text = Text.Insert(Caret, clean);
        Caret += clean.Length;
    }

    public void Backspace(bool word = false) { int from = word ? WordStart() : Math.Max(0, Caret - 1); Remove(from, Caret); }
    public void Delete() => Remove(Caret, Math.Min(Text.Length, Caret + 1));
    public void Move(int offset) => MoveTo(Caret + offset);
    public void MoveTo(int position) => Caret = Math.Clamp(position, 0, Text.Length);

    private void Remove(int from, int to)
    {
        Text = Text.Remove(from, to - from);
        Caret = from;
    }

    private int WordStart()
    {
        int at = Caret;
        while (at > 0 && Text[at - 1] == ' ') at--;
        while (at > 0 && Text[at - 1] != ' ') at--;
        return at;
    }

    private static string Clean(string text) =>
        new([.. text.ReplaceLineEndings(" ").Where(c => !char.IsControl(c))]);
}

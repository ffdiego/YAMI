using Joey.Core;
using Joey.LookAndFeel;

/// <summary>U7: the text field and the search by card name.</summary>
static class UiControlChecks
{
    public static void Run(Action<bool, string> check)
    {
        var field = new TextFieldModel(12);
        field.Insert("Baby");
        field.Insert(" Dragon and more");
        check(field.Text == "Baby Dragon " && field.Caret == 12, "U7 a field drops what does not fit");
        field.Set("Baby Dragon");
        field.MoveTo(4);
        field.Insert("x");
        field.Backspace();
        field.Backspace();
        field.Delete();
        check(field.Text == "BabDragon" && field.Caret == 3, "U7 typing and erasing happen at the caret");
        field.Set("Red Eyes  ");
        field.Backspace(word: true);
        check(field.Text == "Red " && field.Caret == 4, "U7 erasing a word takes the spaces after it");
        field.Move(-99);
        field.Backspace();
        field.Backspace(word: true);
        field.MoveTo(99);
        field.Delete();
        check(field.Text == "Red " && field.Caret == 4, "U7 the ends of the text are safe");
        field.Set("a\r\nb\tc");
        check(field.Text == "a bc", "U7 a pasted line break becomes a space and control characters are dropped");

        Card[] cards = [.. new[] { "Blue-Eyes White Dragon", "Gearfried the Iron Knight", "Harpie's Feather Duster", "M-Warrior #1", "7 Colored Fish", "" }
            .Select((name, i) => new Card(i, (ushort)i, name, "", 0))];
        string Found(string query) => string.Join(",", CardSearch.ByName(cards, query).Select(c => c.Index));
        check(Found("") == "0,1,2,3,4,5" && Found("  ") == "0,1,2,3,4,5", "U5 an empty search shows every card");
        check(Found("blue eyes") == "0" && Found("BLUEEYES") == "0" && Found("dragon blue") == "0" && Found("Blue-Eyes") == "0",
            "U5 the search ignores case, hyphens and the order of the words");
        check(Found("harpies") == "2" && Found("harpie's") == "2" && Found("m-warrior #1") == "3" && Found("7") == "4" && Found("zzz") == "" &&
            Found("eiron") == "",
            "U5 the search ignores apostrophes and finds numbers");
    }
}

using System.Text;
using Joey.AI;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

// Who sits on the other side: Joey, or Kaiba and Yugi when the files of their games (Kaiba the Revenge, Yugi the Destiny) are there.
// Only the character comes from them, with his voice and his decks: the table, the menus and the cards stay Joey's. What they answer is in Joey.AI (KaibaPersona, YugiPersona).
static partial class Game
{
    sealed record Opponent(DuelCharacter Character, IReadOnlyDictionary<int, NativeReactionBank?> Reactions, IReadOnlyDictionary<int, CharacterScene> Scenes, IReadOnlyDictionary<int, CharacterCutIn> CutIns, JoeyVoiceLengths? Voices, string? VoiceFile);

    /// <summary>The opponents besides Joey that can be played, by id.</summary>
    static readonly Dictionary<string, Opponent> otherOpponents = [];
    static readonly Dictionary<string, IDuelPersona> offlinePersonas = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whose pictures and voices the persona at the table uses.</summary>
    static DuelCharacter OpponentCharacter => DuelCharacter.Find(persona.Id) ?? DuelCharacter.Joey;
    static Opponent? CurrentOpponent => otherOpponents.GetValueOrDefault(OpponentCharacter.Id);
    static IReadOnlyDictionary<int, NativeReactionBank?> ReactionBanks => OpponentCharacter.IsJoey ? liveReactionBanks : CurrentOpponent?.Reactions ?? new Dictionary<int, NativeReactionBank?>();
    static double? VoiceMilliseconds(uint request) => (OpponentCharacter.IsJoey ? joeyVoiceLengths : CurrentOpponent?.Voices)?.Milliseconds(OpponentCharacter.Voice(request));
    static bool PlayOpponentVoice(uint request) => OpponentCharacter.Voice(request) is { } path && duelAudio?.PlayBustVoice(path) == true;

    /// <summary>Looks for the other games: <c>dataK.dat</c> and <c>dataY.dat</c> beside Joey's, then the folders beside his. Or only where
    /// <c>--kaiba-dat=</c> and <c>--yugi-dat=</c> say.</summary>
    static void ConfigureOpponents(string[] args, string dataPath)
    {
        foreach (var character in DuelCharacter.All.Where(character => !character.IsJoey))
        {
            char game = char.ToUpperInvariant(character.Id[0]);
            var folders = GameFiles.FoldersBeside(dataPath);
            var places = Option(args, $"--{character.Id}-dat=") is string only ? [only]
                : folders.Prepend(Path.GetDirectoryName(Path.GetFullPath(dataPath))!).Select(folder => GameFiles.Named(folder, game))
                    .Concat(folders.Select(GameFiles.Plain)).OfType<string>();
            foreach (string path in places)
            {
                if (OpenGame(path) is not { } archive) continue;
                if (archive.Contains(CharacterScene.Manifest(character, 0)) && TryAdd(character, archive, path)) break;
                archive.Dispose();
            }
        }
    }

    static Archive? OpenGame(string path)
    {
        try { return new Archive(path); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[opponents] {path}: {ex.Message}");
            return null;
        }
    }

    static bool TryAdd(DuelCharacter character, Archive archive, string path)
    {
        var names = archive.Entries.Select(entry => entry.Name).ToArray();
        string Text(string name) => Encoding.Latin1.GetString(archive.Read(name));
        var scenes = new Dictionary<int, CharacterScene>();
        var reactions = new Dictionary<int, NativeReactionBank?>();
        var cutIns = new Dictionary<int, CharacterCutIn>();
        try
        {
            for (int result = 0; result <= 3; result++)
                scenes.Add(result, CharacterScene.Parse(character, result, Text(CharacterScene.Manifest(character, result)), names));
            foreach (int reaction in character.Reactions)
                reactions.Add(reaction, NativeReactionBank.Parse(character, reaction, Text(character.ReactionManifest(reaction)), names));
            cutIns.Add(CharacterCutIn.Activation, CharacterCutIn.Parse(character, false, Text(CharacterCutIn.Manifest(character, false)), names));
            if (character == DuelCharacter.Yugi) cutIns.Add(CharacterCutIn.Summon, CharacterCutIn.Parse(character, true, Text(CharacterCutIn.Manifest(character, true)), names));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException or NotSupportedException)
        {
            Console.Error.WriteLine($"[opponents] {character.Name} cannot be read from {path}: {ex.Message}");
            return false;
        }
        string? voices = GameFiles.VoiceOf(path);
        graphics.Add(character, archive);
        otherOpponents[character.Id] = new(character, reactions, scenes, cutIns, JoeyVoiceLengths.Open(voices, null), voices);
        duelDeckChooser?.AddOpponent(character.Id, archive);
        Console.WriteLine($"[opponents] {character.Name}: {path}");
        return true;
    }

    /// <summary>"joey", "kaiba", "yugi", or "random" for a different one each time.</summary>
    static string ChosenOpponent => Option(startupArgs, "--opponent=") ?? playerOptions.Opponent ?? "joey";
    static IReadOnlyList<(string Id, string Name)> OpponentChoices => [("joey", "Joey"), .. otherOpponents.Values.Select(other => (other.Character.Id, other.Character.Name)),
        .. otherOpponents.Count > 0 ? new[] { ("random", "Any") } : []];

    /// <summary>Settles who the next offline duel is against.</summary>
    static IDuelPersona SeatOpponent()
    {
        string id = ChosenOpponent.Trim().ToLowerInvariant();
        if (id == "random") id = Random.Shared.Next(otherOpponents.Count + 1) is var pick && pick == 0 ? "joey" : otherOpponents.Keys.ElementAt(pick - 1);
        return OpponentPersona(id);
    }

    /// <summary>That opponent, or Joey when there are no files for him.</summary>
    static IDuelPersona OpponentPersona(string id)
    {
        if (!otherOpponents.ContainsKey(id)) return offlinePersona;
        if (!offlinePersonas.TryGetValue(id, out var seated))
            offlinePersonas[id] = seated = PersonaCatalog.Create(id, ReactionSample, () => (uint)Random.Shared.Next())!;
        return seated;
    }

    /// <summary>The background fills the screen; everything else has the colour of its first corner see-through, as Joey's layers.</summary>
    static Texture2D SceneTexture(string resource) => resource.EndsWith(".yga", StringComparison.OrdinalIgnoreCase) ? graphics.Texture(resource) : ReactionLayerTexture(resource);

    static void DrawCharacterScene(CharacterScene scene, int counter, int variant, uint updates)
    {
        static (int, int) Measure(string resource) => SceneTexture(resource) is var texture ? (texture.Width, texture.Height) : default;
        foreach (var layer in scene.Sample(counter, variant, updates, effectCosine, Measure))
        {
            if (layer.Window is { } window) BeginLogicalScissor(window.X, window.Y, window.Width, window.Height);
            if (layer.Resource is null) Raylib.DrawRectangle(0, 0, 800, 600, Color.Black);
            else
            {
                var texture = SceneTexture(layer.Resource);
                // A whole screen has no colour to see through.
                Raylib.DrawTexture(texture.Width == 800 && texture.Height == 600 ? graphics.Texture(layer.Resource) : texture, layer.X, layer.Y, Color.White);
            }
            if (layer.Window is not null) Raylib.EndScissorMode();
        }
    }
}

using System.IO.Compression;
using System.Text;
using YAMI.Core;
using YAMI.LookAndFeel;
using YAMI.LookAndFeel.Enhanced.CardFaces;
using YAMI.Tools;

/// <summary>E21: packs are read as they are, in the player's order, and a bad one never stops the game.</summary>
static class ResourcePackChecks
{
    public static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "joey-packs-" + Guid.NewGuid().ToString("N")), shared = Path.Combine(root, "shared"), own = Path.Combine(root, "own");
        Directory.CreateDirectory(shared);
        Directory.CreateDirectory(own);
        void Zip(string directory, string file, params (string Name, string Text)[] files)
        {
            using var zip = ZipFile.Open(Path.Combine(directory, file), ZipArchiveMode.Create);
            foreach (var (name, text) in files)
                using (var stream = zip.CreateEntry(name).Open()) stream.Write(Encoding.UTF8.GetBytes(text));
        }
        string? Text(PackFile? file) => file is null ? null : Encoding.UTF8.GetString(file.Read());
        try
        {
            Zip(shared, "a.zip", ("pack.json", "{\"name\":\"First\",\"version\":\"2\"}"), ("sprites/j/x.bmp", "a-x"), ("sprites/j/y.bmp", "a-y"));
            Zip(shared, "b.zip", ("b-folder/pack.json", "{}"), ("b-folder/Sprites/J/X.BMP", "b-x"), ("b-folder/cards/art/37043180.jpg", "b-art"));
            Zip(shared, "c.zip", ("whole/sprites/j/x.bmp", "c-x"), ("__MACOSX/whole/sprites/j/._x.bmp", "no"));
            Zip(shared, "bad-json.zip", ("pack.json", "{"));
            File.WriteAllText(Path.Combine(shared, "not-a-zip.zip"), "hello");
            Zip(own, "a.zip", ("sprites/j/x.bmp", "own-x"));
            Directory.CreateDirectory(Path.Combine(own, "folder", "sprites", "j"));
            File.WriteAllText(Path.Combine(own, "folder", "pack.json"), "{\"name\":\"Folder\"}");
            File.WriteAllText(Path.Combine(own, "folder", "sprites", "j", "z.bmp"), "f-z");
            Directory.CreateDirectory(Path.Combine(own, "not-a-pack"));

            var errors = Console.Error;
            Console.SetError(TextWriter.Null);
            var installed = PackLibrary.Discover(shared);
            var both = PackLibrary.Discover(own, shared);
            Console.SetError(errors);
            check(installed.Select(pack => pack.Id).SequenceEqual(["a", "b", "bad-json", "c", "not-a-zip"]) && installed.Where(pack => pack.Pack is null).Select(pack => pack.Id).SequenceEqual(["bad-json", "not-a-zip"]) &&
                installed.All(pack => pack.Pack is not null || pack.Problem is { Length: > 0 }), "E21 every zip is found, and the ones that cannot be read say why");
            check(installed[0].Pack is { Name: "First", Version: "2" } && installed[1].Pack is { Name: "b", Version: null }, "E21 a pack says its name, or has its file's");
            check(both.Count(pack => pack.Id == "a") == 1 && Text(both.First(pack => pack.Id == "a").Pack!.Find("sprites/j/x.bmp")) == "own-x" &&
                both.Any(pack => pack.Pack?.Name == "Folder") && !both.Any(pack => pack.Id == "not-a-pack"), "E21 the player's folder wins over the shared one, and a folder with pack.json is a pack");

            ResourcePacks Use(params PackChoice[] choices) => new(PackLibrary.On(installed, PackLibrary.Arrange(installed, choices)));
            var ab = Use(new("a", true), new("b", true), new("c", false));
            check(Text(ab.Find(@"sprites\j\X.bmp")) == "a-x" && Text(ab.Find("sprites/j/y.bmp")) == "a-y" && Text(Use(new("b", true), new("a", true), new("c", false)).Find("sprites/j/x.bmp")) == "b-x" &&
                Text(Use(new("c", true), new("b", true), new("a", true)).Find("sprites/j/x.bmp")) == "c-x" && Text(Use(new("b", false), new("a", true), new("c", false)).Find("sprites/j/x.bmp")) == "a-x",
                "E21 the first pack that is on gives the file, in any case, also from a zipped folder");
            check(Text(new HdArtworkStore(ab).Artwork(new Card(0, 255, "Dimensional Warrior", "", 0))) == "b-art", "E21 card art comes from a pack by passcode");

            var arranged = PackLibrary.Arrange(installed, [new("C", false), new("gone", true), new("a", true)]);
            check(arranged.Select(choice => (choice.Id, choice.On)).SequenceEqual([("b", true), ("bad-json", true), ("not-a-zip", true), ("C", false), ("a", true)]), "E21 a new pack comes first and on, and one that is gone is forgotten");
            check(Enumerable.Range(0, 200).AsParallel().WithDegreeOfParallelism(8).All(i => Text(installed[0].Pack!.Find(i % 2 == 0 ? "sprites/j/x.bmp" : "sprites/j/y.bmp")) == (i % 2 == 0 ? "a-x" : "a-y")),
                "E21 several threads read a zip at once");

            string game = Path.Combine(root, "game"), taken = Path.Combine(game, "user", "packs");
            Directory.CreateDirectory(taken);
            Zip(taken, "mine.zip", ("sprites/j/x.bmp", "old"));
            Zip(game, "mine.zip", ("sprites/j/x.bmp", "new"));
            Zip(game, "words.zip", ("text/cards.json", "{}"));
            Zip(game, "YAMI-0.1.0.zip", ("YAMI/YAMI.exe", "game"), ("YAMI/appsettings.json", "{}"));
            File.WriteAllText(Path.Combine(game, "broken.zip"), "hello");
            var movedIn = PackLibrary.TakeIn(game, taken);
            using (var replaced = ResourcePack.OpenZip(Path.Combine(taken, "mine.zip")))
                check(movedIn.Order().SequenceEqual(["mine.zip", "words.zip"]) && Text(replaced.Find("sprites/j/x.bmp")) == "new" && File.Exists(Path.Combine(taken, "words.zip")) &&
                    Directory.GetFiles(game, "*.zip").Select(Path.GetFileName).Order(StringComparer.Ordinal).SequenceEqual(["YAMI-0.1.0.zip", "broken.zip"], StringComparer.Ordinal) && PackLibrary.TakeIn(game, taken).Count == 0,
                    "E21 a pack beside the game goes to the packs, and any other .zip stays");

            Directory.CreateDirectory(Path.Combine(root, "one", "sounds"));
            Directory.CreateDirectory(Path.Combine(root, "two", "sounds"));
            File.WriteAllText(Path.Combine(root, "one", "sounds", "Attack.ogg"), "one");
            File.WriteAllText(Path.Combine(root, "two", "sounds", "attack.wav"), "two");
            File.WriteAllText(Path.Combine(root, "two", "sounds", "m_duel2.mp3"), "music");
            var sounds = new ResourcePacks([ResourcePack.OpenFolder(Path.Combine(root, "one")), ResourcePack.OpenFolder(Path.Combine(root, "two"))]);
            check(sounds.Sound(DuelSoundAssets.Effect(DuelSoundCue.Attack)) is { Extension: ".ogg" } attack && Text(attack) == "one" && Text(sounds.Sound(DuelSoundAssets.StreamFile(4))) == "music" &&
                sounds.Sound(DuelSoundAssets.Effect(DuelSoundCue.Damage)) is null, "E25 a sound comes from the first pack that has its name, in any format");
            check(DuelSoundAssets.CanBeReplaced(DuelSoundAssets.TributeImpact) && !DuelSoundAssets.CanBeReplaced(NativeOpeningPlayback.VoicePath(0x10000025)), "E25 packs change effects and music, never the voices");

            string art = Path.Combine(root, "art"), made = Path.Combine(root, "made.zip");
            Directory.CreateDirectory(art);
            File.WriteAllText(Path.Combine(art, "1.jpg"), "one");
            File.WriteAllText(Path.Combine(art, "2.jpg.part"), "half");
            int Tool(params string[] args) => ToolCli.Run(["pack", .. args], TextWriter.Null, TextWriter.Null);
            check(Tool("create", made, "--name", "Mine", "--version", "1.1", "--art", art) == 0 && Tool("show", made) == 0 && Tool("create", made, "--name", "Mine", "--art", art) == 1 &&
                Tool("create", made, "--name", "Mine", "--art", art, "--force") == 0 && Tool("create", Path.Combine(root, "x.zip"), "--name", "Empty") == 1, "E21 YAMI.Tools makes a pack, and replaces one only when told to");
            using var mine = ResourcePack.OpenZip(made);
            check(mine is { Name: "Mine", Id: "made" } && Text(mine.Find("cards/art/1.jpg")) == "one" && mine.Files.Count == 2, "E21 the pack made has its manifest and the finished downloads only");

            // E24: card texts.
            string map = Path.Combine(root, "map.json"), database = Path.Combine(root, "pt.json"), texts = Path.Combine(root, "cards-pt.zip"), mended = Path.Combine(root, "mended");
            File.WriteAllText(map, """{"cards":{"34":{"name":"Dark Magician","passcode":10,"images":[10,11]},"21":{"name":"Summoned Skull","passcode":21},"99":{"name":"Bat","passcode":99},"1249":{"name":"Cyber Harpie","passcode":80}}}""");
            File.WriteAllText(database, """{"data":[{"id":11,"name":"Mago Negro","desc":"● O mago.\r\nForte.","card_images":[{"id":11}]},{"id":21,"name":"Caveira Invocada","desc":"Um demônio (dos \"grandes\").\n\n(Este card é tratado como um card \"Arquidemônio\".)","card_images":[]},{"id":80,"name":"Cyber Lady Harpia","desc":"(O nome deste card é \"Lady Harpia\".)"}]}""");
            Directory.CreateDirectory(Path.Combine(mended, "text"));
            File.WriteAllText(Path.Combine(mended, "pack.json"), "{}");
            File.WriteAllText(Path.Combine(mended, "text", "cards.json"), """{"cards":{"21":{"name":"Caveira"}}}""");
            check(Tool("text", "--database", database, "--map", map, "--output", texts) == 0 && Tool("text", "--database", database, "--map", map, "--output", texts) == 1 && Tool("text", "--language", "xx", "--output", Path.Combine(root, "y.zip")) == 1,
                "E24 YAMI.Tools makes a pack of card texts from the site's answer");
            Card magician = new(0, 34, "Dark Magician", "The ultimate wizard.", 0), skull = new(1, 21, "Summoned Skull", "A fiend.", 0), bat = new(2, 99, "Bat", "A bat.", 0);
            using (ResourcePack translated = ResourcePack.OpenZip(texts), mine2 = ResourcePack.OpenFolder(mended))
            {
                var read = CardTexts.From([mine2, translated]);
                check(read.Name(magician) == "Mago Negro" && read.Description(magician) == "• O mago.\nForte." && read.Description(skull) == "Um demônio (dos \"grandes\")." && read.Name(bat) == "Bat" && read.Description(bat) == "A bat." &&
                    read.Description(new(3, 1249, "Cyber Harpie", "", 0)) == "(O nome deste card é \"Lady Harpia\".)",
                    "E24 a translated card shows its texts, without the notes about archetypes; another keeps its own");
                check(read.Name(skull) == "Caveira" && CardTexts.From([translated]).Name(skull) == "Caveira Invocada" && CardTexts.None.Name(skull) == skull.Name, "E24 the first pack wins, one text at a time");
                check(CardSearch.ByName([magician, skull, bat], "magico negro", read.Translated).Count == 0 && CardSearch.ByName([magician, skull, bat], "MAGO", read.Translated).Single() == magician &&
                    CardSearch.ByName([magician, skull, bat], "dark", read.Translated).Single() == magician && CardSearch.Matches("Dragão Negro", "dragao"), "E24 a card is found by either name, with or without accents");
            }
            bool Refused(string json) { try { CardTexts.Parse(System.Text.Encoding.UTF8.GetBytes(json)); return false; } catch (InvalidDataException) { return true; } }
            check(Refused("[]") && Refused("{}") && Refused("""{"cards":{"x":{"name":"a"}}}""") && Refused("""{"cards":{"1":{"name":2}}}"""), "E24 a file that is not a list of card texts is refused");
            foreach (var pack in installed.Concat(both)) pack.Pack?.Dispose();
        }
        finally { Directory.Delete(root, true); }
    }
}

using System.Text;
using Joey.AI;
using Joey.Core;
using Joey.LookAndFeel;

/// <summary>I08: Kaiba and Yugi as opponents, from the tables of their own executables.</summary>
static class OpponentChecks
{
    public static void Run(Action<bool, string> check)
    {
        IDuelPersona Kaiba(uint sample) => new KaibaPersona(_ => sample, () => sample);
        IDuelPersona Yugi(uint sample) => new YugiPersona(_ => sample, () => sample);
        static PersonaReaction R(int bust, uint voice) => new(bust, 0x10000000 | voice);

        check(PersonaCatalog.Create("Kaiba", _ => 0, () => 0) is KaibaPersona && PersonaCatalog.Create("yugi", _ => 0, () => 0) is YugiPersona && PersonaCatalog.Create("pegasus", _ => 0, () => 0) is null,
            "I08 this build plays Joey, Kaiba and Yugi");

        check(Kaiba(1).OwnActivation(1, 21, 0, false, ownTurn: true) == R(5, 0x34) && Kaiba(1).OwnActivation(1, 21, 0, false, ownTurn: false) == R(5, 0x33) &&
            Kaiba(0).OwnActivation(1, 22, 0, false, true) == R(9, 0x36) && Kaiba(0).OwnActivation(1, 22, 2, false, true) == R(9, 0x4d) &&
            Kaiba(1).OwnActivation(0x3f0, 22, 0, false, true) == R(9, 0x40) && Kaiba(0).OwnActivation(0x3c0, 21, 0, false, true) is null &&
            Kaiba(0).OwnActivationAfter(0x3c0, 21) == R(12, 0x64) && Kaiba(0).OwnActivationAfter(1, 21) == R(9, 0x35) && Kaiba(0).OwnActivationAfter(1, 22) is null &&
            Kaiba(0).OpponentActivationBefore(22) is null && Kaiba(0).OpponentActivation(1, 21) == R(11, 0x4e) && Kaiba(0).OpponentActivation(0x3f0, 22) == R(3, 0x50) && Kaiba(0).OpponentActivation(1, 22) == R(11, 0x53),
            "I08 Kaiba on Spells and Traps (00401C80, 00401E40)");
        check(Kaiba(2).Summon(true, 1, 2000, 1) is { Kind: PersonaSummonKind.Reaction, ReactionNumber: 8, PrimarySound: 0x10000026, SecondarySound: 0x10000028 } &&
            Kaiba(0).Summon(true, 0x179, 2100, 2) is { ReactionNumber: 8, SecondarySound: 0x1000002b } && Kaiba(0).Summon(true, 1, 1900, 1) == default &&
            Kaiba(0).Summon(true, 0, 3000, 2) is { ReactionNumber: PersonaReaction.ActivationScene, PrimarySound: 0x10000029 } && Kaiba(0).Summon(true, 1, 500, 3) is { PrimarySound: 0x10000049 } &&
            Kaiba(0).Summon(false, 1, 2000, 1) is { ReactionNumber: 3, PrimarySound: 0x1000004f } && Kaiba(0).Summon(false, 1, 1000, 2) is { Kind: PersonaSummonKind.SoundOnly, PrimarySound: 0x1000004f },
            "I08 Kaiba on Summons (004021A0)");
        check(new[] { 400, 1200, 1700, 2100 }.Select(damage => Kaiba(0).Damage(true, 8000, damage)).SequenceEqual([R(2, 0x41), R(6, 0x42), R(10, 0x43), R(10, 0x44)]) &&
            Kaiba(0).Damage(true, 8000, 400) == R(2, 0x41) && Kaiba(0).Damage(true, 4000, 2100) == R(3, 0x45) && Kaiba(0).Damage(true, 1000, 1000) == R(7, 0x46) && Kaiba(0).Damage(false, 8000, 400) is null,
            "I08 Kaiba on damage (004028E0)");
        check(Kaiba(0).Set(true, 0) == R(0, 0x3d) && Kaiba(0).Set(true, 1) == R(0, 0x3d) && Kaiba(0).Set(false, 1) is null && Kaiba(0).PositionChange(true, true) is null &&
            Kaiba(0).Destroyed(true, 2000, 4) == R(3, 0x54) && Kaiba(0).Destroyed(false, 2300, 8) is null && Kaiba(0).Destroyed(false, 2400, 8) == R(0, 0x24),
            "I08 Kaiba speaks for every card he Sets, and the Level of a monster lost does not matter");
        check(Kaiba(1).Result(2, 3) == new PersonaResult(2, 1, 0x10000056) && Kaiba(1).Result(3, 1) == new PersonaResult(3, 0, 0x10000058) && Kaiba(5).OpeningVariant() == 2, "I08 Kaiba's opening and result voices");

        check(Yugi(0).OwnActivation(1, 22, 0, false, true) == R(0, 0x33) && Yugi(1).OwnActivation(1, 21, 0, false, true) == R(0, 0x31) && Yugi(2).OwnActivation(1, 21, 0, false, false) == R(0, 0x31) &&
            Yugi(0).OpponentActivationBefore(22) == R(1, 0x50) && Yugi(0).OpponentActivationBefore(21) is null && Yugi(1).OpponentActivation(1, 21) == R(2, 0x4c) && Yugi(0).OpponentActivation(1, 22) is null &&
            Yugi(0).OwnActivationAfter(0x420, 21) == R(0, 0x38) && Yugi(0).OwnActivationAfter(1, 21) == R(0, 0x32),
            "I08 Yugi looks at the opponent's Spell before it is seen, and only speaks of his own (00404210, 004043D0)");
        check(Yugi(0).Damage(true, 8000, 2100) == R(7, 0x41) && Yugi(2).Damage(true, 4000, 100) == R(6, 0x43) && Yugi(2).Damage(true, 100, 100) == R(7, 0x41) &&
            Yugi(0).Damage(true, 8000, 1600) == R(7, 0x3f) && Yugi(1).Damage(true, 8000, 1500) == R(5, 0x3e) && Yugi(0).Damage(true, 8000, 1500) == R(5, 0x40),
            "I08 Yugi on damage (00404B60)");
        check(PersonaReaction.ActivationScene == CharacterCutIn.Activation && PersonaReaction.SummonScene == CharacterCutIn.Summon && Yugi(1).OwnActivation(0x15b, 22, 0, false, true) == R(101, 0x2d) &&
            Yugi(1).Summon(true, 0x22, 2500, 2) is { ReactionNumber: 114, PrimarySound: 0x10000026 } && Yugi(2).Summon(true, 0x15, 2500, 1) is { ReactionNumber: 112, PrimarySound: 0x10000027 } &&
            Yugi(1).Summon(true, 0x22, 2500, 4) is { Kind: PersonaSummonKind.SoundOnly, PrimarySound: 0x10000026 }, "I08 Yugi's scenes: Swords of Revealing Light and his own monsters, with one Tribute or two");
        check(Yugi(0).Summon(true, 0x15, 2500, 3) is { Kind: PersonaSummonKind.SoundOnly, PrimarySound: 0x10000027 } && Yugi(0).Summon(true, 1, 2500, 2) == default && Yugi(0).Summon(false, 1, 2000, 1) is { ReactionNumber: 4, PrimarySound: 0x1000004d } &&
            Yugi(0).PositionChange(true, true) == R(0, 0x45) && Yugi(0).Result(1, 3) == new PersonaResult(1, 0, 0x10000056), "I08 Yugi on Summons, positions and the result");

        check(DuelCharacter.Joey.Voice(0x10000025) == DuelSoundAssets.InternalPrefix + "joey_01.wav" &&
            DuelCharacter.Kaiba.Voice(0x10000021) == @"kaiba\english\internal\ka01.wav" && DuelCharacter.Kaiba.Voice(0x10000065) == @"kaiba\english\internal\ka69.wav" && DuelCharacter.Kaiba.Voice(0x10000066) is null &&
            DuelCharacter.Yugi.Voice(0x1000001e) == @"yugi\english\internal\yugi_01.wav" && DuelCharacter.Yugi.Voice(0x10000065) == @"yugi\english\internal\yugi_72.wav" && DuelCharacter.Yugi.Voice(0x2000001e) is null,
            "I08 a request is another file in each game");

        for (int stars = JoeyDecks.MinimumStars; stars <= JoeyDecks.MaximumStars; stars++)
            check(OpponentDecks.At("kaiba", stars).Count > 0 && OpponentDecks.At("yugi", stars).Count > 0, $"I08 Kaiba and Yugi have decks at {stars} star(s)");
        check(OpponentDecks.OwnerOf("yk_kkk") == "kaiba" && OpponentDecks.OwnerOf("cpujj") == "yugi" && OpponentDecks.OwnerOf("cpu_013") == "joey", "I08 a deck tells whose it is");

        string folder = Directory.CreateTempSubdirectory("yugire-games").FullName;
        try
        {
            string At(string name) => Path.Combine(folder, name);
            string Put(string name) { Directory.CreateDirectory(Path.GetDirectoryName(At(name))!); File.WriteAllText(At(name), ""); return At(name); }
            string joey = Put("one/data.dat"), kaiba = Put("one/dataK.dat"), joeyVoice = Put("one/Voice.dat"), kaibaVoice = Put("one/voiceK.dat");
            string old = Put("two/Data.dat"), oldVoice = Put("two/Voice.dat");
            check(GameFiles.Plain(At("one")) == joey && GameFiles.Named(At("one"), 'K') == kaiba && GameFiles.Named(At("one"), 'Y') is null &&
                GameFiles.VoiceOf(joey) == joeyVoice && GameFiles.VoiceOf(kaiba) == kaibaVoice, "I08 dataK/voiceK are beside Joey's data and Voice");
            check(GameFiles.Plain(At("two")) == old && GameFiles.VoiceOf(old) == oldVoice && GameFiles.FoldersBeside(joey).SequenceEqual([At("two")]) && GameFiles.Plain(At("three")) is null,
                "I08 the original names in a folder of their own work too");
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>With the other games beside Joey's: everything their manifests name is there, and every moment of the scenes can be drawn.</summary>
    public static void RunWithGames(string dataPath, IReadOnlyList<Card> cards, Action<bool, string> check)
    {
        foreach (var character in DuelCharacter.All.Where(character => !character.IsJoey))
        {
            char game = char.ToUpperInvariant(character.Id[0]);
            var found = GameFiles.FoldersBeside(dataPath).Prepend(Path.GetDirectoryName(Path.GetFullPath(dataPath))!)
                .SelectMany(folder => new[] { GameFiles.Named(folder, game), GameFiles.Plain(folder) }).OfType<string>()
                .FirstOrDefault(path => { using var archive = new Archive(path); return archive.Contains(CharacterScene.Manifest(character, 0)); });
            if (found is null) { Console.WriteLine($"I08 {character.Name}'s game is not here; skipped."); continue; }
            using var archive = new Archive(found);
            var names = archive.Entries.Select(entry => entry.Name).ToArray();
            string Text(string name) => Encoding.Latin1.GetString(archive.Read(name));
            var cosine = Enumerable.Range(0, 512).Select(i => (int)(Math.Cos(i * Math.PI / 256) * 65536)).ToArray();
            foreach (int reaction in character.Reactions)
            {
                var bank = NativeReactionBank.Parse(character, reaction, Text(character.ReactionManifest(reaction)), names);
                int most = 0;
                for (uint scene = 0; scene < 32; scene++)
                    for (int counter = 8; counter <= 0x400; counter += 8) most = Math.Max(most, bank.Sample(counter, scene, 40, cosine).Count);
                check(most > 0 && bank.Resources.All(name => names.Contains(name, StringComparer.OrdinalIgnoreCase)), $"I08 {character.Name}'s reaction {reaction} moves");
            }
            for (int result = 0; result <= 3; result++)
            {
                var scene = CharacterScene.Parse(character, result, Text(CharacterScene.Manifest(character, result)), names);
                bool drawn = true;
                for (int variant = 0; variant < scene.VariantCount; variant++)
                {
                    var shown = scene.Resources(variant).ToHashSet();
                    int end = result == 0 ? NativeOpeningPlayback.ExitEnd : NativeResultPlayback.ExitEnd;
                    foreach (int counter in Enumerable.Range(1, 0x90).Select(i => i * 4).Concat(Enumerable.Range(0, (end - 0x10000) / 4 + 1).Select(i => 0x10000 + i * 4)))
                        drawn &= scene.Sample(counter, variant, (uint)counter / 4, cosine, _ => (320, 200)).All(layer => layer.Resource is null || shown.Contains(layer.Resource));
                }
                check(drawn, $"I08 {character.Name}'s scene {result} uses the pictures it loads");
            }
            foreach (bool summon in character == DuelCharacter.Yugi ? new[] { false, true } : [false])
            {
                var scene = CharacterCutIn.Parse(character, summon, Text(CharacterCutIn.Manifest(character, summon)), names);
                for (int variant = 0; variant < (summon ? 6 : 2); variant++)
                {
                    var steps = scene.Steps(variant, 0x10000026, _ => 60);
                    var dark = steps.Where(step => step.Counter >= 0).ToArray();
                    var known = scene.Resources.Concat(scene.Light is { } light ? [light.Shape] : []).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    check(steps.Count < 1000 && steps[0].Draw == DuelDimDraw.Capture && steps[^1].Counter < 0 && dark.Select(step => step.Counter).SequenceEqual(dark.Select(step => step.Counter).Order()) &&
                        steps.Count(step => step.Sound != 0) == (summon ? 3 : character == DuelCharacter.Yugi ? 3 : 2) &&
                        dark.All(step => scene.Layers(step.Counter, step.Tick, variant, cosine, _ => (320, 200)).All(layer => known.Contains(layer.Resource))),
                        $"I08 {character.Name}'s {(summon ? "summon" : "activation")} scene, line {variant}, begins, speaks and ends");
                }
            }
            if (GameFiles.VoiceOf(found) is { } voiceFile)
            {
                using var voices = new Archive(voiceFile);
                var wrong = character.Voices.Where(path =>
                {
                    try { return NativeWaveInfo.ReadVoiceArchiveEntry(voices.Read(path), out _).ByteRateDurationMilliseconds is not > 100; }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException) { return true; }
                }).ToArray();
                check(wrong.Length == 0 && character.Voices.Count() == (character == DuelCharacter.Kaiba ? 69 : 72), $"I08 all of {character.Name}'s voices are in his Voice.dat ({string.Join(", ", wrong)})");
            }
            foreach (string deck in OpponentDecks.All(character.Id))
            {
                var file = DeckFile.Read(archive.Read(OpponentDecks.Entry(character.Id, deck)));
                check(file.HasDuelSize && file.Resolve(0, cards).Count > 0, $"I08 {character.Name}'s deck {deck} can be played");
            }
        }
    }
}

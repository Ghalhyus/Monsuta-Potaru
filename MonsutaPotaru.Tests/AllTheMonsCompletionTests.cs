using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Complétion All the Mons : tables du modpack (générées par outils/completion_allthemons.py), lecteur SNBT, fichiers
/// gardés d'un monde (succès, quêtes de l'équipe FTB, groupe, Pokédex), étapes lues dans le vrai monde Kantalia
/// (<c>Sauvegardes/all-the-mons.zip</c> : 62 quêtes et 34 succès faits, 9 espèces au Pokédex dont 1 capturée), trois
/// sections d'un tiers chacune, création et liste du service.
/// Pages : <see cref="CompletionPagesTests"/>.
/// </summary>
public sealed class AllTheMonsCompletionTests : IDisposable
{
    private const string Player = CobblemonTests.Player;
    private const string Party = "11111111-2222-3333-4444-555555555555";

    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;
    private readonly CompletionService _completions;

    public AllTheMonsCompletionTests()
    {
        _db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : les mondes seraient refusés
        _saves = _db.StoredSaves();
        _completions = new CompletionService(_db.Factory, NullLogger<CompletionService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    private async Task<int> StoreWorld(string owner = "sacha", byte[]? zip = null)
    {
        var result = await _saves.AddAsync(owner, "Kantalia.zip", zip ?? CobblemonTests.World());
        Assert.True(result.Ok, result.Message);
        return (await _saves.ListAsync(owner)).Single(s => s.FileName == "Kantalia.zip").Id;
    }

    /// <summary>Le vrai monde, avec ces fichiers remplacés (null : retiré).</summary>
    private static byte[] WorldWith(params (string Name, byte[]? Data)[] changes)
    {
        var files = CobblemonTests.Unzip(CobblemonTests.RealZip());
        foreach (var (name, data) in changes)
        {
            if (data is null)
                files.Remove(name);
            else
                files[name] = data;
        }
        return CobblemonTests.Zip([.. files.Select(f => (f.Key, f.Value))]);
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static CobblemonSave Read(byte[] zip) => CobblemonSave.TryRead(zip, out var error) ?? throw new InvalidOperationException(error);

    // ---------- Tables ----------

    [Fact]
    public void Tables_AreConsistent()
    {
        var quests = AllTheMonsCompletionData.Quests;
        var advancements = AllTheMonsCompletionData.Advancements;
        Assert.Equal(4656, quests.Length); // les 4 716 du livre, sans les 60 notes de licence (mode édition seulement)
        Assert.Equal(1735, advancements.Length);
        Assert.Equal(71, AllTheMonsCompletionData.Chapters.Length);
        Assert.Equal(50, AllTheMonsCompletionData.Tabs.Length);
        // Identifiants uniques, chapitres et onglets existants, un titre à chaque étape
        Assert.Equal(quests.Length, quests.Select(q => q.Id).Distinct().Count());
        Assert.Equal(advancements.Length, advancements.Select(a => a.Id).Distinct().Count());
        Assert.All(quests, q => Assert.Matches("^[0-9A-F]{16}$", q.Id));
        Assert.All(quests, q => Assert.InRange(q.Chapter, 0, AllTheMonsCompletionData.Chapters.Length - 1));
        Assert.All(advancements, a => Assert.InRange(a.Tab, 0, AllTheMonsCompletionData.Tabs.Length - 1));
        Assert.All(quests, q => Assert.False(string.IsNullOrWhiteSpace(q.Title), q.Id));
        Assert.All(advancements, a => Assert.False(string.IsNullOrWhiteSpace(a.Title), a.Id));
        // Les recettes (succès sans écran) ne comptent pas ; les codes de couleur de Minecraft sont retirés
        Assert.DoesNotContain(advancements, a => a.Id.Contains(":recipes/"));
        Assert.DoesNotContain(quests, q => q.Title.Contains('&') && q.Title.Length > 1 && "0123456789abcdefklmnor".Contains(q.Title[q.Title.IndexOf('&') + 1]));
        // Ordre : chapitres sans groupe, puis par groupe ; Minecraft d'abord dans les succès
        Assert.Equal("Bienvenue", AllTheMonsCompletionData.Chapters[0].Zone);
        Assert.Equal("Cobblemon — Evolution", AllTheMonsCompletionData.Chapters[10].Zone);
        Assert.Equal(["Minecraft", "Nether", "L'End", "Aventure", "Agriculture"], AllTheMonsCompletionData.Tabs.Take(5));
        Assert.Equal("minecraft:story/root", advancements[0].Id);
        Assert.Contains(advancements, a => a.Id == "minecraft:nether/all_effects" && a.Hidden);
        // Succès créés par le script kubejs du modpack (Pika Star)
        Assert.Contains(advancements, a => a.Id == "allthemons:kantonian_pika_star");
    }

    // ---------- SNBT ----------

    [Fact]
    public void Snbt_ReadsFtbFiles()
    {
        var value = Snbt.TryParse("""
            {
            	version: 1
            	uuid: "650fa532fb2b46d3b055b68008f9a895"
            	"ftbteams:display_name": "Ghalhyus \"le grand\""
            	completed: {
            		09E7D93E692CB782: 1794850253616L
            		0CA0B32D52395A39: 20L
            	}
            	scale: 0.5d, tiny: 1b, flag: true
            	list: [ ], ints: [I; 1, 2, -3]
            	names: ["a", "b"]
            }
            """) as Dictionary<string, object?>;
        Assert.NotNull(value);
        Assert.Equal(1L, value["version"]);
        Assert.Equal("Ghalhyus \"le grand\"", value["ftbteams:display_name"]);
        Assert.Equal(1794850253616L, ((Dictionary<string, object?>)value["completed"]!)["09E7D93E692CB782"]);
        Assert.Equal(0.5, value["scale"]);
        Assert.Equal(1L, value["tiny"]);
        Assert.True((bool?)value["flag"]);
        Assert.Empty((List<object?>)value["list"]!);
        Assert.Equal([1L, 2L, -3L], (List<object?>)value["ints"]!);
        Assert.Equal(["a", "b"], (List<object?>)value["names"]!);

        // Ce qui n'est pas du SNBT : null, jamais d'exception
        Assert.Null(Snbt.TryParse("{ a: "));
        Assert.Null(Snbt.TryParse("{ a 1 }"));
        Assert.Null(Snbt.TryParse("{ a: \"pas fermé }"));
        Assert.Null(Snbt.TryParse("{ a: 1 } en trop"));
        Assert.Null(Snbt.TryParse(new string('[', 1000) + new string(']', 1000))); // trop imbriqué
        Assert.Null(Snbt.TryParseCompound(Utf8("[1, 2]")));
    }

    // ---------- Fichiers du monde ----------

    private const string Pokedex = $"pokedex/65/{Player}.nbt";

    [Fact]
    public void World_KeepsAdvancementsQuestsAndPokedex()
    {
        var world = CobblemonTests.RealWorld();
        Assert.True(world.HasProgress);
        Assert.Null(world.PartyId);
        var kept = CobblemonTests.Unzip(world.Bundle()).Keys;
        Assert.Contains($"advancements/{Player}.json", kept);
        Assert.Contains($"ftbquests/{Player}.snbt", kept);
        Assert.Contains(Pokedex, kept);
        // Rendu au joueur : le dossier pokemon seul, jamais ses succès, ses quêtes ni son Pokédex
        Assert.All(CobblemonTests.Unzip(world.Write()).Keys, k => Assert.StartsWith("pokemon/", k));

        // Un monde envoyé sans ces dossiers se lit encore
        var old = Read(WorldWith(($"advancements/{Player}.json", null), ($"ftbquests/{Player}.snbt", null), (Pokedex, null)));
        Assert.False(old.HasProgress);
        Assert.All(AllTheMonsCompletion.Steps(old), s => Assert.Equal(CompletionState.Missing, s.State));
        Assert.DoesNotContain(AllTheMonsCompletion.Steps(old), s => s.Detail == AllTheMonsCompletion.Seen);
        // Envoyé avant le Pokédex : quêtes et succès comptés, il manque encore une partie de la progression
        var withoutDex = Read(WorldWith((Pokedex, null)));
        Assert.False(withoutDex.HasProgress);
        Assert.Contains(AllTheMonsCompletion.Steps(withoutDex), s => s.Done);
        // Le Pokédex d'un autre joueur, ou sa copie de secours, n'est pas gardé
        var other = Read(WorldWith((Pokedex, null), ("pokedex/99/99999999-9999-9999-9999-999999999999.nbt", Dex(("cobblemon:eevee", "OWNED"))),
            ($"{Pokedex}.old", Dex(("cobblemon:eevee", "OWNED")))));
        Assert.Null(other.Pokedex);
        Assert.DoesNotContain(CobblemonTests.Unzip(other.Bundle()).Keys, k => k.StartsWith("pokedex/"));
    }

    /// <summary>Pokédex de Cobblemon (NBT sans compression) : espèce et état de sa forme normale.</summary>
    private static byte[] Dex(params (string Species, string Knowledge)[] records) =>
        Dex([.. records.Select(r => (r.Species, new[] { ("normal", r.Knowledge) }))]);

    /// <summary>Pokédex de Cobblemon (NBT sans compression) : espèce et état de chacune de ses formes.</summary>
    private static byte[] Dex(params (string Species, (string Form, string Knowledge)[] Forms)[] records)
    {
        var species = new NbtCompound();
        foreach (var (id, forms) in records)
        {
            var formRecords = new NbtCompound();
            foreach (var (form, knowledge) in forms)
            {
                var record = new NbtCompound();
                record["knowledge"] = new NbtValue(NbtType.String, knowledge);
                formRecords[form] = record;
            }
            var entry = new NbtCompound();
            entry["formRecords"] = formRecords;
            species[id] = entry;
        }
        var root = new NbtCompound();
        root["speciesRecords"] = species;
        return Nbt.Write(root, gzip: false);
    }

    [Fact]
    public void World_UsesThePartyQuests_WhenThePlayerIsAMember()
    {
        var partyQuests = Utf8("{ completed: { 3BC0A50886A3222B: 1L } }");
        string PartyFile(string rank) => $$"""{ id: "{{Party}}", type: "party", ranks: { {{Player}}: "{{rank}}" } }""";

        // Membre d'un groupe : la progression du groupe (les fichiers des autres équipes ne sont pas gardés)
        var member = Read(WorldWith(($"ftbteams/party/{Party}.snbt", Utf8(PartyFile("member"))), ($"ftbquests/{Party}.snbt", partyQuests),
            ("ftbquests/99999999-9999-9999-9999-999999999999.snbt", partyQuests)));
        Assert.Equal(Party, member.PartyId);
        Assert.Equal(["3BC0A50886A3222B"], AllTheMonsCompletion.DoneQuests(member.Quests));
        Assert.DoesNotContain("ftbquests/99999999-9999-9999-9999-999999999999.snbt", CobblemonTests.Unzip(member.Bundle()).Keys);

        // Seulement allié (ou invité) : sa propre progression
        var ally = Read(WorldWith(($"ftbteams/party/{Party}.snbt", Utf8(PartyFile("ally"))), ($"ftbquests/{Party}.snbt", partyQuests)));
        Assert.Null(ally.PartyId);
        Assert.Equal(62, AllTheMonsCompletion.DoneQuests(ally.Quests).Count(id => AllTheMonsCompletionData.Quests.Any(q => q.Id == id)));
        Assert.DoesNotContain($"ftbquests/{Party}.snbt", CobblemonTests.Unzip(ally.Bundle()).Keys);
    }

    [Fact]
    public void Folder_SendsAdvancementsAndQuests()
    {
        var payload = CobblemonTests.RealFolderPayload();
        var zip = CobblemonSave.ZipFromFolder(payload, out var error);
        Assert.Equal("", error);
        Assert.True(Read(zip!).HasProgress);
        Assert.Contains(Pokedex, CobblemonTests.Unzip(zip!).Keys);

        var party = Utf8($$"""{ ranks: { {{Player}}: "owner" } }""");
        Assert.NotNull(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(
            ("level.dat", CobblemonTests.Unzip(CobblemonTests.RealZip())["level.dat"]), ($"ftbteams/party/{Party}.snbt", party)), out _));
        // Rien d'autre des dossiers des mods
        Assert.Null(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(("ftbteams/ftbteams.snbt", party)), out _));
        Assert.Null(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(($"ftbquests/{Player}.json", party)), out _));
        Assert.Null(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(($"advancements/{Player}.snbt", party)), out _));
        Assert.Null(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(($"{Pokedex}.old", party)), out _));
        Assert.Null(CobblemonSave.ZipFromFolder(CobblemonTests.FolderPayload(($"pokedex/{Player}.nbt", party)), out _));
    }

    // ---------- Étapes et pourcentages ----------

    [Fact]
    public void Steps_ReadTheRealWorld()
    {
        var steps = AllTheMonsCompletion.Steps(CobblemonTests.RealWorld());
        var progress = CompletionProgress.Of(steps, CompletionSections.For(LivingDexGame.AllTheMons));
        // Quêtes d'abord (la page s'ouvre dessus), le Pokédex en dernier
        Assert.Equal([CompletionSection.ModpackQuests, CompletionSection.Advancements, CompletionSection.Pokedex], progress.Sections.Select(s => s.Section));
        Assert.Equal([(62, 4656), (34, 1735), (1, 1027)], progress.Sections.Select(s => (s.Done, s.Total)));
        // Chaque section pèse un tiers : (62 / 4 656 + 34 / 1 735 + 1 / 1 027) / 3 = 1,13 % (étape par étape : 1,3 %)
        Assert.Equal(11, progress.Tenths);
        Assert.Equal("1,1 %", progress.Percent);
        Assert.Equal("Chaque section compte pour un tiers du total.", progress.Weighting);

        // Une quête faite, avec son chapitre ; un succès de Minecraft en français
        Assert.Contains(steps, s => s is { Section: CompletionSection.ModpackQuests, Zone: "Bienvenue", Label: "Bienvenue dans All The Mods 10!", Done: true });
        Assert.Contains(steps, s => s is { Section: CompletionSection.Advancements, Zone: "Minecraft", Label: "L'âge de pierre", Done: true });
        // Pokédex : le National, puis les deux espèces du modpack ; Feunnec capturé, Évoli seulement vu
        var dex = steps.Where(s => s.Section == CompletionSection.Pokedex).ToList();
        Assert.Equal([.. Enumerable.Range(1, 1025).Select(n => (ushort)n), 9901, 9902], dex.Select(s => s.Species));
        Assert.Equal("#001 Bulbizarre", dex[0].Label);
        Assert.Equal("#9902 Creepyon", dex[^1].Label);
        Assert.Contains(dex, s => s is { Label: "#653 Feunnec", Done: true, Detail: null });
        Assert.Contains(dex, s => s is { Label: "#133 Évoli", Done: false, Detail: AllTheMonsCompletion.Seen });
        Assert.Equal(8, dex.Count(s => s.Detail == AllTheMonsCompletion.Seen));
        Assert.Contains(dex, s => s is { Species: 25, Done: false, Detail: null });
        // Cachés tant qu'ils ne sont pas faits ; un succès caché obtenu montre son titre
        Assert.Contains(steps, s => s is { Label: AllTheMonsCompletion.HiddenQuest, Done: false });
        Assert.Contains(steps, s => s is { Label: AllTheMonsCompletion.HiddenAdvancement, Done: false });
        Assert.DoesNotContain(steps, s => s.Label == "Comment en est-on arrivé là ?");
        Assert.Contains(steps, s => s is { Label: "YUNG's Better Dungeons", Done: true });
    }

    [Fact]
    public void Pokedex_CountsASpeciesOnce_WhenOneOfItsFormsIsCaught()
    {
        var records = AllTheMonsCompletion.DexRecords(Dex(
            ("cobblemon:voltorb", [("normal", "SEEN"), ("hisui", "OWNED")]), // une forme capturée suffit
            ("cobblemon:mrmime", [("galar", "SEEN")]),
            ("allthemons:piglich", [("normal", "OWNED")]), // espèce du modpack
            ("cobblemon:eevee", [("normal", "NONE")]), // ni vue ni capturée
            ("autremod:inconnu", [("normal", "OWNED")]))); // espèce inconnue : ignorée
        Assert.Equal(new Dictionary<ushort, bool> { [100] = true, [122] = false, [9901] = true }, records);

        var world = Read(WorldWith((Pokedex, Dex(("cobblemon:voltorb", [("hisui", "OWNED")]), ("allthemons:piglich", [("normal", "SEEN")])))));
        var dex = AllTheMonsCompletion.Steps(world).Where(s => s.Section == CompletionSection.Pokedex).ToList();
        Assert.Equal([100], dex.Where(s => s.Done).Select(s => (int)s.Species));
        Assert.Contains(dex, s => s is { Species: 9901, Label: "#9901 Piglich", Done: false, Detail: AllTheMonsCompletion.Seen });
    }

    [Fact]
    public void Steps_IgnoreUnreadableFiles()
    {
        var world = Read(WorldWith(($"advancements/{Player}.json", Utf8("{ pas du json")), ($"ftbquests/{Player}.snbt", Utf8("{ completed: ")),
            (Pokedex, Utf8("pas du NBT"))));
        Assert.True(world.HasProgress);
        Assert.DoesNotContain(AllTheMonsCompletion.Steps(world), s => s.Done);
        Assert.Empty(AllTheMonsCompletion.DoneAdvancements(Utf8("[1]")));
        Assert.Empty(AllTheMonsCompletion.DoneAdvancements(Utf8("""{"a:b": {"done": "true"}, "DataVersion": 3955}""")));
        Assert.Equal(["A:B"], AllTheMonsCompletion.DoneAdvancements(Utf8("""{"A:B": {"criteria": {}, "done": true}}""")));
        Assert.Empty(AllTheMonsCompletion.DoneQuests(null));
        Assert.Equal(["0CA0B32D52395A39"], AllTheMonsCompletion.DoneQuests(Utf8("{ completed: { 0ca0b32d52395a39: 1L } }"))); // majuscules
        Assert.Empty(AllTheMonsCompletion.DexRecords(null));
        Assert.Empty(AllTheMonsCompletion.DexRecords([10, 0, 0, 10])); // tronqué
        Assert.Empty(AllTheMonsCompletion.DexRecords(Nbt.Write(new NbtCompound(), gzip: false))); // sans speciesRecords
    }

    [Fact]
    public void Statistics_ShowTheModpackSections_OnlyWhenACompletionHasThem()
    {
        var game = CompletionProgress.Of([new(CompletionSection.Story, "Bourg Palette", null, "Pokédex", CompletionState.Done)]);
        Assert.DoesNotContain(StatisticsService.Summarize([game]).Sections, s => CompletionSections.IsModpack(s.Section));

        var world = CompletionProgress.Of(AllTheMonsCompletion.Steps(CobblemonTests.RealWorld()), CompletionSections.AllTheMons);
        var stats = StatisticsService.Summarize([game, world]);
        Assert.Equal((2, 1), (stats.General.Count, stats.General.Completed));
        Assert.Equal(505, stats.General.Tenths); // (100 % + 1,13 %) / 2
        // Le Pokédex d'All the Mons compte avec celui des jeux (ici le seul : 1 / 1 027)
        Assert.Equal(0, stats.Sections.Single(s => s.Section == CompletionSection.Pokedex).Average.Tenths);
        Assert.Equal(1, stats.Sections.Single(s => s.Section == CompletionSection.Pokedex).Average.Count);
        Assert.Equal(13, stats.Sections.Single(s => s.Section == CompletionSection.ModpackQuests).Average.Tenths);
        Assert.Equal(19, stats.Sections.Single(s => s.Section == CompletionSection.Advancements).Average.Tenths);
    }

    // ---------- Fichiers piégés, relectures ----------

    [Fact]
    public void Snbt_WithTooManyValues_IsRefused()
    {
        // 4 Mo d'ensembles vides : trois caractères chacun dans le fichier, une centaine d'octets en mémoire.
        Assert.Null(Snbt.TryParse("[" + string.Concat(Enumerable.Repeat("{},", 1_300_000)) + "]"));
        // Bien plus que le livre de quêtes terminé (4 656 quêtes, avec leurs tâches et leurs récompenses) : lu
        var completed = string.Join('\n', Enumerable.Range(0, 100_000).Select(i => $"{i:X16}: {i}L"));
        Assert.Equal(100_000, AllTheMonsCompletion.DoneQuests(Utf8($"{{ completed: {{ {completed} }} }}")).Count);
    }

    /// <summary>Le fichier du monde remplacé en base, sans nouvelle version (seule une relecture le verrait).</summary>
    private async Task ReplaceStoredFile(int worldId, byte[] data, bool newVersion)
    {
        await using var db = await _db.Factory.CreateDbContextAsync();
        await db.StoredSaves.Where(s => s.Id == worldId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Data, data).SetProperty(s => s.Version, s => s.Version + (newVersion ? 1 : 0)));
    }

    [Fact]
    public async Task Service_ReadsAWorldOncePerVersion()
    {
        var worldId = await StoreWorld();
        var id = (await _completions.CreateAsync("sacha", worldId, LivingDexGame.AllTheMons)).Id!.Value;
        Assert.Equal(11, (await _completions.GetAsync("sacha", id))!.Progress.Tenths);

        // Affichages suivants (page, liste, autre joueur) : le monde n'est ni relu ni décompressé
        await ReplaceStoredFile(worldId, [1, 2, 3], newVersion: false);
        Assert.Equal(11, (await _completions.GetAsync("sacha", id))!.Progress.Tenths);
        Assert.Equal(11, (await _completions.ListAsync("sacha", forVisitor: true)).Single().Progress.Tenths);

        // Nouvelle version du monde : relu
        await ReplaceStoredFile(worldId, [1, 2, 3], newVersion: true);
        Assert.Empty((await _completions.GetAsync("sacha", id))!.Steps);
        Assert.Equal(0, (await _completions.ListAsync("sacha")).Single().Progress.Tenths);
    }

    [Fact]
    public async Task Service_DoesNotReadTheWorld_ForSomeoneWithoutAllTheMons()
    {
        var cache = new WorldStepsCache();
        var completions = new CompletionService(_db.Factory, NullLogger<CompletionService>.Instance, worldSteps: cache);
        var id = (await completions.CreateAsync("sacha", await StoreWorld(), LivingDexGame.AllTheMons)).Id!.Value;

        Assert.Empty(await completions.ListAsync("sacha", forVisitor: true, allTheMons: false));
        Assert.Null(await completions.GetAsync("sacha", id, forVisitor: true, allTheMons: false));
        Assert.Equal(0, cache.Count);

        Assert.NotNull(await completions.GetAsync("sacha", id, forVisitor: true));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public async Task WorldStepsCache_ReadsOnce_ForPagesOpenedTogether()
    {
        var cache = new WorldStepsCache();
        var zip = CobblemonTests.RealZip();
        var reads = 0;
        async Task<StoredWorldFile?> Load()
        {
            Interlocked.Increment(ref reads);
            await Task.Delay(50); // les autres pages arrivent pendant la lecture
            return new(3, zip);
        }

        var steps = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => cache.GetAsync(1, 3, Load))));

        Assert.Equal(1, reads);
        Assert.All(steps, s => Assert.Equal(4656 + 1735 + 1027, s.Steps.Count));
    }

    [Fact]
    public async Task WorldStepsCache_ForgetsTheLeastRecentlyShownWorld()
    {
        var cache = new WorldStepsCache();
        var reads = new List<int>();
        Task<WorldSteps> Show(int saveId) => cache.GetAsync(saveId, 0, () =>
        {
            reads.Add(saveId);
            return Task.FromResult<StoredWorldFile?>(new(0, [1, 2, 3]));
        });
        for (int id = 1; id <= WorldStepsCache.MaxWorlds; id++)
            await Show(id);
        await Show(1); // revu : le plus ancien est alors le 2
        await Show(1000);
        Assert.Equal(WorldStepsCache.MaxWorlds, cache.Count);

        reads.Clear();
        await Show(1);
        await Show(2);
        Assert.Equal([2], reads);
    }

    [Fact]
    public async Task WorldStepsCache_KeepsNothing_WhenTheWorldIsGoneOrTheReadFails()
    {
        var cache = new WorldStepsCache();
        Assert.Empty((await cache.GetAsync(1, 0, () => Task.FromResult<StoredWorldFile?>(null))).Steps);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetAsync(1, 0, () => throw new InvalidOperationException()));
        Assert.Equal(0, cache.Count);

        // Le tour est rendu : la lecture suivante passe
        Assert.NotEmpty((await cache.GetAsync(1, 0, () => Task.FromResult<StoredWorldFile?>(new(0, CobblemonTests.RealZip())))).Steps);
    }

    // ---------- Service ----------

    [Fact]
    public async Task Service_CreatesTheCompletion_OnAStoredWorld()
    {
        var worldId = await StoreWorld();
        var candidates = await _completions.ListCandidatesAsync("sacha");
        Assert.Equal([LivingDexGame.AllTheMons], candidates.Single(c => c.SaveId == worldId).Games);
        Assert.Contains("All the Mons — Kantalia · Kantalia.zip", candidates.Single().Label);

        // Un monde pour All the Mons seulement ; pas un monde d'un autre compte
        Assert.Equal("Ce monde Minecraft n'est pas une partie de Pokémon Rouge.",
            (await _completions.CreateAsync("sacha", worldId, LivingDexGame.Red)).Message);
        Assert.Equal("Cette sauvegarde n'existe plus.", (await _completions.CreateAsync("ondine", worldId, LivingDexGame.AllTheMons)).Message);
        var created = await _completions.CreateAsync("sacha", worldId, LivingDexGame.AllTheMons);
        Assert.True(created.Ok, created.Message);
        Assert.Equal("Complétion de All the Mons créée.", created.Message);
        Assert.Empty(await _completions.ListCandidatesAsync("sacha"));
        Assert.Contains(LivingDexGame.AllTheMons, await _completions.TakenGamesAsync("sacha"));

        var summary = (await _completions.ListAsync("sacha")).Single();
        Assert.Equal(CompletionSections.AllTheMons, summary.Progress.Sections.Select(s => s.Section));
        Assert.Equal("1,1 %", summary.Progress.Percent);
        var view = (await _completions.GetAsync("sacha", created.Id!.Value))!;
        Assert.Null(view.Notice);
        Assert.Equal(4656 + 1735 + 1027, view.Steps.Count);
        Assert.Equal(CompletionSections.AllTheMons, view.Progress.Sections.Select(s => s.Section));
        Assert.Equal("Kantalia · Kantalia.zip", view.SaveLabel);
    }

    [Fact]
    public async Task Service_RefusesAGameSaveForAllTheMons()
    {
        var result = await _saves.AddAsync("sacha", "rouge.sav", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav")));
        Assert.True(result.Ok, result.Message);
        var saveId = (await _saves.ListAsync("sacha")).Single().Id;
        Assert.Equal("Cette sauvegarde n'est pas un monde All the Mons.",
            (await _completions.CreateAsync("sacha", saveId, LivingDexGame.AllTheMons)).Message);
        Assert.DoesNotContain(LivingDexGame.AllTheMons, (await _completions.ListCandidatesAsync("sacha")).Single().Games);
    }

    [Fact]
    public async Task Service_WorldWithoutProgress_SaysToSendItAgain()
    {
        var worldId = await StoreWorld(zip: WorldWith(($"advancements/{Player}.json", null), ($"ftbquests/{Player}.snbt", null), (Pokedex, null)));
        var created = await _completions.CreateAsync("sacha", worldId, LivingDexGame.AllTheMons);
        var view = (await _completions.GetAsync("sacha", created.Id!.Value))!;
        Assert.Equal(CompletionService.NoProgressNotice, view.Notice);
        Assert.Equal(0, view.Progress.Tenths);
        Assert.Equal(4656 + 1735 + 1027, view.Steps.Count);

        // Renvoyé avec ses dossiers : la complétion suit
        var updated = await _saves.UpdateAsync("sacha", worldId, "Kantalia.zip", CobblemonTests.World());
        Assert.True(updated.Ok, updated.Message);
        view = (await _completions.GetAsync("sacha", created.Id!.Value))!;
        Assert.Null(view.Notice);
        Assert.Equal(11, view.Progress.Tenths);
    }

    [Fact]
    public async Task Service_WorldSentBeforeThePokedex_SaysToSendItAgain()
    {
        var worldId = await StoreWorld(zip: WorldWith((Pokedex, null)));
        var created = await _completions.CreateAsync("sacha", worldId, LivingDexGame.AllTheMons);
        var view = (await _completions.GetAsync("sacha", created.Id!.Value))!;
        Assert.Equal(CompletionService.NoProgressNotice, view.Notice);
        Assert.Equal((0, 1027), view.Progress.Sections.Where(s => s.Section == CompletionSection.Pokedex).Select(s => (s.Done, s.Total)).Single());
        Assert.Equal(10, view.Progress.Tenths); // quêtes et succès comptés : (62 / 4 656 + 34 / 1 735 + 0) / 3
    }
}

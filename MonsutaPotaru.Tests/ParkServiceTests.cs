using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// « Parc » : choix des Pokémon (20 au plus, avec des sprites), parcs et agrandissements payés par une sauvegarde, un
/// parc à la fois par Pokémon, départ avec le Pokémon, sprites Donjon Mystère.
/// </summary>
public sealed class ParkServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly ParkService _park;
    private readonly InventoryService _inventory;

    public ParkServiceTests()
    {
        // Sprites Donjon Mystère (qui peut aller au parc) et types de cases des cartes : chargés une fois pour tous par
        // TestAssemblySetup ; ici, seulement un message clair si les images n'ont pas été récupérées.
        RealSavesTests.WebRootWithImages();
        _park = _db.Parks();
        _inventory = _db.Inventory();
    }

    public void Dispose() => _db.Dispose();

    private int Add(ushort species, string owner = "sacha", bool egg = false, bool shiny = false, MoveType type = MoveType.Normal,
        MoveType? type2 = null, byte level = 10)
    {
        using var db = _db.NewContext();
        var entry = new BankPokemon
        {
            OwnerId = owner, Species = species, SpeciesName = $"Espèce {species}", Nickname = $"N{species}", Level = level,
            IsEgg = egg, IsShiny = shiny, Nature = 0, DepositedAt = DateTime.UtcNow, Data = [1],
            Type1 = (byte)type, Type2 = (byte)(type2 ?? type),
        };
        db.BankPokemon.Add(entry);
        db.SaveChanges();
        return entry.Id;
    }

    /// <summary>La Forêt du joueur (créée à sa première visite).</summary>
    private async Task<int> Forest(string owner = "sacha") =>
        (await _park.ListParksAsync(owner)).Single(p => p.Landscape == ParkLandscape.Forest).Id;

    private async Task<int> Expansions(int parkId, string owner = "sacha") =>
        (await _park.ListParksAsync(owner)).Single(p => p.Id == parkId).Expansions;

    [Fact]
    public async Task GetMember_OnlyAPokemonOfThatPark()
    {
        var pikachu = Add(25);
        var mew = Add(151); // dans la collection de Sacha, pas dans son parc
        var misty = Add(120, owner: "ondine");
        var (sacha, ondine) = (await Forest(), await Forest("ondine"));
        Assert.True((await _park.SetAsync("sacha", sacha, [pikachu])).Ok);
        Assert.True((await _park.SetAsync("ondine", ondine, [misty])).Ok);

        Assert.Equal(pikachu, (await _park.GetMemberAsync("sacha", sacha, pikachu))?.Id);
        Assert.Null(await _park.GetMemberAsync("sacha", sacha, mew)); // numéro envoyé par un navigateur modifié
        Assert.Null(await _park.GetMemberAsync("sacha", sacha, misty)); // dans un autre parc
        Assert.Null(await _park.GetMemberAsync("sacha", ondine, misty)); // le parc d'un autre joueur
        Assert.Null(await _park.GetMemberAsync("ondine", ondine, pikachu));
    }

    [Fact]
    public async Task List_GivesEachPokemonsMood_InTheParkOfItsSize()
    {
        var eevee = Add(133); // Normal : aime la végétation (69 à 80 % des cartes actuelles)
        var roggenrola = Add(524, type: MoveType.Rock); // Roche : ne l'aime pas
        var snorunt = Add(361, type: MoveType.Ice); // Glace : seul le volcan lui déplaît
        var forest = await Forest();
        Assert.True((await _park.SetAsync("sacha", forest, [eevee, roggenrola, snorunt])).Ok);
        var moods = (await _park.ListAsync("sacha", forest)).ToDictionary(p => p.Id, p => p.Mood);
        Assert.Equal("happy", moods[eevee]);
        Assert.Equal("sad", moods[roggenrola]);
        Assert.Equal("normal", moods[snorunt]);
    }

    [Fact]
    public async Task Moods_GiveEachPokemonsHabitatMoodAndReason_WithoutTheAttackMalus()
    {
        var eevee = Add(133, shiny: true, level: 42); // Normal : aime la végétation
        var roggenrola = Add(524, type: MoveType.Rock); // Roche : ne l'aime pas
        var snorunt = Add(361, type: MoveType.Ice); // Glace : ni l'un ni l'autre
        var forest = await Forest();
        Assert.True((await _park.SetAsync("sacha", forest, [eevee, roggenrola, snorunt])).Ok);
        Assert.NotNull(await _park.RecordAttackAsync("sacha", forest, eevee)); // le malus « attaqué » ne compte pas ici

        var moods = await _park.ListMoodsAsync("sacha", forest);
        Assert.Equal([eevee, roggenrola, snorunt], moods.Select(m => m.Id)); // dans l'ordre d'arrivée, comme au parc
        var (happy, sad, normal) = (moods[0], moods[1], moods[2]);
        Assert.Equal((ParkMood.Happy, Habitat.Vegetation), (happy.Mood.Mood, happy.Mood.Habitat));
        Assert.InRange(happy.Mood.Percent, 51, 100);
        Assert.Equal((ParkMood.Sad, Habitat.Vegetation), (sad.Mood.Mood, sad.Mood.Habitat));
        Assert.Equal(ParkMood.Normal, normal.Mood.Mood);
        // De quoi le montrer : nom, niveau, chromatique, sprite
        Assert.Equal(("N133", "Espèce 133", (byte)42, true), (happy.Nickname, happy.SpeciesName, happy.Level, happy.IsShiny));
        Assert.Contains("133", happy.SpriteUrl);

        // Le parc d'un autre joueur, ou un parc qui n'existe pas : rien
        Assert.Empty(await _park.ListMoodsAsync("ondine", forest));
        Assert.Empty(await _park.ListMoodsAsync("sacha", 999_999));
    }

    [Fact]
    public async Task List_GivesEachPokemonsCry_PlayedOnClick()
    {
        var eevee = Add(133);
        var pikachu = Add(25); // sans cri dans la liste des tests (TestDatabase.Cries) : muet
        var forest = await Forest();
        Assert.True((await _park.SetAsync("sacha", forest, [eevee, pikachu])).Ok);
        var cries = (await _park.ListAsync("sacha", forest)).ToDictionary(p => p.Id, p => p.Cry);
        Assert.Equal("images/cris/133.ogg", cries[eevee]);
        Assert.Null(cries[pikachu]);
    }

    [Fact]
    public async Task Attack_LowersTheMoodOneLevel_ForFifteenMinutes_AndAgainAddsALevelAndFifteenMinutes()
    {
        var eevee = Add(133); // heureux dans la forêt
        var forest = await Forest();
        Assert.True((await _park.SetAsync("sacha", forest, [eevee])).Ok);
        Assert.Null((await _park.ListAsync("sacha", forest)).Single().Malus);

        var start = DateTime.UtcNow;
        var first = await _park.RecordAttackAsync("sacha", forest, eevee, start);
        Assert.Equal(1, first?.Levels);
        AssertClose(start.AddMinutes(15), first!.Until);
        var listed = (await _park.ListAsync("sacha", forest)).Single();
        Assert.Equal("happy", listed.Mood); // l'humeur de l'habitat ; parc.js l'abaisse du malus
        Assert.Equal(1, listed.Malus?.Levels);
        Assert.InRange(listed.Malus!.Seconds, 895, 900);
        Assert.Equal("Attaqué : neutre au lieu d'heureux encore 15 min.", (await _park.GetMalusAsync("sacha", forest, eevee))?.Message(ParkMood.Happy, start));

        // Pendant le malus : un niveau de plus, 15 minutes de plus sur le compteur
        var second = await _park.RecordAttackAsync("sacha", forest, eevee, start.AddMinutes(5));
        Assert.Equal(2, second?.Levels);
        AssertClose(start.AddMinutes(30), second!.Until);
        Assert.Equal("Attaqué : malheureux au lieu d'heureux encore 25 min.", second.Message(ParkMood.Happy, start.AddMinutes(5)));
        // Déjà au plus bas : le compteur augmente encore, pas les niveaux
        var third = await _park.RecordAttackAsync("sacha", forest, eevee, start.AddMinutes(6));
        Assert.Equal(ParkService.MaxMalusLevels, third?.Levels);
        AssertClose(start.AddMinutes(45), third!.Until);
        Assert.Equal("Attaqué : malheureux au lieu d'heureux encore 39 min.", third.Message(ParkMood.Happy, start.AddMinutes(6)));
        Assert.Equal(ParkMood.Sad, ParkHabitats.WithMalus(ParkMood.Happy, third.Levels));
    }

    [Fact]
    public async Task EndedMalus_IsForgotten_AndTheNextAttackStartsAgainAtOneLevel()
    {
        var eevee = Add(133);
        var forest = await Forest();
        Assert.True((await _park.SetAsync("sacha", forest, [eevee])).Ok);
        var past = DateTime.UtcNow.AddMinutes(-40);
        await _park.RecordAttackAsync("sacha", forest, eevee, past);
        await _park.RecordAttackAsync("sacha", forest, eevee, past.AddMinutes(1)); // 2 niveaux jusqu'à il y a 10 minutes

        Assert.Null((await _park.ListAsync("sacha", forest)).Single().Malus);
        Assert.Null(await _park.GetMalusAsync("sacha", forest, eevee));
        var now = DateTime.UtcNow;
        var again = await _park.RecordAttackAsync("sacha", forest, eevee, now);
        Assert.Equal(1, again?.Levels);
        AssertClose(now.AddMinutes(15), again!.Until);
    }

    [Fact]
    public async Task Attack_OnlyCountsForAPokemonOfThatParkOfThePlayer_AndEndsWhenItLeaves()
    {
        GiveMoney("sacha", ParkService.ParkPrice);
        var pikachu = Add(25);
        var mew = Add(151); // dans la collection, pas au parc
        var misty = Add(120, owner: "ondine");
        var (forest, ondine) = (await Forest(), await Forest("ondine"));
        Assert.True((await _park.SetAsync("sacha", forest, [pikachu])).Ok);
        Assert.True((await _park.SetAsync("ondine", ondine, [misty])).Ok);

        // Numéros venus du navigateur : rien n'est enregistré ailleurs que dans ce parc du joueur
        Assert.Null(await _park.RecordAttackAsync("sacha", forest, mew));
        Assert.Null(await _park.RecordAttackAsync("sacha", forest, misty));
        Assert.Null(await _park.RecordAttackAsync("sacha", ondine, misty));
        Assert.Null(await _park.RecordAttackAsync("ondine", ondine, pikachu));
        Assert.Null(await _park.GetMalusAsync("ondine", ondine, misty));

        // La fiche ne lit que le malus d'un Pokémon de ce parc du joueur (numéros venus du navigateur)
        Assert.NotNull(await _park.RecordAttackAsync("sacha", forest, pikachu));
        Assert.NotNull(await _park.GetMalusAsync("sacha", forest, pikachu));
        Assert.Null(await _park.GetMalusAsync("ondine", forest, pikachu)); // le parc d'un autre joueur
        Assert.Null(await _park.GetMalusAsync("ondine", ondine, pikachu)); // pas dans ce parc
        Assert.Null(await _park.GetMalusAsync("sacha", ondine, pikachu));
        Assert.Null(await _park.GetMalusAsync("sacha", forest, mew)); // dans la collection, pas au parc

        // Parti dans un autre parc : son malus reste derrière lui
        var beach = await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Beach);
        Assert.True((await _park.SetAsync("sacha", beach.ParkId, [pikachu])).Ok);
        Assert.Null((await _park.ListAsync("sacha", beach.ParkId)).Single().Malus);
        Assert.Null(await _park.GetMalusAsync("sacha", beach.ParkId, pikachu));
    }

    [Theory]
    [InlineData(ParkMood.Happy, 1, ParkMood.Normal)]
    [InlineData(ParkMood.Happy, 2, ParkMood.Sad)]
    [InlineData(ParkMood.Normal, 1, ParkMood.Sad)]
    [InlineData(ParkMood.Normal, 2, ParkMood.Sad)]
    [InlineData(ParkMood.Sad, 1, ParkMood.Sad)]
    [InlineData(ParkMood.Happy, 0, ParkMood.Happy)]
    public void Malus_LowersTheMood_NeverBelowSad(ParkMood mood, int levels, ParkMood expected) =>
        Assert.Equal(expected, ParkHabitats.WithMalus(mood, levels));

    [Fact]
    public void MalusMessage_SaysWhatChanges_AndHowLongItLasts()
    {
        var now = new DateTime(2026, 11, 14, 18, 0, 0, DateTimeKind.Utc);
        Assert.Equal("Attaqué : malheureux au lieu de neutre encore 1 h 05.", new ParkMalus(1, now.AddMinutes(65)).Message(ParkMood.Normal, now));
        Assert.Equal("Attaqué : déjà malheureux, son malus dure encore 1 min.", new ParkMalus(2, now.AddSeconds(10)).Message(ParkMood.Sad, now));
        // Une heure pile s'écrit en heures, une minute de moins en minutes
        Assert.Equal("Attaqué : neutre au lieu d'heureux encore 1 h 00.", new ParkMalus(1, now.AddMinutes(60)).Message(ParkMood.Happy, now));
        Assert.Equal("Attaqué : neutre au lieu d'heureux encore 59 min.", new ParkMalus(1, now.AddMinutes(59)).Message(ParkMood.Happy, now));
        Assert.Null(ParkMalus.Active(1, now, now)); // fini à l'instant
        Assert.Null(ParkMalus.Active(0, now.AddMinutes(1), now));
        Assert.Equal(new ParkMalusInfo(1, 61), new ParkMalus(1, now.AddSeconds(60.5)).Info(now));
    }

    /// <summary>Réussite et message ensemble : un refus doit aussi s'afficher comme une erreur (Ok faux), pas seulement le dire.</summary>
    private static (bool, string) Outcome(ParkResult result) => (result.Ok, result.Message);
    private static (bool, string) Outcome(ParkExpansionResult result) => (result.Ok, result.Message);
    private static (bool, string) Outcome(ParkPurchaseResult result) => (result.Ok, result.Message);

    private static void AssertClose(DateTime expected, DateTime actual) =>
        Assert.InRange((actual - expected).Duration().TotalSeconds, 0, 1);

    private readonly Dictionary<string, int> _purses = [];

    private void GiveMoney(string owner, long money) => SetWallet(owner, money).GetAwaiter().GetResult();

    /// <summary>Sauvegarde « Bourse » du joueur, avec cet argent : celle qui paie les achats du test.</summary>
    private async Task SetWallet(string owner, long money) => _purses[owner] = await _db.SetMoneyAsync(owner, money);

    /// <summary>Sauvegarde qui paie (créée vide si le test ne lui a pas donné d'argent).</summary>
    private async Task<int> Purse(string owner) => _purses.TryGetValue(owner, out var id) ? id : _purses[owner] = await _db.SetMoneyAsync(owner, 0);

    /// <summary>« Payé par … » à la fin du message d'un achat réussi.</summary>
    private static string Receipt(long left) =>
        $"Payé par « Jeu de génération 5 — {TestDatabase.PurseTrainer} », il lui reste {InventoryService.FormatMoney(left)}. " +
        "Télécharge-la depuis « Mes sauvegardes » et remets-la dans ton jeu : il a toujours cet argent.";

    /// <summary>Refus d'un achat de 25 000 ₽ payé par la bourse qui contient <paramref name="money"/>.</summary>
    private static string NotEnough(long money) =>
        $"Il te faut {InventoryService.FormatMoney(25_000)}, « Jeu de génération 5 — {TestDatabase.PurseTrainer} » ne contient que " +
        $"{InventoryService.FormatMoney(money)} : il manque {InventoryService.FormatMoney(25_000 - money)}.";

    [Fact]
    public async Task Choice_IsLimitedToTwentyPokemonWithSprites_OfTheTrainer()
    {
        var pikachu = Add(25);
        var mew = Add(151);
        var chikorita = Add(152); // 2e génération : bienvenue aussi
        var simisear = Add(514); // Flamoutan : pas encore de sprites chez SpriteCollab
        var egg = Add(1, egg: true);
        var misty = Add(120, owner: "ondine");
        var forest = await Forest();

        Assert.Equal((false, "Espèce 514 n'a pas encore de sprites Donjon Mystère : il ne peut pas aller au parc."),
            Outcome(await _park.SetAsync("sacha", forest, [pikachu, simisear])));
        Assert.Equal((false, "Seuls tes Pokémon (pas les œufs) peuvent aller au parc."), Outcome(await _park.SetAsync("sacha", forest, [egg])));
        Assert.False((await _park.SetAsync("sacha", forest, [misty])).Ok); // pas le sien
        var many = Enumerable.Range(0, 21).Select(_ => Add(19)).ToList();
        Assert.Equal("Le parc accueille 20 Pokémon au plus : retires-en 1.", (await _park.SetAsync("sacha", forest, many)).Message);
        Assert.Empty(await _park.ListAsync("sacha", forest));

        var result = await _park.SetAsync("sacha", forest, [mew, pikachu, chikorita]);
        Assert.True(result.Ok, result.Message);
        Assert.Equal("Parc mis à jour : 3 Pokémon.", result.Message);
        Assert.Equal(new[] { mew, pikachu, chikorita }.Order(), (await _park.ListAsync("sacha", forest)).Select(p => p.Id).Order());

        var candidates = await _park.ListCandidatesAsync("sacha", forest);
        Assert.DoesNotContain(candidates, c => c.Id == egg || c.Id == misty);
        Assert.Equal([pikachu, mew, chikorita], candidates.Where(c => c.InPark).Select(c => c.Id)); // par numéro de Pokédex
        Assert.All(candidates, c => Assert.Null(c.OtherPark));
        Assert.False(candidates.Single(c => c.Id == simisear).HasSprites); // grisé dans la fenêtre

        // Les pastilles de « Ma collection », dont la génération.
        var second = await _park.ListCandidatesAsync("sacha", forest, new PokemonCriteria { Generations = new HashSet<byte> { 2 } });
        Assert.Equal([chikorita], second.Select(c => c.Id));
    }

    [Fact]
    public async Task ListParks_CreatesTheForest_OnceOnly()
    {
        var first = await _park.ListParksAsync("sacha");
        var again = await _park.ListParksAsync("sacha");
        var forest = Assert.Single(again);
        Assert.Equal((first.Single().Id, ParkLandscape.Forest, 0, 0, 20), (forest.Id, forest.Landscape, forest.Expansions, forest.Count, forest.Capacity));
        Assert.Empty(await _park.ListParksAsync("inconnu")); // pas de compte : pas de parc
    }

    [Fact]
    public async Task Buying_AnotherLandscape_IsPaidByTheChosenSave_OnceOnly()
    {
        await SetWallet("sacha", 115_000);
        var forest = await Forest();

        var beach = await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Beach);
        Assert.True(beach.Ok, beach.Message);
        Assert.Equal($"Nouveau parc : Plage. Il accueille 20 Pokémon, choisis ceux qui s'y installent. {Receipt(90_000)}", beach.Message);
        Assert.Equal([(forest, ParkLandscape.Forest), (beach.ParkId, ParkLandscape.Beach)],
            (await _park.ListParksAsync("sacha")).Select(p => (p.Id, p.Landscape)));

        // Paysage déjà acheté, la Forêt, paysage inconnu (valeurs envoyées par un navigateur modifié)
        Assert.Equal((false, "Tu as déjà un parc « Plage »."), Outcome(await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Beach)));
        Assert.Equal((false, "Tu as déjà un parc « Forêt »."), Outcome(await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Forest)));
        Assert.Equal((false, "Ce paysage n'existe pas."), Outcome(await _park.BuyAsync("sacha", await Purse("sacha"), (ParkLandscape)99)));
        Assert.Equal(90_000, await _inventory.TotalMoneyAsync("sacha"));
        var operation = Assert.Single(await _inventory.ListOperationsAsync("sacha"));
        Assert.Equal((WalletOperationKind.BuyPark, -25_000L, 90_000L, "Nouveau parc : Plage", "Jeu de génération 5 — Bourse"),
            (operation.Kind, operation.Amount, operation.BalanceAfter, operation.Details, operation.SaveName));

        // Chaque parc a sa taille
        Assert.True((await _park.ExpandAsync("sacha", await Purse("sacha"), beach.ParkId)).Ok);
        Assert.Equal((0, 1), (await Expansions(forest), await Expansions(beach.ParkId)));
        Assert.Equal("Plage : 20 → 40 Pokémon", (await _inventory.ListOperationsAsync("sacha"))[0].Details);
        Assert.Equal([ParkLandscape.Forest], (await _park.ListParksAsync("ondine")).Select(p => p.Landscape)); // Ondine : rien de changé
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(24_999L)]
    public async Task Buying_IsRefused_WithoutEnoughMoney(long money)
    {
        await SetWallet("sacha", money);

        var result = await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Beach);
        Assert.Equal((false, NotEnough(money)), Outcome(result));
        Assert.Equal([ParkLandscape.Forest], (await _park.ListParksAsync("sacha")).Select(p => p.Landscape)); // transaction annulée
        Assert.Equal(money, await _inventory.TotalMoneyAsync("sacha"));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
    }

    [Fact]
    public async Task Buying_WithTheSaveOfAnotherPlayer_IsRefused()
    {
        await SetWallet("ondine", 1_000_000); // numéro de sauvegarde envoyé par un navigateur modifié
        Assert.Equal((false, "Cette sauvegarde n'existe plus."), Outcome(await _park.BuyAsync("sacha", _purses["ondine"], ParkLandscape.Beach)));
        Assert.Equal((false, "Cette sauvegarde n'existe plus."), Outcome(await _park.ExpandAsync("sacha", _purses["ondine"], await Forest())));
        Assert.Equal(1_000_000, await _inventory.TotalMoneyAsync("ondine"));
        Assert.Equal([ParkLandscape.Forest], (await _park.ListParksAsync("sacha")).Select(p => p.Landscape));
        Assert.Equal(0, await Expansions(await Forest()));
    }

    [Fact]
    public async Task APokemon_LivesInOneParkOnly_AndMovesWhenChosenElsewhere()
    {
        await SetWallet("sacha", 25_000);
        var squirtle = Add(7, type: MoveType.Water); // Eau : n'aime que l'eau
        var eevee = Add(133);
        var forest = await Forest();
        var beach = (await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Beach)).ParkId;
        Assert.True((await _park.SetAsync("sacha", forest, [squirtle, eevee])).Ok);
        Assert.Equal("sad", (await _park.ListAsync("sacha", forest)).Single(p => p.Id == squirtle).Mood); // la végétation
        Assert.Equal([2, 0], (await _park.ListParksAsync("sacha")).Select(p => p.Count)); // chaque parc compte les siens

        var candidates = await _park.ListCandidatesAsync("sacha", beach);
        Assert.All(candidates, c => Assert.Equal((false, ParkLandscape.Forest), (c.InPark, c.OtherPark)));

        var result = await _park.SetAsync("sacha", beach, [squirtle]);
        Assert.Equal("Parc mis à jour : 1 Pokémon, dont 1 venu d'un autre parc.", result.Message);
        Assert.Equal([eevee], (await _park.ListAsync("sacha", forest)).Select(p => p.Id));
        var swimmer = Assert.Single(await _park.ListAsync("sacha", beach));
        Assert.Equal((squirtle, "happy"), (swimmer.Id, swimmer.Mood)); // deux tiers de mer
        Assert.Equal([1, 1], (await _park.ListParksAsync("sacha")).Select(p => p.Count));

        var fromForest = await _park.ListCandidatesAsync("sacha", forest);
        Assert.Equal((false, ParkLandscape.Beach), fromForest.Where(c => c.Id == squirtle).Select(c => (c.InPark, c.OtherPark)).Single());
        Assert.Equal((true, (ParkLandscape?)null), fromForest.Where(c => c.Id == eevee).Select(c => (c.InPark, c.OtherPark)).Single());

        // Vider la plage ne touche pas la forêt
        Assert.Equal((true, "Le parc est vide : son Pokémon reste dans ta collection."), Outcome(await _park.ClearAsync("sacha", beach)));
        Assert.Equal([eevee], (await _park.ListAsync("sacha", forest)).Select(p => p.Id));
    }

    [Fact]
    public async Task Ocean_TakesOnlyThePokemonThatSwim()
    {
        // Choix de l'utilisateur : l'océan n'a que de l'eau et des îlots, seuls les nageurs (type Eau) y vivent ; les autres
        // sont grisés dans la fenêtre de choix, et refusés par le service (la liste vient du navigateur)
        await SetWallet("sacha", ParkService.ParkPrice);
        var squirtle = Add(7, type: MoveType.Water);
        var wartortle = Add(8, type: MoveType.Fire, type2: MoveType.Water); // Feu/Eau : nage aussi
        var pikachu = Add(25, type: MoveType.Electric);
        var pidgey = Add(16, type: MoveType.Normal, type2: MoveType.Flying); // vole, mais ne nage pas
        var ocean = (await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Ocean)).ParkId;

        var refusals = (await _park.ListCandidatesAsync("sacha", ocean)).ToDictionary(c => c.Id, c => c.Refusal);
        Assert.Equal([null, null, "Ne nage pas", "Ne nage pas"], new[] { squirtle, wartortle, pikachu, pidgey }.Select(id => refusals[id]));
        Assert.All(await _park.ListCandidatesAsync("sacha", await Forest()), c => Assert.Null(c.Refusal));

        var refused = await _park.SetAsync("sacha", ocean, [squirtle, pidgey]);
        Assert.Equal((false, "Espèce 16 ne nage pas : seuls les Pokémon qui nagent (type Eau) peuvent vivre dans l'océan."),
            (refused.Ok, refused.Message));
        Assert.Empty(await _park.ListAsync("sacha", ocean));

        Assert.True((await _park.SetAsync("sacha", ocean, [squirtle, wartortle])).Ok);
        var swimmers = await _park.ListAsync("sacha", ocean);
        Assert.Equal([("happy", "swim"), ("happy", "swim-lava")], swimmers.Select(p => (p.Mood, p.Moves))); // presque toute en eau
    }

    [Fact]
    public async Task Mountain_TakesEveryPokemon_AndEveryFlyingTypeFliesThere()
    {
        // Choix de l'utilisateur (2026-11-07) : tous les Pokémon vont à la montagne, seuls les volants (type Vol) y volent
        // jusqu'aux sommets ; un Feu/Vol ou un Eau/Vol aussi (ailleurs, il va dans la lave ou nage)
        await SetWallet("sacha", ParkService.ParkPrice);
        var pidgey = Add(16, type: MoveType.Normal, type2: MoveType.Flying);
        var charizard = Add(6, type: MoveType.Fire, type2: MoveType.Flying);
        var gyarados = Add(130, type: MoveType.Water, type2: MoveType.Flying);
        var squirtle = Add(7, type: MoveType.Water);
        var pikachu = Add(25, type: MoveType.Electric);
        var mountain = (await _park.BuyAsync("sacha", await Purse("sacha"), ParkLandscape.Mountain)).ParkId;

        Assert.All(await _park.ListCandidatesAsync("sacha", mountain), c => Assert.Null(c.Refusal));
        Assert.True((await _park.SetAsync("sacha", mountain, [pidgey, charizard, gyarados, squirtle, pikachu])).Ok);
        Assert.Equal(["fly", "fly", "fly", "swim", null], (await _park.ListAsync("sacha", mountain)).Select(p => p.Moves));
        Assert.Equal("happy", (await _park.ListAsync("sacha", mountain)).First().Mood); // herbe et falaises : les Vol aiment
        // Dans la forêt, Dracaufeu garde la lave et Léviator la nage
        var forest = await Forest();
        Assert.Equal((true, "Parc mis à jour : 2 Pokémon, dont 2 venus d'un autre parc."),
            Outcome(await _park.SetAsync("sacha", forest, [charizard, gyarados])));
        Assert.Equal(["lava", "swim"], (await _park.ListAsync("sacha", forest)).Select(p => p.Moves));
    }

    [Fact]
    public async Task ParkOfAnotherPlayer_IsRefused()
    {
        await SetWallet("sacha", 1_000_000);
        var pikachu = Add(25);
        var misty = Add(120, owner: "ondine");
        var ondine = await Forest("ondine");
        Assert.True((await _park.SetAsync("ondine", ondine, [misty])).Ok);

        // Numéro de parc envoyé par un navigateur modifié
        Assert.Equal((false, "Ce parc n'existe pas."), Outcome(await _park.SetAsync("sacha", ondine, [pikachu])));
        Assert.Equal((false, "Ce parc n'existe pas."), Outcome(await _park.ExpandAsync("sacha", await Purse("sacha"), ondine)));
        Assert.False((await _park.ClearAsync("sacha", ondine)).Ok);
        Assert.Empty(await _park.ListAsync("sacha", ondine));
        Assert.DoesNotContain(await _park.ListCandidatesAsync("sacha", ondine), c => c.InPark);

        Assert.Equal([misty], (await _park.ListAsync("ondine", ondine)).Select(p => p.Id));
        Assert.Equal(0, await Expansions(ondine, "ondine"));
        Assert.Equal(1_000_000, await _inventory.TotalMoneyAsync("sacha"));
    }

    [Fact]
    public async Task Expanding_IsPaidByTheChosenSave_AndAddsTwentyPokemon_ThreeTimesAtMost()
    {
        await SetWallet("sacha", 75_000); // le troisième se paie avec la somme exacte
        await SetWallet("ondine", 1_000_000);
        var many = Enumerable.Range(0, 41).Select(_ => Add(19)).ToList();
        var forest = await Forest();

        var first = await _park.ExpandAsync("sacha", await Purse("sacha"), forest);
        Assert.Equal((true, $"Parc agrandi : il accueille maintenant 40 Pokémon. {Receipt(50_000)}"), Outcome(first));
        Assert.Equal(1, first.Expansions);
        Assert.True((await _park.SetAsync("sacha", forest, many[..40])).Ok);
        Assert.Equal("Le parc accueille 40 Pokémon au plus : retires-en 1.", (await _park.SetAsync("sacha", forest, many)).Message);

        Assert.True((await _park.ExpandAsync("sacha", await Purse("sacha"), forest)).Ok);
        var third = await _park.ExpandAsync("sacha", await Purse("sacha"), forest);
        Assert.Equal((true, 3), (third.Ok, third.Expansions));
        Assert.EndsWith(Receipt(0), third.Message, StringComparison.Ordinal);
        Assert.Equal(80, ParkService.CapacityOf(await Expansions(forest)));

        var fourth = await _park.ExpandAsync("sacha", await Purse("sacha"), forest); // la plus grande taille pour l'instant
        Assert.Equal((false, "Ce parc a déjà sa plus grande taille (80 Pokémon)."), Outcome(fourth));
        Assert.Equal(3, await Expansions(forest));
        Assert.Equal(0, await _inventory.TotalMoneyAsync("sacha"));

        var operations = await _inventory.ListOperationsAsync("sacha"); // les plus récentes d'abord
        Assert.All(operations, op => Assert.Equal((WalletOperationKind.ExpandPark, -25_000L), (op.Kind, op.Amount)));
        Assert.Equal(["Forêt : 60 → 80 Pokémon", "Forêt : 40 → 60 Pokémon", "Forêt : 20 → 40 Pokémon"], operations.Select(o => o.Details));
        Assert.Equal(0, await Expansions(await Forest("ondine"), "ondine")); // l'achat de Sacha ne touche pas Ondine
        Assert.Equal(1_000_000, await _inventory.TotalMoneyAsync("ondine"));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(24_999L)]
    public async Task Expanding_IsRefused_WithoutEnoughMoney(long money)
    {
        await SetWallet("sacha", money);
        var forest = await Forest();

        var result = await _park.ExpandAsync("sacha", await Purse("sacha"), forest);
        Assert.Equal((false, NotEnough(money)), Outcome(result));
        Assert.Equal(0, await Expansions(forest)); // taille remise comme avant (transaction annulée)
        Assert.Equal(money, await _inventory.TotalMoneyAsync("sacha"));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
    }

    [Fact]
    public async Task ParkAboveItsCapacity_KeepsItsPokemon_ButTakesNoNewOne()
    {
        // 30 Pokémon : la capacité d'avant les agrandissements
        var old = Enumerable.Range(0, 30).Select(_ => Add(19)).ToList();
        var forest = await Forest();
        using (var db = _db.NewContext())
        {
            db.ParkMembers.AddRange(old.Select(id => new ParkMember { BankPokemonId = id, OwnerId = "sacha", ParkId = forest, AddedAt = DateTime.UtcNow }));
            await db.SaveChangesAsync();
        }
        var newcomer = Add(25);

        Assert.True((await _park.SetAsync("sacha", forest, old[..29])).Ok); // en retirer un : permis, même au-dessus de 20
        Assert.Equal("Le parc accueille 20 Pokémon au plus : retires-en 9.", (await _park.SetAsync("sacha", forest, [.. old[..28], newcomer])).Message);
        Assert.False((await _park.SetAsync("sacha", forest, old)).Ok); // celui retiré ne revient pas tant que le parc dépasse
        Assert.Equal(29, (await _park.ListAsync("sacha", forest)).Count);
        Assert.True((await _park.SetAsync("sacha", forest, [.. old[..19], newcomer])).Ok); // revenu à 20 : de nouveau ouvert
    }

    [Fact]
    public async Task NewChoice_KeepsThoseWhoStay_InTheirOrder()
    {
        var (a, b, c) = (Add(1), Add(4), Add(7));
        var forest = await Forest();
        await _park.SetAsync("sacha", forest, [b, c]);
        Assert.NotNull(await _park.RecordAttackAsync("sacha", forest, c));
        await Task.Delay(10);
        // c reste, a arrive : c d'abord, bien que son numéro soit plus grand (l'ordre d'arrivée, pas celui des numéros) ;
        // c n'est pas « venu d'un autre parc » et garde son malus
        Assert.Equal((true, "Parc mis à jour : 2 Pokémon."), Outcome(await _park.SetAsync("sacha", forest, [a, c])));
        var list = await _park.ListAsync("sacha", forest);
        Assert.Equal([c, a], list.Select(p => p.Id));
        Assert.Equal(1, list[0].Malus?.Levels);
        Assert.True(await _park.RemoveAsync("sacha", c));
        Assert.False(await _park.RemoveAsync("ondine", a)); // pas le sien
        Assert.Equal([a], (await _park.ListAsync("sacha", forest)).Select(p => p.Id));
        // Aucun Pokémon choisi : le parc se vide
        Assert.Equal((true, "Le parc est vide."), Outcome(await _park.SetAsync("sacha", forest, [])));
        Assert.Empty(await _park.ListAsync("sacha", forest));
    }

    [Fact]
    public async Task Candidates_ByPokedexNumber_ThenHighestLevel_ThenArrival()
    {
        var low = Add(19, level: 5);
        var high = Add(19, level: 30);
        var highToo = Add(19, level: 30);
        var pidgey = Add(16, level: 2);
        var forest = await Forest();
        Assert.Equal([pidgey, high, highToo, low], (await _park.ListCandidatesAsync("sacha", forest)).Select(c => c.Id));
    }

    [Fact]
    public async Task Clear_EmptiesOnlyThatPark_AndKeepsTheCollection()
    {
        var (a, b) = (Add(1), Add(4));
        var misty = Add(120, owner: "ondine");
        var (sacha, ondine) = (await Forest(), await Forest("ondine"));
        await _park.SetAsync("sacha", sacha, [a, b]);
        await _park.SetAsync("ondine", ondine, [misty]);

        var result = await _park.ClearAsync("sacha", sacha);
        Assert.True(result.Ok, result.Message);
        Assert.Equal("Le parc est vide : ses 2 Pokémon restent dans ta collection.", result.Message);
        Assert.Empty(await _park.ListAsync("sacha", sacha));
        Assert.Equal([misty], (await _park.ListAsync("ondine", ondine)).Select(p => p.Id)); // le parc d'Ondine ne bouge pas
        using (var db = _db.NewContext())
            Assert.Equal(2, db.BankPokemon.Count(p => p.OwnerId == "sacha"));
        Assert.Equal("Le parc est déjà vide.", (await _park.ClearAsync("sacha", sacha)).Message);
    }

    [Fact]
    public async Task PokemonLeavesThePark_WhenItLeavesTheCollection()
    {
        var pikachu = Add(25);
        var forest = await Forest();
        await _park.SetAsync("sacha", forest, [pikachu]);
        using (var db = _db.NewContext())
            await db.BankPokemon.Where(p => p.Id == pikachu).ExecuteDeleteAsync(); // comme une sauvegarde mise à jour ou supprimée
        Assert.Empty(await _park.ListAsync("sacha", forest));
        using (var db = _db.NewContext())
            Assert.Empty(db.ParkMembers);
    }

    [Fact]
    public void Sprites_AndFamilies()
    {
        static string Folder(ushort species, byte form = 0, EntityContext context = EntityContext.Gen9, bool shiny = false,
            bool female = false, int heldItem = 0) =>
            PokemonSprites.DonjonFolder(species, form, context, shiny, female, heldItem).Replace("images/donjon/", "");
        Assert.Equal("0025/", Folder(25));
        Assert.Equal("0025/0000/0001/", Folder(25, shiny: true)); // chromatique
        Assert.Equal("0025/0000/0000/0002/", Folder(25, female: true)); // femelle
        // Espèce sans chromatique : cherchée dans les images (SpriteCollab en ajoute, Roucool a eu le sien en 2026-11).
        var donjon = Path.Combine(RealSavesTests.WebRootWithImages(), "images", "donjon");
        var sansChromatique = Enumerable.Range(1, 1025).Select(n => (ushort)n).First(n =>
            PokemonSprites.HasDonjonSprites(n) && !File.Exists(Path.Combine(donjon, $"{n:0000}", "0000", "0001", "AnimData.xml")));
        Assert.Equal($"{sansChromatique:0000}/", Folder(sansChromatique, shiny: true)); // repli sur l'espèce
        Assert.Equal("0026/0001/", Folder(26, 1, EntityContext.Gen7)); // Raichu d'Alola
        Assert.Equal("0077/0001/", Folder(77, 1, EntityContext.Gen8)); // Ponyta de Galar
        Assert.Equal("0128/0001/", Folder(128, 1)); // Tauros de Paldea, race Combative : « Paldea » chez SpriteCollab
        Assert.Equal("0201/0001/", Folder(201, 1, EntityContext.Gen4)); // Zarbi B
        Assert.Equal("0006/0001/", Folder(6, heldItem: ItemStorage9ZA.GetExpectedMegaStoneOrPrimalOrb(6, 1))); // Méga-Dracaufeu X
        Assert.Equal("0006/", Folder(6, heldItem: ItemStorage9ZA.GetExpectedMegaStoneOrPrimalOrb(6, 2))); // Méga Y : pas de sprite
        Assert.True(PokemonSprites.HasDonjonSprites(152));
        Assert.False(PokemonSprites.HasDonjonSprites(514));
        Assert.Equal(172, ParkService.Family(26)); // Raichu : famille de Pichu
        Assert.Equal(ParkService.Family(1), ParkService.Family(3)); // Bulbizarre, Florizarre
    }
}

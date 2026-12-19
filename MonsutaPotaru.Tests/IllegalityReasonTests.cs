using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Raisons de PKHeX au survol de la pastille « Illégal » (<see cref="IllegalityReason"/>, <see cref="IllegalBadge"/>) :
/// fiche d'un Pokémon, GTS, équipe d'un combat. Pokémon légaux de vraies sauvegardes, retouchés.
/// </summary>
public sealed class IllegalityReasonTests : PageTestContext
{
    private const string NoEncounter = "Impossible de trouver une correspondance de rencontre dans le jeu d'origine.";
    private const string Heading = "Selon l'analyse de légalité de PKHeX";

    /// <summary>Premier Pokémon légal de la vraie Noire 2 (Majaspic), retouché.</summary>
    private static PKM Tampered(Action<PKM> change)
    {
        Assert.True(SaveUtil.TryGetSaveFile(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "noire-2.sav")), out var sav));
        var pk = sav.BoxData.First(p => p.Species != 0 && PokemonInfo.IsLegal(p)).Clone();
        change(pk);
        pk.RefreshChecksum();
        return pk;
    }

    private string? BadgeTitle(PKM pk, bool? isLegal = null) =>
        Render<PokemonCard>(p => p.Add(c => c.Pokemon, Services.GetRequiredService<PokemonInfo>().Describe(pk, isLegal)))
            .FindAll(".badge").SingleOrDefault(b => b.TextContent == "Illégal")?.GetAttribute("title");

    [Fact]
    public void LegalPokemon_HasNoReason() => Assert.Null(IllegalityReason.Of(Tampered(_ => { })));

    [Fact]
    public void Reasons_AreInFrench_OnePerLine()
    {
        Assert.Equal("Type de Ball impossible pour le type de rencontre actuel.", IllegalityReason.Of(Tampered(pk => pk.Ball = 1)));
        Assert.Equal($"{NoEncounter}\nNiveau actuel au-dessous du niveau de rencontre.", IllegalityReason.Of(Tampered(pk => pk.MetLevel = 60)));
    }

    [Fact]
    public void ImpossibleMove_IsNamed()
    {
        var snivy = Tampered(pk => { pk.Move1 = 619; pk.HealPP(); });
        Assert.Equal("Capacité 1 (Lame Pangéenne) : Capacité non valide.", IllegalityReason.Of(snivy));
    }

    [Fact]
    public void Egg_SaysNothingOfItsContent()
    {
        var egg = Tampered(pk => pk.IsEgg = true); // PKHeX citerait les attaques attendues : « Attendu : Fouet Lianes »
        Assert.Equal(IllegalityReason.EggText, IllegalityReason.Of(egg));
    }

    [Fact]
    public void Card_ShowsTheReasonOnTheBadge()
    {
        Assert.Equal($"{Heading} :\nType de Ball impossible pour le type de rencontre actuel.", BadgeTitle(Tampered(pk => pk.Ball = 1)));
        // Légalité déjà connue (colonne de la base) : la raison est cherchée quand même
        Assert.Equal($"{Heading} :\nType de Ball impossible pour le type de rencontre actuel.", BadgeTitle(Tampered(pk => pk.Ball = 1), false));
    }

    [Fact]
    public void Card_StoredAsIllegal_ButLegalNow_KeepsTheGeneralText() => Assert.Equal(Heading, BadgeTitle(Tampered(_ => { }), false));

    [Fact]
    public async Task Gts_ShowsTheReason_OnAnOfferAndItsDepositChoice()
    {
        var pk = Tampered(p => p.Ball = 1);
        int id;
        using (var db = Db.NewContext())
        {
            var entry = BankService.CreateEntry(new PokemonInfo(), pk, "sacha", DateTime.UtcNow);
            db.BankPokemon.Add(entry);
            db.SaveChanges();
            id = entry.Id;
        }
        var gts = Services.GetRequiredService<GtsService>();
        Assert.Equal("Type de Ball impossible pour le type de rencontre actuel.", (await gts.DepositChoiceAsync("sacha", id))!.Pokemon.IllegalityReason);
        var deposit = await gts.DepositAsync("sacha", id, [new GtsWanted(25)]);
        Assert.True(deposit.Ok, deposit.Message);

        var cut = Render<Gts>();
        cut.WaitForText("Majaspic");
        Assert.Equal($"{Heading} :\nType de Ball impossible pour le type de rencontre actuel.",
            cut.FindAll(".badge").First(b => b.TextContent == "Illégal").GetAttribute("title"));
    }

    [Fact]
    public async Task BattleTeam_ShowsTheReason()
    {
        await StoreReal("sacha", "rubis.sav"); // complétée de Pokémon retouchés : la plupart sont illégaux
        var battles = Services.GetRequiredService<BattleService>();
        var save = (await StoredSaves.ListAsync("sacha")).Single().Id;

        var candidates = await battles.CandidatesAsync("sacha", save);

        Assert.Contains(candidates, c => !c.IsLegal);
        Assert.All(candidates, c => Assert.Equal(c.IsLegal ? null : NoEncounter, c.IllegalityReason));
    }
}

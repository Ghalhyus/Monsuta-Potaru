using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Onglets de la fiche d'un Pokémon : statistiques (valeur, IV, EV, effet de la nature) et rubans portés, lus par
/// <see cref="PokemonSheet"/>, puis affichés par <see cref="PokemonCard"/>.
/// </summary>
public sealed class PokemonSheetTests : BunitContext
{
    private static readonly PokemonInfo Info = new();

    /// <summary>Base vide : la fiche y cherche le vrai jeu d'origine des Pokémon venus de la 1re ou de la 2e génération.</summary>
    private readonly TestDatabase _db = new();

    public PokemonSheetTests() => Services.AddSingleton(new PokemonOriginService(_db.Factory));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _db.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Carchacrok N.50, IV parfaits, 4 EV en PV, 252 en Attaque et en Vitesse, nature Jovial (+Vitesse, −Atq. Spé.).</summary>
    private static PK9 Garchomp()
    {
        var pk = new PK9 { Species = (ushort)Species.Garchomp, CurrentLevel = 50, Nature = Nature.Jolly, StatAlignment = Nature.Jolly };
        pk.SetIVs([31, 31, 31, 31, 31, 31]);
        (pk.EV_HP, pk.EV_ATK, pk.EV_SPE) = (4, 252, 252);
        return pk;
    }

    private static List<(string Name, int? Value, int Iv, int Ev, int Nature)> Lines(PokemonStats stats) =>
        [.. stats.Lines.Select(l => (l.Name, l.Value, l.Iv, l.Ev, l.Nature))];

    [Fact]
    public void Stats_InTheGamesOrder_WithNatureEffect()
    {
        var stats = PokemonSheet.Stats(Garchomp());

        // Valeurs du jeu pour ce Carchacrok (calculateurs de Showdown) : 184 / 182 / 115 / 90 / 105 / 169.
        Assert.Equal(
        [
            ("PV", 184, 31, 4, 0), ("Attaque", 182, 31, 252, 0), ("Défense", 115, 31, 0, 0),
            ("Atq. Spé.", 90, 31, 0, -1), ("Déf. Spé.", 105, 31, 0, 0), ("Vitesse", 169, 31, 252, 1),
        ], Lines(stats));
        Assert.Equal(508, stats.EvTotal);
        Assert.False(stats.Legacy);
    }

    [Fact]
    public void Stats_FollowTheMint_NotTheOriginalNature()
    {
        var pk = Garchomp();
        pk.StatAlignment = Nature.Adamant; // menthe Rigide : +Attaque, −Atq. Spé.

        var stats = PokemonSheet.Stats(pk);

        Assert.Equal([0, 1, 0, -1, 0, 0], stats.Lines.Select(l => l.Nature));
        Assert.Equal(200, stats.Lines[1].Value); // 182 × 1,1
        Assert.Equal(154, stats.Lines[5].Value); // Vitesse redevenue neutre
    }

    [Fact]
    public void Stats_NeutralNature_ChangesNothing()
    {
        var pk = Garchomp();
        pk.StatAlignment = Nature.Hardy;

        Assert.All(PokemonSheet.Stats(pk).Lines, l => Assert.Equal(0, l.Nature));
    }

    [Fact]
    public void Stats_FirstGeneration_OneSpecialLine_DvAndStatExperience()
    {
        var pk = new PK1 { Species = (ushort)Species.Pikachu, CurrentLevel = 50 };
        (pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPC) = (15, 10, 8, 6);
        (pk.EV_HP, pk.EV_SPC) = (65535, 1000);

        var stats = PokemonSheet.Stats(pk);

        Assert.True(stats.Legacy);
        Assert.Equal(["PV", "Attaque", "Défense", "Spécial", "Vitesse"], stats.Lines.Select(l => l.Name));
        Assert.Equal([15, 10, 6, 8], stats.Lines.Skip(1).Select(l => l.Iv)); // DV de 0 à 15 (Attaque, Défense, Spécial, Vitesse)
        Assert.Equal(65535, stats.Lines[0].Ev);
        Assert.Equal(1000, stats.Lines[3].Ev);
        Assert.Equal(pk.GetStats(pk.PersonalInfo)[4], stats.Lines[3].Value);
        Assert.All(stats.Lines, l => Assert.Equal(0, l.Nature)); // pas de nature avant la 3e génération
    }

    [Fact]
    public void Stats_SecondGeneration_BothSpecialStats_ShareTheirDv()
    {
        var pk = new PK2 { Species = (ushort)Species.Pikachu, CurrentLevel = 50, IV_SPC = 12, EV_SPC = 500 };

        var stats = PokemonSheet.Stats(pk);

        Assert.Equal(6, stats.Lines.Count);
        Assert.Equal([(12, 500), (12, 500)], stats.Lines.Skip(3).Take(2).Select(l => (l.Iv, l.Ev)));
        Assert.NotEqual(stats.Lines[3].Value, stats.Lines[4].Value); // Pikachu : Atq. Spé. 50, Déf. Spé. 40 de base
    }

    [Fact]
    public void Ribbons_EveryWornRibbon_WithFrenchNames_AndMarksApart()
    {
        var pk = new PK9 { Species = (ushort)Species.Pikachu, RibbonChampionPaldea = true, RibbonClassic = true, RibbonMarkLunchtime = true };

        var (ribbons, marks) = PokemonSheet.Worn(pk);

        // Un ruban compté garde le nom de « Rubans » ; les autres, celui de PKHeX (distribution comprise).
        Assert.Equal(
            [new WornRibbon("Classique", "images/rubans/ribbonclassic.png"), new WornRibbon("Maître de Paldea", "images/rubans/ribbonchampionpaldea.png")],
            ribbons.OrderBy(r => r.Name));
        Assert.Equal([new WornRibbon("Insigne Appétit", "images/rubans/ribbonmarklunchtime.png")], marks);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(40, true)]
    public void Ribbons_Memory_CarriesItsCounter_GoldWhenComplete(byte count, bool gold)
    {
        var pk = new PK9 { Species = (ushort)Species.Pikachu, RibbonCountMemoryContest = count };

        var memory = Assert.Single(PokemonSheet.Worn(pk).Ribbons);

        Assert.Equal("Souvenir Concours", memory.Name);
        Assert.Equal($"{count} / 40", memory.Count);
        Assert.Equal(gold ? "images/rubans/ribboncountmemorycontest2.png" : "images/rubans/ribboncountmemorycontest.png", memory.Image);
    }

    [Fact]
    public void Ribbons_HoennContestRank_GivesEachRibbonUpToIt_WithoutTheMemoryPkhexDeduces()
    {
        var pk = new PK3 { Species = (ushort)Species.Pikachu, RibbonCountG3Cool = 2, RibbonCountG3Tough = 4 };

        var ribbons = PokemonSheet.Worn(pk).Ribbons;

        Assert.Equal(
        [
            "Sang-Froid (Hoenn)", "Sang-Froid Super (Hoenn)",
            "Robustesse (Hoenn)", "Robustesse Super (Hoenn)", "Robustesse Hyper (Hoenn)", "Robustesse Master (Hoenn)",
        ], ribbons.Select(r => r.Name));
        Assert.Equal("images/rubans/ribbong3coolsuper.png", ribbons[1].Image);
    }

    [Fact]
    public void Ribbons_ContestRibbonsOfAFourthGenerationPokemon_SayTheirRegion()
    {
        var pk = new PK4 { Species = (ushort)Species.Pikachu, RibbonG3Cool = true, RibbonG4CoolGreat = true, RibbonAbilityDouble = true };

        Assert.Equal(["Aptitude Duo", "Sang-Froid (Hoenn)", "Sang-Froid Méga (Sinnoh)"], PokemonSheet.Worn(pk).Ribbons.Select(r => r.Name).Order());
    }

    /// <summary>Chaque ruban de chaque format, posé : un nom français (pas la clé de PKHeX) et une image à son nom.</summary>
    [Fact]
    public void Ribbons_EveryRibbonOfEveryFormat_HasAFrenchName()
    {
        foreach (var pk in new PKM[] { new PK3(), new CK3(), new PK4(), new PK5(), new PK6(), new PK7(), new PK8(), new PB8(), new PA8(), new PK9() })
        {
            var flags = PKHeX.Core.RibbonInfo.GetRibbonInfo(pk).Where(r => r.Type == RibbonValueType.Boolean).Select(r => r.Name).ToList();
            foreach (var name in flags)
                ReflectUtil.SetValue(pk, name, true);

            var (ribbons, marks) = PokemonSheet.Worn(pk);

            Assert.Equal(flags.Count, ribbons.Count + marks.Count);
            Assert.Equal(flags.Count(f => f.StartsWith("RibbonMark")), marks.Count);
            Assert.All(ribbons.Concat(marks), r => Assert.False(string.IsNullOrWhiteSpace(r.Name) || r.Name.StartsWith("Ribbon") || r.Name != r.Name.Trim(), r.Name));
            Assert.Equal(flags.Select(f => $"images/rubans/{f.ToLowerInvariant()}.png").Order(), ribbons.Concat(marks).Select(r => r.Image).Order());
        }
    }

    [Fact]
    public void Describe_RealSave_ShowsTheRibbonsOfPyrane()
    {
        var sav = SaveUtil.GetSaveFile(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rubis-omega.sav")))!;
        var pyrane = sav.GetAllPKM().First(p => p.Nickname == "Pyrane");

        var view = Info.Describe(pyrane, true);

        Assert.Equal(["Maître Beauté", "Maître de Hoenn", "Maître Sang-Froid", "Sublime"], view.Ribbons.Select(r => r.Name).Order());
        Assert.Empty(view.Marks);
        Assert.Equal(6, view.Stats!.Lines.Count);
    }

    [Fact]
    public void Describe_Egg_HasNoStats()
    {
        var egg = Garchomp();
        egg.IsEgg = true;

        Assert.Null(Info.Describe(egg, true).Stats);
    }

    // ---------- La fiche ----------

    private IRenderedComponent<PokemonCard> Card(PKM pk) => Render<PokemonCard>(p => p.Add(c => c.Pokemon, Info.Describe(pk, true)));

    private static void Open(IRenderedComponent<PokemonCard> card, string tab) =>
        card.FindAll(".nav-link").First(b => b.TextContent.StartsWith(tab)).Click();

    [Fact]
    public void Card_OpensOnGeneral_ThenShowsTheStatsTable()
    {
        var card = Card(Garchomp());
        Assert.Equal(["Générale", "Statistiques", "Rubans"], card.FindAll(".nav-link").Select(b => b.TextContent));
        Assert.Contains("Jovial", card.Find("dl").TextContent);
        Assert.Empty(card.FindAll("table"));

        Open(card, "Statistiques");

        Assert.Empty(card.FindAll("dl"));
        Assert.Equal(["Valeur", "IV", "EV"], card.FindAll("thead th").Skip(1).Select(th => th.TextContent));
        var rows = card.FindAll("tbody tr");
        Assert.Equal(["PV", "184", "31", "4"], rows[0].Children.Select(c => c.TextContent));
        Assert.Equal(["Vitesse ▲", "169", "31", "252"], rows[5].Children.Select(c => c.TextContent));
        Assert.Contains("stat-up", rows[5].ClassName);
        Assert.Equal("Augmentée par la nature", rows[5].GetAttribute("title"));
        Assert.Equal(["Atq. Spé. ▼", "90", "31", "0"], rows[3].Children.Select(c => c.TextContent));
        Assert.Contains("stat-down", rows[3].ClassName);
        Assert.Equal(["Total des EV", "508"], card.FindAll("tfoot tr > *").Select(c => c.TextContent));
    }

    [Fact]
    public void Card_General_TypesFactsAndMovesInTheirTypeColour()
    {
        var pk = Garchomp();
        (pk.Move1, pk.Move2, pk.HeldItem) = ((ushort)Move.Earthquake, (ushort)Move.DragonClaw, 287); // Mouchoir Choix
        var card = Card(pk);

        Assert.Equal([("type-dragon", "Dragon"), ("type-ground", "Sol")],
            card.FindAll(".pokemon-type").Select(t => (t.ClassList[1], t.TextContent)));
        var facts = card.FindAll(".pokemon-fact").Select(f => (f.QuerySelector("dt")!.TextContent, f.QuerySelector("dd")!.TextContent.Trim())).ToList();
        Assert.Equal(["Nature", "Talent", "Objet", "Dresseur", "Jeu d'origine"], facts.Select(f => f.Item1));
        // La nature, et dessous ce qu'elle monte et baisse
        Assert.StartsWith("Jovial", facts[0].Item2);
        Assert.Equal("▲ Vitesse", card.Find(".pokemon-fact-hint .stat-up-text").TextContent);
        Assert.Equal("▼ Atq. Spé.", card.Find(".pokemon-fact-hint .stat-down-text").TextContent);
        Assert.Equal("Mouchoir Choix", facts[2].Item2);
        Assert.Equal("images/objets/287.png", card.Find(".pokemon-fact-item img").GetAttribute("src"));
        Assert.Equal(["Dresseur", "Jeu d'origine"], card.FindAll(".pokemon-fact.wide dt").Select(d => d.TextContent));
        Assert.Equal([("type-ground", "Séisme Sol"), ("type-dragon", "Draco-Griffe Dragon")],
            card.FindAll(".pokemon-move").Select(m => (m.ClassList[1], string.Join(" ", m.Children.Select(c => c.TextContent)))));
    }

    [Fact]
    public void Card_General_NeutralNature_NoItem()
    {
        var pk = Garchomp();
        pk.StatAlignment = Nature.Hardy;
        var card = Card(pk);

        Assert.Contains("Neutre", card.FindAll(".pokemon-fact dd")[0].TextContent);
        Assert.Equal("—", card.FindAll(".pokemon-fact dd")[2].TextContent.Trim());
        Assert.Empty(card.FindAll(".pokemon-fact-item img"));
    }

    [Fact]
    public void Card_FirstGeneration_DvAndStatExperience_WithoutTotal()
    {
        var card = Card(new PK1 { Species = (ushort)Species.Pikachu, CurrentLevel = 50 });

        Open(card, "Statistiques");

        Assert.Equal(["Valeur", "DV", "Exp. Stat."], card.FindAll("thead th").Skip(1).Select(th => th.TextContent));
        Assert.Equal(5, card.FindAll("tbody tr").Count);
        Assert.Empty(card.FindAll("tfoot"));
    }

    [Fact]
    public void Card_Ribbons_ImagesWithTheirName_ThenMarks()
    {
        var pk = Garchomp();
        (pk.RibbonChampionPaldea, pk.RibbonCountMemoryBattle, pk.RibbonMarkLunchtime) = (true, 3, true);
        var card = Card(pk);
        Assert.Equal("Rubans (2)", card.FindAll(".nav-link")[2].TextContent);

        Open(card, "Rubans");

        var groups = card.FindAll(".pokemon-card-ribbons");
        Assert.Equal(["Maître de Paldea", "Souvenir Combat (3 / 8)"], groups[0].QuerySelectorAll("img").Select(i => i.GetAttribute("title")).Order());
        Assert.Equal("Marques (1)", card.Find("h6").TextContent);
        Assert.Equal("Insigne Appétit", groups[1].QuerySelector("img")!.GetAttribute("alt"));
        Assert.Contains("active", card.FindAll(".nav-link")[2].ClassName);
    }

    [Fact]
    public void Card_NoRibbon_SaysSo()
    {
        var card = Card(Garchomp());

        Open(card, "Rubans");

        Assert.Equal("Aucun ruban.", card.Find("p").TextContent);
        Assert.Empty(card.FindAll(".pokemon-card-ribbons img"));
        Assert.Empty(card.FindAll("h6"));
    }

    [Fact]
    public void Card_Egg_NoTabs_OnlyItsGeneralInformation()
    {
        var pk = Garchomp();
        var card = Card(pk);
        Open(card, "Statistiques");
        pk.IsEgg = true;

        // L'onglet choisi reste celui d'avant ; un œuf ne montre pourtant que « Générale », sans nature.
        card.Render(p => p.Add(c => c.Pokemon, Info.Describe(pk, true)));

        Assert.Empty(card.FindAll(".nav-link"));
        Assert.Empty(card.FindAll("table"));
        Assert.Contains("Dresseur", card.Find("dl").TextContent);
        Assert.DoesNotContain("Nature", card.Find("dl").TextContent);
    }

    [Fact]
    public void Card_KeepsTheChosenTab_ForTheNextPokemon()
    {
        var card = Card(Garchomp());
        Open(card, "Statistiques");

        card.Render(p => p.Add(c => c.Pokemon, Info.Describe(new PK9 { Species = (ushort)Species.Pikachu, CurrentLevel = 5 }, true)));

        Assert.Equal(6, card.FindAll("tbody tr").Count);
    }
}

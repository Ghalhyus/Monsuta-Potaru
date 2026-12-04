using System.Globalization;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Carte de Kanto des complétions de Rouge, Bleu et Jaune : lieux, couleurs, étapes d'un lieu, adresses.</summary>
public sealed class CompletionMapTests
{
    private static CompletionStep Step(string zone, string? detail = null, CompletionState state = CompletionState.Missing,
        CompletionSection section = CompletionSection.Trainers) => new(section, zone, detail, $"{zone} {detail}", state);

    [Theory]
    [InlineData(nameof(Gen1CompletionData.RedBlue))]
    [InlineData(nameof(Gen1CompletionData.Yellow))]
    public void Kanto_HasEveryPlaceOfTheTables_OnlyRoute7AndDiglettsCaveWithoutObjectives(string table)
    {
        var rows = table == nameof(Gen1CompletionData.RedBlue) ? Gen1CompletionData.RedBlue : Gen1CompletionData.Yellow;
        var onMap = CompletionMaps.Kanto.Zones.Select(z => z.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap));
        Assert.Equal(["Cave Taupiqueur", "Route 7"], onMap.Except(rows.Select(r => r.Zone)).Order());
    }

    [Fact]
    public void Kanto_ForRedBlueAndYellowOnly()
    {
        Assert.Same(CompletionMaps.Kanto, CompletionMaps.For(LivingDexGame.Red));
        Assert.Same(CompletionMaps.Kanto, CompletionMaps.For(LivingDexGame.Blue));
        Assert.Same(CompletionMaps.Kanto, CompletionMaps.For(LivingDexGame.Yellow));
        Assert.Null(CompletionMaps.For(LivingDexGame.Gold));
        Assert.Null(CompletionMaps.For(LivingDexGame.AllTheMons));
    }

    [Fact]
    public void Kanto_ShapesInsideTheMap_RoutePathsWithADecimalPoint()
    {
        var map = CompletionMaps.Kanto;
        foreach (var zone in map.Zones)
        {
            Assert.True(zone.Shape == CompletionMapShape.Route ? zone.Points.Length >= 4 && zone.Points.Length % 2 == 0 : zone.Points.Length == 2, zone.Zone);
            Assert.All(zone.Points.Chunk(2), p => Assert.True(p[0] >= 0 && p[0] <= map.Width && p[1] >= 0 && p[1] <= map.Height, zone.Zone));
        }
        // Le SVG veut un point décimal, même dans un navigateur réglé en français
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("M 3 3.5 L 6.5 3.5 L 6.5 2.9", map.Zones.Single(z => z.Zone == "Route 3").Path);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(0, 0, CompletionMapStatus.Empty)]
    [InlineData(0, 3, CompletionMapStatus.Low)]
    [InlineData(1, 3, CompletionMapStatus.Low)]
    [InlineData(4, 9, CompletionMapStatus.Low)]
    [InlineData(1, 2, CompletionMapStatus.Half)] // 50 % pile : jaune
    [InlineData(2, 3, CompletionMapStatus.Half)]
    [InlineData(8, 9, CompletionMapStatus.Half)]
    [InlineData(3, 3, CompletionMapStatus.Done)]
    public void Status_GreenYellowRedOrGrey(int done, int total, CompletionMapStatus expected) =>
        Assert.Equal(expected, new CompletionMapArea(CompletionMaps.Kanto.Zones[0], done, total).Status);

    [Fact]
    public void Areas_EverySectionButThePokedex_AMissedStepIsNotDone()
    {
        List<CompletionStep> steps =
        [
            Step("Argenta", "Arène", CompletionState.Done, CompletionSection.Story),
            Step("Argenta", "Arène", CompletionState.Done),
            Step("Argenta", null, CompletionState.Missed, CompletionSection.Items),
            Step("Route 22", "premier combat", CompletionState.Missed),
            Step("Route 22", "second combat", CompletionState.Done),
            new(CompletionSection.Pokedex, "Argenta", null, "#001 Bulbizarre", CompletionState.Missing, 1),
        ];
        var areas = CompletionMaps.Areas(CompletionMaps.Kanto, steps).ToDictionary(a => a.Zone.Zone);

        Assert.Equal((2, 3, CompletionMapStatus.Half), (areas["Argenta"].Done, areas["Argenta"].Total, areas["Argenta"].Status));
        Assert.Equal((1, 2, CompletionMapStatus.Half), (areas["Route 22"].Done, areas["Route 22"].Total, areas["Route 22"].Status));
        Assert.Equal(CompletionMapStatus.Empty, areas["Bourg Palette"].Status);
        Assert.Equal(CompletionMaps.Kanto.Zones.Count, areas.Count);
    }

    [Fact]
    public void ZoneSteps_NoPokedex_BySubPlace_InVisitOrder()
    {
        List<CompletionStep> steps =
        [
            Step("Sylphe SARL", "6e étage"), // le rival, premier des dresseurs de la table
            Step("Sylphe SARL", "1er étage"),
            Step("Sylphe SARL", "10e étage"),
            Step("Sylphe SARL", "2e étage"),
            Step("Sylphe SARL", null, CompletionState.Done, CompletionSection.Story),
            Step("Safrania", "Arène"),
            new(CompletionSection.Pokedex, "Sylphe SARL", null, "#131 Lokhlass", CompletionState.Missing, 131),
        ];
        var zone = CompletionMaps.ZoneSteps(steps, "Sylphe SARL");
        Assert.Equal(["Sylphe SARL", "1er étage", "2e étage", "6e étage", "10e étage"], zone.Select(s => s.Zone));
        Assert.All(zone, s => Assert.Null(s.Detail));
        Assert.DoesNotContain(zone, s => s.Section == CompletionSection.Pokedex);

        // Le lieu, les autres sous-lieux dans l'ordre des tables, le rez-de-chaussée, les étages, les sous-sols en descendant
        List<CompletionStep> manor = [Step("Manoir Pokémon", "sous-sol"), Step("Manoir Pokémon", "maison"),
            Step("Manoir Pokémon", "2e étage"), Step("Manoir Pokémon", "rez-de-chaussée"), Step("Manoir Pokémon", "sous-sol 3"),
            Step("Manoir Pokémon", "Arène")];
        Assert.Equal(["Maison", "Arène", "Rez-de-chaussée", "2e étage", "Sous-sol", "Sous-sol 3"],
            CompletionMaps.ZoneSteps(manor, "Manoir Pokémon").Select(s => s.Zone));
    }

    [Theory]
    [InlineData("sous-sol 2, caché", "Sous-sol 2", "caché")]
    [InlineData("Casino, cachés", "Casino", "cachés")]
    [InlineData("poste de garde, cadeau", "Poste de garde", "cadeau")]
    [InlineData("Labo Pokémon, échange", "Labo Pokémon", "échange")]
    [InlineData("sous-sol 2, au choix", "Sous-sol 2", "au choix")]
    [InlineData("cadeau", "Mont Sélénite", "cadeau")]
    [InlineData("premier combat", "Mont Sélénite", "premier combat")]
    [InlineData("toit du Centre commercial", "Toit du Centre commercial", null)]
    public void ZoneSteps_TheKindOfAStepStaysItsDetail(string detail, string subPlace, string? kind)
    {
        var step = Assert.Single(CompletionMaps.ZoneSteps([Step("Mont Sélénite", detail)], "Mont Sélénite"));
        Assert.Equal((subPlace, kind), (step.Zone, step.Detail));
    }

    [Fact]
    public void ZoneSteps_OfTheRealTables_FloorsInOrder()
    {
        var steps = Gen1CompletionData.RedBlue.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing));
        var floors = CompletionMaps.ZoneSteps(steps, "Sylphe SARL").Where(s => s.Section == CompletionSection.Trainers)
            .Select(s => s.Zone).Distinct();
        Assert.Equal(Enumerable.Range(1, 10).Select(n => n == 1 ? "1er étage" : $"{n}e étage"), floors);
        var hideout = CompletionMaps.ZoneSteps(steps, "Repaire Rocket").Select(s => s.Zone).Distinct();
        Assert.Equal(["Repaire Rocket", "Sous-sol 1", "Sous-sol 2", "Sous-sol 3", "Sous-sol 4"], hideout);
    }

    [Theory]
    [InlineData("S.S. Anne", "s-s-anne")]
    [InlineData("Cramois'Île", "cramois-ile")]
    [InlineData("Îles Écume", "iles-ecume")]
    [InlineData("Route 22", "route-22")]
    [InlineData("Carmin sur Mer", "carmin-sur-mer")]
    public void Slug_ReadableAddress_BackToItsPlace(string zone, string slug)
    {
        Assert.Equal(slug, CompletionMaps.Slug(zone));
        Assert.Equal(zone, CompletionMaps.FromSlug(CompletionMaps.Kanto, slug.ToUpperInvariant())!.Zone);
    }

    [Fact]
    public void Slug_EveryPlaceHasItsOwn_UnknownIsIgnored()
    {
        var slugs = CompletionMaps.Kanto.Zones.Select(z => CompletionMaps.Slug(z.Zone)).ToList();
        Assert.Equal(slugs.Count, slugs.Distinct().Count());
        Assert.Null(CompletionMaps.FromSlug(CompletionMaps.Kanto, "atlantide"));
        Assert.Null(CompletionMaps.FromSlug(CompletionMaps.Kanto, null));
    }
}

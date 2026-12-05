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
    public void Kanto_HasEveryPlaceOfTheTables_OnTheMapOrInsideAPlaceOfIt(string table)
    {
        var rows = table == nameof(Gen1CompletionData.RedBlue) ? Gen1CompletionData.RedBlue : Gen1CompletionData.Yellow;
        var map = CompletionMaps.Kanto;
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap)); // un donjon ou un bâtiment d'une ville n'est jamais sur la carte
        // Ceux des villes dans leur ville ; ceux des routes en pastilles
        Assert.All(map.Inside, i => Assert.Equal(CompletionMapShape.Town, map.Zones.Single(z => z.Zone == i.Parent).Shape));
        Assert.Equal(["Route Victoire", "Forêt de Jade", "Mont Sélénite", "Souterrain", "Grotte", "Centrale", "Îles Écume"],
            map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).Select(z => z.Zone));
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Sans objectif : la Route 7 seulement
        Assert.Equal(["Route 7"], onMap.Except(rows.Select(r => map.Parent(r.Zone))));
        Assert.Equal("Safrania", map.Parent("Sylphe SARL"));
        Assert.Equal("Argenta", map.Parent("Argenta"));
        Assert.Equal("Mont Sélénite", map.Parent("Mont Sélénite"));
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
            var size = zone.Shape switch { CompletionMapShape.Route => 4, CompletionMapShape.Spot => 2, _ => 3 };
            Assert.True(zone.Points.Length % size == 0 && zone.Points.Length > 0, zone.Zone);
            // Dans la partie montrée (deux cases de moins à gauche, en haut et à droite), son nom aussi
            Assert.True(zone.Points[0] >= map.Left && zone.Points[0] <= map.Left + map.Width
                && zone.Points[1] >= map.Top && zone.Points[1] <= map.Top + map.Height, zone.Zone);
            Assert.True(zone.LabelX >= map.Left && zone.LabelX <= map.Left + map.Width
                && zone.LabelY >= map.Top && zone.LabelY <= map.Top + map.Height, zone.Zone);
        }
        Assert.Equal((2, 2, 20, 16), (map.Left, map.Top, map.Width, map.Height));
        // Le numéro d'une route au centre de sa plus longue bande (Route 3 : la bande de Argenta au coude)
        var route3 = map.Zones.Single(z => z.Zone == "Route 3");
        Assert.Equal((7.905, 6.5), (Math.Round(route3.LabelX, 3), Math.Round(route3.LabelY, 3)));
        Assert.Equal("middle", route3.Anchor);
        // Les villes : chacune sa case
        var places = map.Zones.Where(z => z.Shape == CompletionMapShape.Town)
            .Select(z => (z.Zone, Cell: ((int)Math.Floor(z.Points[0]), (int)Math.Floor(z.Points[1])))).ToList();
        Assert.Equal(places.Count, places.Select(p => p.Cell).Distinct().Count());
        // Le SVG veut un point décimal, même dans un navigateur réglé en français
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Equal("M 5.19 11 h 0.62 v 2 h -0.62 Z", map.Zones.Single(z => z.Zone == "Route 1").Path);
            Assert.Equal(3, map.Zones.Single(z => z.Zone == "Route 3").Path.Split('M').Length - 1); // une bande par direction
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Kanto_RoutesNeverOverlap_NotEvenTheirDarkEdges()
    {
        // Chaque bande avec son bord sombre (0,08 de chaque côté) : deux routes ne se couvrent jamais
        const double Edge = 0.08, Tolerance = 1e-9;
        var map = CompletionMaps.Kanto;
        var bands = map.Zones.Where(z => z.Shape == CompletionMapShape.Route)
            .SelectMany(z => z.Points.Chunk(4).Select(r => (z.Zone, X: r[0] - Edge, Y: r[1] - Edge, Right: r[0] + r[2] + Edge, Bottom: r[1] + r[3] + Edge)))
            .ToList();
        Assert.All(bands, b => Assert.True(b.Right > b.X && b.Bottom > b.Y, b.Zone));
        foreach (var a in bands)
            foreach (var b in bands.Where(b => string.CompareOrdinal(b.Zone, a.Zone) > 0))
            {
                var overlap = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X) > Tolerance
                    && Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y) > Tolerance;
                Assert.False(overlap, $"{a.Zone} empiète sur {b.Zone}");
            }
    }

    /// <summary>Rectangle d'une forme ou d'un nom de la carte.</summary>
    private sealed record Box(string Zone, double X, double Y, double Right, double Bottom)
    {
        public bool Overlaps(Box other) => Math.Min(Right, other.Right) - Math.Max(X, other.X) > 1e-9
            && Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y) > 1e-9;
    }

    /// <summary>Bandes des routes et carrés des villes, avec leur bord sombre (0,08 de chaque côté).</summary>
    private static List<Box> RoutesAndTowns(CompletionMap map)
    {
        const double Edge = 0.08;
        return [.. map.Zones.SelectMany(z => z.Shape switch
        {
            CompletionMapShape.Route => z.Points.Chunk(4).Select(r => new Box(z.Zone, r[0] - Edge, r[1] - Edge, r[0] + r[2] + Edge, r[1] + r[3] + Edge)),
            CompletionMapShape.Town => [Square(z, Edge)],
            _ => [],
        })];
    }

    /// <summary>
    /// Rectangle d'un nom : environ 0,22 case par lettre pour une ville (gras de 0,4 case, mesuré dans le navigateur),
    /// 0,18 pour une pastille (0,32 case).
    /// </summary>
    private static Box Label(CompletionMapZone zone)
    {
        var (letter, half) = zone.Shape == CompletionMapShape.Town ? (0.22, 0.2) : (0.18, 0.16);
        var width = zone.Label.Length * letter;
        var left = zone.Anchor switch { "start" => zone.LabelX, "end" => zone.LabelX - width, _ => zone.LabelX - width / 2 };
        return new(zone.Zone, left, zone.LabelY - half, left + width, zone.LabelY + half);
    }

    private static Box Square(CompletionMapZone town, double edge)
    {
        var (x, y, size) = (town.Points[0] + (1 - town.Points[2]) / 2, town.Points[1] + (1 - town.Points[2]) / 2, town.Points[2]);
        return new(town.Zone, x - edge, y - edge, x + size + edge, y + size + edge);
    }

    [Fact]
    public void Kanto_SpotsInTheMiddleOfTheirRoute_ButThePowerPlant_TouchingNothingElse()
    {
        var map = CompletionMaps.Kanto;
        var outer = CompletionMapZone.SpotRadius + 0.08;
        Dictionary<string, string?> routes = new()
        {
            ["Route Victoire"] = "Route 23", ["Forêt de Jade"] = "Route 2", ["Mont Sélénite"] = "Route 3",
            ["Souterrain"] = "Route 5", ["Grotte"] = "Route 10", ["Îles Écume"] = "Route 20",
            ["Centrale"] = null, // à côté de la Route 10 (choix de l'utilisateur)
        };
        var spots = map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).ToList();
        Assert.Equal(routes.Keys.Order(), spots.Select(z => z.Zone).Order());
        foreach (var spot in spots)
        {
            var (cx, cy) = (spot.Points[0], spot.Points[1]);
            var own = routes[spot.Zone];
            if (own is not null)
            {
                // Au milieu de la largeur d'une bande de sa route, entière dans sa longueur ; le numéro de la route visible
                var route = map.Zones.Single(z => z.Zone == own);
                Assert.Contains(route.Points.Chunk(4), b => b[2] > b[3]
                    ? Math.Abs(cy - (b[1] + b[3] / 2)) < 1e-9 && cx - outer >= b[0] && cx + outer <= b[0] + b[2]
                    : Math.Abs(cx - (b[0] + b[2] / 2)) < 1e-9 && cy - outer >= b[1] && cy + outer <= b[1] + b[3]);
                Assert.True(Math.Abs(route.LabelX - cx) + Math.Abs(route.LabelY - cy) >= outer + 0.3, $"{spot.Zone} couvre le numéro de {own}");
            }
            foreach (var box in RoutesAndTowns(map).Where(b => b.Zone != own))
            {
                // Distance du centre de la pastille au rectangle
                var dx = Math.Max(Math.Max(box.X - cx, 0), cx - box.Right);
                var dy = Math.Max(Math.Max(box.Y - cy, 0), cy - box.Bottom);
                Assert.True(Math.Sqrt(dx * dx + dy * dy) >= outer, $"{spot.Zone} touche {box.Zone}");
            }
            foreach (var other in spots.Where(o => o != spot))
                Assert.True(Math.Sqrt(Math.Pow(other.Points[0] - cx, 2) + Math.Pow(other.Points[1] - cy, 2)) >= 2 * outer, $"{spot.Zone} touche {other.Zone}");
            Assert.True(cx - outer >= map.Left && cy - outer >= map.Top && cx + outer <= map.Left + map.Width, spot.Zone);
            // Son nom (au survol) : dans la carte, sur aucune ville ni aucun nom de ville
            var label = Label(spot);
            Assert.True(label.X >= map.Left && label.Right <= map.Left + map.Width && label.Y >= map.Top, $"{spot.Zone} : nom coupé");
            Assert.All(map.Zones.Where(z => z.Shape == CompletionMapShape.Town), t =>
                Assert.False(label.Overlaps(Square(t, 0.08)) || label.Overlaps(Label(t)), $"Le nom de {spot.Zone} couvre {t.Zone}"));
        }
    }

    [Fact]
    public void Kanto_TownNamesNextToTheirSquare_OnNoRouteTownOrSpot()
    {
        var map = CompletionMaps.Kanto;
        var others = RoutesAndTowns(map).Concat(map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).Select(z =>
            new Box(z.Zone, z.Points[0] - 0.36, z.Points[1] - 0.36, z.Points[0] + 0.36, z.Points[1] + 0.36))).ToList();
        var labels = new List<Box>();
        foreach (var town in map.Zones.Where(z => z.Shape == CompletionMapShape.Town))
        {
            var square = Square(town, 0);
            // Collé au carré : à 0,12 de son bord, au plus (la moitié de la hauteur du nom en plus, au-dessus ou en dessous)
            var dx = Math.Max(Math.Max(square.X - town.LabelX, 0), town.LabelX - square.Right);
            var dy = Math.Max(Math.Max(square.Y - town.LabelY, 0), town.LabelY - square.Bottom);
            Assert.True(dx <= 0.12 + 1e-9 && dy <= 0.12 + 0.2 + 1e-9, $"{town.Zone} : nom loin de son carré");
            var label = Label(town);
            Assert.True(label.X >= map.Left && label.Right <= map.Left + map.Width && label.Y >= map.Top, $"{town.Zone} : nom coupé");
            Assert.All(others.Where(o => o.Zone != town.Zone), o => Assert.False(label.Overlaps(o), $"Le nom de {town.Zone} couvre {o.Zone}"));
            Assert.All(labels, o => Assert.False(label.Overlaps(o), $"Le nom de {town.Zone} couvre celui de {o.Zone}"));
            labels.Add(label);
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
    public void Areas_EverySectionButThePokedex_PlacesInsideCount_AMissedStepIsNotDone()
    {
        List<CompletionStep> steps =
        [
            Step("Argenta", "Arène", CompletionState.Done, CompletionSection.Story),
            Step("Argenta", "Arène", CompletionState.Done),
            Step("Argenta", null, CompletionState.Missed, CompletionSection.Items),
            Step("Route 22", "premier combat", CompletionState.Missed),
            Step("Route 22", "second combat", CompletionState.Done),
            Step("Safrania", "Arène", CompletionState.Done),
            Step("Sylphe SARL", "1er étage"), // dans Safrania
            Step("Sylphe SARL", "2e étage"),
            Step("Mont Sélénite", "1er sous-sol", CompletionState.Done), // sa pastille, pas la Route 3
            Step("Route 3", null),
            new(CompletionSection.Pokedex, "Argenta", null, "#001 Bulbizarre", CompletionState.Missing, 1),
        ];
        var areas = CompletionMaps.Areas(CompletionMaps.Kanto, steps).ToDictionary(a => a.Zone.Zone);

        Assert.Equal((2, 3, CompletionMapStatus.Half), (areas["Argenta"].Done, areas["Argenta"].Total, areas["Argenta"].Status));
        Assert.Equal((1, 2, CompletionMapStatus.Half), (areas["Route 22"].Done, areas["Route 22"].Total, areas["Route 22"].Status));
        Assert.Equal((1, 3, CompletionMapStatus.Low), (areas["Safrania"].Done, areas["Safrania"].Total, areas["Safrania"].Status));
        Assert.DoesNotContain("Sylphe SARL", areas.Keys);
        Assert.Equal((1, 1, CompletionMapStatus.Done), (areas["Mont Sélénite"].Done, areas["Mont Sélénite"].Total, areas["Mont Sélénite"].Status));
        Assert.Equal((0, 1, CompletionMapStatus.Low), (areas["Route 3"].Done, areas["Route 3"].Total, areas["Route 3"].Status));
        Assert.Equal(CompletionMapStatus.Empty, areas["Bourg Palette"].Status);
        Assert.Equal(CompletionMaps.Kanto.Zones.Count, areas.Count);
    }

    [Fact]
    public void ZoneSteps_NoPokedex_TheTownBySubPlace_ThenItsBuildingsAsCategories()
    {
        List<CompletionStep> steps =
        [
            Step("Sylphe SARL", "6e étage"), // le rival, premier des dresseurs de la table
            Step("Sylphe SARL", "1er étage"),
            Step("Safrania", "Arène"),
            Step("Sylphe SARL", "10e étage, caché"),
            Step("Sylphe SARL", "2e étage"),
            Step("Sylphe SARL", null, CompletionState.Done, CompletionSection.Story),
            Step("Safrania", "Dojo"),
            Step("Safrania", null, CompletionState.Done, CompletionSection.Story),
            Step("Argenta", "Arène"),
            new(CompletionSection.Pokedex, "Sylphe SARL", null, "#131 Lokhlass", CompletionState.Missing, 131),
        ];
        var zone = CompletionMaps.ZoneSteps(CompletionMaps.Kanto, steps, "Safrania");
        // La ville par sous-lieu (la précision devient la catégorie), puis la Sylphe SARL : une catégorie, étages dans l'ordre,
        // précision entière
        Assert.Equal([("Safrania", null), ("Arène", null), ("Dojo", null), ("Sylphe SARL", null), ("Sylphe SARL", "1er étage"),
            ("Sylphe SARL", "2e étage"), ("Sylphe SARL", "6e étage"), ("Sylphe SARL", "10e étage, caché")],
            zone.Select(s => (s.Zone, s.Detail)));
        Assert.DoesNotContain(zone, s => s.Section == CompletionSection.Pokedex);

        // Dans un bâtiment : ses autres sous-lieux dans l'ordre des tables, le rez-de-chaussée, les étages, les sous-sols
        List<CompletionStep> manor = [Step("Manoir Pokémon", "sous-sol"), Step("Manoir Pokémon", "maison"),
            Step("Manoir Pokémon", "2e étage"), Step("Manoir Pokémon", "rez-de-chaussée"), Step("Manoir Pokémon", "sous-sol 3"),
            Step("Manoir Pokémon", "Arène")];
        Assert.Equal(["maison", "Arène", "rez-de-chaussée", "2e étage", "sous-sol", "sous-sol 3"],
            CompletionMaps.ZoneSteps(CompletionMaps.Kanto, manor, "Cramois'Île").Select(s => s.Detail));
    }

    [Theory]
    [InlineData("sous-sol 2, caché", "Sous-sol 2", "caché")]
    [InlineData("Casino, cachés", "Casino", "cachés")]
    [InlineData("poste de garde, cadeau", "Poste de garde", "cadeau")]
    [InlineData("Labo Pokémon, échange", "Labo Pokémon", "échange")]
    [InlineData("sous-sol 2, au choix", "Sous-sol 2", "au choix")]
    [InlineData("cadeau", "Argenta", "cadeau")]
    [InlineData("premier combat", "Argenta", "premier combat")]
    [InlineData("toit du Centre commercial", "Toit du Centre commercial", null)]
    public void ZoneSteps_TheKindOfAStepStaysItsDetail(string detail, string subPlace, string? kind)
    {
        var step = Assert.Single(CompletionMaps.ZoneSteps(CompletionMaps.Kanto, [Step("Argenta", detail)], "Argenta"));
        Assert.Equal((subPlace, kind), (step.Zone, step.Detail));
    }

    [Fact]
    public void ZoneSteps_OfTheRealTables_BuildingsAfterTheTown_FloorsInOrder()
    {
        var steps = Gen1CompletionData.RedBlue.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var saffron = CompletionMaps.ZoneSteps(CompletionMaps.Kanto, steps, "Safrania").Where(s => s.Section == CompletionSection.Trainers).ToList();
        Assert.Equal(["Dojo", "Arène", "Sylphe SARL"], saffron.Select(s => s.Zone).Distinct()); // la ville dans l'ordre des tables
        Assert.Equal(Enumerable.Range(1, 10).Select(n => n == 1 ? "1er étage" : $"{n}e étage"),
            saffron.Where(s => s.Zone == "Sylphe SARL").Select(s => s.Detail).Distinct());
        // Une route n'a pas les étapes de sa pastille ; la pastille, les siennes, par sous-lieu
        Assert.DoesNotContain(CompletionMaps.ZoneSteps(CompletionMaps.Kanto, steps, "Route 3"), s => s.Zone == "Mont Sélénite");
        Assert.NotEmpty(CompletionMaps.ZoneSteps(CompletionMaps.Kanto, steps, "Mont Sélénite"));
        var celadon = CompletionMaps.ZoneSteps(CompletionMaps.Kanto, steps, "Céladopole");
        Assert.Equal("Repaire Rocket", celadon[^1].Zone); // le repaire après la ville
        Assert.Equal([null, "sous-sol 1", "sous-sol 2", "sous-sol 3", "sous-sol 4"],
            celadon.Where(s => s.Zone == "Repaire Rocket").Select(s => CompletionMaps.SplitDetail(s.Detail).Place).Distinct());
    }

    [Theory]
    [InlineData("Plateau Indigo", "plateau-indigo")]
    [InlineData("Cramois'Île", "cramois-ile")]
    [InlineData("Céladopole", "celadopole")]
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

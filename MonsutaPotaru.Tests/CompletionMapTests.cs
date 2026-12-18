using System.Globalization;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Cartes des complétions : Kanto de Rouge, Bleu et Jaune ; Johto et Kanto d'Or, Argent et Cristal ; Hoenn de Rubis, Saphir
/// et Émeraude ; Kanto et les Îles Sevii de Rouge Feu et Vert Feuille ; Sinnoh ; Johto et Kanto de HeartGold et SoulSilver ;
/// Unys de Noire et Blanche, de Noire 2 et Blanche 2 ; Kalos de X et Y ; Hoenn de Rubis Oméga et Saphir Alpha ; les quatre îles
/// d'Alola de Soleil et Lune (routes en courbes) ; Galar, l'Isolarmure et Couronneige d'Épée et Bouclier (zones ouvertes en
/// surfaces) ; Hisui de Légendes Arceus ; Paldea, Septentria et le Terra-Dôme d'Écarlate et Violet.
/// Lieux, formes, couleurs, étapes d'un lieu, adresses.
/// </summary>
public sealed class CompletionMapTests
{
    /// <summary>Lieux de Kanto sans objectif dans les tables de la 2e génération.</summary>
    private static readonly string[] KantoWithoutGoal = ["Lavanville", "Route 7", "Route 16", "Route 22", "Route 23", "Route 24"];

    /// <summary>Les cartes, par leur nom dans les théories.</summary>
    private static readonly Dictionary<string, CompletionMap> Maps = new()
    {
        [nameof(CompletionMaps.Kanto)] = CompletionMaps.Kanto,
        [nameof(CompletionMaps.LetsGoKanto)] = CompletionMaps.LetsGoKanto,
        [nameof(CompletionMaps.Johto)] = CompletionMaps.Johto,
        [nameof(CompletionMaps.Gen2Kanto)] = CompletionMaps.Gen2Kanto,
        [nameof(CompletionMaps.Hoenn)] = CompletionMaps.Hoenn,
        [nameof(CompletionMaps.EmeraldHoenn)] = CompletionMaps.EmeraldHoenn,
        [nameof(CompletionMaps.FireRedKanto)] = CompletionMaps.FireRedKanto,
        [nameof(CompletionMaps.Sevii)] = CompletionMaps.Sevii,
        [nameof(CompletionMaps.Sinnoh)] = CompletionMaps.Sinnoh,
        [nameof(CompletionMaps.PlatinumSinnoh)] = CompletionMaps.PlatinumSinnoh,
        [nameof(CompletionMaps.BdspSinnoh)] = CompletionMaps.BdspSinnoh,
        [nameof(CompletionMaps.HgssJohto)] = CompletionMaps.HgssJohto,
        [nameof(CompletionMaps.HgssKanto)] = CompletionMaps.HgssKanto,
        [nameof(CompletionMaps.Unova)] = CompletionMaps.Unova,
        [nameof(CompletionMaps.WhiteUnova)] = CompletionMaps.WhiteUnova,
        [nameof(CompletionMaps.Unova2)] = CompletionMaps.Unova2,
        [nameof(CompletionMaps.WhiteUnova2)] = CompletionMaps.WhiteUnova2,
        [nameof(CompletionMaps.Kalos)] = CompletionMaps.Kalos,
        [nameof(CompletionMaps.OmegaRubyHoenn)] = CompletionMaps.OmegaRubyHoenn,
        [nameof(CompletionMaps.AlphaSapphireHoenn)] = CompletionMaps.AlphaSapphireHoenn,
        [nameof(CompletionMaps.MeleMele)] = CompletionMaps.MeleMele,
        [nameof(CompletionMaps.Akala)] = CompletionMaps.Akala,
        [nameof(CompletionMaps.UlaUla)] = CompletionMaps.UlaUla,
        [nameof(CompletionMaps.MoonUlaUla)] = CompletionMaps.MoonUlaUla,
        [nameof(CompletionMaps.Poni)] = CompletionMaps.Poni,
        [nameof(CompletionMaps.MoonPoni)] = CompletionMaps.MoonPoni,
        [nameof(CompletionMaps.UltraMeleMele)] = CompletionMaps.UltraMeleMele,
        [nameof(CompletionMaps.UltraAkala)] = CompletionMaps.UltraAkala,
        [nameof(CompletionMaps.UltraUlaUla)] = CompletionMaps.UltraUlaUla,
        [nameof(CompletionMaps.UltraMoonUlaUla)] = CompletionMaps.UltraMoonUlaUla,
        [nameof(CompletionMaps.UltraPoni)] = CompletionMaps.UltraPoni,
        [nameof(CompletionMaps.UltraSpace)] = CompletionMaps.UltraSpace,
        [nameof(CompletionMaps.Galar)] = CompletionMaps.Galar,
        [nameof(CompletionMaps.IsleOfArmor)] = CompletionMaps.IsleOfArmor,
        [nameof(CompletionMaps.CrownTundra)] = CompletionMaps.CrownTundra,
        [nameof(CompletionMaps.Hisui)] = CompletionMaps.Hisui,
        [nameof(CompletionMaps.Paldea)] = CompletionMaps.Paldea,
        [nameof(CompletionMaps.VioletPaldea)] = CompletionMaps.VioletPaldea,
        [nameof(CompletionMaps.Septentria)] = CompletionMaps.Septentria,
        [nameof(CompletionMaps.TerraDome)] = CompletionMaps.TerraDome,
    };

    /// <summary>Les cartes aux routes en courbes (Alola), par leur nom dans les théories.</summary>
    public static TheoryData<string> CurvedMapNames => [.. Maps.Where(m => m.Value.Zones.Any(z => z.Shape == CompletionMapShape.Road)).Select(m => m.Key)];

    public static TheoryData<string> MapNames => [.. Maps.Keys];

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

    [Theory]
    [InlineData(nameof(Gen7CompletionData.LetsGoPikachu))]
    [InlineData(nameof(Gen7CompletionData.LetsGoEevee))]
    public void LetsGoKanto_HasEveryPlaceOfTheTables_TheMapOfRedAndBlue_TheExpertsAtTheirPlace(string table)
    {
        var rows = table == nameof(Gen7CompletionData.LetsGoPikachu) ? Gen7CompletionData.LetsGoPikachu : Gen7CompletionData.LetsGoEevee;
        var map = Assert.Single(CompletionMaps.For(table == nameof(Gen7CompletionData.LetsGoPikachu) ? LivingDexGame.LetsGoPikachu : LivingDexGame.LetsGoEevee));
        Assert.Same(CompletionMaps.LetsGoKanto, map);
        Assert.Equal("Carte de Kanto", map.Title);
        // La carte de Rouge, Bleu et Jaune : sa côte, ses villes et ses routes aux mêmes places
        Assert.Same(CompletionMaps.Kanto.Land, map.Land);
        Assert.Equal(CompletionMaps.Kanto.Zones.Where(z => z.Shape == CompletionMapShape.Town), map.Zones.Where(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(CompletionMaps.Kanto.Zones.Single(z => z.Zone == "Route 20").Points, map.Zones.Single(z => z.Zone == "Chenal 20").Points);
        Assert.Equal("20", map.Zones.Single(z => z.Zone == "Chenal 20").Label);
        // Les noms de Let's Go, la Grotte Taupiqueur en plus, sans le Souterrain
        Assert.Equal(["Route Victoire", "Forêt de Jade", "Mont Sélénite", "Grotte Sombre", "Centrale abandonnée", "Îles Écume", "Grotte Taupiqueur"],
            map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).Select(z => z.Zone));
        Assert.Equal("Centrale abandonnée", map.Zones.Single(z => z.Zone == "Centrale abandonnée").Label);
        Assert.Equal("Carmin sur Mer", map.Parent("L'Océane"));
        Assert.DoesNotContain(map.Inside, i => i.Zone == "Parc Safari");
        // Chaque lieu des tables sur la carte ou dans un de ses lieux, sauf les Experts et l'après-Ligue (à leur lieu)
        var placed = map.Zones.Select(z => z.Zone).Concat(map.Inside.Select(i => i.Zone)).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count());
        Assert.Equal(["Après la Ligue", "Experts Pokémon"], rows.Select(r => r.Zone).Distinct().Except(placed).Order(StringComparer.Ordinal));
        var activities = rows.Where(r => r.Zone is "Experts Pokémon" or "Après la Ligue")
            .Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        Assert.Equal(158, activities.Count);
        Assert.All(activities, s => Assert.NotEqual(s, map.Located(s))); // chacune à son lieu
        // Pokémon GO (« Kanto ») à Parmanie, où est le Parc GO
        Assert.Equal("Parmanie", map.Parent("Kanto"));
        // Sans objectif : la Route 1 seulement
        var steps = rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        Assert.Equal(["Route 1"], CompletionMaps.Areas(map, steps).Where(a => a.Total == 0).Select(a => a.Zone.Zone));
        // Les deux Experts de la Grotte Taupiqueur, ceux du Souterrain sur la Route 5
        Assert.Equal(2, CompletionMaps.ZoneSteps(map, steps, "Grotte Taupiqueur").Count(s => s.Section == CompletionSection.Quests));
        Assert.Contains(CompletionMaps.ZoneSteps(map, steps, "Route 5"), s => s.Label == "Battre l'Expert Nidorina" && s.Zone == "Souterrain");
        // Rouge, Bleu et Jaune gardent leur carte
        Assert.Contains(CompletionMaps.Kanto.Zones, z => z.Zone == "Souterrain");
    }

    [Theory]
    [InlineData(nameof(Gen2CompletionData.GoldSilver))]
    [InlineData(nameof(Gen2CompletionData.Crystal))]
    public void JohtoAndKanto_HaveEveryPlaceOfTheTables_EachOnOneMapOnly(string table)
    {
        var rows = table == nameof(Gen2CompletionData.Crystal) ? Gen2CompletionData.Crystal : Gen2CompletionData.GoldSilver;
        var (johto, kanto) = (CompletionMaps.Johto, CompletionMaps.Gen2Kanto);
        var onMap = johto.Zones.Concat(kanto.Zones).Select(z => z.Zone).ToList();
        var inside = johto.Inside.Concat(kanto.Inside).Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count()); // un lieu sur une seule carte
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(johto.Inside, i => Assert.Equal(CompletionMapShape.Town, johto.Zones.Single(z => z.Zone == i.Parent).Shape));
        Assert.Empty(kanto.Inside); // en 2e génération, rien n'est dans une ville de Kanto
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Sans objectif : Lavanville, les Routes 7, 16, 22, 23 et 24 (et la Route 6 en Or et Argent : ses dresseurs n'y sont
        // qu'en Cristal)
        string[] empty = table == nameof(Gen2CompletionData.Crystal) ? [] : ["Route 6"];
        Assert.Equal(KantoWithoutGoal.Concat(empty).Order(StringComparer.Ordinal),
            onMap.Except(rows.Select(r => johto.Parent(r.Zone))).Order(StringComparer.Ordinal));
        Assert.Equal("Rosalia", johto.Parent("Tour Ferraille"));
        Assert.Equal("Oliville", johto.Parent("L'Aquaria"));
        // Les routes de Johto (26, 27, 29 à 46) sur Johto, celles de Kanto sur Kanto ; le Plateau Indigo à Kanto
        Assert.All(johto.Zones.Where(z => z.Shape == CompletionMapShape.Route), z => Assert.True(
            int.Parse(z.Label, CultureInfo.InvariantCulture) is 26 or 27 or (>= 29 and <= 46), z.Zone));
        Assert.All(kanto.Zones.Where(z => z.Shape == CompletionMapShape.Route), z => Assert.True(
            int.Parse(z.Label, CultureInfo.InvariantCulture) is <= 25 or 28, z.Zone));
        Assert.Contains(kanto.Zones, z => z.Zone == "Plateau Indigo");
    }

    [Theory]
    [InlineData(nameof(Gen3CompletionData.RubySapphire))]
    [InlineData(nameof(Gen3CompletionData.Emerald))]
    public void Hoenn_HasEveryPlaceOfTheTables_OnTheMapOrInsideAPlaceOfIt(string table)
    {
        var emerald = table == nameof(Gen3CompletionData.Emerald);
        var (rows, map) = emerald ? (Gen3CompletionData.Emerald, CompletionMaps.EmeraldHoenn) : (Gen3CompletionData.RubySapphire, CompletionMaps.Hoenn);
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // 16 villes, 34 routes et chenaux (101 à 134)
        Assert.Equal(16, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(Enumerable.Range(101, 34), map.Zones.Where(z => z.Shape == CompletionMapShape.Route).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal("Chenal 105", map.Zones.Single(z => z.Label == "105").Zone); // les routes de mer
        Assert.Equal("Route 110", map.Zones.Single(z => z.Label == "110").Zone);
        // Sans objectif : le Chenal 122 seulement (le Mont Mémoria, dessus, a sa pastille)
        Assert.Equal(["Chenal 122"], onMap.Except(rows.Select(r => map.Parent(r.Zone))));
        // Les fonds marins dans leur chenal ; la Planque Magma à Nénucrique en Rubis et Saphir, au Sentier Sinuroc en Émeraude
        Assert.Equal("Chenal 126", map.Parent("Fond marin (Chenal 126)"));
        Assert.Equal(emerald ? "Sentier Sinuroc" : "Nénucrique", map.Parent("Planque Magma"));
        Assert.Equal(emerald, onMap.Contains("Zone de Combat"));
        Assert.Equal(emerald, onMap.Contains("Tour Mirage"));
        if (emerald)
            Assert.Equal("Zone de Combat", map.Parent("Grotte Atelier"));
        // Même dessin, même nom (?carte=hoenn) : la carte du PokéNav de Rubis Oméga (demande de l'utilisateur), sans sa marge vide
        Assert.Equal(("Hoenn", 0, 1, 34, 22), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Same(CompletionMaps.Hoenn.Land, map.Land);
    }

    [Fact]
    public void FireRedLeafGreen_HaveEveryPlaceOfTheTable_EachOnOneMapOnly()
    {
        var rows = Gen3CompletionData.FireRedLeafGreen;
        var (kanto, sevii) = (CompletionMaps.FireRedKanto, CompletionMaps.Sevii);
        var onMap = kanto.Zones.Concat(sevii.Zones).Select(z => z.Zone).ToList();
        var inside = kanto.Inside.Concat(sevii.Inside).Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count()); // un lieu sur une seule carte
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(kanto.Inside.Concat(sevii.Inside), i => Assert.Equal(CompletionMapShape.Town,
            kanto.Zones.Concat(sevii.Zones).Single(z => z.Zone == i.Parent).Shape));
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Chaque lieu de la carte a des objectifs
        Assert.Empty(onMap.Except(rows.Select(r => kanto.Parent(sevii.Parent(r.Zone)))));
        // Kanto : 11 villes (la Ligue Pokémon à la place du Plateau Indigo), Routes 1 à 25 dont les Chenaux 19 à 21, la côte
        // de la carte d'Or, Argent et Cristal
        Assert.Equal(11, kanto.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Contains(kanto.Zones, z => z.Zone == "Ligue Pokémon");
        Assert.Equal(Enumerable.Range(1, 25), kanto.Zones.Where(z => z.Shape == CompletionMapShape.Route).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal("Chenal 20", kanto.Zones.Single(z => z.Label == "20").Zone);
        Assert.Equal("Carmin sur Mer", kanto.Parent("L'Océane"));
        Assert.Same(CompletionMaps.Gen2Kanto.Land, kanto.Land);
        Assert.Equal(("Kanto", 2, 2, 20, 16), (kanto.Name, kanto.Left, kanto.Top, kanto.Width, kanto.Height));
        // Îles Sevii : les sept îles, des chemins sans numéro (rien d'écrit dessus), la Grotte de Glace dans l'Île 4
        Assert.Equal(Enumerable.Range(1, 7).Select(n => $"Île {n}"), sevii.Zones.Where(z => z.Shape == CompletionMapShape.Town).Select(z => z.Zone));
        Assert.Equal(17, sevii.Zones.Count(z => z.Shape == CompletionMapShape.Route));
        Assert.All(sevii.Zones.Where(z => z.Shape == CompletionMapShape.Route), z => Assert.Equal("", z.Label));
        Assert.Equal("Île 4", sevii.Parent("Grotte de Glace"));
        Assert.Equal(("Îles Sevii", 0, 0, 25, 21), (sevii.Name, sevii.Left, sevii.Top, sevii.Width, sevii.Height));
    }

    [Theory]
    [InlineData(nameof(Gen4CompletionData.DiamondPearl))]
    [InlineData(nameof(Gen4CompletionData.Platinum))]
    public void Sinnoh_HasEveryPlaceOfTheTables_OnTheMapOrInsideAPlaceOfIt(string table)
    {
        var platinum = table == nameof(Gen4CompletionData.Platinum);
        var (rows, map) = platinum ? (Gen4CompletionData.Platinum, CompletionMaps.PlatinumSinnoh) : (Gen4CompletionData.DiamondPearl, CompletionMaps.Sinnoh);
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap)); // dans un lieu de la carte
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Chaque lieu de la carte a des objectifs ; aucun lieu de la carte n'est d'un autre jeu
        Assert.Empty(onMap.Except(rows.Select(r => map.Parent(r.Zone))));
        // 18 villes (la Ligue Pokémon et les trois Aires de la Zone de Combat comprises), Routes 201 à 230 dont 4 chenaux
        Assert.Equal(18, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(Enumerable.Range(201, 30), map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length > 0).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        // Le Mont Couronné : un chemin sans numéro (demande de l'utilisateur), pas une pastille
        Assert.Equal(("", CompletionMapShape.Route), map.Zones.Where(z => z.Zone == "Mont Couronné").Select(z => (z.Label, z.Shape)).Single());
        Assert.Equal(["Chenal 220", "Chenal 223", "Chenal 226", "Chenal 230"], map.Zones.Where(z => z.Zone.StartsWith("Chenal", StringComparison.Ordinal)).Select(z => z.Zone));
        // Les rives dans leur lac, les errants de Platine à Vestigion (choix de l'utilisateur), le Monde Distorsion dans le
        // Mont Couronné
        Assert.Equal("Lac Courage", map.Parent("Rive Lac Courage"));
        Assert.Equal("Lac Courage", map.Parent("Restaurant"));
        Assert.Equal("Mont Couronné", map.Parent("Colonnes Lances"));
        Assert.Equal(platinum ? "Vestigion" : "Sinnoh", map.Parent("Sinnoh"));
        Assert.Equal(platinum ? "Mont Couronné" : "Monde Distorsion", map.Parent("Monde Distorsion"));
        Assert.Equal(!platinum, onMap.Contains("Grotte Retour"));
        Assert.Equal(platinum, onMap.Contains("Paradis Fleuri"));
        // Même dessin, même nom (?carte=sinnoh)
        Assert.Equal(("Sinnoh", 0, 5, 30, 25), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Same(CompletionMaps.Sinnoh.Land, map.Land);
    }

    [Theory]
    [InlineData(nameof(Gen8CompletionData.BrilliantDiamond))]
    [InlineData(nameof(Gen8CompletionData.ShiningPearl))]
    public void BdspSinnoh_HasEveryPlaceOfTheTables_TheMapOfDiamondAndPearl_TheUndergroundOffTheMap(string table)
    {
        var pearl = table == nameof(Gen8CompletionData.ShiningPearl);
        var rows = pearl ? Gen8CompletionData.ShiningPearl : Gen8CompletionData.BrilliantDiamond;
        var map = Assert.Single(CompletionMaps.For(pearl ? LivingDexGame.ShiningPearl : LivingDexGame.BrilliantDiamond));
        Assert.Same(CompletionMaps.BdspSinnoh, map);
        Assert.Equal("Carte de Sinnoh", map.Title);
        // La carte de Diamant et Perle : sa côte, ses villes et ses routes aux mêmes places, sauf la Route 221, allongée
        Assert.Same(CompletionMaps.Sinnoh.Land, map.Land);
        Assert.Equal(("Sinnoh", 0, 5, 30, 25), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Equal(CompletionMaps.Sinnoh.Zones.Where(z => z.Shape == CompletionMapShape.Town), map.Zones.Where(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(CompletionMaps.Sinnoh.Zones.Single(z => z.Zone == "Route 210").Points, map.Zones.Single(z => z.Zone == "Route 210").Points);
        Assert.True(map.Zones.Single(z => z.Zone == "Route 221").Points.Sum() > CompletionMaps.Sinnoh.Zones.Single(z => z.Zone == "Route 221").Points.Sum());
        // Les noms du remake, la Tour Perdue et le Parc Rosa Rugosa en plus, sans le Café ni le Grand Lac
        Assert.Equal(["Lac Vérité", "Entrée de Charbourg", "Chemin Rocheux", "Forge Fuego", "Forêt de Vestigion", "Parc Éolien",
            "Grotte des Égarés", "Manoir Pokémon", "Lac Courage", "Lac Savoir", "Route Victoire", "Mont Abrupt", "Île de Fer",
            "Île Pleine Lune", "Grotte du Ruinophile", "Grotte du Retour", "Tour Perdue", "Parc Rosa Rugosa"],
            map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).Select(z => z.Zone));
        Assert.Equal("Grotte des Égarés", map.Zones.Single(z => z.Zone == "Grotte des Égarés").Label);
        Assert.Equal("Forêt de Vestigion", map.Parent("Vieux Château"));
        Assert.Equal("Lac Courage", map.Parent("Rive du Lac Courage"));
        Assert.Equal("Charbourg", map.Parent("Arène de Charbourg"));
        Assert.Equal("Charbourg", map.Parent("Musée Minier de Charbourg"));
        Assert.Equal("Aire de Combat", map.Parent("Tour de Combat"));
        Assert.Equal("Voilaroc", map.Parent("QG Team Galaxie"));
        // Chaque lieu des tables sur la carte ou dans un de ses lieux, sauf les activités (à leur lieu) et les Grands
        // Souterrains (hors carte, choix de l'utilisateur)
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap));
        Assert.Equal(["Concours", "Grands Souterrains", "Statues des Grands Souterrains", "Zarbi"],
            rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside).Order(StringComparer.Ordinal));
        // Aucun lieu de la carte ni d'un lieu sans objectif, sauf la Route 201 (grise, elle mène au Lac Vérité)
        var steps = rows.Select(r => map.Located(new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing))).ToList();
        Assert.Equal(["Route 201"], CompletionMaps.Areas(map, steps).Where(a => a.Total == 0).Select(a => a.Zone.Zone));
        Assert.Empty(inside.Except(steps.Select(s => s.Zone)));
        // Concours à Unionpolis, Zarbi aux Ruines de Bonville (dans Bonville)
        Assert.Equal(5, CompletionMaps.ZoneSteps(map, steps, "Unionpolis").Count(s => s.Label.Contains("rang Master", StringComparison.Ordinal)));
        Assert.Equal(28, CompletionMaps.ZoneSteps(map, steps, "Bonville").Count(s => s.Label.StartsWith("Zarbi", StringComparison.Ordinal)));
        Assert.Contains(CompletionMaps.ZoneSteps(map, steps, "Tour Perdue"), s => s.Section == CompletionSection.Items);
        Assert.Contains(CompletionMaps.ZoneSteps(map, steps, "Parc Rosa Rugosa"), s => s.Section == CompletionSection.Encounters);
        // Diamant et Perle gardent leurs noms
        Assert.Contains(CompletionMaps.Sinnoh.Zones, z => z.Zone == "Grotte Revêche");
        Assert.Contains(CompletionMaps.Sinnoh.Zones, z => z.Zone == "Café");
    }

    [Fact]
    public void Hisui_FiveRegionsAsSurfaces_RustiCiteATown_WispsAndUnownInTheirRegion()
    {
        var rows = Gen8CompletionData.LegendsArceus;
        var map = Assert.Single(CompletionMaps.For(LivingDexGame.LegendsArceus));
        Assert.Equal("Carte de Hisui", map.Title);
        // Les cinq régions en surfaces (choix de l'utilisateur), Rusti-Cité en carré, rien d'autre
        Assert.Equal(["Terres Immaculées", "Plaines Obsidiennes", "Contrefort Couronné", "Marais Carmin", "Côte Lazuli"],
            map.Zones.Where(z => z.Shape == CompletionMapShape.Area).Select(z => z.Zone));
        Assert.Equal(["Rusti-Cité"], map.Zones.Where(z => z.Shape == CompletionMapShape.Town).Select(z => z.Zone));
        Assert.Equal(6, map.Zones.Count);
        // Leur nom en grand (demande de l'utilisateur ; 0,55 case : 0,3 case par lettre en gras, mesuré dans le navigateur,
        // plus le contour blanc de 0,09 de chaque côté) : il tient dans sa région et sur la terre, de bout en bout, en haut
        // comme en bas
        Assert.True(map.Regions);
        Assert.DoesNotContain(Maps.Where(m => m.Key != nameof(CompletionMaps.Hisui)), m => m.Value.Regions); // les autres : petits noms
        foreach (var region in map.Zones.Where(z => z.IsSurface))
        {
            var half = region.Label.Length * 0.3 / 2 + 0.09;
            var corners = new[] { -half, 0, half }.SelectMany(dx => new[] { -0.3, 0.3 }.Select(dy => (region.LabelX + dx, region.LabelY + dy)));
            Assert.All(corners, p => Assert.True(InPolygon(region.Points, p) && OnLand(map, p), $"Le nom de {region.Zone} déborde en {p}"));
        }
        // Les trois lacs sont des trous dans la terre ; le nord-ouest au-dessus de Rusti-Cité n'est dans aucune région
        Assert.All(new[] { (14.09, 1.88), (28.04, 12.33), (11.62, 16.02) }, lake => Assert.False(OnLand(map, lake)));
        Assert.True(OnLand(map, (33.3, 6.36))); // l'île Crache-Feu
        Assert.True(OnLand(map, (13, 9)));
        Assert.All(map.Zones.Where(z => z.IsSurface), z => Assert.False(InPolygon(z.Points, (13, 9)), z.Zone));
        Assert.Contains(map.Zones, z => z.Zone == "Plaines Obsidiennes" && InPolygon(z.Points, (10.1, 15)));
        // Chaque lieu des tables sur la carte ou dans un de ses lieux, sauf les Flammes Étranges et les Zarbi (à leur lieu)
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap));
        Assert.Equal(["Flammes Étranges", "Zarbi"], rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside).Order(StringComparer.Ordinal));
        Assert.Equal("Contrefort Couronné", map.Parent("Temple de Sinnoh"));
        Assert.Equal("Terres Immaculées", map.Parent("Arène de l'Iceberg"));
        Assert.Equal("Rusti-Cité", map.Parent("Rangs du Groupe Galaxie"));
        // Toutes les étapes (sans le Pokédex) à un lieu de la carte, aucun lieu sans objectif
        var steps = rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        var areas = CompletionMaps.Areas(map, steps);
        Assert.DoesNotContain(areas, a => a.Total == 0);
        Assert.Equal(steps.Count(s => s.Section != CompletionSection.Pokedex), areas.Sum(a => a.Total));
        // Les Flammes Étranges et les Zarbi dans la région de leur précision (20 Flammes par région, 7 à Rusti-Cité)
        var wisps = CompletionMaps.ZoneSteps(map, steps, "Côte Lazuli").Where(s => s.Label.StartsWith("Flamme Étrange", StringComparison.Ordinal)).ToList();
        Assert.Equal(20, wisps.Count);
        Assert.Equal(7, CompletionMaps.ZoneSteps(map, steps, "Rusti-Cité").Count(s => s.Label.StartsWith("Flamme Étrange", StringComparison.Ordinal)));
        var unown = Assert.Single(CompletionMaps.ZoneSteps(map, steps, "Plaines Obsidiennes"), s => s.Label == "Zarbi E");
        Assert.Equal(("Bocage Agité", null), (unown.Zone, unown.Detail)); // rangé sous son sous-lieu dans la page
    }

    [Theory]
    [InlineData(nameof(Gen9CompletionData.Scarlet))]
    [InlineData(nameof(Gen9CompletionData.Violet))]
    public void ScarletViolet_PaldeaKitakamiAndTheTerarium_EveryPlaceOnOneMap_TheRematchesAtTheirPlace(string table)
    {
        var scarlet = table == nameof(Gen9CompletionData.Scarlet);
        var rows = scarlet ? Gen9CompletionData.Scarlet : Gen9CompletionData.Violet;
        var maps = CompletionMaps.For(scarlet ? LivingDexGame.Scarlet : LivingDexGame.Violet);
        Assert.Equal(["Carte de Paldea", "Carte de Septentria", "Carte du Terra-Dôme"], maps.Select(m => m.Title));
        // Leurs noms un peu plus grands (demande de l'utilisateur), pas ceux des autres cartes
        Assert.All(maps, m => Assert.True(m.LargerNames));
        Assert.Equal(4, Maps.Values.Count(m => m.LargerNames)); // Paldea (deux versions), Septentria, Terra-Dôme
        Assert.Equal(["paldea", "septentria", "terra-dome"], maps.Select(m => CompletionMaps.Slug(m.Name)));
        // « nº » des tables : un « o » dans l'adresse
        Assert.Equal("Zone Sud nº 1", CompletionMaps.FromSlug(maps[0], "zone-sud-no-1")!.Zone);
        // Un monde ouvert : des surfaces, des villes, des pastilles, aucune route
        Assert.DoesNotContain(maps.SelectMany(m => m.Zones), z => z.Shape is CompletionMapShape.Route or CompletionMapShape.Road);
        Assert.Equal(22, maps[0].Zones.Count(z => z.Shape == CompletionMapShape.Area)); // 20 zones, le Cratère et la Zone Zéro
        Assert.Equal(["Mer du Nord de Paldea", "Mer de l'Est de Paldea", "Mer du Sud de Paldea", "Mer de l'Ouest de Paldea"],
            maps[0].Zones.Where(z => z.Shape == CompletionMapShape.Water).Select(z => z.Zone));
        Assert.Equal(12, maps[0].Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(10, maps[1].Zones.Count(z => z.Shape == CompletionMapShape.Area)); // les Terres Vierges comprises
        Assert.Equal(["Zone Polaire", "Zone Côtière", "Zone Savane", "Zone Canyon"],
            maps[2].Zones.Where(z => z.Shape == CompletionMapShape.Area).Select(z => z.Zone));
        // Chaque lieu sur une seule carte ; hors carte (choix de l'utilisateur) : CT, raids, pieux, Mordudor, Billy et O'Nare,
        // diplômes ; les revanches vont au lieu de leur précision
        var placed = maps.SelectMany(m => m.Zones.Select(z => z.Zone).Concat(m.Inside.Select(i => i.Zone))).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count());
        Assert.All(maps, m => Assert.All(m.Inside, i => Assert.Contains(i.Parent, m.Zones.Select(z => z.Zone))));
        Assert.Equal(["Diplômes du Pokédex", "Machine à CT", "Mordudor", "Pieux des Fléaux", "Quête de Billy et O'Nare",
            "Raids Téracristal", "Revanches d'Arène", "Revanches de la Team Star"],
            rows.Select(r => r.Zone).Distinct().Except(placed).Order(StringComparer.Ordinal));
        Assert.Equal("Mesaledo", maps[0].Parent(scarlet ? "Académie Orange" : "Académie Raisin"));
        Assert.Equal("Zone Zéro", maps[0].Parent("Abîme Zéro"));
        Assert.Equal("Mont Nappé", maps[0].Parent("Glisse du Mont Nappé"));
        Assert.Equal("Parc Adorami", maps[1].Parent("Chasse aux Monstres"));
        Assert.Equal(["Terra-Dôme", "Club de la Ligue"], maps[2].Inside.Select(i => i.Zone));
        var steps = rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        var rematches = steps.Where(s => s.Zone.StartsWith("Revanches", StringComparison.Ordinal)).Select(maps[0].Located).ToList();
        Assert.Equal(14, rematches.Count);
        Assert.All(rematches, s => Assert.Contains(maps[0].Zones, z => z.Zone == s.Zone));
        Assert.Equal("Repaire du Groupe Segin", rematches.Single(s => s.Label == "Revanche contre Brome").Zone);
        Assert.Equal("Mesaledo", rematches.Single(s => s.Label == "Revanche contre Pania").Zone);
        Assert.Equal("Mont Nappé", rematches.Single(s => s.Label == "Revanche contre Grusha (visite d'inspection)").Zone);
        // Gris (aucun objectif) : rien
        Assert.DoesNotContain(maps.SelectMany(m => CompletionMaps.Areas(m, steps)), a => a.Total == 0);
        // Le Lac Asrol et le bassin de Mesaledo sont de l'eau dans la terre ; la neige et le fond du Cratère, de la terre
        Assert.All(new[] { (8.5, 13.5), (19.5, 34) }, lake => Assert.False(OnLand(maps[0], lake)));
        Assert.All(new[] { (22, 10), (19.5, 25.6) }, land => Assert.True(OnLand(maps[0], land)));
        // Le dôme est un disque : son milieu, pas ses coins
        Assert.True(OnLand(maps[2], (20, 20)));
        Assert.False(OnLand(maps[2], (2, 2)));
    }

    [Theory]
    [InlineData(nameof(Gen5CompletionData.Black))]
    [InlineData(nameof(Gen5CompletionData.White))]
    public void Unova_HasEveryPlaceOfTheTable_OnTheMapOrInsideAPlaceOfIt(string table)
    {
        var white = table == nameof(Gen5CompletionData.White);
        var (rows, map) = white ? (Gen5CompletionData.White, CompletionMaps.WhiteUnova) : (Gen5CompletionData.Black, CompletionMaps.Unova);
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap)); // dans un lieu de la carte
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Sans objectif : Arabelle, le Pont Sagiciel et le Pont Yoneuve (des chemins gris, pour relier les routes)
        Assert.Equal(["Arabelle", "Pont Sagiciel", "Pont Yoneuve"], onMap.Except(rows.Select(r => map.Parent(r.Zone))).Order(StringComparer.Ordinal));
        // 15 villes (la Ligue Pokémon et Rotombourg comprises), Routes 1 à 18 dont le Chenal 17 ; ponts et Forêt d'Empoigne :
        // des chemins sans numéro (choix de l'utilisateur)
        Assert.Equal(15, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(Enumerable.Range(1, 18), map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length > 0).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal("Chenal 17", map.Zones.Single(z => z.Label == "17").Zone);
        Assert.Equal(["Pont Sagiciel", "Forêt d'Empoigne", "Pont Yoneuve", "Pont Ferroviaire", "Pont du Hameau", "Pont de l'Inconnu"],
            map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length == 0).Select(z => z.Zone));
        // Ville Noire dans Noire, la Forêt Blanche dans Blanche, au même carré
        var town = map.Zones.Single(z => z.Zone == (white ? "Forêt Blanche" : "Ville Noire"));
        Assert.Equal([23.0, 11, 1], town.Points);
        Assert.DoesNotContain(white ? "Ville Noire" : "Forêt Blanche", onMap);
        // Les errants là où on les lâche, le Château Enfoui dans le désert, les bâtiments des villes dans leur ville
        Assert.Equal("Route 7", map.Parent("Unys"));
        Assert.Equal("Désert Délassant", map.Parent("Château Enfoui"));
        Assert.Equal("Méanville", map.Parent("Métro de Combat"));
        Assert.Equal("Ligue Pokémon", map.Parent("Château de N"));
        // Même dessin, même nom (?carte=unys), montré en entier
        Assert.Equal(("Unys", 0, 0, 32, 21), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Same(CompletionMaps.Unova.Land, map.Land);
    }

    [Theory]
    [InlineData(nameof(Gen5CompletionData.Black2))]
    [InlineData(nameof(Gen5CompletionData.White2))]
    public void Unova2_HasEveryPlaceOfTheTable_ButTheMedals(string table)
    {
        var white = table == nameof(Gen5CompletionData.White2);
        var (rows, map) = white ? (Gen5CompletionData.White2, CompletionMaps.WhiteUnova2) : (Gen5CompletionData.Black2, CompletionMaps.Unova2);
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap)); // dans un lieu de la carte
        // Les médailles ne sont sur aucune carte (choix de l'utilisateur) : comme le Pokédex, seulement dans toute la partie
        Assert.Equal(["Médailles"], rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        Assert.Equal("Médailles", map.Parent("Médailles"));
        // Sans objectif : le Pont Ferroviaire seulement
        Assert.Equal(["Pont Ferroviaire"], onMap.Except(rows.Select(r => map.Parent(r.Zone))));
        // 20 villes (Pavonnay, Amaillide, Ondes-sur-Mer, Arpentières, Papeloa en plus), Routes 1 à 23 sans la 10 (Chenaux 17
        // et 21) ; chemins sans numéro : les ponts, la Forêt d'Empoigne, la Route Bardane, le Mont Renenvers, l'Aquatube
        Assert.Equal(20, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal([.. Enumerable.Range(1, 9), .. Enumerable.Range(11, 13)], map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length > 0).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal("Chenal 21", map.Zones.Single(z => z.Label == "21").Zone);
        Assert.Equal(["Pont Sagiciel", "Forêt d'Empoigne", "Pont Yoneuve", "Pont Ferroviaire", "Pont du Hameau", "Pont de l'Inconnu",
            "Route Bardane", "Mont Renenvers", "Aquatube"], map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length == 0).Select(z => z.Zone));
        Assert.Equal([23.0, 11, 1], map.Zones.Single(z => z.Zone == (white ? "Forêt Blanche" : "Ville Noire")).Points);
        // Les lieux rangés dans un autre lieu
        Assert.Equal("Ondes-sur-Mer", map.Parent("Z.I. d'Ondes-sur-Mer"));
        Assert.Equal("Route Bardane", map.Parent("Ruines Enfouies"));
        Assert.Equal("Pont Sagiciel", map.Parent("Porte de Pont"));
        // Même nom que la carte de Noire et Blanche (?carte=unys), son propre dessin, montré en entier
        Assert.Equal(("Unys", 0, 0, 32, 21), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Same(CompletionMaps.Unova2.Land, map.Land);
        Assert.NotEqual(CompletionMaps.Unova.Land, map.Land);
    }

    [Fact]
    public void ZoneSteps_OfBlack2_TheHarbourAndTheComplexInVirbank_TheKinds()
    {
        var steps = Gen5CompletionData.Black2.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.Unova2;
        // Ondes-sur-Mer : la ville, puis le port et la Z.I., une catégorie chacun
        var virbank = CompletionMaps.ZoneSteps(map, steps, "Ondes-sur-Mer").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal("Ondes-sur-Mer", virbank[0]);
        Assert.Equal(["Ondes-sur-Mer (port)", "Z.I. d'Ondes-sur-Mer"], virbank.Where(z => map.Inside.Any(i => i.Zone == z)));
        // Des natures, pas des sous-lieux : le Goyah chromatique, la Sage Carmine, les jours, le fossile d'Aloé
        foreach (var kind in new[] { "Goyah, chromatique", "Sage Carmine", "le lundi", "le jeudi", "fossile, Aloé" })
            Assert.Equal((null, kind), CompletionMaps.SplitDetail(kind));
        Assert.Equal(("Arène", "cadeau"), CompletionMaps.SplitDetail("Arène, cadeau"));
    }

    [Fact]
    public void ZoneSteps_OfBlack_TheBuildingsOfNimbasa_TheKindsOfUnova()
    {
        var steps = Gen5CompletionData.Black.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.Unova;
        // Méanville : la ville (l'Arène, le Music-Hall de la ville en sous-lieux), puis le Music-Hall et le Métro de Combat
        var nimbasa = CompletionMaps.ZoneSteps(map, steps, "Méanville").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal("Méanville", nimbasa[0]);
        Assert.Contains("Arène", nimbasa);
        Assert.Equal(["Music-Hall", "Métro de Combat"], nimbasa.Where(z => map.Inside.Any(i => i.Zone == z)));
        // Les parures, le Pass Liberté, le Bonbon Rage, les objets déguisés, l'achat : des natures, pas des sous-lieux
        foreach (var kind in new[] { "parure", "Pass Liberté", "Bonbon Rage", "déguisé en objet", "achat" })
            Assert.Equal((null, kind), CompletionMaps.SplitDetail(kind));
        Assert.Equal(["Désert Délassant", "Château Enfoui"], CompletionMaps.ZoneSteps(map, steps, "Désert Délassant").Select(s => s.Zone).Distinct());
    }

    [Fact]
    public void HeartGoldSoulSilver_HaveEveryPlaceOfTheTable_EachOnOneMapOnly()
    {
        var rows = Gen4CompletionData.HeartGoldSoulSilver;
        var (johto, kanto) = (CompletionMaps.HgssJohto, CompletionMaps.HgssKanto);
        var onMap = johto.Zones.Concat(kanto.Zones).Select(z => z.Zone).ToList();
        var inside = johto.Inside.Concat(kanto.Inside).Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count()); // un lieu sur une seule carte
        Assert.Empty(inside.Intersect(onMap));
        // Un lieu rangé dans un autre est dans un lieu de sa carte
        Assert.All(johto.Inside, i => Assert.Contains(johto.Zones, z => z.Zone == i.Parent));
        Assert.All(kanto.Inside, i => Assert.Contains(kanto.Zones, z => z.Zone == i.Parent));
        Assert.Empty(rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside));
        // Sans objectif : Lavanville et les Routes 16, 22 et 24 de Kanto
        Assert.Equal(["Lavanville", "Route 16", "Route 22", "Route 24"],
            onMap.Except(rows.Select(r => kanto.Parent(johto.Parent(r.Zone)))).Order(StringComparer.Ordinal));
        // Johto : Routes 26, 27, 29 à 48 (les Chenaux 40 et 41), dix villes ; Kanto : Routes 1 à 22, 24, 25 et 28 (pas de
        // Route 23 en HeartGold / SoulSilver : la forme de la carte d'Or, Argent et Cristal, pas ses lieux), onze villes
        Assert.Equal([26, 27, .. Enumerable.Range(29, 20)], johto.Zones.Where(z => z.Shape == CompletionMapShape.Route).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal([.. Enumerable.Range(1, 22), 24, 25, 28], kanto.Zones.Where(z => z.Shape == CompletionMapShape.Route).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal(10, johto.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(11, kanto.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal("Chenal 41", johto.Zones.Single(z => z.Label == "41").Zone);
        // Les errants là d'où ils partent (choix de l'utilisateur) : Raikou et Entei dans la Tour Cendrée (un lieu de la
        // table, plus de lieu « Johto »), Latias ou Latios chez le Prof. Chen ; la Grotte Argentée dans le Mont Argenté
        Assert.Equal("Rosalia", johto.Parent("Tour Cendrée"));
        Assert.DoesNotContain(johto.Inside, i => i.Zone == "Johto");
        Assert.Equal("Bourg Palette", kanto.Parent("Kanto"));
        Assert.Equal("Mont Argenté", kanto.Parent("Grotte Argentée"));
        Assert.Equal("Zone de Combat", johto.Parent("Atrium de Combat"));
        // Kanto : la carte d'Or, Argent et Cristal reprise (demande de l'utilisateur) ; les noms des cartes d'Or, Argent et Cristal
        Assert.Same(CompletionMaps.Gen2Kanto.Land, kanto.Land);
        Assert.Equal("Chenal 20", kanto.Zones.Single(z => z.Label == "20").Zone);
        Assert.Equal([("Johto", 1, 1, 26, 18), ("Kanto", 0, 2, 22, 16)], // Johto : la Route 27 raccourcie de 2 cases
            new[] { johto, kanto }.Select(m => (m.Name, m.Left, m.Top, m.Width, m.Height)));
    }

    [Fact]
    public void ZoneSteps_OfHeartGold_ThePeopleAreKinds_TheBuildingsSubPlaces()
    {
        var steps = Gen4CompletionData.HeartGoldSoulSilver.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.HgssJohto;
        // Rosalia : la ville, puis ses tours (les errants dans la Tour Cendrée) et le Sentier Carillon, une catégorie
        // chacun, dans l'ordre de la carte
        var ecruteak = CompletionMaps.ZoneSteps(map, steps, "Rosalia").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal(["Tour Cendrée", "Tour Carillon", "Sentier Carillon"], ecruteak.Where(z => map.Inside.Any(i => i.Zone == z)));
        // Oliville : l'échange avec Jasmine est une nature, pas un sous-lieu
        Assert.Equal((null, "échange, Jasmine"), CompletionMaps.SplitDetail("échange, Jasmine"));
        Assert.Equal(("Sylphe SARL", "Pierre Rochard"), CompletionMaps.SplitDetail("Sylphe SARL, Pierre Rochard"));
        Assert.DoesNotContain(CompletionMaps.ZoneSteps(map, steps, "Oliville"), s => s.Zone == "Échange");
    }

    [Fact]
    public void ZoneSteps_OfPlatinum_TheRoamersInEterna_TheLostTowerOnRoute209()
    {
        var steps = Gen4CompletionData.Platinum.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.PlatinumSinnoh;
        // Vestigion : la ville, puis ses bâtiments et les errants, une catégorie chacun, dans l'ordre de la carte
        var eterna = CompletionMaps.ZoneSteps(map, steps, "Vestigion").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal(["Boutique de Vélo", "Bâtiment Galaxie de Vestigion", "Sinnoh"], eterna.Where(z => map.Inside.Any(i => i.Zone == z)));
        Assert.Equal("errant, après la Ligue", CompletionMaps.ZoneSteps(map, steps, "Vestigion").First(s => s.Zone == "Sinnoh").Detail);
        // Route 209 : la Tour Perdue, un sous-lieu, la Clé de Voûte une nature ; les étages en montant
        var route = CompletionMaps.ZoneSteps(map, steps, "Route 209");
        Assert.Equal("Clé de Voûte", route.Single(s => s.Zone == "Tour Perdue").Detail);
        var floors = route.Select(s => s.Zone).Distinct().ToList();
        Assert.True(floors.IndexOf("1er étage") < floors.IndexOf("4e étage"), string.Join(", ", floors));
        // Les œufs d'Armand et de Cynthia : des natures, pas des sous-lieux
        Assert.Equal((null, "œuf, Armand"), CompletionMaps.SplitDetail("œuf, Armand"));
    }

    [Fact]
    public void Title_DeKanto_DesIlesSevii()
    {
        Assert.Equal("Carte de Kanto", CompletionMaps.FireRedKanto.Title);
        Assert.Equal("Carte des Îles Sevii", CompletionMaps.Sevii.Title);
        Assert.Equal("Carte de Hoenn", CompletionMaps.Hoenn.Title);
        Assert.Equal("Carte de Sinnoh", CompletionMaps.PlatinumSinnoh.Title);
        Assert.Equal("Carte d'Unys", CompletionMaps.WhiteUnova.Title); // élision devant une voyelle
        Assert.Equal("Carte de Kalos", CompletionMaps.Kalos.Title);
        Assert.Equal("Carte de Hoenn", CompletionMaps.AlphaSapphireHoenn.Title);
        Assert.Equal("Carte de Mele-Mele", CompletionMaps.MeleMele.Title);
        Assert.Equal("Carte d'Akala", CompletionMaps.Akala.Title);
        Assert.Equal("Carte d'Ula-Ula", CompletionMaps.MoonUlaUla.Title);
        Assert.Equal("Carte de Poni", CompletionMaps.Poni.Title);
        Assert.Equal("Carte de l'Ultra-Dimension", CompletionMaps.UltraSpace.Title);
    }

    [Theory]
    [InlineData(nameof(Gen6CompletionData.OmegaRuby))]
    [InlineData(nameof(Gen6CompletionData.AlphaSapphire))]
    public void OrasHoenn_HasEveryPlaceOfTheTable_ButHoennSpaceTheSkyTrainingAndContests(string table)
    {
        var sapphire = table == nameof(Gen6CompletionData.AlphaSapphire);
        var (rows, map) = sapphire ? (Gen6CompletionData.AlphaSapphire, CompletionMaps.AlphaSapphireHoenn) : (Gen6CompletionData.OmegaRuby, CompletionMaps.OmegaRubyHoenn);
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap)); // dans un lieu de la carte
        // Sur aucune carte (choix de l'utilisateur) : l'Épisode Delta et les distributions (« Hoenn »), l'Espace, le Grand
        // Envol, le Super Training, les Salles Concours Live
        Assert.Equal(["Espace", "Grand Envol", "Hoenn", "Salles Concours Live", "Super Training"],
            rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside).Order(StringComparer.Ordinal));
        // Sans objectif : Rosyères et le Chenal 122
        Assert.Equal(["Chenal 122", "Rosyères"], onMap.Except(rows.Select(r => map.Parent(r.Zone))).Order(StringComparer.Ordinal));
        // 17 villes (la Ligue Pokémon à part d'Éternara), Routes 101 à 134 (chenaux compris), la Route Victoire entre les deux
        Assert.Equal(17, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(Enumerable.Range(101, 34), map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length > 0).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal(["Route Victoire"], map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length == 0).Select(z => z.Zone));
        // Les mirages en rangée, dans la mer
        Assert.All(Mirages, m => Assert.Equal(21.6, map.Zones.Single(z => z.Zone == m).Points[1]));
        // La planque de la version au Sentier Sinuroc, celle de l'histoire à Nénucrique
        Assert.Equal("Sentier Sinuroc", map.Parent(sapphire ? "Planque Aqua" : "Planque Magma"));
        Assert.Equal("Nénucrique", map.Parent("Planque Aqua/Magma"));
        Assert.Equal("Atoll de Combat", map.Parent("Maison de Combat"));
        Assert.Equal("Poivressel", map.Parent("Le Marina"));
        // Même nom et même dessin (la carte du PokéNav) que la carte de Rubis, Saphir et Émeraude (?carte=hoenn)
        Assert.Equal(("Hoenn", 0, 1, 34, 22), (map.Name, map.Left, map.Top, map.Width, map.Height));
        Assert.Same(CompletionMaps.Hoenn.Land, map.Land);
    }

    [Fact]
    public void ZoneSteps_OfOmegaRuby_TheBuildingsOfSootopolis_TheKindsOfOras()
    {
        var steps = Gen6CompletionData.OmegaRuby.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.OmegaRubyHoenn;
        // Atalanopolis : la ville, puis son arène et la Grotte Origine, une catégorie chacune
        var sootopolis = CompletionMaps.ZoneSteps(map, steps, "Atalanopolis").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal("Atalanopolis", sootopolis[0]);
        Assert.Equal(["Arène d'Atalanopolis", "Grotte Origine"], sootopolis.Where(z => map.Inside.Any(i => i.Zone == z)));
        // Des natures, pas des sous-lieux : les Méga-Gemmes données, les mirages, les Pokémon invisibles, les starters
        foreach (var kind in new[] { "Pierre Rochard, 2e victoire, Méga-Gemme", "mirage", "invisible (pont)", "starter d'Unys", "Flûte Éon" })
            Assert.Equal((null, kind), CompletionMaps.SplitDetail(kind));
        Assert.Equal(("Piste Cyclable", "Méga-Gemme"), CompletionMaps.SplitDetail("Piste Cyclable, Méga-Gemme"));
        Assert.Equal(("sous l'eau", "caché"), CompletionMaps.SplitDetail("sous l'eau, caché"));
    }

    [Theory]
    [InlineData(nameof(Gen6CompletionData.X))]
    [InlineData(nameof(Gen6CompletionData.Y))]
    public void Kalos_HasEveryPlaceOfTheTable_ButKalosTheHotelsAndSuperTraining(string table)
    {
        var rows = table == nameof(Gen6CompletionData.Y) ? Gen6CompletionData.Y : Gen6CompletionData.X;
        var map = CompletionMaps.Kalos;
        var onMap = map.Zones.Select(z => z.Zone).ToList();
        var inside = map.Inside.Select(i => i.Zone).ToList();
        Assert.Equal(onMap.Count, onMap.Distinct().Count());
        Assert.Empty(inside.Intersect(onMap));
        Assert.All(map.Inside, i => Assert.Contains(i.Parent, onMap)); // dans un lieu de la carte
        // Sur aucune carte (choix de l'utilisateur) : les errants et distributions (« Kalos »), les hôtels, le Super Training
        Assert.Equal(["Hôtels de Kalos", "Kalos", "Super Training"],
            rows.Select(r => r.Zone).Distinct().Except(onMap).Except(inside).Order(StringComparer.Ordinal));
        // Sans objectif : Bourg Croquis et la Route 1
        Assert.Equal(["Bourg Croquis", "Route 1"], onMap.Except(rows.Select(r => map.Parent(r.Zone))).Order(StringComparer.Ordinal));
        // 17 villes (la Ligue Pokémon et Batisques comprises), Routes 1 à 22, la Route Victoire : un chemin sans numéro
        Assert.Equal(17, map.Zones.Count(z => z.Shape == CompletionMapShape.Town));
        Assert.Equal(Enumerable.Range(1, 22), map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length > 0).Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal(["Route Victoire"], map.Zones.Where(z => z.Shape == CompletionMapShape.Route && z.Label.Length == 0).Select(z => z.Zone));
        // Illumis : un grand carré (cinq routes y arrivent)
        Assert.Equal([16.0, 7.6, 2], map.Zones.Single(z => z.Zone == "Illumis").Points);
        Assert.Equal("Illumis", map.Parent("Repaire Team Flare"));
        Assert.Equal("Yantreizh", map.Parent("Tour Maîtrise"));
        Assert.Equal("Route 7", map.Parent("Château de Combat"));
        Assert.Equal("Batisques", map.Parent("Maison de Combat"));
        // La carte du jeu montrée en entier (?carte=kalos)
        Assert.Equal(("Kalos", 0, 0, 32, 21), (map.Name, map.Left, map.Top, map.Width, map.Height));
    }

    [Fact]
    public void ZoneSteps_OfX_TheGymAndBuildingsOfIllumis_TheKindsOfKalos()
    {
        var steps = Gen6CompletionData.X.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.Kalos;
        // Illumis : la ville et ses sous-lieux (Arène, boutique…), puis le labo, la gare, les Labos Lysandre, le repaire
        var lumiose = CompletionMaps.ZoneSteps(map, steps, "Illumis").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal("Illumis", lumiose[0]);
        Assert.Contains("Arène", lumiose);
        Assert.Equal(["Illumis (labo)", "Labo Platane", "Gare du TMV (Illumis)", "Labos Lysandre", "Repaire Team Flare"],
            lumiose.Where(z => map.Inside.Any(i => i.Zone == z)));
        // Relifac-le-Haut : la ville, ses sous-lieux (l'Arène, l'hôtel par étages), puis son arène (un lieu des tables)
        var cyllage = CompletionMaps.ZoneSteps(map, steps, "Relifac-le-Haut").Select(s => s.Zone).Distinct().ToList();
        Assert.Equal("Relifac-le-Haut", cyllage[0]);
        Assert.True(cyllage.IndexOf("Hôtel, rez-de-chaussée") < cyllage.IndexOf("Hôtel, 1er étage"), string.Join(", ", cyllage));
        Assert.Equal("Arène de Relifac-le-Haut", cyllage[^1]);
        // Des natures, pas des sous-lieux : les Méga-Gemmes, les champions, les heures, les prix
        foreach (var kind in new[] { "20h-21h, Méga-Gemme", "Champion", "Championne", "4h-11h", "Prof. Platane ou Joyau d'Illumis, Méga-Gemme" })
            Assert.Equal((null, kind), CompletionMaps.SplitDetail(kind));
        Assert.Equal(("Boutique", "50 000 P"), CompletionMaps.SplitDetail("Boutique, 50 000 P"));
        Assert.Equal(("Maison de Combat", "48 PCo"), CompletionMaps.SplitDetail("Maison de Combat, 48 PCo"));
        // La nature la plus longue : l'heure avec la Méga-Gemme
        Assert.Equal(("Arène", "20h-21h, Méga-Gemme"), CompletionMaps.SplitDetail("Arène, 20h-21h, Méga-Gemme"));
        Assert.Equal(("Tour Radio, 2e étage", "caché"), CompletionMaps.SplitDetail("Tour Radio, 2e étage, caché"));
    }

    [Fact]
    public void ZoneSteps_OfEmerald_ThePlacesInsideAfterTheirRouteOrSpot()
    {
        var steps = Gen3CompletionData.Emerald.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.EmeraldHoenn;
        // Le Chenal 128 : ses étapes, puis celles de son fond marin, une catégorie
        var route = CompletionMaps.ZoneSteps(map, steps, "Chenal 128");
        Assert.Equal("Fond marin (Chenal 128)", route[^1].Zone);
        Assert.Equal("Chenal 128", route[0].Zone);
        // Le Sentier Sinuroc : la Planque Magma après lui, étages dans l'ordre (rez-de-chaussée, puis 3e étage)
        var pass = CompletionMaps.ZoneSteps(map, steps, "Sentier Sinuroc").Where(s => s.Zone == "Planque Magma")
            .Select(s => CompletionMaps.SplitDetail(s.Detail).Place).Distinct().ToList();
        Assert.True(pass.IndexOf("rez-de-chaussée") < pass.IndexOf("3e étage"), string.Join(", ", pass));
        // La Maison des Pièges : un sous-lieu, ses épreuves des natures
        var trickHouse = CompletionMaps.ZoneSteps(map, steps, "Route 110").Where(s => s.Zone == "Maison des Pièges").ToList();
        Assert.Equal(Enumerable.Range(1, 7).Select(n => $"épreuve {n}"), trickHouse.Select(s => s.Detail).Distinct());
    }

    [Fact]
    public void For_KantoForRedBlueAndYellow_JohtoThenKantoForGoldSilverAndCrystal()
    {
        foreach (var game in new[] { LivingDexGame.Red, LivingDexGame.Blue, LivingDexGame.Yellow })
            Assert.Same(CompletionMaps.Kanto, Assert.Single(CompletionMaps.For(game)));
        foreach (var game in new[] { LivingDexGame.Gold, LivingDexGame.Silver, LivingDexGame.Crystal })
            Assert.Equal([CompletionMaps.Johto, CompletionMaps.Gen2Kanto], CompletionMaps.For(game));
        Assert.Same(CompletionMaps.Hoenn, Assert.Single(CompletionMaps.For(LivingDexGame.Ruby)));
        Assert.Same(CompletionMaps.Hoenn, Assert.Single(CompletionMaps.For(LivingDexGame.Sapphire)));
        Assert.Same(CompletionMaps.EmeraldHoenn, Assert.Single(CompletionMaps.For(LivingDexGame.Emerald)));
        foreach (var game in new[] { LivingDexGame.FireRed, LivingDexGame.LeafGreen })
            Assert.Equal([CompletionMaps.FireRedKanto, CompletionMaps.Sevii], CompletionMaps.For(game));
        Assert.Same(CompletionMaps.Sinnoh, Assert.Single(CompletionMaps.For(LivingDexGame.Diamond)));
        Assert.Same(CompletionMaps.Sinnoh, Assert.Single(CompletionMaps.For(LivingDexGame.Pearl)));
        Assert.Same(CompletionMaps.PlatinumSinnoh, Assert.Single(CompletionMaps.For(LivingDexGame.Platinum)));
        foreach (var game in new[] { LivingDexGame.HeartGold, LivingDexGame.SoulSilver })
            Assert.Equal([CompletionMaps.HgssJohto, CompletionMaps.HgssKanto], CompletionMaps.For(game));
        Assert.Same(CompletionMaps.Unova, Assert.Single(CompletionMaps.For(LivingDexGame.Black)));
        Assert.Same(CompletionMaps.WhiteUnova, Assert.Single(CompletionMaps.For(LivingDexGame.White)));
        Assert.Same(CompletionMaps.Unova2, Assert.Single(CompletionMaps.For(LivingDexGame.Black2)));
        Assert.Same(CompletionMaps.WhiteUnova2, Assert.Single(CompletionMaps.For(LivingDexGame.White2)));
        Assert.Same(CompletionMaps.Kalos, Assert.Single(CompletionMaps.For(LivingDexGame.X)));
        Assert.Same(CompletionMaps.Kalos, Assert.Single(CompletionMaps.For(LivingDexGame.Y)));
        Assert.Same(CompletionMaps.OmegaRubyHoenn, Assert.Single(CompletionMaps.For(LivingDexGame.OmegaRuby)));
        Assert.Same(CompletionMaps.AlphaSapphireHoenn, Assert.Single(CompletionMaps.For(LivingDexGame.AlphaSapphire)));
        Assert.Equal([CompletionMaps.MeleMele, CompletionMaps.Akala, CompletionMaps.UlaUla, CompletionMaps.Poni], CompletionMaps.For(LivingDexGame.Sun));
        Assert.Equal([CompletionMaps.MeleMele, CompletionMaps.Akala, CompletionMaps.MoonUlaUla, CompletionMaps.MoonPoni], CompletionMaps.For(LivingDexGame.Moon));
        Assert.Equal([CompletionMaps.UltraMeleMele, CompletionMaps.UltraAkala, CompletionMaps.UltraUlaUla, CompletionMaps.UltraPoni, CompletionMaps.UltraSpace],
            CompletionMaps.For(LivingDexGame.UltraSun));
        Assert.Equal([CompletionMaps.UltraMeleMele, CompletionMaps.UltraAkala, CompletionMaps.UltraMoonUlaUla, CompletionMaps.UltraPoni, CompletionMaps.UltraSpace],
            CompletionMaps.For(LivingDexGame.UltraMoon));
        Assert.Same(CompletionMaps.LetsGoKanto, Assert.Single(CompletionMaps.For(LivingDexGame.LetsGoPikachu)));
        Assert.Same(CompletionMaps.LetsGoKanto, Assert.Single(CompletionMaps.For(LivingDexGame.LetsGoEevee)));
        Assert.Same(CompletionMaps.BdspSinnoh, Assert.Single(CompletionMaps.For(LivingDexGame.BrilliantDiamond)));
        Assert.Same(CompletionMaps.BdspSinnoh, Assert.Single(CompletionMaps.For(LivingDexGame.ShiningPearl)));
        Assert.Same(CompletionMaps.Hisui, Assert.Single(CompletionMaps.For(LivingDexGame.LegendsArceus)));
        Assert.Empty(CompletionMaps.For(LivingDexGame.AllTheMons));
        Assert.Equal(["Johto", "Kanto"], CompletionMaps.For(LivingDexGame.Gold).Select(m => m.Name));
    }

    [Fact]
    public void Open_ByTheNameOfTheMap_TheFirstForOne_OrThatOfThePlace()
    {
        var maps = CompletionMaps.For(LivingDexGame.Crystal);
        Assert.Same(CompletionMaps.Johto, CompletionMaps.Open(maps, "johto", null));
        Assert.Same(CompletionMaps.Gen2Kanto, CompletionMaps.Open(maps, "KANTO", "doublonville")); // la carte demandée
        Assert.Same(CompletionMaps.Johto, CompletionMaps.Open(maps, "1", null)); // les anciennes adresses : la première
        Assert.Same(CompletionMaps.Gen2Kanto, CompletionMaps.Open(maps, null, "argenta")); // la carte du lieu
        Assert.Same(CompletionMaps.Johto, CompletionMaps.Open(maps, "hoenn", "mont-creuset"));
        Assert.Null(CompletionMaps.Open(maps, null, null)); // fermée
        Assert.Null(CompletionMaps.Open(maps, "hoenn", "atlantide"));
        Assert.Null(CompletionMaps.Open([], "1", "argenta"));
        Assert.Same(CompletionMaps.Kanto, CompletionMaps.Open(CompletionMaps.For(LivingDexGame.Red), "kanto", null));
        var fireRed = CompletionMaps.For(LivingDexGame.FireRed);
        Assert.Same(CompletionMaps.Sevii, CompletionMaps.Open(fireRed, "iles-sevii", null)); // l'adresse du nom, sans accent
        Assert.Same(CompletionMaps.Sevii, CompletionMaps.Open(fireRed, null, "ile-3"));
        Assert.Same(CompletionMaps.FireRedKanto, CompletionMaps.Open(fireRed, null, "ligue-pokemon"));
    }

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_ALakeIsInThePathOfItsLand_NotDrawnAsAPatchOfLand(string name)
    {
        // Chaque chemin de Land est dessiné à part (evenodd dans le chemin seul) : un contour posé dans la terre d'un autre
        // chemin y serait une tache de terre, pas un lac (vu sur Hisui : les lacs couverts par la couleur des régions)
        var loops = Maps[name].Land.Select((path, i) => (Path: i, Points: path.Split('M', StringSplitOptions.RemoveEmptyEntries)
            .Select(loop => loop.Replace("L", " ", StringComparison.Ordinal).Replace("Z", " ", StringComparison.Ordinal)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray())))
            .SelectMany(p => p.Points.Select(points => (p.Path, Points: points))).ToList();
        var onLand = loops.Where(loop => loops.Any(other => other.Path != loop.Path && InPolygon(other.Points, (loop.Points[0], loop.Points[1]))))
            .Select(loop => loop.Path).ToList();
        Assert.Equal(LoopsOnLand.GetValueOrDefault(Maps[name].Land, []), onLand);
    }

    /// <summary>
    /// Chemins de Land posés dans la terre d'un autre, déjà là avant ce test (2026-12-12) : le 3e chemin de Hoenn (cases x
    /// 18,7 à 21,1, y 8,9 à 10,2), un « îlot » de <c>outils/completion_xy_carte.py</c> sur la terre ferme ; sans effet visible
    /// s'il est de la terre, un lac perdu sinon (signalé à l'utilisateur, pas encore regardé).
    /// </summary>
    private static readonly Dictionary<IReadOnlyList<string>, int[]> LoopsOnLand = new()
    {
        [CompletionMaps.Hoenn.Land] = [2],
    };

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_ShapesInsideTheMap(string name)
    {
        var map = Maps[name];
        foreach (var zone in map.Zones)
        {
            var size = zone.Shape switch { CompletionMapShape.Route => 4, CompletionMapShape.Town => 3, _ => 2 };
            Assert.True(zone.Points.Length % size == 0 && zone.Points.Length > 0, zone.Zone);
            // Dans la partie montrée, son nom aussi
            Assert.True(zone.Points[0] >= map.Left && zone.Points[0] <= map.Left + map.Width
                && zone.Points[1] >= map.Top && zone.Points[1] <= map.Top + map.Height, zone.Zone);
            Assert.True(zone.LabelX >= map.Left && zone.LabelX <= map.Left + map.Width
                && zone.LabelY >= map.Top && zone.LabelY <= map.Top + map.Height, zone.Zone);
        }
        // Les villes : chacune sa case
        var places = map.Zones.Where(z => z.Shape == CompletionMapShape.Town)
            .Select(z => (z.Zone, Cell: ((int)Math.Floor(z.Points[0]), (int)Math.Floor(z.Points[1])))).ToList();
        Assert.Equal(places.Count, places.Select(p => p.Cell).Distinct().Count());
        // Une adresse par lieu
        var slugs = map.Zones.Select(z => CompletionMaps.Slug(z.Zone)).ToList();
        Assert.Equal(slugs.Count, slugs.Distinct().Count());
    }

    [Fact]
    public void Kanto_ShowsTheModelWithoutTwoCells_RoutePathsWithADecimalPoint()
    {
        var map = CompletionMaps.Kanto;
        Assert.Equal((2, 2, 20, 16), (map.Left, map.Top, map.Width, map.Height));
        // Le numéro d'une route au centre de sa plus longue bande (Route 3 : la bande de Argenta au coude)
        var route3 = map.Zones.Single(z => z.Zone == "Route 3");
        Assert.Equal((7.905, 6.5), (Math.Round(route3.LabelX, 3), Math.Round(route3.LabelY, 3)));
        Assert.Equal("middle", route3.Anchor);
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

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_RoutesNeverOverlap_NotEvenTheirDarkEdges(string name)
    {
        // Chaque bande avec son bord sombre (0,08 de chaque côté) : deux routes ne se couvrent jamais
        const double Edge = 0.08, Tolerance = 1e-9;
        var map = Maps[name];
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

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_RoutesReachingATown_ComeToTheMiddleOfItsSquare(string name)
    {
        // Une bande qui touche le carré d'une ville a son axe au milieu du carré (demande de l'utilisateur : sur Johto, des
        // routes arrivaient à côté du centre des villes)
        var map = Maps[name];
        var reached = 0;
        foreach (var town in map.Zones.Where(z => z.Shape == CompletionMapShape.Town))
        {
            var square = Square(town, 0);
            var (cx, cy) = (town.Points[0] + 0.5, town.Points[1] + 0.5);
            foreach (var route in map.Zones.Where(z => z.Shape == CompletionMapShape.Route))
                foreach (var b in route.Points.Chunk(4).Where(b => Math.Min(b[0] + b[2], square.Right) - Math.Max(b[0], square.X) > -1e-9
                    && Math.Min(b[1] + b[3], square.Bottom) - Math.Max(b[1], square.Y) > -1e-9))
                {
                    reached++;
                    var off = b[2] > b[3] ? b[1] + b[3] / 2 - cy : b[0] + b[2] / 2 - cx;
                    Assert.True(Math.Abs(Math.Abs(off) - Beside(town.Zone, route.Zone)) < 1e-9, $"{route.Zone} arrive à {off:0.##} case du milieu de {town.Zone}");
                }
        }
        // Les Îles Sevii ont peu de chemins, l'Île 4 aucun ; les cartes d'Alola n'ont que des courbes (leur propre test)
        if (map.Zones.Any(z => z.Shape == CompletionMapShape.Route))
            Assert.True(reached >= (name == nameof(CompletionMaps.Sevii) ? 10 : 20), $"{reached} routes arrivent à une ville");
    }

    /// <summary>
    /// Écart voulu entre une route et le milieu du carré de sa ville : aucun, sauf à Illumis (cinq routes, choix de
    /// l'utilisateur), où les Routes 5 et 13 arrivent sur la moitié basse et la moitié haute de son côté gauche.
    /// </summary>
    private static double Beside(string town, string route) => town == "Illumis" && route is "Route 5" or "Route 13" ? 0.5 : 0;

    /// <summary>Bouts de route qui ne mènent à rien sur la carte, carte par carte.</summary>
    private static readonly Dictionary<string, string[]> DeadEnds = new()
    {
        [nameof(CompletionMaps.Kanto)] = ["Route 25"], // la maison de Léo, au bout
        [nameof(CompletionMaps.LetsGoKanto)] = ["Route 25"],
        [nameof(CompletionMaps.Johto)] = ["Route 26"], // vers Kanto, par le haut
        [nameof(CompletionMaps.Gen2Kanto)] = ["Route 25"],
        [nameof(CompletionMaps.Hoenn)] = [],
        [nameof(CompletionMaps.EmeraldHoenn)] = [],
        [nameof(CompletionMaps.FireRedKanto)] = ["Route 25"],
        // Les bouts des îles : plage, cap, port, labyrinthe, pilier, îlot, vallée, tour, ruines (aux deux bouts)
        [nameof(CompletionMaps.Sevii)] = ["Plage Trésor", "Cap Falaise", "Chemin Île 3", "Labyrinthe d'O", "Mémorial",
            "Île du Lointain", "Vallée Ruine", "Tour Dresseurs (extérieur)", "Ruines Tanoby", "Ruines Tanoby"],
        // Le Parc des Amis, le chemin du Paradis Fleuri
        [nameof(CompletionMaps.Sinnoh)] = ["Route 221", "Route 224"],
        [nameof(CompletionMaps.PlatinumSinnoh)] = ["Route 221", "Route 224"],
        [nameof(CompletionMaps.BdspSinnoh)] = ["Route 224"], // la Route 221 va au Parc Rosa Rugosa
        [nameof(CompletionMaps.HgssJohto)] = ["Route 26"], // vers Kanto, par le haut
        [nameof(CompletionMaps.HgssKanto)] = ["Route 25"], // la maison de Léo
        [nameof(CompletionMaps.Unova)] = ["Route 18"], // une île, au bout du Chenal 17
        [nameof(CompletionMaps.WhiteUnova)] = ["Route 18"],
        [nameof(CompletionMaps.Unova2)] = ["Route 18"],
        [nameof(CompletionMaps.WhiteUnova2)] = ["Route 18"],
        [nameof(CompletionMaps.Kalos)] = [],
        [nameof(CompletionMaps.OmegaRubyHoenn)] = [],
        [nameof(CompletionMaps.AlphaSapphireHoenn)] = [],
        [nameof(CompletionMaps.MeleMele)] = [], // des courbes : leurs bouts dans leur propre test
        [nameof(CompletionMaps.Akala)] = [],
        [nameof(CompletionMaps.UlaUla)] = [],
        [nameof(CompletionMaps.MoonUlaUla)] = [],
        [nameof(CompletionMaps.Poni)] = [],
        [nameof(CompletionMaps.MoonPoni)] = [],
        [nameof(CompletionMaps.UltraMeleMele)] = [],
        [nameof(CompletionMaps.UltraAkala)] = [],
        [nameof(CompletionMaps.UltraUlaUla)] = [],
        [nameof(CompletionMaps.UltraMoonUlaUla)] = [],
        [nameof(CompletionMaps.UltraPoni)] = [],
        [nameof(CompletionMaps.UltraSpace)] = [],
        [nameof(CompletionMaps.Galar)] = [], // routes en courbes : CurvedDeadEnds
        [nameof(CompletionMaps.IsleOfArmor)] = [],
        [nameof(CompletionMaps.CrownTundra)] = [],
        [nameof(CompletionMaps.Hisui)] = [], // aucune route
        [nameof(CompletionMaps.Paldea)] = [],
        [nameof(CompletionMaps.VioletPaldea)] = [],
        [nameof(CompletionMaps.Septentria)] = [],
        [nameof(CompletionMaps.TerraDome)] = [],
    };

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_EachEndOfARoute_ReachesATownARouteOrASpot(string name)
    {
        // Chaque bout de bande touche une ville, une pastille ou une autre bande (à l'écart des bords près, 0,16) : pas de
        // route qui s'arrête dans le vide (demande de l'utilisateur : la Route 33 n'était pas reliée à la Route 32)
        const double Gap = 0.16, Tolerance = 1e-9;
        var map = Maps[name];
        var shapes = map.Zones.SelectMany(z => z.Shape switch
        {
            CompletionMapShape.Route => z.Points.Chunk(4).Select(b => new Box(z.Zone, b[0], b[1], b[0] + b[2], b[1] + b[3])),
            CompletionMapShape.Town => [Square(z, 0)],
            CompletionMapShape.Spot => [new Box(z.Zone, z.Points[0] - CompletionMapZone.SpotRadius, z.Points[1] - CompletionMapZone.SpotRadius,
                z.Points[0] + CompletionMapZone.SpotRadius, z.Points[1] + CompletionMapZone.SpotRadius)],
            _ => [],
        }).ToList();
        var loose = new List<string>();
        foreach (var route in map.Zones.Where(z => z.Shape == CompletionMapShape.Route))
            foreach (var b in route.Points.Chunk(4))
            {
                var band = new Box(route.Zone, b[0], b[1], b[0] + b[2], b[1] + b[3]);
                Box[] ends = b[2] > b[3]
                    ? [band with { Right = band.X }, band with { X = band.Right }]
                    : [band with { Bottom = band.Y }, band with { Y = band.Bottom }];
                loose.AddRange(ends.Where(end => !shapes.Any(s => s != band && Distance(end, s) <= Gap + Tolerance))
                    .Select(end => $"{route.Zone} ({end.X:0.##} ; {end.Y:0.##})"));
            }
        Assert.True(DeadEnds[name].SequenceEqual(loose.Select(l => l[..l.LastIndexOf(" (", StringComparison.Ordinal)])),
            $"Bouts dans le vide : {string.Join(", ", loose)}");
    }

    private static double Distance(Box a, Box b) =>
        Math.Max(Math.Max(Math.Max(a.X - b.Right, b.X - a.Right), 0), Math.Max(Math.Max(a.Y - b.Bottom, b.Y - a.Bottom), 0));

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
    /// <summary>
    /// Boîte du nom d'une ville (0,22 case par lettre, police de 0,4) ou d'une pastille (0,18, police de 0,32) ; plus grande
    /// d'autant sur une carte aux noms plus grands (<see cref="CompletionMap.LargerNames"/>).
    /// </summary>
    private static Box Label(CompletionMapZone zone, double scale = 1)
    {
        var (letter, half) = zone.Shape == CompletionMapShape.Town ? (0.22 * scale, 0.2 * scale) : (0.18 * scale, 0.16 * scale);
        var width = zone.Label.Length * letter;
        var left = zone.Anchor switch { "start" => zone.LabelX, "end" => zone.LabelX - width, _ => zone.LabelX - width / 2 };
        return new(zone.Zone, left, zone.LabelY - half, left + width, zone.LabelY + half);
    }

    /// <summary>Taille des noms d'une carte : 1, ou plus sur une carte aux noms plus grands (Écarlate / Violet).</summary>
    private static double NameScale(CompletionMap map) => map.LargerNames ? CompletionMap.LargerScale : 1;

    private static Box Square(CompletionMapZone town, double edge)
    {
        var (x, y, size) = (town.Points[0] + (1 - town.Points[2]) / 2, town.Points[1] + (1 - town.Points[2]) / 2, town.Points[2]);
        return new(town.Zone, x - edge, y - edge, x + size + edge, y + size + edge);
    }

    /// <summary>Route de chaque pastille, carte par carte (null : à côté d'une route).</summary>
    private static readonly Dictionary<string, Dictionary<string, string?>> SpotRoutes = new()
    {
        [nameof(CompletionMaps.Kanto)] = new()
        {
            ["Route Victoire"] = "Route 23", ["Forêt de Jade"] = "Route 2", ["Mont Sélénite"] = "Route 3",
            ["Souterrain"] = "Route 5", ["Grotte"] = "Route 10", ["Îles Écume"] = "Route 20",
            ["Centrale"] = null, // à côté de la Route 10 (choix de l'utilisateur), la Grotte étant dessus
        },
        [nameof(CompletionMaps.LetsGoKanto)] = new()
        {
            ["Route Victoire"] = "Route 23", ["Forêt de Jade"] = "Route 2", ["Mont Sélénite"] = "Route 3",
            ["Grotte Sombre"] = "Route 10", ["Îles Écume"] = "Chenal 20", ["Grotte Taupiqueur"] = "Route 11",
            ["Centrale abandonnée"] = null, // à côté de la Route 10, comme en Rouge, Bleu et Jaune
        },
        [nameof(CompletionMaps.Johto)] = new()
        {
            ["Lac Colère"] = "Route 43", ["Antre Noir"] = "Route 31", ["Ruines d'Alpha"] = "Route 32", ["Caves Jumelles"] = "Route 32",
            ["Bois aux Chênes"] = "Route 34", ["Parc Naturel"] = "Route 35", ["Tourb'Îles"] = "Route 41",
            ["Mont Creuset"] = "Route 42", ["Route de Glace"] = "Route 44", ["Chutes Tohjo"] = "Route 27",
        },
        [nameof(CompletionMaps.Gen2Kanto)] = new()
        {
            ["Mont Argenté"] = "Route 28", ["Route Victoire"] = "Route 23", ["Cave Taupiqueur"] = "Route 2",
            ["Mont Sélénite"] = "Route 3", ["Souterrain"] = "Route 5", ["Grotte"] = "Route 10", ["Îles Écume"] = "Route 20",
            ["Centrale"] = null, // à côté de la Route 10, comme en 1re génération (même grille)
        },
        [nameof(CompletionMaps.Hoenn)] = HoennSpots(),
        [nameof(CompletionMaps.EmeraldHoenn)] = HoennSpots(("Tour Mirage", "Route 111"), ("Grotte Terra", "Route 118"),
            ("Grotte Marine", "Chenal 129"), ("Zone de Combat", null), ("Roc Nombri", null), ("Île Lointaine", null),
            ("Île Aurore", null)),
        [nameof(CompletionMaps.FireRedKanto)] = new()
        {
            ["Route Victoire"] = "Route 23", ["Forêt de Jade"] = "Route 2", ["Mont Sélénite"] = "Route 3",
            ["Grotte"] = "Route 10", ["Îles Écume"] = "Chenal 20",
            ["Centrale"] = null, // à côté de la Route 10, comme en 1re génération (même grille)
        },
        [nameof(CompletionMaps.Sevii)] = new()
        {
            ["Mont Braise"] = "Route Tison", ["Source Braise"] = "Route Tison", ["Bois Baies"] = "Pont du Lien",
            ["Grotte Perdue"] = "Camp de Vacances", ["Entrepôt"] = "Pré de l'Île 5", ["Forbuissons"] = "Chemin Vert",
            ["Roc Nombri"] = null, ["Île Aurore"] = null, // des îles seules, dans la mer
        },
        [nameof(CompletionMaps.Sinnoh)] = SinnohSpots(("Grotte Ruinemaniac", "Route 214"), ("Grotte Retour", "Route 214")),
        [nameof(CompletionMaps.PlatinumSinnoh)] = SinnohSpots(("Tunnel Ruinemaniac", "Route 214"), ("Ruines Iceberg", "Route 217"),
            ("Ruines Pic Roche", "Route 228"), ("Île Nouvellune", null), ("Paradis Fleuri", null)),
        [nameof(CompletionMaps.BdspSinnoh)] = BdspSpots(),
        [nameof(CompletionMaps.HgssJohto)] = new()
        {
            ["Lac Colère"] = "Route 43", ["Antre Noir"] = "Route 31", ["Ruines d'Alpha"] = "Route 32",
            ["Caves Jumelles"] = "Route 32", ["Bois aux Chênes"] = "Route 34", ["Parc Naturel"] = "Route 35",
            ["Dôme Pokéathlon"] = "Route 36", ["Zone de Combat"] = "Chenal 40", ["Tourb'Îles"] = "Chenal 41",
            ["Mont Creuset"] = "Route 42", ["Route de Glace"] = "Route 44", ["Chutes Tohjo"] = "Route 27",
            ["Portail Falaise"] = "Route 47", ["Grotte Falaise"] = "Route 47", ["Tour Enfouie"] = "Route 47",
            ["Portail Safari"] = "Route 48",
            ["Ruines Sinjoh"] = null, ["Aquaria"] = null, // à leur place du Pokématos, sans route
        },
        [nameof(CompletionMaps.HgssKanto)] = new()
        {
            ["Cave Taupiqueur"] = "Route 2", ["Forêt de Jade"] = "Route 2", ["Mont Sélénite"] = "Route 3",
            ["Grotte"] = "Route 10", ["Îles Écume"] = "Chenal 20", ["Route Victoire"] = "Route 22", ["Mont Argenté"] = "Route 28",
            ["Centrale"] = null, // à côté de la Route 10, comme sur la carte d'Or, Argent et Cristal
        },
        [nameof(CompletionMaps.Unova)] = UnovaSpots(),
        [nameof(CompletionMaps.WhiteUnova)] = UnovaSpots(),
        [nameof(CompletionMaps.Unova2)] = Unova2Spots(),
        [nameof(CompletionMaps.WhiteUnova2)] = Unova2Spots(),
        [nameof(CompletionMaps.Kalos)] = new()
        {
            ["Forêt de Neuvartault"] = "Route 2", ["Palais Chaydeuvre"] = "Route 6", ["Cave Connecterre"] = "Route 7",
            ["Grotte Étincelante"] = "Route 9", ["Grotte Miroitante"] = "Route 11", ["Centrale de Kalos"] = "Route 13",
            ["Hôtel Désolation"] = "Route 16", ["Caverne Gelée"] = "Route 17", ["Grotte Coda"] = "Route 18",
            ["Village Pokémon"] = "Route 20", ["Chambre Néant"] = "Route 22", ["Usine de Poké Balls"] = null, ["Baie Azur"] = null,
        },
        [nameof(CompletionMaps.OmegaRubyHoenn)] = OrasHoennSpots(),
        [nameof(CompletionMaps.AlphaSapphireHoenn)] = OrasHoennSpots(),
        // Alola : aucune pastille posée sur une bande droite (les courbes ont leur propre test)
        [nameof(CompletionMaps.MeleMele)] = WithoutBands(CompletionMaps.MeleMele),
        [nameof(CompletionMaps.Akala)] = WithoutBands(CompletionMaps.Akala),
        [nameof(CompletionMaps.UlaUla)] = WithoutBands(CompletionMaps.UlaUla),
        [nameof(CompletionMaps.MoonUlaUla)] = WithoutBands(CompletionMaps.MoonUlaUla),
        [nameof(CompletionMaps.Poni)] = WithoutBands(CompletionMaps.Poni),
        [nameof(CompletionMaps.MoonPoni)] = WithoutBands(CompletionMaps.MoonPoni),
        [nameof(CompletionMaps.UltraMeleMele)] = WithoutBands(CompletionMaps.UltraMeleMele),
        [nameof(CompletionMaps.UltraAkala)] = WithoutBands(CompletionMaps.UltraAkala),
        [nameof(CompletionMaps.UltraUlaUla)] = WithoutBands(CompletionMaps.UltraUlaUla),
        [nameof(CompletionMaps.UltraMoonUlaUla)] = WithoutBands(CompletionMaps.UltraMoonUlaUla),
        [nameof(CompletionMaps.UltraPoni)] = WithoutBands(CompletionMaps.UltraPoni),
        [nameof(CompletionMaps.UltraSpace)] = WithoutBands(CompletionMaps.UltraSpace),
        [nameof(CompletionMaps.Galar)] = WithoutBands(CompletionMaps.Galar),
        [nameof(CompletionMaps.IsleOfArmor)] = WithoutBands(CompletionMaps.IsleOfArmor),
        [nameof(CompletionMaps.CrownTundra)] = WithoutBands(CompletionMaps.CrownTundra),
        [nameof(CompletionMaps.Hisui)] = WithoutBands(CompletionMaps.Hisui),
        [nameof(CompletionMaps.Paldea)] = WithoutBands(CompletionMaps.Paldea),
        [nameof(CompletionMaps.VioletPaldea)] = WithoutBands(CompletionMaps.VioletPaldea),
        [nameof(CompletionMaps.Septentria)] = WithoutBands(CompletionMaps.Septentria),
        [nameof(CompletionMaps.TerraDome)] = WithoutBands(CompletionMaps.TerraDome),
    };

    /// <summary>Les pastilles d'une carte sans bandes droites : aucune n'est sur une bande.</summary>
    private static Dictionary<string, string?> WithoutBands(CompletionMap map) =>
        map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).ToDictionary(z => z.Zone, string? (_) => null);

    /// <summary>
    /// Pastilles d'Unys de Noire 2 et Blanche 2 : le Mont Foré sur la Route Bardane, la Grotte Cyclopéenne et la Route
    /// Victoire sur les Routes 22 et 23, le Manoir de l'Étrange sur le Mont Renenvers. Sans route : le Chemin Enfoui, la Baie
    /// Vaguelone, la Frégate Plasma et la Réserve Naturelle.
    /// </summary>
    private static Dictionary<string, string?> Unova2Spots() => new()
    {
        ["Veine Souterraine"] = "Route 3", ["Désert Délassant"] = "Route 4", ["Grotte Électrolithe"] = "Route 6",
        ["Grotte Parsemille"] = "Route 6", ["Tour des Cieux"] = "Route 7", ["Mont Foré"] = "Route Bardane",
        ["Tourbière Flocombe"] = "Route 8", ["Centre Commercial"] = "Route 9", ["Route Victoire"] = "Route 23",
        ["Grotte Cyclopéenne"] = "Route 22", ["Autel Abondance"] = "Route 14", ["Bois des Illusions"] = "Route 16",
        ["Labo P2"] = "Chenal 17", ["Grotte Littorale"] = "Chenal 21", ["Manoir de l'Étrange"] = "Mont Renenvers",
        ["Chemin Enfoui"] = null, ["Baie Vaguelone"] = null, ["Frégate Plasma"] = null, ["Réserve Naturelle"] = null,
    };

    /// <summary>
    /// Pastilles de Hoenn de Rubis Oméga et Saphir Alpha. Sans route : l'Île du Sud et l'Atoll de Combat (sur leur île), les
    /// dix lieux des mirages (une rangée dans la mer).
    /// </summary>
    private static Dictionary<string, string?> OrasHoennSpots()
    {
        var spots = new Dictionary<string, string?>
        {
            ["Bois Clémenti"] = "Route 104", ["Grotte de l'Îlot"] = "Chenal 105", ["Grotte Granite"] = "Chenal 106",
            ["Lavandia Sea"] = "Chenal 108", ["Tunnel Mérazon"] = "Route 116", ["Site Météore"] = "Route 114",
            ["Mont Chimnée"] = "Route 112", ["Chemin Ardent"] = "Route 112", ["Sentier Sinuroc"] = "Route 112",
            ["New Lavandia"] = "Route 110", ["Ruines Désert"] = "Route 111", ["Centre Météo"] = "Route 119",
            ["Tombeau Antique"] = "Route 120", ["Grotte Zénith"] = "Route 120", ["Parc Safari"] = "Route 121",
            ["Mont Mémoria"] = "Chenal 122", ["Grotte Tréfonds"] = "Chenal 125", ["Caverne Fondmer"] = "Chenal 128",
            ["Pilier Céleste"] = "Chenal 131", ["Île du Sud"] = null, ["Atoll de Combat"] = null,
        };
        foreach (var mirage in Mirages)
            spots[mirage] = null;
        return spots;
    }

    /// <summary>
    /// Les lieux des mirages de Rubis Oméga et Saphir Alpha, dans l'ordre de leur rangée (une propriété : <see cref="SpotRoutes"/>,
    /// déclaré plus haut, en a besoin à son initialisation).
    /// </summary>
    private static string[] Mirages => ["Île Mirage", "Forêt Mirage", "Grotte Mirage", "Mont Mirage", "Forêt Impénétrable",
        "Grotte Oubliée", "Île de l'Arc", "Grotte Évanescente", "Gouffre Informe", "Plaine sans Nom"];

    /// <summary>Pastilles d'Unys (les mêmes dans Noire et Blanche). Sans route : l'Île Liberté et la Baie Vaguelone, dans la mer.</summary>
    private static Dictionary<string, string?> UnovaSpots() => new()
    {
        ["Veine Souterraine"] = "Route 3", ["Désert Délassant"] = "Route 4", ["Grotte Électrolithe"] = "Route 6",
        ["Grotte Parsemille"] = "Route 6", ["Tour des Cieux"] = "Route 7", ["Mont Foré"] = "Route 7",
        ["Tourbière Flocombe"] = "Route 8", ["Antre d'Entraînement"] = "Route 9", ["Centre Commercial"] = "Route 9",
        ["Route Victoire"] = "Route 10", ["Grotte Cyclopéenne"] = "Route 13", ["Autel Abondance"] = "Route 14",
        ["Bois des Illusions"] = "Route 16", ["Labo P2"] = "Chenal 17", ["Île Liberté"] = null, ["Baie Vaguelone"] = null,
    };

    /// <summary>
    /// Pastilles de Sinnoh : celles des trois jeux, plus celles de Diamant et Perle ou de Platine (<paramref name="more"/>).
    /// Sans route : les îles, dans la mer.
    /// </summary>
    /// <summary>
    /// Les pastilles de Diamant Étincelant et Perle Scintillante : celles de Diamant et Perle sous leurs noms du remake,
    /// sans le Café ni le Grand Lac (aucun objectif), avec la Tour Perdue (Route 209) et le Parc Rosa Rugosa (Route 221).
    /// </summary>
    private static Dictionary<string, string?> BdspSpots()
    {
        var spots = SinnohSpots(("Grotte du Ruinophile", "Route 214"), ("Grotte du Retour", "Route 214"),
            ("Tour Perdue", "Route 209"), ("Parc Rosa Rugosa", "Route 221"));
        foreach (var (old, name) in new[] { ("Entrée Charbourg", "Entrée de Charbourg"), ("Forêt Vestigion", "Forêt de Vestigion"),
            ("Les Éoliennes", "Parc Éolien"), ("Grotte Revêche", "Grotte des Égarés") })
        {
            spots[name] = spots[old];
            spots.Remove(old);
        }
        spots.Remove("Café");
        spots.Remove("Grand Lac");
        return spots;
    }

    private static Dictionary<string, string?> SinnohSpots(params (string Spot, string? Route)[] more)
    {
        var spots = new Dictionary<string, string?>
        {
            ["Lac Vérité"] = "Route 201", ["Entrée Charbourg"] = "Route 203", ["Chemin Rocheux"] = "Route 204",
            ["Forge Fuego"] = "Route 205", ["Forêt Vestigion"] = "Route 205", ["Les Éoliennes"] = "Route 205",
            ["Grotte Revêche"] = "Route 206", ["Café"] = "Route 210",
            ["Manoir Pokémon"] = "Route 212", ["Grand Lac"] = "Route 213", ["Lac Courage"] = "Route 214",
            ["Lac Savoir"] = "Route 217", ["Route Victoire"] = "Chenal 223", ["Mont Abrupt"] = "Route 227",
            ["Île de Fer"] = null, ["Île Pleine Lune"] = null,
        };
        foreach (var (spot, route) in more)
            spots[spot] = route;
        return spots;
    }

    /// <summary>
    /// Pastilles de Hoenn : celles de Rubis et Saphir, plus celles d'Émeraude (<paramref name="more"/>). Sans route : la
    /// Route Victoire, à côté d'Éternara (choix de l'utilisateur), et les îles dans la mer.
    /// </summary>
    private static Dictionary<string, string?> HoennSpots(params (string Spot, string? Route)[] more)
    {
        var spots = new Dictionary<string, string?>
        {
            ["Bois Clémenti"] = "Route 104", ["Grotte Island"] = "Chenal 105", ["Grotte Granite"] = "Chenal 106",
            ["Épave"] = "Chenal 108", ["New Lavandia"] = "Route 110", ["Ruines Désert"] = "Route 111",
            ["Mont Chimnée"] = "Route 112", ["Chemin Ardent"] = "Route 112", ["Sentier Sinuroc"] = "Route 112",
            ["Site Météore"] = "Route 114", ["Tunnel Mérazon"] = "Route 116", ["Grotte Zénith"] = "Route 120",
            ["Tombeau Antique"] = "Route 120", ["Parc Safari"] = "Route 121", ["Mont Mémoria"] = "Chenal 122",
            ["Grotte Tréfonds"] = "Chenal 125", ["Caverne Fondmer"] = "Chenal 128", ["Pilier Céleste"] = "Chenal 131",
            ["Route Victoire"] = null, ["Île du Sud"] = null,
        };
        foreach (var (spot, route) in more)
            spots[spot] = route;
        return spots;
    }

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_SpotsInTheMiddleOfTheirRoute_TouchingNothingElse(string name)
    {
        var map = Maps[name];
        var outer = CompletionMapZone.SpotRadius + 0.08;
        var routes = SpotRoutes[name];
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
                Assert.True(route.Label.Length == 0 || Math.Abs(route.LabelX - cx) + Math.Abs(route.LabelY - cy) >= outer + 0.3, $"{spot.Zone} couvre le numéro de {own}");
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
            var label = Label(spot, NameScale(map));
            Assert.True(label.X >= map.Left && label.Right <= map.Left + map.Width && label.Y >= map.Top, $"{spot.Zone} : nom coupé");
            Assert.All(map.Zones.Where(z => z.Shape == CompletionMapShape.Town), t =>
                Assert.False(label.Overlaps(Square(t, 0.08)) || label.Overlaps(Label(t, NameScale(map))), $"Le nom de {spot.Zone} couvre {t.Zone}"));
        }
    }

    [Theory]
    [MemberData(nameof(MapNames))]
    public void Maps_TownNamesNextToTheirSquare_OnNoRouteTownOrSpot(string name)
    {
        var map = Maps[name];
        var others = RoutesAndTowns(map).Concat(map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).Select(z =>
            new Box(z.Zone, z.Points[0] - 0.36, z.Points[1] - 0.36, z.Points[0] + 0.36, z.Points[1] + 0.36))).Concat(RoadBoxes(map)).ToList();
        var labels = new List<Box>();
        foreach (var town in map.Zones.Where(z => z.Shape == CompletionMapShape.Town))
        {
            var square = Square(town, 0);
            // Collé au carré : à 0,12 de son bord, au plus (la moitié de la hauteur du nom en plus, au-dessus ou en dessous ;
            // un nom plus grand, plus haut)
            var dx = Math.Max(Math.Max(square.X - town.LabelX, 0), town.LabelX - square.Right);
            var dy = Math.Max(Math.Max(square.Y - town.LabelY, 0), town.LabelY - square.Bottom);
            Assert.True(dx <= 0.12 + 1e-9 && dy <= 0.12 + 0.2 * NameScale(map) + 1e-9, $"{town.Zone} : nom loin de son carré");
            var label = Label(town, NameScale(map));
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
    [InlineData("Centre Pokémon, œuf", "Centre Pokémon", "œuf")] // 2e génération
    [InlineData("Centre Pokémon, distribution", "Centre Pokémon", "distribution")]
    [InlineData("sous-sol 2, le vendredi", "Sous-sol 2", "le vendredi")]
    [InlineData("autel, GS Ball", "Autel", "GS Ball")]
    [InlineData("chromatique", "Argenta", "chromatique")]
    [InlineData("errant dans Johto", "Argenta", "errant dans Johto")]
    [InlineData("Fratrie des sept jours", "Argenta", "Fratrie des sept jours")]
    [InlineData("Devon SARL, fossile", "Devon SARL", "fossile")] // 3e génération
    [InlineData("errant dans Hoenn", "Argenta", "errant dans Hoenn")]
    [InlineData("Maître des capacités", "Argenta", "Maître des capacités")]
    [InlineData("femme du Maître des Baies", "Argenta", "femme du Maître des Baies")]
    [InlineData("Ticket Éon", "Argenta", "Ticket Éon")]
    [InlineData("Maison des Pièges, épreuve 7", "Maison des Pièges", "épreuve 7")]
    [InlineData("maison de Pierre Rochard, cadeau", "Maison de Pierre Rochard", "cadeau")]
    [InlineData("Centre Pokémon, acheté", "Centre Pokémon", "acheté")]
    [InlineData("Labo Pokémon, Vieil Ambre", "Labo Pokémon", "Vieil Ambre")]
    [InlineData("errant dans Kanto", "Argenta", "errant dans Kanto")]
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

    [Fact]
    public void ZoneSteps_OfGoldSilver_TheBuildingsOfATown_FloorsGoingUp()
    {
        var steps = Gen2CompletionData.GoldSilver.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        var goldenrod = CompletionMaps.ZoneSteps(CompletionMaps.Johto, steps, "Doublonville");
        // Dans chaque section : la Tour Radio, puis son rez-de-chaussée et ses étages en montant, à la suite ; le Centre
        // commercial, son sous-sol après ses étages
        foreach (var section in goldenrod.GroupBy(s => s.Section))
        {
            var zones = section.Select(s => s.Zone).Distinct().ToList();
            var radio = zones.Where(z => z.StartsWith("Tour Radio", StringComparison.Ordinal)).ToList();
            if (radio.Count == 0)
                continue;
            Assert.Equal(radio.Count, zones.IndexOf(radio[^1]) - zones.IndexOf(radio[0]) + 1);
            Assert.Equal(radio.OrderBy(z => CompletionMaps.Building(z).Level), radio);
        }
        var trainers = goldenrod.Where(s => s.Section == CompletionSection.Trainers).Select(s => s.Zone).Distinct().ToList();
        Assert.Equal(["Tour Radio, rez-de-chaussée", "Tour Radio, 1er étage", "Tour Radio, 2e étage", "Tour Radio, 3e étage",
            "Tour Radio, 4e étage"],
            trainers.Where(z => z.StartsWith("Tour Radio", StringComparison.Ordinal)));
        var items = goldenrod.Where(s => s.Section == CompletionSection.Items).Select(s => s.Zone).Distinct().ToList();
        Assert.True(items.IndexOf("Centre commercial, sous-sol 1") > items.IndexOf("Centre commercial, 4e étage")
            || !items.Contains("Centre commercial, 4e étage"));
        Assert.Equal(("Tour Radio", 4), CompletionMaps.Building("Tour Radio, 2e étage"));
        Assert.Equal(("Arène", 0), CompletionMaps.Building("Arène"));
        Assert.Equal(("", 0), CompletionMaps.Building(null));
        // Rosalia : la ville, puis la Tour Cendrée et la Tour Ferraille, des catégories
        var ecruteak = CompletionMaps.ZoneSteps(CompletionMaps.Johto, steps, "Rosalia");
        Assert.Equal(["Tour Cendrée", "Tour Ferraille"], ecruteak.Select(s => s.Zone).Where(z => z.StartsWith("Tour", StringComparison.Ordinal)).Distinct());
        Assert.Equal("Tour Ferraille", ecruteak[^1].Zone);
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
    public void Slug_UnknownIsIgnored()
    {
        Assert.Equal("tourb-iles", CompletionMaps.Slug("Tourb'Îles"));
        Assert.Null(CompletionMaps.FromSlug(CompletionMaps.Kanto, "atlantide"));
        Assert.Null(CompletionMaps.FromSlug(CompletionMaps.Kanto, null));
    }
    /// <summary>Les tables de Soleil et de Lune et leurs quatre cartes.</summary>
    private static (CompletionRow[] Rows, IReadOnlyList<CompletionMap> Maps) Alola(string table) => table == nameof(Gen7CompletionData.Moon)
        ? (Gen7CompletionData.Moon, CompletionMaps.For(LivingDexGame.Moon))
        : (Gen7CompletionData.Sun, CompletionMaps.For(LivingDexGame.Sun));

    [Theory]
    [InlineData(nameof(Gen7CompletionData.Sun))]
    [InlineData(nameof(Gen7CompletionData.Moon))]
    public void Alola_HasEveryPlaceOfTheTables_EachOnOneIslandOnly_TheActivitiesAtTheirPlace(string table)
    {
        var (rows, maps) = Alola(table);
        Assert.Equal(["Mele-Mele", "Akala", "Ula-Ula", "Poni"], maps.Select(m => m.Name));
        var placed = maps.SelectMany(m => m.Zones.Select(z => z.Zone).Concat(m.Inside.Select(i => i.Zone))).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count()); // chaque lieu sur une seule île
        Assert.All(maps, m => Assert.Empty(m.Inside.Select(i => i.Zone).Intersect(m.Zones.Select(z => z.Zone))));
        Assert.All(maps, m => Assert.All(m.Inside, i => Assert.Contains(i.Parent, m.Zones.Select(z => z.Zone))));
        // Sur aucune carte : les distributions (« Alola »), les dresseurs sans lieu, l'Ultra-Dimension ; les activités vont
        // au lieu de leur précision (choix de l'utilisateur)
        Assert.Equal(["Alola", "Lieu inconnu", "Scanner des Îles", "Ultra-Abysses", "Zygarde"],
            rows.Select(r => r.Zone).Distinct().Except(placed).Order(StringComparer.Ordinal));
        var activities = rows.Where(r => r.Zone is "Zygarde" or "Scanner des Îles")
            .Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        Assert.Equal(128, activities.Count);
        Assert.All(activities, s => Assert.Single(maps, m => m.Located(s) != s)); // chacune sur une île
        // Chaque lieu de la carte a des objectifs
        var areas = maps.SelectMany(m => CompletionMaps.Areas(m, rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)))).ToList();
        Assert.Empty(areas.Where(a => a.Total == 0).Select(a => a.Zone.Zone));
        // Les routes 1 à 17 en courbes numérotées ; les lieux de passage en chemins sans numéro
        Assert.Equal(Enumerable.Range(1, 17), maps.SelectMany(m => m.Zones).Where(z => z.Shape == CompletionMapShape.Road && z.Label.Length > 0)
            .Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Contains(maps[0].Zones, z => z.Zone == "Abords d'Ekaeka" && z.Shape == CompletionMapShape.Road && z.Label.Length == 0);
        Assert.Equal(9, maps[3].Zones.Count(z => z.Shape == CompletionMapShape.Road)); // Poni : des chemins seulement
        // L'autel et le lac de la version
        var altar = table == nameof(Gen7CompletionData.Moon) ? "Autel de la Lune" : "Autel du Soleil";
        Assert.Equal(CompletionMapShape.Spot, maps[3].Zones.Single(z => z.Zone == altar).Shape);
        Assert.Equal("Colline Dicarat", maps[0].Parent("Caldeira Toutofon"));
        Assert.Equal("Mont Hokulani", maps[2].Parent("Observatoire"));
    }

    [Theory]
    [InlineData(nameof(Gen7CompletionData.UltraSun))]
    [InlineData(nameof(Gen7CompletionData.UltraMoon))]
    public void UltraAlola_HasEveryPlaceOfTheTables_TheUltraSpaceOnAFifthMap(string table)
    {
        var moon = table == nameof(Gen7CompletionData.UltraMoon);
        var rows = moon ? Gen7CompletionData.UltraMoon : Gen7CompletionData.UltraSun;
        var maps = CompletionMaps.For(moon ? LivingDexGame.UltraMoon : LivingDexGame.UltraSun);
        Assert.Equal(["Mele-Mele", "Akala", "Ula-Ula", "Poni", "Ultra-Dimension"], maps.Select(m => m.Name));
        var placed = maps.SelectMany(m => m.Zones.Select(z => z.Zone).Concat(m.Inside.Select(i => i.Zone))).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count()); // chaque lieu sur une seule carte
        Assert.All(maps, m => Assert.All(m.Inside, i => Assert.Contains(i.Parent, m.Zones.Select(z => z.Zone))));
        // Sur aucune carte : les distributions, les dresseurs sans lieu ; les activités à leur lieu
        Assert.Equal(["Alola", "Lieu inconnu", "Scanner des Îles", "Zygarde"],
            rows.Select(r => r.Zone).Distinct().Except(placed).Order(StringComparer.Ordinal));
        // Sans objectif : les Abords d'Ekaeka (rangés dans la Route 1 en Ultra : un chemin gris, choix de l'utilisateur)
        var steps = rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        Assert.Equal(["Abords d'Ekaeka"], maps.SelectMany(m => CompletionMaps.Areas(m, steps)).Where(a => a.Total == 0).Select(a => a.Zone.Zone));
        // Les nouveautés d'Ultra ; les lacs de la version ; les deux autels
        Assert.Equal("Plage Big Wave", maps[0].Parent("Grotte de la Plage"));
        Assert.Equal("Paradis Æther", maps[0].Parent("Château Rocket"));
        Assert.Contains(maps[1].Zones, z => z.Zone == "Plaine des Pikachu");
        Assert.Equal(moon ? ["Lac du Halo Solaire"] : ["Lac du Halo Solaire", "Lac du Halo Lunaire"],
            maps[2].Zones.Where(z => z.Zone.StartsWith("Lac du Halo", StringComparison.Ordinal)).Select(z => z.Zone));
        Assert.Equal(2, maps[3].Zones.Count(z => z.Zone.StartsWith("Autel", StringComparison.Ordinal)));
        Assert.NotSame(CompletionMaps.MeleMele.Land, maps[0].Land); // la côte d'Ultra
        // L'Ultra-Dimension : huit pastilles, fond violet nuit et noms écrits
        Assert.True(maps[4].Space);
        Assert.Equal(8, maps[4].Zones.Count(z => z.Shape == CompletionMapShape.Spot));
        Assert.Same(maps[4], CompletionMaps.Open(maps, "ultra-dimension", null));
    }

    [Fact]
    public void Alola_Moon_TheLakeOfItsVersion_TheTmOfTheSunneLakeInIt()
    {
        var map = CompletionMaps.MoonUlaUla;
        Assert.Contains(map.Zones, z => z.Zone == "Lac du Halo Lunaire");
        Assert.DoesNotContain(map.Zones, z => z.Zone == "Lac du Halo Solaire");
        Assert.Equal("Lac du Halo Lunaire", map.Parent("Lac du Halo Solaire")); // la CT, rangée sous ce nom dans la table de Lune
        Assert.Contains(CompletionMaps.UlaUla.Zones, z => z.Zone == "Lac du Halo Solaire");
        Assert.Equal(CompletionMaps.UlaUla.Left, map.Left);
    }

    [Fact]
    public void ZoneSteps_OfSun_ZygardeAndTheScannerAtTheirPlace_TheKindsOfAlola()
    {
        var steps = Gen7CompletionData.Sun.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        var map = CompletionMaps.MeleMele;
        // Route 1 : ses cellules de Zygarde, le moment de la journée pour précision
        var route1 = CompletionMaps.ZoneSteps(map, steps, "Route 1");
        var cell = route1.Single(s => s.Label == "Cellule Zygarde n° 3");
        Assert.Equal(("Route 1", "jour", CompletionSection.Quests), (cell.Zone, cell.Detail, cell.Section));
        Assert.Contains(route1, s => s.Label == "Cellule Zygarde n° 13" && s.Detail is null);
        // Lili'i : le Cœur de Zygarde de la maison de Pectorius, un sous-lieu
        Assert.Contains(CompletionMaps.ZoneSteps(map, steps, "Lili'i"), s => s.Label == "Cœur de Zygarde n° 2" && s.Zone == "Maison de Pectorius");
        // Colline Dicarat : le Scanner des Îles (le jour de la semaine), puis la Caldeira Toutofon, une catégorie
        var hill = CompletionMaps.ZoneSteps(map, steps, "Colline Dicarat");
        Assert.Contains(hill, s => s.Label == "Capturer Solochi" && s.Detail == "mardi");
        Assert.Equal("Caldeira Toutofon", hill[^1].Zone);
        // L'Observatoire, dans le Mont Hokulani d'Ula-Ula : sa cellule de Zygarde y va aussi
        Assert.Contains(CompletionMaps.ZoneSteps(CompletionMaps.UlaUla, steps, "Mont Hokulani"), s => s.Label == "Cellule Zygarde n° 57" && s.Zone == "Observatoire");
        // Un lieu des activités d'une autre île n'est pas sur celle-ci
        Assert.DoesNotContain(CompletionMaps.ZoneSteps(map, steps, "Route 1"), s => s.Label == "Cellule Zygarde n° 15");
        // Des natures, pas des sous-lieux : les cristaux Z et qui les donne, le jour, l'œuf de la Garderie
        foreach (var kind in AlolaKinds)
            Assert.Equal((null, kind), CompletionMaps.SplitDetail(kind));
        Assert.Equal(("Laboratoire des Fossiles", "caché"), CompletionMaps.SplitDetail("Laboratoire des Fossiles, caché"));
    }

    private static readonly string[] AlolaKinds = ["Poussée Mackogneur, cristal Z", "starter, ou Tili après la Ligue, cristal Z", "nuit",
        "dimanche", "Œuf, Garderie", "ou Parc de Malié"];

    [Fact]
    public void Curve_PassesThroughEachPoint_WithADecimalPoint()
    {
        var route4 = CompletionMaps.Akala.Zones.Single(z => z.Zone == "Route 4");
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            // Ho'ohale, deux points, Ohana : un morceau de courbe par point, qui finit sur lui
            Assert.Equal("M 9.2 18.7 C 9.3 18.383 9.4 17.333 9.8 16.8 C 10.2 16.267 11.217 16.008 11.6 15.5 C 11.983 14.992 12.017 14.042 12.1 13.75",
                route4.Path);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
        // Son numéro à la moitié de sa longueur
        Assert.Equal((10.63, 16.2), (Math.Round(route4.LabelX, 2), Math.Round(route4.LabelY, 2)));
        Assert.Equal((5.5, 0.0), CompletionMaps.Halfway([(0, 0), (10, 0), (10, 1)]));
    }

    [Theory]
    [MemberData(nameof(CurvedMapNames))]
    public void Maps_CurvedRoads_EndAtATownASpotOrAnotherRoad_TouchNothingElse(string name)
    {
        var map = Maps[name];
        var roads = map.Zones.Where(z => z.Shape == CompletionMapShape.Road).ToList();
        var towns = map.Zones.Where(z => z.Shape == CompletionMapShape.Town).ToList();
        var spots = map.Zones.Where(z => z.Shape == CompletionMapShape.Spot).ToList();
        const double Half = CompletionMapZone.RoadWidth / 2 + 0.08; // avec le bord sombre
        var loose = new List<string>();
        foreach (var road in roads)
        {
            var points = road.Points.Chunk(2).Select(c => (X: c[0], Y: c[1])).ToList();
            var ends = new[] { points[0], points[^1] };
            // Chaque bout : le milieu d'une ville, le centre d'une pastille, ou un point d'une autre route (pas de bout dans le
            // vide), sauf les bouts voulus (CurvedDeadEnds)
            loose.AddRange(ends.Where(end => !towns.Any(t => Same(Centre(t), end)) && !spots.Any(s => Same((s.Points[0], s.Points[1]), end))
                && !roads.Any(r => r != road && r.Points.Chunk(2).Any(c => Same((c[0], c[1]), end)))).Select(_ => road.Zone));
            var samples = Samples(road);
            // Elle ne passe sur aucune pastille ni aucune ville où elle ne finit pas (une pastille peut être posée sur un de ses
            // points : le Mont Ardent sur la Route 12)
            foreach (var spot in spots.Where(s => !points.Any(e => Same((s.Points[0], s.Points[1]), e))))
                Assert.True(samples.Min(p => Distance(p, (spot.Points[0], spot.Points[1]))) >= CompletionMapZone.SpotRadius + 0.08 + Half - 1e-9,
                    $"{road.Zone} touche {spot.Zone}");
            foreach (var town in towns.Where(t => !ends.Any(e => Same(Centre(t), e))))
                Assert.False(samples.Any(p => Inside(Square(town, 0.08 + Half), p)), $"{road.Zone} passe sur {town.Zone}");
            // Son numéro : dans la carte, sur aucune pastille ni aucune ville
            if (road.Label.Length > 0)
            {
                var label = (road.LabelX, road.LabelY);
                Assert.All(spots, s => Assert.True(Distance(label, (s.Points[0], s.Points[1])) >= 0.7, $"Le numéro de {road.Zone} est sous {s.Zone}"));
                Assert.All(towns, t => Assert.False(Inside(Square(t, 0.3), label), $"Le numéro de {road.Zone} est sous {t.Zone}"));
            }
        }
        Assert.Equal(CurvedDeadEnds.GetValueOrDefault(name, []), loose);
        // Deux routes ne se couvrent pas, sauf là où elles se rejoignent (une ville, une pastille ou un point commun)
        var joints = roads.SelectMany(r => r.Points.Chunk(2).Select(c => (X: c[0], Y: c[1]))).GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key)
            .Concat(towns.Select(Centre)).Concat(spots.Select(s => (X: s.Points[0], Y: s.Points[1]))).ToList();
        foreach (var a in roads)
            foreach (var b in roads.Where(b => string.CompareOrdinal(b.Zone, a.Zone) > 0))
            {
                var near = Samples(a).Where(p => joints.All(j => Distance(p, j) > 1.2))
                    .Any(p => Samples(b).Any(q => Distance(p, q) < 2 * Half));
                Assert.False(near, $"{a.Zone} passe sur {b.Zone}");
            }
    }

    /// <summary>
    /// Bouts de route en courbe qui ne mènent à rien, carte par carte : la Plage Hano-Hano (un chemin qui finit sur la plage) ;
    /// à Galar, la Route 2 (au labo de Magnolia) et la Route 10 (à la gare de White Hill), qui ne sont pas des lieux des tables.
    /// </summary>
    private static readonly Dictionary<string, string[]> CurvedDeadEnds = new()
    {
        [nameof(CompletionMaps.Akala)] = ["Plage Hano-Hano"],
        [nameof(CompletionMaps.UltraAkala)] = ["Plage Hano-Hano"],
        [nameof(CompletionMaps.Galar)] = ["Route 2", "Route 10"],
    };

    /// <summary>Les cartes qui ont des surfaces (zones ouvertes ou de mer), par leur nom dans les théories.</summary>
    public static TheoryData<string> SurfaceMapNames => [.. Maps.Where(m => m.Value.Zones.Any(z => z.IsSurface)).Select(m => m.Key)];

    /// <summary>Surfaces posées sur une autre (une île dans un lac), carte par carte : dessinées après elle, entières dedans.</summary>
    private static readonly Dictionary<string, (string Inner, string Outer)[]> SurfaceIslands = new()
    {
        [nameof(CompletionMaps.Galar)] = [("Œil du Lac", "Lac Coupenotte Est")],
        [nameof(CompletionMaps.CrownTundra)] = [("Cimetière Ancien", "Repos du Géant"), ("Butte du Dynarbre", "Lac Poké Ball")],
        // Le fond du Cratère (la Zone Zéro) posé sur son disque
        [nameof(CompletionMaps.Paldea)] = [("Zone Zéro", "Cratère de Paldea")],
        [nameof(CompletionMaps.VioletPaldea)] = [("Zone Zéro", "Cratère de Paldea")],
    };

    [Theory]
    [MemberData(nameof(SurfaceMapNames))]
    public void Maps_Surfaces_NeverOverlap_ButAnIslandInsideItsLake(string name)
    {
        var map = Maps[name];
        var surfaces = map.Zones.Where(z => z.IsSurface).ToList();
        var islands = SurfaceIslands.GetValueOrDefault(name, []);
        // Des points tous les dixièmes de case (décalés d'un vingtième : jamais sur un bord commun)
        var grid = Enumerable.Range(0, map.Width * 10).SelectMany(i => Enumerable.Range(0, map.Height * 10)
            .Select(j => (X: map.Left + i / 10.0 + 0.05, Y: map.Top + j / 10.0 + 0.05))).ToList();
        var inside = surfaces.ToDictionary(z => z.Zone, z => grid.Where(p => InPolygon(z.Points, p)).ToHashSet());
        Assert.All(inside, i => Assert.NotEmpty(i.Value)); // chacune dans la partie montrée
        foreach (var a in surfaces)
            foreach (var b in surfaces.Where(b => b.Shape == a.Shape && string.CompareOrdinal(b.Zone, a.Zone) > 0))
            {
                var island = islands.FirstOrDefault(i => (i.Inner == a.Zone && i.Outer == b.Zone) || (i.Inner == b.Zone && i.Outer == a.Zone));
                if (island.Inner is null)
                    Assert.False(inside[a.Zone].Overlaps(inside[b.Zone]), $"{a.Zone} couvre {b.Zone}");
                else
                {
                    Assert.Subset(inside[island.Outer], inside[island.Inner]);
                    Assert.True(map.Zones.ToList().IndexOf(map.Zones.Single(z => z.Zone == island.Inner))
                        > map.Zones.ToList().IndexOf(map.Zones.Single(z => z.Zone == island.Outer)), $"{island.Inner} dessinée sous son lac");
                }
            }
        // Le nom (au survol) dans la surface, dans la carte, sur aucune autre (une île posée dessus)
        Assert.All(surfaces, z => Assert.True(InPolygon(z.Points, (z.LabelX, z.LabelY)) && z.LabelY >= map.Top && z.LabelY <= map.Top + map.Height, z.Zone));
        // Le nom d'une zone ouverte sur la terre, celui d'une mer en mer (sinon la côte le coupe, ou la terre le cache)
        Assert.All(surfaces, z => Assert.True(OnLand(map, (z.LabelX, z.LabelY)) == (z.Shape == CompletionMapShape.Area),
            $"Le nom de {z.Zone} est {(z.Shape == CompletionMapShape.Area ? "en mer" : "sur la terre")}"));
        // Celui d'une mer, dessiné sous la terre, en mer sur toute sa largeur (0,18 case par lettre)
        Assert.All(surfaces.Where(z => z.Shape == CompletionMapShape.Water), z =>
            Assert.False(Enumerable.Range(0, 11).Select(k => (z.LabelX + (k / 10.0 - 0.5) * z.Label.Length * 0.18 * NameScale(map), z.LabelY)).Any(p => OnLand(map, p)),
                $"Le nom de {z.Zone} passe sous la terre"));
        foreach (var z in surfaces)
            foreach (var other in surfaces.Where(o => o != z && o.Shape == z.Shape && !islands.Contains((z.Zone, o.Zone))))
                Assert.False(InPolygon(other.Points, (z.LabelX, z.LabelY - 0.16)) || InPolygon(other.Points, (z.LabelX, z.LabelY + 0.16)),
                    $"Le nom de {z.Zone} est sur {other.Zone}");
    }

    /// <summary>Un point sur la terre de la carte : dans un nombre impair de ses contours (« evenodd » : un lac est un trou).</summary>
    private static bool OnLand(CompletionMap map, (double X, double Y) p) =>
        map.Land.SelectMany(path => path.Split('M', StringSplitOptions.RemoveEmptyEntries))
            .Select(loop => loop.Replace("L", " ", StringComparison.Ordinal).Replace("Z", " ", StringComparison.Ordinal)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray())
            .Count(loop => InPolygon(loop, p)) % 2 == 1;

    /// <summary>Un point dans un polygone (x, y à la suite) : nombre impair de côtés croisés par la demi-droite vers la droite.</summary>
    private static bool InPolygon(double[] points, (double X, double Y) p)
    {
        var v = points.Chunk(2).ToArray();
        var inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            if ((v[i][1] > p.Y) != (v[j][1] > p.Y) && p.X < (v[j][0] - v[i][0]) * (p.Y - v[i][1]) / (v[j][1] - v[i][1]) + v[i][0])
                inside = !inside;
        return inside;
    }

    [Fact]
    public void Surface_PolygonPath_LabelAtItsCentroid()
    {
        var plain = CompletionMaps.IsleOfArmor.Zones.Single(z => z.Zone == "Îlot Calméole");
        Assert.Equal(CompletionMapShape.Area, plain.Shape);
        Assert.Equal("M 10.3 8.3 L 12.7 8.3 L 12.7 10.6 L 10.3 10.6 Z", plain.Path);
        Assert.Equal((11.5, 9.45), (Math.Round(plain.LabelX, 3), Math.Round(plain.LabelY, 3)));
        Assert.True(plain.IsSurface);
        Assert.Equal(CompletionMapShape.Water, CompletionMaps.IsleOfArmor.Zones.Single(z => z.Zone == "Mer Calméole").Shape);
        Assert.False(CompletionMaps.Galar.Zones.Single(z => z.Zone == "Route 1").IsSurface);
        // Le centre de la surface, pas la moyenne de ses sommets (un L : beaucoup de sommets dans le coin)
        Assert.Equal((1.5, 1.5), CompletionMaps.Centroid([(0, 0), (3, 0), (3, 3), (0, 3)]));
        var (x, y) = CompletionMaps.Centroid([(0, 0), (4, 0), (4, 1), (1, 1), (1, 4), (0, 4)]);
        Assert.Equal((Math.Round(9.5 / 7, 9), Math.Round(9.5 / 7, 9)), (Math.Round(x, 9), Math.Round(y, 9))); // pas la moyenne des sommets : (5/3, 5/3)
    }

    [Theory]
    [InlineData(nameof(Gen8CompletionData.Sword))]
    [InlineData(nameof(Gen8CompletionData.Shield))]
    public void SwordShield_HaveEveryPlaceOfTheTables_EachOnOneMapOnly_TheDiglettAtTheirPlace(string table)
    {
        var rows = table == nameof(Gen8CompletionData.Sword) ? Gen8CompletionData.Sword : Gen8CompletionData.Shield;
        var maps = CompletionMaps.For(table == nameof(Gen8CompletionData.Sword) ? LivingDexGame.Sword : LivingDexGame.Shield);
        Assert.Equal(["Carte de Galar", "Carte de l'Isolarmure", "Carte de Couronneige"], maps.Select(m => m.Title));
        var placed = maps.SelectMany(m => m.Zones.Select(z => z.Zone).Concat(m.Inside.Select(i => i.Zone))).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count()); // chaque lieu sur une seule carte
        Assert.All(maps, m => Assert.All(m.Inside, i => Assert.Contains(i.Parent, m.Zones.Select(z => z.Zone))));
        // Sur aucune carte : les raids de tous les antres (« Terres Sauvages »), Artikodin (« Couronneige », au hasard) ;
        // le Taupiqueur d'Alola va à la zone de sa précision
        Assert.Equal(["Couronneige", "Taupiqueur d'Alola", "Terres Sauvages"],
            rows.Select(r => r.Zone).Distinct().Except(placed).Order(StringComparer.Ordinal));
        var diglett = rows.Where(r => r.Zone == "Taupiqueur d'Alola")
            .Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        Assert.Equal(149, diglett.Count);
        Assert.All(diglett, s => Assert.NotEqual(s, maps[1].Located(s))); // tous sur l'Isolarmure
        Assert.Equal("Plaine Salutation", maps[1].Parent("Dojo de la Maîtrise"));
        Assert.Equal("Lagune Circulaire", maps[1].Parent("Isolarmure")); // Sulfura, autour de la Lagune Circulaire
        Assert.Equal("Plateau Beau-Gant", maps[2].Parent("Grand Antre Dynamax"));
        Assert.Equal("Repos du Géant", maps[2].Parent("Ruines de Fer"));
        // Gris (aucun objectif) : les zones des Terres Sauvages hors des tables et le Tunnel de la Route 9 ; Galar défile
        var steps = rows.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, "", CompletionState.Missing)).ToList();
        Assert.Equal(["Bois de Clairjour", "Lac Coupenotte Est", "Lac Coupenotte Ouest", "Lac Milobellus Sud", "Miroir du Géant",
            "Plaine Rocheuse", "Plateau de Kickenham", "Tunnel de la Route 9"],
            maps.SelectMany(m => CompletionMaps.Areas(m, steps)).Where(a => a.Total == 0).Select(a => a.Zone.Zone).Order(StringComparer.Ordinal));
        Assert.Equal([true, false, false], maps.Select(m => m.Scroll));
        Assert.Equal(Enumerable.Range(1, 10), maps[0].Zones.Where(z => z.Shape == CompletionMapShape.Road && z.Label.Length > 0)
            .Select(z => int.Parse(z.Label, CultureInfo.InvariantCulture)).Order());
        Assert.Equal(11, maps[0].Zones.Count(z => z.Shape == CompletionMapShape.Town));
    }

    [Fact]
    public void ZoneSteps_OfSword_TheVersionTmsOfTheGymsInTheirTown_TheKindsOfGalar()
    {
        var steps = Gen8CompletionData.Sword.Select(r => new CompletionStep(r.Section, r.Zone, r.Detail, r.Label ?? "", CompletionState.Missing)).ToList();
        var oldChister = CompletionMaps.ZoneSteps(CompletionMaps.Galar, steps, "Old Chister");
        // Les étapes de la ville, puis une catégorie par lieu dedans, dans l'ordre d'Inside
        Assert.Equal(["Stade d'Old Chister", "Arène d'Old Chister", "Toit d'Old Chister"],
            oldChister.Select(s => s.Zone).Distinct().TakeLast(3));
        Assert.Contains(oldChister, s => s.Zone == "Arène d'Old Chister" && s.Detail == "Épée, ou Corrifey (Bouclier)");
        Assert.Equal((null, "Épée, ou Corrifey (Bouclier)"), CompletionMaps.SplitDetail("Épée, ou Corrifey (Bouclier)"));
        Assert.Equal(("Garderie", "cadeau"), CompletionMaps.SplitDetail("Garderie, cadeau"));
        Assert.Equal((null, "sauvegarde de Let's Go, Pikachu"), CompletionMaps.SplitDetail("sauvegarde de Let's Go, Pikachu"));
        // Le Taupiqueur d'Alola à sa zone de l'Isolarmure, sans précision
        var plain = CompletionMaps.ZoneSteps(CompletionMaps.IsleOfArmor, steps, "Plaine Salutation");
        Assert.Equal(18, plain.Count(s => s.Label.StartsWith("Taupiqueur d'Alola", StringComparison.Ordinal)));
    }

    private static (double X, double Y) Centre(CompletionMapZone town) => (town.Points[0] + 0.5, town.Points[1] + 0.5);

    private static bool Same((double X, double Y) a, (double X, double Y) b) => Distance(a, b) < 1e-9;

    private static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static bool Inside(Box box, (double X, double Y) p) => p.X >= box.X && p.X <= box.Right && p.Y >= box.Y && p.Y <= box.Bottom;

    /// <summary>Points de la courbe d'une route, lus dans son tracé SVG (« M x y C x1 y1 x2 y2 x y … »), tous les vingtièmes de morceau.</summary>
    private static List<(double X, double Y)> Samples(CompletionMapZone road)
    {
        var n = road.Path.Split(' ').Where(w => w is not ("M" or "C")).Select(w => double.Parse(w, CultureInfo.InvariantCulture)).ToArray();
        var points = new List<(double X, double Y)> { (n[0], n[1]) };
        for (var i = 2; i + 5 < n.Length; i += 6)
            for (var k = 1; k <= 20; k++)
            {
                var t = k / 20.0;
                double At(int c) => Math.Pow(1 - t, 3) * n[i - 2 + c] + 3 * Math.Pow(1 - t, 2) * t * n[i + c] + 3 * (1 - t) * t * t * n[i + 2 + c] + t * t * t * n[i + 4 + c];
                points.Add((At(0), At(1)));
            }
        return points;
    }

    /// <summary>Les routes en courbes, en petits carrés le long de leur tracé (leur largeur et leur bord sombre).</summary>
    private static IEnumerable<Box> RoadBoxes(CompletionMap map)
    {
        const double Half = CompletionMapZone.RoadWidth / 2 + 0.08;
        return map.Zones.Where(z => z.Shape == CompletionMapShape.Road)
            .SelectMany(z => Samples(z).Select(p => new Box(z.Zone, p.X - Half, p.Y - Half, p.X + Half, p.Y + Half)));
    }
}

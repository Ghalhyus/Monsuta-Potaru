using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Médailles du Pokémon Global Link de X / Y et de Rubis Oméga / Saphir Alpha, dans les quêtes annexes (un lieu par
/// catégorie, une étape par palier). Le jeu ne les garde pas : le PGL les déduisait de la sauvegarde, comme ici. Noms et
/// conditions : Pokébip (« Médailles » de X / Y et de Rubis Oméga / Saphir Alpha) ; seuils des médailles « souvent »
/// ou « beaucoup » : Poképédia (« Médaille », X / Y ; repris pour les mêmes médailles de Rubis Oméga / Saphir Alpha). Seulement celles qui laissent une trace (compteurs du jeu, Pokédex, drapeaux) :
/// voir <c>docs/claude/completion.md</c>, « Médailles du PGL ».
/// </summary>
/// <remarks>
/// Conditions (lues par <see cref="Test"/>) :
/// <list type="bullet">
/// <item>« RC:i:n » : compteur i du jeu (<see cref="RecordBlock6"/>) au moins à n ; « RC:i/j:n » : leur somme ;</item>
/// <item>« HF:n » : n entrées au Panthéon ; « MS:s:n » : meilleure série de n victoires à la Maison de Combat, style s
/// (<see cref="BattleStyle6"/>), en normal ou en Super ; « OP » : les 17 O-Aura de base ; « SR:n » : n épreuves
/// du Super Training avec un record ; « SY:n » : n points de Style (X / Y, Illumis) ;</item>
/// <item>« PD:dex » : Pokédex complet (capturés, sans les Pokémon fabuleux) ; « PD:dex:t » : tous ceux du type t
/// (<see cref="MoveType"/>) ; dex : K1, K2, K3 (Kalos Centre, Côtes, Montagnes), K (Kalos), H (Hoenn), N (national).</item>
/// </list>
/// </remarks>
public static class Gen6Medals
{
    private const string Adventure = "Médailles : Aventure";
    private const string Battle = "Médailles : Combat";
    private const string Fun = "Médailles : Passe-temps";

    /// <summary>Types dans l'ordre des médailles « Collectionneur » (A-006 à A-023).</summary>
    private static readonly (string Name, MoveType Type)[] Types =
    [
        ("Normal", MoveType.Normal), ("Feu", MoveType.Fire), ("Eau", MoveType.Water), ("Électrik", MoveType.Electric),
        ("Plante", MoveType.Grass), ("Glace", MoveType.Ice), ("Combat", MoveType.Fighting), ("Poison", MoveType.Poison),
        ("Sol", MoveType.Ground), ("Vol", MoveType.Flying), ("Psy", MoveType.Psychic), ("Insecte", MoveType.Bug),
        ("Roche", MoveType.Rock), ("Spectre", MoveType.Ghost), ("Dragon", MoveType.Dragon), ("Ténèbres", MoveType.Dark),
        ("Acier", MoveType.Steel), ("Fée", MoveType.Fairy),
    ];

    /// <summary>Titres du Château de Combat, du plus bas au plus haut (« Grand » d'abord : « Grand-Duc » n'est pas « Duc »).</summary>
    private static readonly string[][] Titles =
        [["Baron ", "Baronne "], ["Vicomte ", "Vicomtesse "], ["Comte ", "Comtesse "], ["Marquis ", "Marquise "], ["Duc ", "Duchesse "],
         ["Grand-Duc ", "Grande-Duchesse "]];

    private static readonly string[] TitleMedals = ["Vicomte", "Comte", "Marquis", "Duc", "Grand-Duc"];

    /// <summary>Compteurs 37 à 58 : pourboires laissés (restaurants, cafés, cameraman, majordome…), en Pokédollars.</summary>
    private static readonly string Tips = string.Join('/', Enumerable.Range(37, 22));

    /// <summary>Médailles du jeu ; celles du Château viennent de ses nobles dans <paramref name="rows"/> (table de X ou de Y).</summary>
    public static IEnumerable<CompletionRow> For(LivingDexGame game, IReadOnlyList<CompletionRow> rows) =>
        game is LivingDexGame.OmegaRuby or LivingDexGame.AlphaSapphire ? Oras : XY(rows);

    private static CompletionRow Medal(string zone, string name, string detail, string done) =>
        new(CompletionSection.Quests, zone, detail, done, Label: name);

    /// <summary>Paliers d'un même compteur : (nom, seuil), le texte du détail reprend le seuil.</summary>
    private static IEnumerable<CompletionRow> Tiers(string zone, string records, Func<int, string> detail,
        params (string Name, int Threshold)[] tiers) =>
        tiers.Select(t => Medal(zone, t.Name, detail(t.Threshold), $"RC:{records}:{t.Threshold}"));

    private static string Number(int n) => n.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));

    private static string Times(int n, string what) => n == 1 ? $"1 {what}" : $"{Number(n)} {what}s";

    /// <summary>Médailles d'Aventure communes aux deux paires de jeux, jusqu'aux Pokédex (exclus).</summary>
    private static IEnumerable<CompletionRow> FirstAdventure(string region) =>
    [
        .. Tiers(Adventure, "0", n => $"{Number(n)} pas à {region}", ("Marcheur du Dimanche", 5000), ("Marcheur Assidu", 10000),
            ("Marcheur Chevronné", 20000), ("Vieux Routard", 100000)),
        .. Tiers(Adventure, "1", n => Times(n, "sauvegarde"), ("Archiviste Débutant", 10), ("Archiviste Confirmé", 20),
            ("Archiviste Expert", 50), ("Grand Conservateur", 100)),
        Medal(Adventure, "Fan du Centre Pokémon", "Se reposer 10 fois dans un Centre Pokémon", "RC:11:10"),
        .. Tiers(Adventure, "3", n => n == 1 ? "Première balade à Bicyclette" : $"{Number(n)} balades à Bicyclette",
            ("Cycliste Débutant", 1), ("Cycliste Pépère", 30), ("Cycliste Passionné", 100), ("Légende du Guidon", 500)),
        .. Tiers(Adventure, "8", n => n == 1 ? "Premier Pokémon pêché" : $"{Number(n)} Pokémon pêchés", ("Pêcheur du Dimanche", 1),
            ("Super Pêcheur", 10), ("Méga Pêcheur", 50), ("Champion de l'Hameçon", 100)),
    ];

    private static IEnumerable<CompletionRow> Collectors(string dex, string region) =>
        Types.Select(t => Medal(Adventure, $"Collectionneur {t.Name}", $"Tous les Pokémon de type {t.Name} du Pokédex de {region}",
            $"PD:{dex}:{(int)t.Type}"));

    /// <summary>Médailles d'Aventure communes aux deux paires de jeux, après les Pokédex.</summary>
    private static IEnumerable<CompletionRow> LastAdventure(string region) =>
    [
        Medal(Adventure, "Coup de Filet", "50 Pokémon capturés en un jour", "RC:112:50"),
        .. Tiers(Adventure, "10", n => Times(n, "évolution"), ("Espoir de l'Évolution", 1), ("Technicien Évolution", 10),
            ("Expert de l'Évolution", 50), ("Évolution en Marche", 100)),
        Medal(Adventure, "Écuyer du Ciel", $"Voyager 10 fois avec Vol à {region}", "RC:146:10"),
        Medal(Adventure, "Grand Chiffonnier", "Fouiller 10 fois des poubelles", "RC:69:10"),
        Medal(Adventure, "Nominator", "Donner un surnom à 10 Pokémon", "RC:32:10"),
        Medal(Adventure, "Enfant de la Télé", "Regarder la télévision 10 fois", "RC:26:10"),
        Medal(Adventure, "Client Régulier", "Faire 10 achats au Poké Mart", "RC:24:10"),
        .. Tiers(Adventure, "25", n => $"Dépenser {Number(n)} $ au Poké Mart", ("Grosses Dépenses", 10000), ("Folles Dépenses", 100000),
            ("Dépenses Somptuaires", 1000000), ("Ploutocrate", 10000000)),
        Medal(Adventure, "Sens des Affaires", "Recevoir une Honor Ball en achetant des Poké Balls par 10", "RC:33:1"),
        Medal(Adventure, "Home, Sweet Home", "Se reposer dans sa maison natale", "RC:101:1"),
        .. Tiers(Adventure, "61/62", n => n == 1 ? "Croiser un premier joueur" : $"Croiser {Number(n)} joueurs",
            ("Premier Chassé-Croisé", 1), ("Dresseur Abordable", 100), ("Sociable par Profession", 10000), ("Mondain à Plein Temps", 1000000)),
        Medal(Adventure, "Légataire des O-Aura", "Obtenir les 17 O-Aura", "OP"),
        .. Tiers(Adventure, "78", n => n == 1 ? "Utiliser une O-Aura" : $"Utiliser {Number(n)} O-Aura", ("O-Aura Niveau 1", 1),
            ("O-Aura Niveau 2", 10), ("O-Aura Niveau 3", 50), ("O-Aura Niveau Maximum", 100)),
        .. Tiers(Adventure, "9", n => n == 1 ? "Faire éclore un Œuf" : $"Faire éclore {Number(n)} Œufs", ("Couveur Débutant", 1),
            ("Couveur Amateur", 10), ("Couveur Confirmé", 50), ("Miracle de la Vie", 100)),
        Medal(Adventure, "Habitué de la Pension", "Confier 10 Pokémon à la Pension", "RC:27:10"),
        Medal(Adventure, "Paléontologue", "Faire revivre un Pokémon fossile", "RC:118:1"),
    ];

    /// <summary>Médailles de Combat communes aux deux paires de jeux, jusqu'au Château (exclu).</summary>
    private static IEnumerable<CompletionRow> FirstBattle() =>
    [
        .. Tiers(Battle, "4", n => Times(n, "combat"), ("Combattant Apprenti", 100), ("Combattant Confirmé", 200),
            ("Maître Combattant", 400), ("Vétéran du Combat", 2000)),
        .. Tiers(Battle, "13/17/21", n => n == 1 ? "Premier combat en Link" : $"{Number(n)} combats en Link", ("Duelliste Débutant", 1),
            ("Duelliste Pionnier", 10), ("Duelliste Expert", 50), ("Belliciste", 100)),
        Medal(Battle, "Prix Magicarpe", "Utiliser Trempette 10 fois", "RC:102:10"),
        Medal(Battle, "Irréductible", "Utiliser Lutte", "RC:103:1"),
        Medal(Battle, "Roi de la Gaffe", "Une capacité sans effet", "RC:104:1"),
        Medal(Battle, "Maison de Combat Solo 20", "20 victoires d'affilée en Combat Solo", "MS:0:20"),
        Medal(Battle, "Maison de Combat Duo 20", "20 victoires d'affilée en Combat Duo", "MS:1:20"),
        Medal(Battle, "Maison de Combat Trio 20", "20 victoires d'affilée en Combat Trio", "MS:2:20"),
        Medal(Battle, "Maison de C. Rotatif 20", "20 victoires d'affilée en Combat Rotatif", "MS:3:20"),
        Medal(Battle, "Maison de C. Multi 20", "20 victoires d'affilée en Combat Multi", "MS:4:20"),
    ];

    /// <summary>Médailles de Combat communes aux deux paires de jeux, après le Château.</summary>
    private static IEnumerable<CompletionRow> LastBattle() =>
    [
        Medal(Battle, "Premiers Pas au Club", "10 Tests de Combat", "RC:120:10"),
        Medal(Battle, "Triomphateur du Club", "6 500 points à un Test de Combat", "RC:122:6500"),
        Medal(Battle, "Millionnaire Pts Exp.", "1 000 000 points d'expérience en un jour", "RC:29:1000000"),
        Medal(Battle, "Millionnaire en PCo", "100 Points Combat gagnés", "RC:34:100"),
        Medal(Battle, "10 Panthéons", "Entrer 10 fois au Panthéon", "HF:10"),
        Medal(Battle, "50 Panthéons", "Entrer 50 fois au Panthéon", "HF:50"),
    ];

    /// <summary>Médailles de Passe-temps communes aux deux paires de jeux.</summary>
    private static IEnumerable<CompletionRow> Trades() =>
        Tiers(Fun, "12/16/20", n => n == 1 ? "Premier échange en Link" : $"{Number(n)} Pokémon échangés en Link", ("Premier Échange", 1),
            ("Échanges Réguliers", 10), ("Échanges Massifs", 50), ("Empereur du Troc", 100));

    private static IEnumerable<CompletionRow> CommonFun() =>
    [
        Medal(Fun, "Fan de la Poké Récré", "Jouer 10 fois à la Poké Récré", "RC:155:10"),
        Medal(Fun, "Entraîneur SPV", "10 séances au Super Training", "RC:66:10"),
    ];

    private static IEnumerable<CompletionRow> LastFun() =>
    [
        Medal(Fun, "Joyeux Anniversaire !", "Recevoir des vœux d'anniversaire", "RC:60:1"),
        Medal(Fun, "Collecteur de Poké Miles", "Gagner 10 000 Poké Miles", "RC:64:10000"),
    ];

    private static List<CompletionRow> XY(IReadOnlyList<CompletionRow> rows) =>
    [
        .. FirstAdventure("Kalos"),
        .. Collectors("K", "Kalos"),
        Medal(Adventure, "Expert-Pokédex : Centre", "Compléter le Pokédex de Kalos Centre", "PD:K1"),
        Medal(Adventure, "Expert-Pokédex : Côtes", "Compléter le Pokédex de Kalos Côtes", "PD:K2"),
        Medal(Adventure, "Expert-Pokédex : Monts", "Compléter le Pokédex de Kalos Montagnes", "PD:K3"),
        Medal(Adventure, "Expert-Pokédex de Kalos", "Compléter le Pokédex de Kalos", "PD:K"),
        Medal(Adventure, "Expert-Pokédex National", "Compléter le Pokédex National (sans les fabuleux)", "PD:N"),
        .. LastAdventure("Kalos"),
        Medal(Adventure, "Héritier en Herbe", "Faire méga-évoluer un Pokémon (Méga-Anneau reçu)", "K:696"),
        .. FirstBattle(),
        .. TitleMedals.Select((name, i) => Medal(Battle, name, $"Titre de {name} au Château de Combat", Nobles(rows, i + 1))),
        .. LastBattle(),
        .. Trades(),
        Medal(Fun, "Une Bonne Éducation", "Donner 10 000 $ de pourboires", $"RC:{Tips}:10000"),
        Medal(Fun, "Pépiniériste", "Récolter 10 Baies", "RC:74:10"),
        Medal(Fun, "Doctorant en Jardinage", "Obtenir une mutation de Baie", "RC:75:1"),
        Medal(Fun, "Comme un Natif d'Illumis", "25 points de Style", "SY:25"),
        Medal(Fun, "Faubourien d'Illumis", "90 points de Style", "SY:90"),
        Medal(Fun, "Illuminien", "190 points de Style", "SY:190"),
        Medal(Fun, "Enfant Chéri d'Illumis", "255 points de Style", "SY:255"),
        .. CommonFun(),
        Medal(Fun, "Tenant du Titre au SPV", "Un record à 10 épreuves du Super Training", "SR:10"),
        .. LastFun(),
        Medal(Fun, "10 aux Safaris des Amis", "Rencontrer 10 Pokémon aux Safaris des Amis", "RC:77:10"),
    ];

    private static readonly List<CompletionRow> Oras =
    [
        .. FirstAdventure("Hoenn"),
        .. Collectors("H", "Hoenn"),
        Medal(Adventure, "Expert-Pokédex de Hoenn", "Compléter le Pokédex de Hoenn (sans les fabuleux)", "PD:H"),
        Medal(Adventure, "Expert-Pokédex National", "Compléter le Pokédex National (sans les fabuleux)", "PD:N"),
        .. LastAdventure("Hoenn"),
        Medal(Adventure, "Si on cherchait ?", "Utiliser 100 fois le Cherch'Objet", "RC:176:100"),
        Medal(Adventure, "La discrétion est un art", "1 000 pas en mode discret", "RC:84:1000"),
        Medal(Adventure, "Plongeurs de Hoenn", "Plonger 10 fois", "RC:172:10"),
        .. Tiers(Adventure, "88", n => n == 1 ? "Rencontrer un Pokémon caché" : $"Rencontrer {Number(n)} Pokémon cachés",
            ("Premier Cache-cache", 1), ("Cache-cache occasionnel", 10), ("Cache-cache fréquent", 50), ("Cache-cache acharné", 100)),
        Medal(Adventure, "Rencontre miraculeuse", "Rencontrer un Pokémon chromatique sauvage", "RC:179:1"),
        Medal(Adventure, "Le secret du Delta", "Finir l'Épisode Delta", "E:2938"),
        .. FirstBattle(),
        .. LastBattle(),
        .. Tiers(Battle, "168/169", n => n == 1 ? "Premier combat dans une Base Secrète" : $"{Number(n)} combats dans des Bases Secrètes",
            ("1 combat en secret", 1), ("10 combats en secret", 10), ("50 combats en secret", 50), ("100 combats en secret", 100)),
        .. Tiers(Battle, "177", n => n == 1 ? "Une revanche avec le Registre Dresseurs" : $"{Number(n)} revanches avec le Registre Dresseurs",
            ("Première revanche", 1), ("Revanches fréquentes", 10), ("Revanchard", 50), ("La revanche se mange froid", 100)),
        .. Trades(),
        Medal(Fun, "Pépiniériste", "Récolter 10 Baies", "RC:74:10"),
        .. CommonFun(),
        .. LastFun(),
        Medal(Fun, "10 au Parc Safari", "Rencontrer 10 Pokémon au Parc Safari", "RC:77:10"),
        .. Tiers(Fun, "81", n => n == 1 ? "Participer à un Concours Pokémon" : $"Participer à {Number(n)} Concours Pokémon",
            ("Premiers Pas au Concours Live", 1), ("Concours Live Niveau Normal", 10), ("Concours Live Niveau Super", 30)),
        Medal(Fun, "Concours Live Niveau Master", "Remporter le rang Master dans les 5 catégories", "W:215:17"),
        .. Tiers(Fun, "80", n => n == 1 ? "Premier Drapeau pris dans une Base Secrète" : $"{Number(n)} Drapeaux pris dans des Bases Secrètes",
            ("Drapeau Banal", 1), ("Drapeau Bronze", 30), ("Drapeau Argent", 100), ("Drapeau Or", 500), ("Drapeau Platine", 1000)),
    ];

    /// <summary>
    /// Titre au moins égal à <paramref name="title"/> : un noble de ce titre ou d'un titre supérieur battu (on ne combat que
    /// des nobles de son titre ou d'un titre inférieur). Un titre obtenu sans avoir encore battu un noble de ce rang reste
    /// « à faire » : le jeu ne garde pas le titre ailleurs à notre connaissance.
    /// </summary>
    private static string Nobles(IReadOnlyList<CompletionRow> rows, int title) =>
        string.Join('|', rows.Where(r => r.Zone == "Château de Combat" && TitleOf(r.Label!) >= title).Select(r => r.Done));

    private static int TitleOf(string noble)
    {
        for (var title = Titles.Length - 1; title >= 0; title--)
        {
            if (Titles[title].Any(t => noble.StartsWith(t, StringComparison.Ordinal)))
                return title;
        }
        throw new InvalidOperationException($"Noble sans titre connu : {noble}");
    }

    /// <summary>Condition propre aux médailles (voir les remarques de la classe).</summary>
    internal static bool Test(SAV6 sav, string[] parts)
    {
        var main = (ISaveBlock6Main)sav;
        return parts[0] switch
        {
            "RC" => parts[1].Split('/').Sum(i => (long)sav.Records.GetRecord(int.Parse(i))) >= int.Parse(parts[2]),
            "HF" => Clears(main.HallOfFame) >= int.Parse(parts[1]),
            "MS" => MaisonStreak(main.Maison, (BattleStyle6)int.Parse(parts[1])) >= int.Parse(parts[2]),
            "OP" => BaseOPowers.All(p => main.OPower.GetState(p) == OPowerFlagState.Unlocked),
            "SR" => Enumerable.Range(0, 30).Count(n => main.SuperTrain.GetTime1(n) > 0) >= int.Parse(parts[1]),
            "SY" => sav.Situation.Style >= int.Parse(parts[1]),
            _ => Pokedex(sav, parts[1], parts.Length > 2 ? (MoveType)int.Parse(parts[2]) : MoveType.Any),
        };
    }

    private static uint Clears(HallOfFame6 hallOfFame)
    {
        hallOfFame.GetInsertIndex(out var clears);
        return clears;
    }

    private static int MaisonStreak(MaisonBlock maison, BattleStyle6 style) =>
        Math.Max(maison.GetMaisonStat(style, false, true), maison.GetMaisonStat(style, true, true));

    /// <summary>
    /// Les 17 O-Aura de base (niveau 1), celles de Pierce Hanlov ; pas Soin Total, ni les niveaux 2, 3, S et MAX.
    /// </summary>
    private static readonly OPower6Index[] BaseOPowers =
    [
        OPower6Index.Hatching1, OPower6Index.Bargain1, OPower6Index.PrizeMoney1, OPower6Index.Experience1, OPower6Index.Capture1,
        OPower6Index.Encounter1, OPower6Index.Stealth1, OPower6Index.HPRestoring1, OPower6Index.PPRestoring1,
        OPower6Index.Befriending1, OPower6Index.Attack1, OPower6Index.Defense1,
        OPower6Index.SpecialAttack1, OPower6Index.SpecialDefense1, OPower6Index.Speed1, OPower6Index.Critical1,
        OPower6Index.Accuracy1,
    ];

    /// <summary>Tous les Pokémon (du type, s'il est donné) du Pokédex capturés, sauf les fabuleux.</summary>
    private static bool Pokedex(SAV6 sav, string dex, MoveType type) =>
        Species(dex).Where(n => !SpeciesCategory.IsMythical(n))
            .Where(n => type == MoveType.Any || sav.Personal[n].Type1 == (byte)type || sav.Personal[n].Type2 == (byte)type)
            .All(sav.GetCaught);

    private static IEnumerable<ushort> Species(string dex)
    {
        if (dex == "N")
            return Enumerable.Range(1, 721).Select(n => (ushort)n);
        if (dex == "H")
            return LivingDexGames.Get(LivingDexGame.OmegaRuby).Regional;
        var kalos = LivingDexGames.Get(LivingDexGame.X);
        if (dex == "K")
            return kalos.Regional;
        var section = dex[1] - '1';
        return kalos.Regional.Skip(kalos.Sections!.Take(section).Sum(s => s.Count)).Take(kalos.Sections![section].Count);
    }
}

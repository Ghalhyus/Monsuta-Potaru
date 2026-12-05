using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Une ligne du tableau des statistiques de la fiche : valeur au niveau actuel (null quand l'espèce est inconnue de PKHeX),
/// IV et EV ; <paramref name="Nature"/> vaut 1 quand la nature monte la statistique, -1 quand elle la baisse, 0 sinon.
/// </summary>
public sealed record StatLine(string Name, int? Value, int Iv, int Ev, int Nature);

/// <summary>
/// Statistiques d'un Pokémon pour l'onglet « Statistiques » de sa fiche, dans l'ordre des jeux. <paramref name="Legacy"/> :
/// 1re et 2e génération, où les IV sont des DV (0 à 15) et les EV de l'expérience de statistique (jusqu'à 65 535).
/// </summary>
public sealed record PokemonStats(IReadOnlyList<StatLine> Lines, bool Legacy)
{
    public int EvTotal => Lines.Sum(l => l.Ev);
}

/// <summary>Un ruban porté, sur la fiche : nom français, image, et pour un souvenir son compteur (« 23 / 40 »).</summary>
public sealed record WornRibbon(string Name, string Image, string? Count = null);

/// <summary>Ce que montrent les onglets « Statistiques » et « Rubans » de la fiche d'un Pokémon.</summary>
public static class PokemonSheet
{
    private static readonly string[] StatNames = ["PV", "Attaque", "Défense", "Atq. Spé.", "Déf. Spé.", "Vitesse"];

    /// <summary>
    /// PKHeX range les statistiques PV, Attaque, Défense, Vitesse, Atq. Spé., Déf. Spé. : pour chaque statistique dans
    /// l'ordre des jeux (<see cref="StatNames"/>), sa place chez PKHeX.
    /// </summary>
    private static readonly int[] PkhexIndex = [0, 1, 2, 4, 5, 3];

    /// <summary>
    /// Place dans l'ordre des jeux des statistiques que la nature modifie, numérotées par PKHeX (Attaque, Défense,
    /// Vitesse, Atq. Spé., Déf. Spé.).
    /// </summary>
    private static readonly int[] AmpToGame = [1, 2, 5, 3, 4];

    private const string RibbonPrefix = "Ribbon";
    private const string MarkPrefix = "RibbonMark";
    private const string CountG3Prefix = "RibbonCountG3";

    private static readonly RibbonStrings FrenchNames = GameInfo.GetStrings("fr").Ribbons;

    /// <summary>
    /// Statistiques au niveau actuel (calculées par PKHeX, comme le jeu : un Pokémon de boîte ne les garde pas), IV et EV.
    /// En 1re génération, une seule ligne « Spécial » ; en 2e, Atq. Spé. et Déf. Spé. partagent le même DV et la même
    /// expérience. La nature ne change rien avant la 3e génération (celle affichée est celle du transfert) ; à partir de
    /// la 8e, c'est celle d'une menthe qui compte.
    /// </summary>
    public static PokemonStats Stats(PKM pk)
    {
        var values = pk.GetStats(pk.PersonalInfo);
        int[] ivs = [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD];
        int[] evs = [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPE, pk.EV_SPA, pk.EV_SPD];
        var legacy = pk is GBPKM;
        var effects = legacy ? new int[6] : NatureEffects(pk.StatAlignment);
        var lines = PkhexIndex.Select((i, n) => new StatLine(StatNames[n], values[i], ivs[i], evs[i], effects[n])).ToList();
        if (pk is PK1)
        {
            // Un seul Spécial : la ligne d'Atq. Spé. le porte, celle de Déf. Spé. disparaît.
            lines[3] = lines[3] with { Name = "Spécial" };
            lines.RemoveAt(4);
        }
        return new PokemonStats(lines, legacy);
    }

    /// <summary>
    /// Statistiques d'un Pokémon de Minecraft : IV et EV lus dans le monde, valeurs calculées comme dans les jeux d'après
    /// les statistiques de base de PKHeX (table d'Écarlate / Violet). Espèce ajoutée par un autre mod : valeurs inconnues.
    /// </summary>
    public static PokemonStats Stats(CobblemonPokemon mon)
    {
        var ivs = mon.ReadIvs();
        var evs = mon.ReadEvs();
        var effects = mon.Nature is { } nature ? NatureEffects((Nature)nature) : new int[6];
        var personal = mon.Species == 0 ? null : PersonalTable.SV.GetFormEntry(mon.Species, mon.Form);
        var lines = StatNames.Select((name, n) =>
        {
            int? value = personal is null ? null : Compute(personal, n, ivs[n], evs[n], mon.Level, effects[n]);
            return new StatLine(name, value, ivs[n], evs[n], effects[n]);
        }).ToList();
        return new PokemonStats(lines, false);
    }

    /// <summary>
    /// Formule des jeux depuis la 3e génération (statistique <paramref name="stat"/> dans l'ordre des jeux) ; Munja a
    /// toujours 1 PV.
    /// </summary>
    private static int Compute(PersonalInfo personal, int stat, int iv, int ev, int level, int effect)
    {
        var baseStat = stat switch
        {
            0 => personal.HP,
            1 => personal.ATK,
            2 => personal.DEF,
            3 => personal.SPA,
            4 => personal.SPD,
            _ => personal.SPE,
        };
        var raw = (2 * baseStat + iv + ev / 4) * level / 100;
        if (stat == 0)
            return baseStat == 1 ? 1 : raw + level + 10;
        return (raw + 5) * (10 + effect) / 10;
    }

    /// <summary>Effet de la nature sur chaque statistique, dans l'ordre des jeux : +1, -1 ou 0 (nature neutre).</summary>
    private static int[] NatureEffects(Nature nature)
    {
        var effects = new int[6];
        if (NatureAmp.IsNeutralOrInvalid(nature))
            return effects;
        var (up, down) = NatureAmp.GetNatureModification(nature);
        effects[AmpToGame[up]] = 1;
        effects[AmpToGame[down]] = -1;
        return effects;
    }

    /// <summary>
    /// Tous les rubans que porte le Pokémon, dans l'ordre de PKHeX, distributions et anciens tournois compris, et à part
    /// ses Marques (8e et 9e génération). Les rubans de concours de Hoenn d'un Pokémon de 3e génération (un rang par
    /// catégorie) deviennent chacun des rubans obtenus ; un souvenir porte son compteur.
    /// </summary>
    public static (IReadOnlyList<WornRibbon> Ribbons, IReadOnlyList<WornRibbon> Marks) Worn(PKM pk)
    {
        var ribbons = new List<WornRibbon>();
        var marks = new List<WornRibbon>();
        foreach (var ribbon in PKHeX.Core.RibbonInfo.GetRibbonInfo(pk))
        {
            if (ribbon.Type == RibbonValueType.Byte)
                ribbons.AddRange(Counted(ribbon.Name, ribbon.RibbonCount, pk is IRibbonSetMemory6));
            else if (ribbon.HasRibbon)
                (ribbon.Name.StartsWith(MarkPrefix, StringComparison.Ordinal) ? marks : ribbons).Add(Simple(ribbon.Name));
        }
        return (ribbons, marks);
    }

    /// <summary>Un ruban oui / non : son nom chez nous s'il en a un, sinon celui de PKHeX, et son image (même nom).</summary>
    private static WornRibbon Simple(string name)
    {
        var key = name[RibbonPrefix.Length..];
        var image = $"images/rubans/{name.ToLowerInvariant()}.png";
        if (Ribbons.All.FirstOrDefault(r => r.Key == key) is { } counted)
            return new WornRibbon(counted.Name, image);
        if (Ribbons.ContestParts.FirstOrDefault(p => p.Key == key) is { } contest)
            return new WornRibbon($"{contest.Name} ({contest.Group})", image);
        if (Ribbons.BattleParts.FirstOrDefault(p => p.Key == key) is { } battle)
            return new WornRibbon(battle.Name, image);
        return new WornRibbon(FrenchNames.GetName(name).Trim(), image);
    }

    /// <summary>
    /// Un ruban à compteur : rang atteint dans une catégorie de concours de Hoenn (de 0 à 4 : Normal, Super, Hyper,
    /// Master, chacun un ruban), ou souvenir (un ruban, image dorée au complet). Un Pokémon de 3e génération a aussi un
    /// compteur de souvenir chez PKHeX, déduit de ses rubans de concours et de combat, déjà montrés un par un : seuls ceux
    /// d'un format qui garde vraiment les souvenirs (<paramref name="keepsMemory"/>, à partir de la 6e) sont montrés.
    /// </summary>
    private static IEnumerable<WornRibbon> Counted(string name, int count, bool keepsMemory)
    {
        var isHoennRank = name.StartsWith(CountG3Prefix, StringComparison.Ordinal);
        if (count == 0 || (!isHoennRank && !keepsMemory))
            return [];
        if (isHoennRank)
        {
            var category = "G3" + name[CountG3Prefix.Length..];
            return Ribbons.ContestParts.Where(p => p.Key.StartsWith(category, StringComparison.Ordinal)).Take(count)
                .Select(p => new WornRibbon($"{p.Name} ({p.Group})", p.Image));
        }
        var memory = Ribbons.All.First(r => r.Key == name[RibbonPrefix.Length..]);
        return [new WornRibbon(memory.Name, Ribbons.Image(memory, count >= memory.MemoryMax), $"{count} / {memory.MemoryMax}")];
    }
}

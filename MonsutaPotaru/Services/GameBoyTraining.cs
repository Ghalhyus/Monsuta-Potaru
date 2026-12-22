using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// L'entraînement entre la Game Boy et la 3G et après (choix de l'utilisateur, 2026-12-22) : l'expérience de stats de la 1G et de la 2G
/// (0 à 65 535 par stat, sans limite au total, un seul Spécial) et les EV (0 à 255 par stat, 510 au total). Un EV vaut la racine carrée de
/// l'expérience de stats, que ces jeux comptent dans leurs calculs : les stats restent presque les mêmes. Rien de gagné n'est perdu, dans
/// un sens ni dans l'autre, sauf ce qui dépasse 510.
/// </summary>
public static class GameBoyTraining
{
    /// <summary>EV au total, dès la 3G.</summary>
    private const int MaxTotal = 510;

    /// <summary>EV par stat à partir de la 6G ; 255 avant : un EV de 252 peut en être un plus grand, réduit en y passant.</summary>
    private const int MaxSinceGen6 = 252;

    /// <summary>
    /// Les EV (PV, Attaque, Défense, Vitesse, Attaque Spéciale, Défense Spéciale) d'un Pokémon de la Game Boy : le Spécial pour les deux
    /// stats spéciales ; au-delà de 510 au total, tous réduits dans la même proportion.
    /// </summary>
    public static int[] Evs(GBPKM pk) => Fit(Roots(pk), MaxTotal);

    /// <summary>
    /// Rend à ce Pokémon de la 3G (<paramref name="pk"/>), tiré de son souvenir, ce qu'il a gagné sur Game Boy (<paramref name="current"/>), dans
    /// la limite de 255 par stat et de 510 au total. <paramref name="before"/> : le Pokémon de la Game Boy qu'il était redevenu en
    /// arrivant (null : il n'en venait pas), pour savoir d'où il est parti.
    /// </summary>
    public static void Gain(PK3 pk, GBPKM current, PK2? before)
    {
        var arrival = new PK2();
        Return(arrival, pk, before);
        var (start, now, evs) = (Roots(arrival), Roots(current), Evs(pk));
        var gains = Enumerable.Range(0, evs.Length).Select(i => Math.Clamp(now[i] - start[i], 0, pk.MaxEV - evs[i])).ToArray();
        gains = Fit(gains, Math.Max(0, MaxTotal - evs.Sum()));
        Set(pk, [.. evs.Zip(gains, (ev, gain) => ev + gain)]);
    }

    /// <summary>
    /// L'expérience de stats d'un Pokémon qui descend de la 3G (<paramref name="from"/>) sur Game Boy : le carré de chaque EV, et du plus grand
    /// des deux spéciaux. Un Pokémon qui en venait (<paramref name="before"/>) retrouve la sienne pour chaque stat dont l'EV n'a pas baissé, avec
    /// ce qu'il a gagné.
    /// </summary>
    public static void Return(PK2 arrived, PK3 from, PK2? before)
    {
        var evs = OnGameBoy(Evs(from));
        var had = before is null ? null : OnGameBoy(Evs(before));
        int[] original = before is null ? [] : [before.EV_HP, before.EV_ATK, before.EV_DEF, before.EV_SPE, before.EV_SPC];
        var values = evs.Select((ev, i) => had is not null && ev >= Math.Min(had[i], MaxSinceGen6) ? Math.Max(original[i], ev * ev) : ev * ev).ToArray();
        (arrived.EV_HP, arrived.EV_ATK, arrived.EV_DEF, arrived.EV_SPE, arrived.EV_SPC) = (values[0], values[1], values[2], values[3], values[4]);
    }

    /// <summary>Donne ces EV au Pokémon (même ordre que <see cref="Evs(GBPKM)"/>).</summary>
    public static void Set(PKM pk, int[] evs) =>
        (pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPE, pk.EV_SPA, pk.EV_SPD) = (evs[0], evs[1], evs[2], evs[3], evs[4], evs[5]);

    private static int[] Evs(PK3 pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPE, pk.EV_SPA, pk.EV_SPD];

    /// <summary>Les cinq stats de la Game Boy : un seul Spécial, le plus grand des deux.</summary>
    private static int[] OnGameBoy(int[] evs) => [evs[0], evs[1], evs[2], evs[3], Math.Max(evs[4], evs[5])];

    /// <summary>La racine carrée (entière) de l'expérience de chaque stat.</summary>
    private static int[] Roots(GBPKM pk)
    {
        int[] experience = [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPE, pk.EV_SPC, pk.EV_SPC];
        return [.. experience.Select(e => (int)Math.Sqrt(e))];
    }

    /// <summary>Ces valeurs, réduites dans la même proportion si leur total dépasse <paramref name="max"/>.</summary>
    private static int[] Fit(int[] values, int max)
    {
        var total = values.Sum();
        return total <= max ? values : [.. values.Select(v => v * max / total)];
    }
}

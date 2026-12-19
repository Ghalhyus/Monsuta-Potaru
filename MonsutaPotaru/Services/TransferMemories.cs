using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Souvenirs des Pokémon qui passent entre la 3G et la 4G ou après (<see cref="TransferMemory"/>, choix de l'utilisateur,
/// 2026-12-19) :
/// <list type="bullet">
/// <item><b>de la 4G</b>, descendu en 3G ou plus bas : le Pokémon entier (lieu et date de capture, rubans de Sinnoh, Ball, talent, forme de
/// Deoxys, PID de Zarbi), qu'il redevient en repartant vers la 4G ou plus loin (<see cref="RestoreGen4"/>), même après un
/// passage en 2G ou en 1G ;</item>
/// <item><b>de la 3G</b>, monté en 4G ou plus loin : son lieu et son niveau de capture, rendus en revenant en 3G
/// (<see cref="Gen4Transfer"/>).</item>
/// </list>
/// Écrits à l'arrivée (transfert, retrait, GTS), supprimés une fois rendus.
/// </summary>
public static class TransferMemories
{
    /// <summary>
    /// Le souvenir qui sert à ce Pokémon pour aller dans ce jeu (empreinte et génération retenue) : celui de la 3G pour
    /// redescendre de la 4G, celui de la 4G pour y remonter depuis la 3G, ou depuis la 1G et la 2G par le Pokémon de la 3G
    /// qu'il y redevient (<paramref name="gen3"/>) ; null si aucun ne peut servir.
    /// </summary>
    public static (string Fingerprint, int Generation)? KeyFor(PKM pk, Gen3Memory? gen3, SaveFile to) => pk switch
    {
        PK4 when to.Generation <= 3 => (PokemonFingerprint.Of(pk), 3),
        PK3 when to.Generation >= 4 => (PokemonFingerprint.Of(pk), 4),
        GBPKM when to.Generation >= 4 && gen3 is not null => (Gen3Fingerprint(gen3), 4),
        _ => null,
    };

    /// <summary>Empreinte du Pokémon de la 3G gardé dans ce souvenir.</summary>
    private static string Gen3Fingerprint(Gen3Memory gen3) => PokemonFingerprint.Of(new PK3(gen3.Data.ToArray()));

    /// <summary>
    /// Le Pokémon de la 4G que redevient ce Pokémon de la 3G (<paramref name="current"/>) : celui du souvenir, avec ce qu'il a
    /// gagné en 3G (espèce s'il a évolué, expérience, EV, attaques et PP Plus, bonheur, Pokérus, concours, rubans, surnom s'il
    /// a été renommé). L'objet tenu est posé ensuite (<see cref="GenerationTransfer.Complete"/>).
    /// </summary>
    public static PK4 RestoreGen4(PK3 current, TransferMemory memory)
    {
        var pk = new PK4(memory.Data.ToArray())
        {
            EXP = current.EXP,
            HeldItem = 0,
            OriginalTrainerFriendship = current.OriginalTrainerFriendship,
            PokerusStrain = current.PokerusStrain,
            PokerusDays = current.PokerusDays,
        };
        var evolved = pk.Species != current.Species;
        if (evolved)
        {
            pk.Species = current.Species;
            pk.Form = 0;
            var abilities = pk.PersonalInfo;
            pk.RefreshAbility(abilities.Ability1 != abilities.Ability2 ? (int)(pk.PID & 1) : 0);
        }
        if (current.Nickname != memory.Nickname || (evolved && !pk.IsNicknamed))
            Rename(pk, current);
        Gen4Transfer.CopyEvs(current, pk);
        current.CopyContestStatsTo(pk);
        AddRibbons(pk, current);
        pk.SetMoves([current.Move1, current.Move2, current.Move3, current.Move4]);
        (pk.Move1_PPUps, pk.Move2_PPUps, pk.Move3_PPUps, pk.Move4_PPUps) = (current.Move1_PPUps, current.Move2_PPUps, current.Move3_PPUps, current.Move4_PPUps);
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Le nom qu'il porte maintenant : son surnom, ou le nom de l'espèce dans sa langue s'il n'en a plus.</summary>
    private static void Rename(PK4 pk, PK3 current)
    {
        pk.IsNicknamed = current.IsNicknamed;
        pk.Nickname = current.IsNicknamed ? Gen2Transfer.TargetText(pk, current.Nickname) : SpeciesName.GetSpeciesNameGeneration(current.Species, pk.Language, 4);
    }

    /// <summary>
    /// Ajoute les rubans gagnés en 3G à ceux du souvenir : la conversion de PKHeX vers la 4G sait changer les compteurs de
    /// concours de la 3G en rubans.
    /// </summary>
    private static void AddRibbons(PK4 pk, PK3 current)
    {
        if (EntityConverter.ConvertToType(current, typeof(PK4), out _) is not PK4 climbed)
            return;
        foreach (var ribbon in PKHeX.Core.RibbonInfo.GetRibbonInfo(climbed).Where(r => r.HasRibbon))
            typeof(PK4).GetProperty(ribbon.Name)!.SetValue(pk, true);
    }

    /// <summary>Ce Pokémon a un ruban que la 3G ne connaît pas (Sinnoh, Super Concours…), pour la confirmation.</summary>
    public static bool HasGen4Ribbons(PK4 pk) => PKHeX.Core.RibbonInfo.GetRibbonInfo(pk)
        .Exists(r => r.HasRibbon && !r.Name.StartsWith("RibbonG3", StringComparison.Ordinal) && typeof(PK3).GetProperty(r.Name) is null);

    /// <summary>
    /// Écrit et consomme les souvenirs des Pokémon qui viennent de changer de format, dans la transaction de l'appelant, avant
    /// <see cref="Gen3Memories.RecordAsync"/> (qui supprime le souvenir de la 3G d'un Pokémon de la Game Boy).
    /// </summary>
    public static async Task RecordAsync(ApplicationDbContext db, IEnumerable<(PKM Source, PKM Arrived)> moves, DateTime now)
    {
        foreach (var (source, arrived) in moves)
        {
            if (source is PK4 pk4 && arrived.Format <= 3)
            {
                await DescendAsync(db, pk4, arrived, now);
            }
            else if (arrived.Format >= 4 && await Gen3Of(db, source) is { } gen3)
            {
                await ClimbAsync(db, gen3, arrived, now);
            }
        }
    }

    /// <summary>
    /// Un Pokémon de la 4G descendu : il laisse son souvenir sous l'empreinte qu'il a en 3G, et celui de la 3G a servi. Plus
    /// bas que la 3G, le Pokémon de la 3G par lequel il est passé (<see cref="Gen4Transfer.Stage"/>) est retenu aussi, comme
    /// s'il s'y était arrêté : les deux souvenirs s'enchaînent au retour.
    /// </summary>
    private static async Task DescendAsync(ApplicationDbContext db, PK4 source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        var gen3 = arrived as PK3 ?? Gen4Transfer.Stage(source, await FindAsync(db, (fingerprint, 3)));
        await DeleteAsync(db, fingerprint, 3);
        await WriteAsync(db, source, gen3, now);
        if (arrived is GBPKM)
            await Gen3Memories.WriteAsync(db, gen3, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 3G (<paramref name="gen3"/>) monté en 4G ou plus loin : il y a retrouvé son souvenir de la 4G, s'il en
    /// avait un (supprimé) ; s'il est né en 3G, il y laisse son lieu et son niveau de capture.
    /// </summary>
    private static async Task ClimbAsync(ApplicationDbContext db, PK3 gen3, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(gen3);
        var restored = await FindAsync(db, (fingerprint, 4));
        if (restored is not null)
            await DeleteAsync(db, fingerprint, 4);
        if (restored is null || new PK4(restored.Data.ToArray()).Gen3)
            await WriteAsync(db, gen3, arrived, now);
    }

    /// <summary>Le Pokémon de la 3G qui monte : lui-même, ou celui que redevient un Pokémon de la Game Boy ; null sinon.</summary>
    private static async Task<PK3?> Gen3Of(ApplicationDbContext db, PKM source) => source switch
    {
        PK3 pk3 => pk3,
        GBPKM => await Gen3Memories.OfAsync(db, source) is { } memory ? new PK3(memory.Data.ToArray()) : null,
        _ => null,
    };

    private static async Task WriteAsync(ApplicationDbContext db, PKM source, PKM arrived, DateTime now)
    {
        var (fingerprint, generation, data) = (PokemonFingerprint.Of(arrived), (int)source.Format, BankService.StoredData(source));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO TransferMemories (Fingerprint, Generation, Data, Nickname, RecordedAt)
            VALUES ({fingerprint}, {generation}, {data}, {arrived.Nickname}, {now})
            ON CONFLICT (Fingerprint, Generation) DO UPDATE SET Data = excluded.Data, Nickname = excluded.Nickname, RecordedAt = excluded.RecordedAt
            """);
    }

    private static Task<int> DeleteAsync(ApplicationDbContext db, string fingerprint, int generation) =>
        db.TransferMemories.Where(m => m.Fingerprint == fingerprint && m.Generation == generation).ExecuteDeleteAsync();

    private static Task<TransferMemory?> FindAsync(ApplicationDbContext db, (string Fingerprint, int Generation) key) =>
        db.TransferMemories.AsNoTracking().FirstOrDefaultAsync(m => m.Fingerprint == key.Fingerprint && m.Generation == key.Generation);

    /// <summary>
    /// Souvenirs des Pokémon de ce compte (stockage interne et sauvegardes stockées), par empreinte et génération, avec ceux
    /// du Pokémon de la 3G que redeviendra un Pokémon de la Game Boy (<paramref name="gen3"/>).
    /// </summary>
    public static async Task<Dictionary<(string, int), TransferMemory>> OfOwnerAsync(ApplicationDbContext db, string ownerId, IEnumerable<Gen3Memory> gen3)
    {
        var later = gen3.Select(Gen3Fingerprint).ToList();
        var rows = await db.TransferMemories.AsNoTracking()
            .Where(m => later.Contains(m.Fingerprint) || db.BankPokemon.Any(p => p.OwnerId == ownerId && p.Fingerprint == m.Fingerprint))
            .ToListAsync();
        return rows.ToDictionary(m => (m.Fingerprint, m.Generation));
    }

    /// <summary>Le souvenir qui sert à ce Pokémon pour aller dans ce jeu (<see cref="KeyFor"/> ; null : aucun), pour la GTS.</summary>
    public static async Task<TransferMemory?> OfAsync(ApplicationDbContext db, PKM pk, Gen3Memory? gen3, SaveFile to) =>
        KeyFor(pk, gen3, to) is { } key ? await FindAsync(db, key) : null;
}

using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Vrai jeu d'origine des Pokémon de la 1re et de la 2e génération (choix de l'utilisateur, 2026-12-11) : un Pokémon de
/// Rouge transféré dans Or, Émeraude ou Écarlate ne le dit plus (la 2G n'a aucune case pour lui ; de la 3G à la 6G, il
/// prend le jeu d'arrivée). Le site le retient (<see cref="PokemonOrigin"/>, par empreinte, pour tout le serveur) :
/// <list type="bullet">
/// <item>à chaque enregistrement d'une sauvegarde de la 1re ou de la 2e génération (envoi, mise à jour, écriture par le
/// serveur), le jeu de la sauvegarde (<see cref="SaveVersion.GameBoyGame"/>) pour chacun de ses Pokémon dont le site ne
/// connaît pas encore l'origine, comme Poké Transporter note la cartouche d'où part le Pokémon ;</item>
/// <item>à chaque arrivée dans un autre format (transfert, retrait, échange, GTS), le même jeu sous l'empreinte du Pokémon
/// arrivé (<see cref="RecordArrivalsAsync"/>).</item>
/// </list>
/// La fiche affiche ce jeu (<see cref="PokemonOriginService"/>), et un transfert vers la 7e génération et suivantes
/// l'écrit dans le Pokémon (<see cref="ArrivalVersion"/>).
/// </summary>
public static class PokemonOrigins
{
    /// <summary>Jeux Game Boy qu'un Pokémon de la 7e génération et suivantes sait noter (Console virtuelle de la 3DS).</summary>
    private static readonly HashSet<GameVersion> VirtualConsole =
        [GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.GD, GameVersion.SI, GameVersion.C];

    /// <summary>Noms des jeux (versions de groupe comprises).</summary>
    private static readonly PokemonInfo Names = new();

    /// <summary>
    /// Jeu d'origine à noter dans un Pokémon arrivé de la 1re ou de la 2e génération : dès la 7e génération (sauf Let's Go,
    /// où tout vient de Pokémon GO), le jeu Game Boy d'où il vient, comme par Poké Transporter, s'il est connu exactement ;
    /// sinon (format qui ne connaît pas les jeux Game Boy, jeu inconnu ou de groupe comme Rouge / Bleu) le jeu d'arrivée
    /// (<see cref="ArrivalGame"/>).
    /// </summary>
    public static GameVersion ArrivalVersion(PKM arrived, SaveFile to, GameVersion origin) =>
        arrived.Format >= 7 && arrived is not PB7 && VirtualConsole.Contains(origin) ? origin : ArrivalGame(to);

    /// <summary>
    /// Le jeu de la sauvegarde d'arrivée : celui que le site reconnaît quand PKHeX ne lit que le groupe (Rubis / Saphir,
    /// Diamant / Perle : d'après les Pokémon du dresseur, <see cref="SaveVersion.Exact"/> ; le nom du fichier n'est pas connu
    /// ici), sinon le dernier jeu du format (<see cref="GenerationTransfer.LearnVersion"/> : Émeraude, SoulSilver). Les
    /// attaques apprises restent cherchées dans ce dernier, sans changement.
    /// </summary>
    internal static GameVersion ArrivalGame(SaveFile to) =>
        SaveVersion.Exact(to, "") is var exact && exact.IsValidSavedVersion() ? exact : GenerationTransfer.LearnVersion(to);

    /// <summary>
    /// Nom affiché d'un jeu d'origine : PKHeX nomme Bleu occidental et Vert japonais d'un seul nom (même valeur) ; une
    /// cartouche japonaise dit lequel.
    /// </summary>
    public static string GameName(GameVersion version, bool japanese) => version switch
    {
        GameVersion.GN => japanese ? "Vert" : "Bleu",
        GameVersion.BU => "Bleu",
        _ => Names.GameName(version),
    };

    /// <summary>
    /// Retient le jeu de cette sauvegarde de la 1re ou de la 2e génération (rien pour une autre) pour chacun de ses
    /// Pokémon dont l'origine n'est pas encore connue ; une origine de groupe (Rouge / Bleu) devient exacte si la sauvegarde
    /// la précise. Dans la transaction de l'appelant.
    /// </summary>
    public static async Task RecordSaveAsync(ApplicationDbContext db, SaveFile sav, string fileName, IEnumerable<PKM> pokemon, DateTime now)
    {
        if (sav is SAV1 or SAV2)
            await RecordAsync(db, GameOf(sav, fileName), pokemon, now);
    }

    /// <summary>
    /// Jeu exact (ou de groupe) d'une sauvegarde de la 1re ou de la 2e génération, d'après son contenu et le nom de son
    /// fichier (<see cref="SaveVersion.GameBoyGame"/>), et son nom affiché.
    /// </summary>
    public static (GameVersion Version, string Name) GameOf(SaveFile sav, string fileName)
    {
        var version = SaveVersion.GameBoyGame(sav, fileName);
        return (version, GameName(version, sav is SAV1 { Japanese: true } or SAV2 { Japanese: true }));
    }

    /// <summary>
    /// Retient ce jeu (<paramref name="game"/>, lu à l'ouverture de la sauvegarde) pour ces Pokémon, comme
    /// <see cref="RecordSaveAsync"/>.
    /// </summary>
    public static async Task RecordAsync(ApplicationDbContext db, (GameVersion Version, string Name) game, IEnumerable<PKM> pokemon, DateTime now)
    {
        var (version, name) = game;
        foreach (var fingerprint in pokemon.Where(pk => pk.Species != 0).Select(PokemonFingerprint.Of).Distinct())
        {
            // Une ligne déjà là reste, sauf une origine de groupe que ce jeu précise (Rouge / Bleu → Rouge).
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO PokemonOrigins (Fingerprint, Version, GameName, RecordedAt) VALUES ({fingerprint}, {(int)version}, {name}, {now})
                ON CONFLICT (Fingerprint) DO UPDATE SET Version = excluded.Version, GameName = excluded.GameName, RecordedAt = excluded.RecordedAt
                WHERE (PokemonOrigins.Version = {(int)GameVersion.RB} AND excluded.Version IN ({(int)GameVersion.RD}, {(int)GameVersion.GN}, {(int)GameVersion.BU}))
                   OR (PokemonOrigins.Version = {(int)GameVersion.GS} AND excluded.Version IN ({(int)GameVersion.GD}, {(int)GameVersion.SI}))
                """);
        }
    }

    /// <summary>
    /// Retient, pour chaque Pokémon arrivé dans un autre format, l'origine connue du Pokémon d'où il vient
    /// (<paramref name="arrivals"/> : son empreinte, et le Pokémon arrivé) ; rien si elle ne l'est pas ou si l'empreinte ne
    /// change pas (1G → 2G, ou dès la 3G : PID et dresseur gardés). Dans la transaction de l'appelant.
    /// </summary>
    public static async Task RecordArrivalsAsync(ApplicationDbContext db, IEnumerable<(string Source, PKM Arrived)> arrivals, DateTime now)
    {
        foreach (var (source, arrived) in arrivals)
        {
            var fingerprint = PokemonFingerprint.Of(arrived);
            if (fingerprint == source)
                continue;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO PokemonOrigins (Fingerprint, Version, GameName, RecordedAt)
                SELECT {fingerprint}, Version, GameName, {now} FROM PokemonOrigins WHERE Fingerprint = {source}
                ON CONFLICT (Fingerprint) DO NOTHING
                """);
        }
    }

    /// <summary>
    /// Retient le jeu d'un Pokémon descendu dans une génération plus ancienne (3G → 2G, 2026-12-18 : un Pokémon de Rouge Feu
    /// dans Argent ; 4G → 3G, 2026-12-19 : un Pokémon de Perle, qui note Rubis), sous l'empreinte qu'il y a, s'il n'en a pas
    /// déjà un (celui-là, déjà recopié par <see cref="RecordArrivalsAsync"/>) : en 1G et en 2G, la sauvegarde d'arrivée
    /// prendrait sinon sa place à son enregistrement. Dans la transaction de l'appelant.
    /// </summary>
    public static async Task RecordFromNewerAsync(ApplicationDbContext db, IEnumerable<(PKM Source, PKM Arrived)> moves, DateTime now)
    {
        foreach (var (source, arrived) in moves)
        {
            if (source is GBPKM || arrived.Format >= source.Format)
                continue;
            var fingerprint = PokemonFingerprint.Of(arrived);
            var version = source.Version;
            var name = Names.GameName(version);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO PokemonOrigins (Fingerprint, Version, GameName, RecordedAt) VALUES ({fingerprint}, {(int)version}, {name}, {now})
                ON CONFLICT (Fingerprint) DO NOTHING
                """);
        }
    }

    /// <summary>
    /// Origines connues des Pokémon de la 1re et de la 2e génération de ce compte (stockage interne et sauvegardes
    /// stockées) : pour les transferts de « Transfert » vers la 7e génération et suivantes.
    /// </summary>
    public static async Task<Dictionary<string, GameVersion>> OfOwnerAsync(ApplicationDbContext db, string ownerId)
    {
        var rows = await (
                from p in db.BankPokemon.AsNoTracking()
                where p.OwnerId == ownerId && p.Fingerprint!.StartsWith(PokemonFingerprint.GameBoyPrefix)
                join o in db.PokemonOrigins.AsNoTracking() on p.Fingerprint equals o.Fingerprint
                select new { o.Fingerprint, o.Version })
            .Distinct()
            .ToListAsync();
        return rows.ToDictionary(r => r.Fingerprint, r => (GameVersion)r.Version);
    }

    /// <summary>
    /// Jeu où ce Pokémon a été capturé, d'après ses octets (Any : il ne le dit pas, 1re et 2e génération). Épée / Bouclier ne
    /// connaissent pas les jeux sortis après eux : HOME y écrit « Épée » ou « Bouclier », et le vrai jeu dans le lieu de
    /// rencontre.
    /// </summary>
    public static GameVersion CaughtIn(PKM pk)
    {
        if (pk is GBPKM)
            return GameVersion.Any;
        return pk is PK8 && LocationsHOME.IsLocationSWSH(pk.MetLocation) ? LocationsHOME.GetVersionSWSHOriginal(pk.MetLocation) : pk.Version;
    }

    /// <summary>
    /// Origines connues des Pokémon d'une sauvegarde stockée, par empreinte : ceux de la 1re et de la 2e génération, et ceux
    /// que le site a fait descendre (<see cref="RecordFromNewerAsync"/>).
    /// </summary>
    public static Task<Dictionary<string, GameVersion>> OfSaveAsync(ApplicationDbContext db, int saveId) =>
        db.PokemonOrigins.AsNoTracking()
            .Where(o => db.BankPokemon.Any(p => p.StoredSaveId == saveId && p.Fingerprint == o.Fingerprint))
            .ToDictionaryAsync(o => o.Fingerprint, o => (GameVersion)o.Version);

    /// <summary>Origine connue de ce Pokémon (Any : inconnue), pour un échange ou la GTS.</summary>
    public static async Task<GameVersion> OfAsync(ApplicationDbContext db, PKM pk)
    {
        var fingerprint = PokemonFingerprint.Of(pk);
        var version = await db.PokemonOrigins.AsNoTracking().Where(o => o.Fingerprint == fingerprint)
            .Select(o => (int?)o.Version).FirstOrDefaultAsync();
        return version is { } known ? (GameVersion)known : GameVersion.Any;
    }

    /// <summary>
    /// Retient le jeu des Pokémon des sauvegardes de la 1re et de la 2e génération stockées avant cette mémoire ; appelé au
    /// démarrage (rien ne change pour une origine déjà connue).
    /// </summary>
    public static async Task FillAsync(ApplicationDbContext db)
    {
        var saves = await db.StoredSaves.AsNoTracking().Where(s => s.Generation == 1 || s.Generation == 2)
            .Select(s => new { s.Data, s.FileName }).ToListAsync();
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(); // une écriture sur le disque, pas une par Pokémon
        foreach (var save in saves)
            if (StoredSaveService.TryRead(save.Data, save.FileName, out var sav))
                await RecordSaveAsync(db, sav, save.FileName, StoredSaveService.ReadAllPokemon(sav).Select(p => p.Pokemon), now);
        await tx.CommitAsync();
    }
}

/// <summary>Le vrai jeu d'origine d'un Pokémon, retenu par le site, pour sa fiche (<see cref="PokemonOrigins"/>).</summary>
public sealed class PokemonOriginService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    /// <summary>Noms français des natures.</summary>
    private static readonly PokemonInfo Names = new();

    /// <summary>Nom du jeu d'origine retenu pour cette empreinte, ou null si le site ne le connaît pas.</summary>
    public async Task<string?> GameNameAsync(string fingerprint)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.PokemonOrigins.AsNoTracking().Where(o => o.Fingerprint == fingerprint).Select(o => o.GameName).FirstOrDefaultAsync();
    }

    /// <summary>
    /// Nature (nom français) à montrer pour un Pokémon de la 1G ou de la 2G de ce compte, descendu d'une génération plus récente, d'après son
    /// souvenir de la 3G (<see cref="Gen3Memories.NatureOf"/>) ; null s'il n'en a pas. La fiche la montre à la place de celle
    /// tirée de l'expérience (bug signalé le 2026-12-18) ; son talent ne s'y voit pas (2026-12-19).
    /// </summary>
    public async Task<string?> Gen3NatureAsync(string ownerId, string fingerprint)
    {
        if (!fingerprint.StartsWith(PokemonFingerprint.GameBoyPrefix, StringComparison.Ordinal))
            return null;
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Gen3Memories.AsNoTracking().FirstOrDefaultAsync(m => m.OwnerId == ownerId && m.Fingerprint == fingerprint) is { } memory
            ? Names.NatureName(Gen3Memories.NatureOf(memory)) : null;
    }
}

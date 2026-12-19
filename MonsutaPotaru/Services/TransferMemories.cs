using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Souvenirs des Pokémon qui passent entre la 3G, la 4G, la 5G et après (<see cref="TransferMemory"/>, choix de
/// l'utilisateur, 2026-12-19) :
/// <list type="bullet">
/// <item><b>descendu</b> de la 4G ou de la 5G : le Pokémon entier (lieu et date de capture, rubans, Ball, talent, forme, PID,
/// nature), qu'il redevient en y remontant ou en allant plus loin (<see cref="RestoreGen4"/>, <see cref="RestoreGen5"/>),
/// même après un passage en 2G ou en 1G ;</item>
/// <item><b>monté</b> de la 3G ou de la 4G : son lieu et son niveau de capture, rendus en y redescendant
/// (<see cref="Gen4Transfer"/>, <see cref="Gen5Transfer"/>).</item>
/// </list>
/// Écrits à l'arrivée (transfert, retrait, GTS), supprimés une fois rendus. Ils s'enchaînent : un Pokémon de la 5G descendu
/// en 4G puis en 3G a deux souvenirs, chacun sous l'empreinte qu'il avait à l'étape suivante (<see cref="ChainFor"/>). Ils
/// disent aussi quelle empreinte avait un Pokémon dont le PID a changé (<see cref="CurrentOfAsync"/>, doublons).
/// </summary>
public static class TransferMemories
{
    /// <summary>Dernière génération d'où un Pokémon descend en laissant un souvenir.</summary>
    private const int Latest = 5;

    /// <summary>
    /// Les souvenirs qui servent à ce Pokémon pour aller dans ce jeu, dans l'ordre (vide : aucun). En descendant : ceux des
    /// générations traversées (4G puis 3G), d'où il est monté (aucun pour un Pokémon né en 5G, dont le lieu de capture en 4G
    /// n'était pas un vrai ; un Pokémon monté de la 3G à la 5G d'un coup n'a que celui de la 3G). En montant : celui de la 4G, puis celui de la 5G, chacun sous l'empreinte du Pokémon de l'étape d'avant ; un
    /// Pokémon de la 1G ou de la 2G part de celui de la 3G qu'il redevient (<paramref name="gen3"/>).
    /// </summary>
    public static List<TransferMemory> ChainFor(PKM pk, Gen3Memory? gen3, SaveFile to, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        if (to.Generation < pk.Format)
        {
            var fingerprint = PokemonFingerprint.Of(pk);
            return pk is PK4 or PK5 { Gen5: false }
                ? [.. Enumerable.Range(3, pk.Format - 3).Reverse().Where(g => g >= to.Generation)
                    .Select(g => memories.GetValueOrDefault((fingerprint, g))).OfType<TransferMemory>()]
                : [];
        }
        List<TransferMemory> chain = [];
        var step = pk is GBPKM && gen3 is not null ? new PK3(gen3.Data.ToArray()) : pk;
        for (var generation = step.Format + 1; step.Format >= 3 && generation <= Math.Min((int)to.Generation, Latest); generation++)
        {
            if (!memories.TryGetValue((PokemonFingerprint.Of(step), generation), out var memory))
                break;
            chain.Add(memory);
            step = Read(memory);
        }
        return chain;
    }

    /// <summary>
    /// Descendu de la 5G sans s'arrêter en 4G (<see cref="Gen5Transfer.Stage"/>) : ce Pokémon de la 4G n'a jamais été dans un
    /// jeu, il n'a pas de jeu d'origine.
    /// </summary>
    public static bool NeverInGen4(TransferMemory memory) => memory.Generation == 4 && Read(memory).Version == GameVersion.Any;

    /// <summary>Le Pokémon gardé dans ce souvenir.</summary>
    private static PKM Read(TransferMemory memory) => memory.Generation switch
    {
        3 => new PK3(memory.Data.ToArray()),
        4 => new PK4(memory.Data.ToArray()),
        _ => new PK5(memory.Data.ToArray()),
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
        var pk = new PK4(memory.Data.ToArray());
        var evolved = pk.Species != current.Species;
        if (evolved)
        {
            pk.Species = current.Species;
            pk.Form = 0;
            var abilities = pk.PersonalInfo;
            pk.RefreshAbility(abilities.Ability1 != abilities.Ability2 ? (int)(pk.PID & 1) : 0);
        }
        current.CopyContestStatsTo(pk);
        Regain(pk, current, evolved, memory);
        return pk;
    }

    /// <summary>
    /// Le Pokémon de la 5G que redevient ce Pokémon de la 4G (<paramref name="current"/>), comme <see cref="RestoreGen4"/> : il
    /// retrouve son PID, sa nature, son talent (caché compris, celui de son évolution s'il a évolué) et sa forme de Platine
    /// perdue dans Diamant / Perle ; une autre forme changée en 4G (Deoxys, Cheniti) reste.
    /// </summary>
    public static PK5 RestoreGen5(PK4 current, TransferMemory memory)
    {
        var pk = new PK5(memory.Data.ToArray());
        var evolved = pk.Species != current.Species;
        if (evolved)
        {
            var slot = pk.AbilityNumber >> 1; // 1, 2 ou 4 (caché) : premier, second ou troisième talent
            pk.Species = current.Species;
            pk.RefreshAbility(slot);
        }
        var form = Gen5Transfer.HeldForm(current, 5);
        if (form != 0 || pk.Species is not ((ushort)Species.Rotom or (ushort)Species.Shaymin))
            pk.Form = form;
        current.CopyContestStatsTo(pk);
        Regain(pk, current, evolved, memory);
        return pk;
    }

    /// <summary>
    /// Rend à <paramref name="pk"/>, tiré de son souvenir, ce que le Pokémon a gagné depuis dans une génération plus ancienne
    /// (<paramref name="current"/>) : expérience, EV, attaques et PP Plus, bonheur, Pokérus, rubans, et son nom s'il a changé.
    /// </summary>
    private static void Regain(PKM pk, PKM current, bool evolved, TransferMemory memory)
    {
        pk.EXP = current.EXP;
        pk.HeldItem = 0;
        pk.OriginalTrainerFriendship = current.OriginalTrainerFriendship;
        pk.PokerusStrain = current.PokerusStrain;
        pk.PokerusDays = current.PokerusDays;
        if (current.Nickname != memory.Nickname || (evolved && !pk.IsNicknamed))
            Rename(pk, current);
        Gen4Transfer.CopyEvs(current, pk);
        AddRibbons(pk, current);
        pk.SetMoves([current.Move1, current.Move2, current.Move3, current.Move4]);
        (pk.Move1_PPUps, pk.Move2_PPUps, pk.Move3_PPUps, pk.Move4_PPUps) = (current.Move1_PPUps, current.Move2_PPUps, current.Move3_PPUps, current.Move4_PPUps);
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
    }

    /// <summary>Le nom qu'il porte maintenant : son surnom, ou le nom de l'espèce dans sa langue s'il n'en a plus.</summary>
    private static void Rename(PKM pk, PKM current)
    {
        pk.IsNicknamed = current.IsNicknamed;
        pk.Nickname = current.IsNicknamed ? Gen2Transfer.TargetText(pk, current.Nickname) : SpeciesName.GetSpeciesNameGeneration(current.Species, pk.Language, pk.Format);
    }

    /// <summary>
    /// Ajoute à <paramref name="pk"/> (4G ou 5G, qui ont les mêmes) les rubans de <paramref name="from"/> ; depuis la 3G, la
    /// conversion de PKHeX vers la 4G sait changer ses compteurs de concours en rubans.
    /// </summary>
    internal static void AddRibbons(PKM pk, PKM from)
    {
        var owner = from is PK3 ? EntityConverter.ConvertToType(from, typeof(PK4), out _) : from;
        if (owner is null)
            return;
        foreach (var ribbon in PKHeX.Core.RibbonInfo.GetRibbonInfo(owner).Where(r => r.HasRibbon))
            pk.GetType().GetProperty(ribbon.Name)!.SetValue(pk, true);
    }

    /// <summary>Ce Pokémon a un ruban que la 3G ne connaît pas (Sinnoh, Super Concours…), pour la confirmation.</summary>
    public static bool HasGen4Ribbons(PKM pk) => PKHeX.Core.RibbonInfo.GetRibbonInfo(pk)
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
            else if (source is PK5 pk5 && arrived.Format <= 4)
            {
                await DescendAsync(db, pk5, arrived, now);
            }
            else if (arrived.Format >= 4 && arrived.Format > source.Format)
            {
                var gen3 = await Gen3Of(db, source);
                var gen4 = source as PK4 ?? (gen3 is null ? null : await Gen4Of(db, gen3));
                if (gen3 is not null)
                    await ClimbAsync(db, gen3, arrived, now);
                if (gen4 is not null && arrived.Format >= 5)
                    await ClimbFromGen4Async(db, gen4, arrived, now);
            }
        }
    }

    /// <summary>
    /// Un Pokémon de la 5G descendu : il laisse son souvenir sous l'empreinte qu'il a en 4G, et celui de la 4G a servi. Plus
    /// bas, le Pokémon de la 4G par lequel il est passé (<see cref="Gen5Transfer.Stage"/>) descend à son tour, comme s'il s'y
    /// était arrêté.
    /// </summary>
    private static async Task DescendAsync(ApplicationDbContext db, PK5 source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        var gen4 = arrived as PK4 ?? Gen5Transfer.Stage(source, source.Gen5 ? null : await FindAsync(db, (fingerprint, 4)));
        await DeleteAsync(db, fingerprint, 4);
        await WriteAsync(db, source, gen4, now);
        if (arrived.Format <= 3)
            await DescendAsync(db, gen4, arrived, now);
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

    /// <summary>
    /// Un Pokémon de la 4G (<paramref name="gen4"/>) monté en 5G ou plus loin : il y a retrouvé son souvenir de la 5G, s'il en
    /// avait un (supprimé). Il laisse dans tous les cas celui de la 4G : son lieu de capture s'il y est né, et l'empreinte
    /// qu'il y avait, pour reconnaître une vieille copie (<see cref="CurrentOfAsync"/>).
    /// </summary>
    private static async Task ClimbFromGen4Async(ApplicationDbContext db, PK4 gen4, PKM arrived, DateTime now)
    {
        await DeleteAsync(db, PokemonFingerprint.Of(gen4), 5);
        await WriteAsync(db, gen4, arrived, now);
    }

    /// <summary>Le Pokémon de la 4G que redevient ce Pokémon de la 3G en montant ; null s'il n'y est jamais allé.</summary>
    private static async Task<PK4?> Gen4Of(ApplicationDbContext db, PK3 gen3) =>
        await FindAsync(db, (PokemonFingerprint.Of(gen3), 4)) is { } memory ? new PK4(memory.Data.ToArray()) : null;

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
    /// du Pokémon de la 3G que redeviendra un Pokémon de la Game Boy (<paramref name="gen3"/>), et ceux des étapes suivantes.
    /// </summary>
    public static async Task<Dictionary<(string, int), TransferMemory>> OfOwnerAsync(ApplicationDbContext db, string ownerId, IEnumerable<Gen3Memory> gen3)
    {
        var rows = await db.TransferMemories.AsNoTracking()
            .Where(m => db.BankPokemon.Any(p => p.OwnerId == ownerId && p.Fingerprint == m.Fingerprint)
                || db.GtsPokemon.Any(g => g.OwnerId == ownerId && g.Fingerprint == m.Fingerprint))
            .ToListAsync();
        return await WithNextStepsAsync(db, rows, gen3.Select(Gen3Fingerprint));
    }

    /// <summary>
    /// Ces souvenirs, ceux de ces empreintes, et ceux des Pokémon qu'ils gardent, de proche en proche (5G → 4G → 3G : celui de
    /// la 5G est sous l'empreinte de la 4G).
    /// </summary>
    private static async Task<Dictionary<(string, int), TransferMemory>> WithNextStepsAsync(ApplicationDbContext db, List<TransferMemory> rows, IEnumerable<string> fingerprints)
    {
        Dictionary<(string, int), TransferMemory> found = [];
        HashSet<string> seen = [.. rows.Select(m => m.Fingerprint)];
        var next = fingerprints.ToList();
        while (true)
        {
            foreach (var row in rows)
                found[(row.Fingerprint, row.Generation)] = row;
            next.AddRange(rows.Select(m => PokemonFingerprint.Of(Read(m))));
            var wanted = next.Where(seen.Add).ToList();
            if (wanted.Count == 0)
                return found;
            next = [];
            rows = await db.TransferMemories.AsNoTracking().Where(m => wanted.Contains(m.Fingerprint)).ToListAsync();
        }
    }

    /// <summary>Les souvenirs qui servent à ce Pokémon pour aller dans ce jeu (<see cref="ChainFor"/>), pour la GTS.</summary>
    public static async Task<List<TransferMemory>> OfAsync(ApplicationDbContext db, PKM pk, Gen3Memory? gen3, SaveFile to)
    {
        var start = gen3 is null ? PokemonFingerprint.Of(pk) : Gen3Fingerprint(gen3);
        return ChainFor(pk, gen3, to, await WithNextStepsAsync(db, [], [start]));
    }

    /// <summary>
    /// Empreintes actuelles des Pokémon du compte qui avaient l'une de ces empreintes (<paramref name="former"/>) avant un
    /// transfert qui a changé leur PID (5G → 4G, pour garder la nature ; de même un Zarbi vers la 3G, ou un Pokémon parti en 2G
    /// ou en 1G), à l'aller comme au retour : une vieille copie de leur sauvegarde d'avant ne doit pas les faire revenir
    /// (<see cref="PokemonFingerprint.FindAsync"/>).
    /// </summary>
    public static async Task<List<string>> CurrentOfAsync(ApplicationDbContext db, string ownerId, IEnumerable<string> former)
    {
        var gen3 = await Gen3Memories.OfOwnerAsync(db, ownerId);
        var kept = await OfOwnerAsync(db, ownerId, gen3.Values);
        var steps = gen3.Select(m => (Before: Gen3Fingerprint(m.Value), After: m.Key))
            .Concat(kept.Values.Select(m => (Before: PokemonFingerprint.Of(Read(m)), After: m.Fingerprint)))
            .Where(s => s.Before != s.After).ToLookup(s => s.Before, s => s.After);
        HashSet<string> seen = [.. former];
        Queue<string> todo = new(seen);
        List<string> current = [];
        while (todo.TryDequeue(out var fingerprint))
        {
            foreach (var after in steps[fingerprint].Where(seen.Add))
            {
                current.Add(after);
                todo.Enqueue(after);
            }
        }
        return current;
    }
}

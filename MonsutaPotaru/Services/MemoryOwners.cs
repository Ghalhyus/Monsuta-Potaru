using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// À qui sont les souvenirs des Pokémon qui ont changé de génération (<see cref="Gen2Memories"/>, <see cref="Gen3Memories"/>,
/// <see cref="TransferMemories"/>) : au compte qui a le Pokémon, jamais à tout le serveur, car une empreinte se fabrique. Un échange ou
/// la GTS les transmet (<see cref="GiveAsync"/>, appelé par <see cref="PokemonGifts"/>).
/// </summary>
public static class MemoryOwners
{
    /// <summary>Souvenir d'avant ce partage, sans compte : à attribuer au démarrage (<see cref="FillAsync"/>).</summary>
    private const string None = "";

    /// <summary>Souvenir d'avant ce partage dont aucun compte n'avait plus le Pokémon : gardé, jamais rendu à personne.</summary>
    public const string Unknown = "?";

    /// <summary>
    /// Donne au receveur les souvenirs de ces empreintes, dans la transaction de l'échange et avant que le Pokémon arrive. Un receveur
    /// qui a déjà un Pokémon de la même empreinte garde les siens (<paramref name="keepTheirs"/>) : le donneur ne peut pas les remplacer.
    /// </summary>
    public static async Task GiveAsync(ApplicationDbContext db, IReadOnlyCollection<string> fingerprints, string from, string to, bool keepTheirs)
    {
        await GiveAsync(db.Gen2Memories, fingerprints, from, to, keepTheirs);
        await GiveAsync(db.Gen3Memories, fingerprints, from, to, keepTheirs);
        await GiveAsync(db.TransferMemories, fingerprints, from, to, keepTheirs);
    }

    private static async Task GiveAsync<T>(DbSet<T> memories, IReadOnlyCollection<string> fingerprints, string from, string to, bool keepTheirs)
        where T : class, IOwnedMemory
    {
        foreach (var fingerprint in fingerprints)
        {
            var given = memories.Where(m => m.OwnerId == from && m.Fingerprint == fingerprint);
            var theirs = memories.Where(m => m.OwnerId == to && m.Fingerprint == fingerprint);
            if (keepTheirs && await theirs.AnyAsync())
            {
                await given.ExecuteDeleteAsync();
                continue;
            }
            if (!await given.AnyAsync())
                continue;
            await theirs.ExecuteDeleteAsync();
            await given.ExecuteUpdateAsync(u => u.SetProperty(m => m.OwnerId, to));
        }
    }

    /// <summary>Efface les souvenirs d'un compte supprimé.</summary>
    public static async Task ForgetAsync(ApplicationDbContext db, string ownerId)
    {
        await db.Gen2Memories.Where(m => m.OwnerId == ownerId).ExecuteDeleteAsync();
        await db.Gen3Memories.Where(m => m.OwnerId == ownerId).ExecuteDeleteAsync();
        await db.TransferMemories.Where(m => m.OwnerId == ownerId).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Au démarrage : les souvenirs d'avant (sans compte) vont à chaque compte qui a leur Pokémon, avec ceux des étapes suivantes. Les
    /// autres sont mis de côté (<see cref="Unknown"/>), pour ne pas revenir un jour à qui fabriquerait leur empreinte.
    /// </summary>
    public static async Task FillAsync(ApplicationDbContext db)
    {
        if (!await db.Gen2Memories.AnyAsync(m => m.OwnerId == None) && !await db.Gen3Memories.AnyAsync(m => m.OwnerId == None)
            && !await db.TransferMemories.AnyAsync(m => m.OwnerId == None))
            return;
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var ownerId in await db.Users.Select(u => u.Id).ToListAsync())
            await FillAsync(db, ownerId);
        // Attribués : l'original ne sert plus.
        await db.Gen2Memories.Where(m => m.OwnerId == None && db.Gen2Memories.Any(o => o.OwnerId != None && o.Fingerprint == m.Fingerprint)).ExecuteDeleteAsync();
        await db.Gen3Memories.Where(m => m.OwnerId == None && db.Gen3Memories.Any(o => o.OwnerId != None && o.Fingerprint == m.Fingerprint)).ExecuteDeleteAsync();
        await db.TransferMemories.Where(m => m.OwnerId == None
            && db.TransferMemories.Any(o => o.OwnerId != None && o.Fingerprint == m.Fingerprint && o.Generation == m.Generation)).ExecuteDeleteAsync();
        await db.Gen2Memories.Where(m => m.OwnerId == None).ExecuteUpdateAsync(u => u.SetProperty(m => m.OwnerId, Unknown));
        await db.Gen3Memories.Where(m => m.OwnerId == None).ExecuteUpdateAsync(u => u.SetProperty(m => m.OwnerId, Unknown));
        await db.TransferMemories.Where(m => m.OwnerId == None).ExecuteUpdateAsync(u => u.SetProperty(m => m.OwnerId, Unknown));
        await tx.CommitAsync();
    }

    /// <summary>Copie pour ce compte les souvenirs sans compte de ses Pokémon.</summary>
    private static async Task FillAsync(ApplicationDbContext db, string ownerId)
    {
        var gen2 = await OfPokemonOf(db, db.Gen2Memories, ownerId).ToListAsync();
        var gen3 = await OfPokemonOf(db, db.Gen3Memories, ownerId).ToListAsync();
        var first = await OfPokemonOf(db, db.TransferMemories, ownerId).ToListAsync();
        var kept = await TransferMemories.WithNextStepsAsync(new(db, None), first, gen3.Select(TransferMemories.Gen3Fingerprint));
        foreach (var memory in gen2.Concat<IOwnedMemory>(gen3).Concat(kept.Values))
        {
            memory.OwnerId = ownerId;
            db.Add(memory);
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    /// <summary>Les souvenirs sans compte dont ce compte a le Pokémon (collection ou GTS).</summary>
    private static IQueryable<T> OfPokemonOf<T>(ApplicationDbContext db, DbSet<T> memories, string ownerId) where T : class, IOwnedMemory =>
        memories.AsNoTracking().Where(m => m.OwnerId == None
            && (db.BankPokemon.Any(p => p.OwnerId == ownerId && p.Fingerprint == m.Fingerprint)
                || db.GtsPokemon.Any(g => g.OwnerId == ownerId && g.Fingerprint == m.Fingerprint)));
}

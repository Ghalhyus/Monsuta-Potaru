using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Un groupe du stockage interne, pour les listes : <paramref name="Id"/> null pour le groupe par défaut, « Stockage
/// interne ». <paramref name="LivingDexes"/> : les living dex globaux qui le comptent (un au plus, sauf les deux globaux
/// d'avant les groupes, restés ensemble sur « Stockage interne »).
/// </summary>
public sealed record StorageGroupInfo(int? Id, string Name, int Count, IReadOnlyList<LivingDexGame> LivingDexes)
{
    public bool IsDefault => Id is null;

    /// <summary>« 1 Pokémon », « 12 Pokémon ».</summary>
    public string CountLabel => $"{Count} Pokémon";

    /// <summary>
    /// Valeur d'une option de liste (« groupe-12 » ; « » pour « Stockage interne ») ; relue par
    /// <see cref="StorageGroupService.ParseKey"/>.
    /// </summary>
    public string Key => StorageGroupService.KeyOf(Id);
}

/// <summary>Résultat d'une action sur les groupes : message prêt à afficher, et le groupe créé.</summary>
public sealed record StorageGroupResult(bool Ok, string Message, int? Id = null);

/// <summary>
/// Groupes du stockage interne (page « Mes groupes ») : le joueur en crée, les renomme et les supprime ; il y déplace ses
/// Pokémon dans « Transfert », sans limite de taille (la taille de la collection, elle, compte tous les groupes). « Stockage interne »,
/// le groupe par défaut, n'a pas de ligne en base (<see cref="BankPokemon.StorageGroupId"/> null) : il ne se renomme ni
/// ne se supprime. Un groupe supprimé rend ses Pokémon à « Stockage interne » et emporte son living dex global.
/// </summary>
public sealed class StorageGroupService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ILogger<StorageGroupService> logger)
{
    /// <summary>Nom du groupe par défaut.</summary>
    public const string DefaultName = "Stockage interne";

    public const int MaxNameLength = 40;

    /// <summary>Nombre de groupes qu'un compte peut créer (« Stockage interne » en plus).</summary>
    public const int MaxGroups = 100;

    public const string MissingGroupMessage = "Ce groupe n'existe plus : recharge la page.";

    /// <summary>Refus des déplacements en attente : un groupe d'arrivée a disparu.</summary>
    public const string MissingTargetMessage = "Un des groupes où vont tes Pokémon a été supprimé. Annule ces déplacements et recommence.";

    /// <summary>Refus des déplacements en attente : un des Pokémon est parti entre-temps.</summary>
    public const string MissingPokemonMessage =
        "Un des Pokémon déplacés n'est plus dans ton stockage interne (retiré depuis un autre onglet ?). Annule et recommence.";

    private static readonly StringComparer NameOrder = StringComparer.Create(CultureInfo.GetCultureInfo("fr-FR"), CompareOptions.IgnoreCase);

    /// <summary>Début de la valeur de liste d'un groupe créé par le joueur (« groupe-12 »).</summary>
    public const string KeyPrefix = "groupe-";

    /// <summary>
    /// Valeur d'une option de liste pour ce groupe (« groupe-12 » ; « » pour « Stockage interne ») : distincte de
    /// l'identifiant d'une sauvegarde quand les deux sont dans la même liste (origine, destination GTS).
    /// </summary>
    public static string KeyOf(int? id) => id is { } value ? KeyPrefix + value.ToString(CultureInfo.InvariantCulture) : "";

    /// <summary>Valeur de liste d'un groupe créé par le joueur (<see cref="KeyOf"/>) ?</summary>
    public static bool IsGroupKey(string? key) => key is not null && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    /// <summary>Groupe d'une valeur de liste (<see cref="KeyOf"/>) : null pour « Stockage interne » ou une valeur illisible.</summary>
    public static int? ParseKey(string? key) =>
        IsGroupKey(key) && int.TryParse(key![KeyPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>Groupes du compte : « Stockage interne » d'abord, puis les autres par nom, avec leur nombre de Pokémon.</summary>
    public async Task<List<StorageGroupInfo>> ListAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var groups = await db.StorageGroups.AsNoTracking().Where(g => g.OwnerId == ownerId)
            .Select(g => new { g.Id, g.Name }).ToListAsync();
        var counts = await db.BankPokemon.Where(p => p.OwnerId == ownerId && p.StoredSaveId == null)
            .GroupBy(p => p.StorageGroupId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var dexes = await db.LivingDexes.Where(d => d.OwnerId == ownerId && d.StoredSaveId == null)
            .Select(d => new { d.StorageGroupId, d.Game }).ToListAsync();

        int CountOf(int? id) => counts.FirstOrDefault(c => c.Key == id)?.Count ?? 0;
        List<LivingDexGame> DexesOf(int? id) => [.. dexes.Where(d => d.StorageGroupId == id).Select(d => d.Game).Order()];

        return
        [
            new(null, DefaultName, CountOf(null), DexesOf(null)),
            .. groups.OrderBy(g => g.Name, NameOrder).Select(g => new StorageGroupInfo(g.Id, g.Name, CountOf(g.Id), DexesOf(g.Id))),
        ];
    }

    /// <summary>Le groupe existe et appartient à ce compte (« Stockage interne », null : toujours).</summary>
    public static async Task<bool> OwnsAsync(ApplicationDbContext db, string ownerId, int? groupId) =>
        groupId is not { } id || await db.StorageGroups.AnyAsync(g => g.Id == id && g.OwnerId == ownerId);

    /// <summary>Nom d'un groupe du compte (« Stockage interne » pour null), null s'il n'existe pas ou n'est pas à lui.</summary>
    public static async Task<string?> NameAsync(ApplicationDbContext db, string ownerId, int? groupId) =>
        groupId is not { } id ? DefaultName
            : await db.StorageGroups.Where(g => g.Id == id && g.OwnerId == ownerId).Select(g => g.Name).FirstOrDefaultAsync();

    /// <summary>Nouveau groupe vide.</summary>
    public async Task<StorageGroupResult> CreateAsync(string ownerId, string? name)
    {
        var trimmed = (name ?? "").Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        var names = await db.StorageGroups.Where(g => g.OwnerId == ownerId).Select(g => g.Name).ToListAsync();
        if (names.Count >= MaxGroups)
            return new(false, $"Tu as déjà {MaxGroups} groupes : supprimes-en un pour en créer un autre.");
        if (NameProblem(trimmed, names) is { } problem)
            return new(false, problem);

        var group = new StorageGroup { OwnerId = ownerId, Name = trimmed, CreatedAt = DateTime.UtcNow };
        db.StorageGroups.Add(group);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // même nom créé au même moment depuis un autre onglet (index unique)
        {
            return new(false, AlreadyExists(trimmed));
        }
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : groupe {Group} créé.", ownerId, group.Id);
        return new(true, $"Groupe « {trimmed} » créé.", group.Id);
    }

    /// <summary>Change le nom d'un groupe (pas celui de « Stockage interne »).</summary>
    public async Task<StorageGroupResult> RenameAsync(string ownerId, int groupId, string? name)
    {
        var trimmed = (name ?? "").Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        var group = await db.StorageGroups.FirstOrDefaultAsync(g => g.Id == groupId && g.OwnerId == ownerId);
        if (group is null)
            return new(false, MissingGroupMessage);
        if (group.Name == trimmed)
            return new(true, $"Le groupe s'appelle déjà « {trimmed} ».", groupId);
        var others = await db.StorageGroups.Where(g => g.OwnerId == ownerId && g.Id != groupId).Select(g => g.Name).ToListAsync();
        if (NameProblem(trimmed, others) is { } problem)
            return new(false, problem);

        var old = group.Name;
        group.Name = trimmed;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // même nom donné au même moment depuis un autre onglet (index unique)
        {
            return new(false, AlreadyExists(trimmed));
        }
        return new(true, $"Groupe « {old} » renommé en « {trimmed} ».", groupId);
    }

    /// <summary>
    /// Supprime un groupe : ses Pokémon reviennent dans « Stockage interne », son living dex global est supprimé. Tout
    /// ou rien (transaction).
    /// </summary>
    public async Task<StorageGroupResult> DeleteAsync(string ownerId, int groupId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var name = await db.StorageGroups.Where(g => g.Id == groupId && g.OwnerId == ownerId).Select(g => g.Name).FirstOrDefaultAsync();
        if (name is null)
            return new(false, MissingGroupMessage);

        var moved = await db.BankPokemon.Where(p => p.OwnerId == ownerId && p.StorageGroupId == groupId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.StorageGroupId, (int?)null));
        var dexes = await db.LivingDexes.Where(d => d.OwnerId == ownerId && d.StorageGroupId == groupId).ExecuteDeleteAsync();
        await db.StorageGroups.Where(g => g.Id == groupId).ExecuteDeleteAsync();
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : groupe {Group} supprimé ({Moved} Pokémon rendus au stockage interne).", ownerId, groupId, moved);
        var message = $"Groupe « {name} » supprimé.";
        if (moved > 0)
            message += moved == 1 ? $" Son Pokémon est dans « {DefaultName} »." : $" Ses {moved} Pokémon sont dans « {DefaultName} ».";
        if (dexes > 0)
            message += " Son living dex a été supprimé.";
        return new(true, message);
    }

    /// <summary>
    /// Valide les déplacements en attente de « Transfert », d'un groupe à l'autre (null : « Stockage interne »). Tout ou rien :
    /// refusé si un Pokémon n'est plus au stockage interne du compte (retiré ou déposé sur la GTS depuis un autre onglet) ou si
    /// un groupe d'arrivée n'existe plus. Ni la collection, ni les sauvegardes ne changent.
    /// </summary>
    public async Task<StorageGroupResult> MoveAsync(string ownerId, IReadOnlyCollection<PendingMove> moves)
    {
        if (moves.Count == 0)
            return new(false, "Choisis d'abord les Pokémon à déplacer.");
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var names = new List<string>();
        foreach (var group in moves.GroupBy(m => m.GroupId))
        {
            if (await NameAsync(db, ownerId, group.Key) is not { } name)
                return new(false, MissingTargetMessage);
            names.Add(name);
            var ids = group.Select(m => m.Entry.Id).Distinct().ToList();
            var moved = await db.BankPokemon.Where(p => p.OwnerId == ownerId && p.StoredSaveId == null && ids.Contains(p.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StorageGroupId, group.Key));
            if (moved < ids.Count)
                return new(false, MissingPokemonMessage); // transaction abandonnée : rien n'a bougé
        }
        await tx.CommitAsync();
        var count = moves.Count == 1 ? "1 Pokémon déplacé" : $"{moves.Count} Pokémon déplacés";
        return new(true, names.Count == 1 ? $"{count} dans « {names[0]} »." : $"{count}.");
    }

    /// <summary>Pourquoi ce nom ne convient pas (vide, trop long, celui du groupe par défaut, déjà pris), ou null.</summary>
    private static string? NameProblem(string name, IReadOnlyCollection<string> others)
    {
        if (name.Length == 0)
            return "Donne un nom au groupe.";
        if (name.Length > MaxNameLength)
            return $"Le nom d'un groupe a {MaxNameLength} caractères au plus.";
        if (NameOrder.Equals(name, DefaultName))
            return $"« {DefaultName} » est le nom du groupe par défaut : choisis-en un autre.";
        return others.Any(n => NameOrder.Equals(n, name)) ? AlreadyExists(name) : null;
    }

    private static string AlreadyExists(string name) => $"Tu as déjà un groupe « {name} ».";
}

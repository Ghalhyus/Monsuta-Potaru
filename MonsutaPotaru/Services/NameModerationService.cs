using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Un nom bloqué présent sur le site : où il sert et à qui, pour l'onglet « Noms interdits ».</summary>
/// <param name="Word">Le mot interdit qu'il contient.</param>
/// <param name="Uses">« 3 Pokémon, 1 sauvegarde », prêt à afficher.</param>
/// <param name="Owners">Pseudos des comptes (« sans pseudo » compris), dans l'ordre alphabétique.</param>
public sealed record BlockedName(string Name, string Word, string Uses, IReadOnlyList<string> Owners);

/// <summary>Contenu de l'onglet « Noms interdits » : règles ajoutées, et noms bloqués trouvés sur le site.</summary>
public sealed record NameModerationOverview(IReadOnlyList<NameRule> Rules, IReadOnlyList<BlockedName> Blocked);

/// <summary>Ce que bloquerait un mot de plus ; <see cref="Error"/> s'il est refusé.</summary>
/// <param name="Pseudos">Pseudos bloqués : leurs comptes devraient en choisir un autre.</param>
/// <param name="Pokemon">Pokémon cachés en plus.</param>
public sealed record NameRulePreview(string? Error, IReadOnlyList<string> Pseudos, int Pokemon);

/// <summary>
/// Noms insultants (<see cref="NameFilter"/>) : règles de l'administration, et leur application aux comptes. Appliquées au
/// démarrage et à chaque changement de règle : Pokémon cachés (<see cref="BankPokemon.NameHidden"/>), pseudo imposé, offres
/// de la GTS retirées. Chaque action d'administration revérifie le rôle en base.
/// </summary>
public sealed class NameModerationService(IDbContextFactory<ApplicationDbContext> dbFactory, NameFilter names,
    AccountRestrictions restrictions, LiveActivity live, ILogger<NameModerationService> logger)
{
    /// <summary>Noms bloqués affichés au plus.</summary>
    public const int MaxBlockedShown = 200;

    /// <summary>Motif d'un pseudo imposé par le site : le joueur le lit en choisissant le nouveau.</summary>
    public const string PseudoReason = "Ton pseudo contient un mot qui n'est pas permis sur le site.";

    /// <summary>Action du journal qui ne vise aucun compte.</summary>
    private static readonly AdminTarget NoTarget = new(null, null);

    /// <summary>Règles et noms bloqués, pour un administrateur ; null sinon.</summary>
    public async Task<NameModerationOverview?> OverviewAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var rules = await db.NameRules.AsNoTracking().OrderBy(r => r.Key).ToListAsync();
        return new(rules, await BlockedAsync(db));
    }

    /// <summary>Où sert un nom bloqué, avant d'être regroupé par nom.</summary>
    private sealed record Use(string Name, string Kind, int Count, string OwnerId);

    private async Task<List<BlockedName>> BlockedAsync(ApplicationDbContext db)
    {
        var pokemon = await db.BankPokemon.AsNoTracking().Where(p => p.NameHidden)
            .GroupBy(p => new { p.OwnerId, p.Nickname, p.OriginalTrainer })
            .Select(g => new { g.Key.OwnerId, g.Key.Nickname, g.Key.OriginalTrainer, Count = g.Count() }).ToListAsync();
        var saves = await db.StoredSaves.AsNoTracking().Select(s => new { s.OwnerId, s.TrainerName }).ToListAsync();
        var groups = await db.StorageGroups.AsNoTracking().Select(g => new { g.OwnerId, g.Name }).ToListAsync();
        var uses = pokemon.Select(p => new Use(p.Nickname, "Pokémon", p.Count, p.OwnerId))
            .Concat(pokemon.Select(p => new Use(p.OriginalTrainer, "Pokémon de ce dresseur", p.Count, p.OwnerId)))
            .Concat(saves.Select(s => new Use(s.TrainerName, "sauvegarde", 1, s.OwnerId)))
            .Concat(groups.Select(g => new Use(g.Name, "groupe", 1, g.OwnerId)))
            .Where(u => names.IsBlocked(u.Name)).ToList();
        var owners = uses.Select(u => u.OwnerId).Distinct().ToList();
        var pseudos = await db.Users.AsNoTracking().Where(u => owners.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
        return [.. uses.GroupBy(u => u.Name, StringComparer.Ordinal)
            .Select(g => new BlockedName(g.Key, names.Match(g.Key) ?? "", UsesText(g), OwnersText(g, pseudos)))
            .OrderBy(b => NameFilter.KeyOf(b.Name), StringComparer.Ordinal).Take(MaxBlockedShown)];
    }

    private static string UsesText(IEnumerable<Use> uses) =>
        string.Join(", ", uses.GroupBy(u => u.Kind).Select(k => CountText(k.Sum(u => u.Count), k.Key)));

    /// <summary>« 1 sauvegarde », « 2 sauvegardes », « 3 Pokémon ».</summary>
    private static string CountText(int count, string kind) =>
        $"{count} {kind}{(count > 1 && !kind.StartsWith("Pokémon", StringComparison.Ordinal) ? "s" : "")}";

    private static List<string> OwnersText(IEnumerable<Use> uses, Dictionary<string, string?> pseudos) =>
        [.. uses.Select(u => pseudos.GetValueOrDefault(u.OwnerId) is { } name && AccountService.HasPseudo(name) ? name : "sans pseudo")
            .Distinct().Order(StringComparer.CurrentCulture)];

    /// <summary>Ce qui ne va pas dans une règle (venue du navigateur), ou null.</summary>
    private static string? Check(NameRuleKind kind, string text)
    {
        if (!Enum.IsDefined(kind))
            return "Règle inconnue.";
        if (text.Length is 0 or > NameRule.TextMaxLength)
            return $"Écris un mot ou un nom de {NameRule.TextMaxLength} caractères au plus.";
        if (kind == NameRuleKind.Allowed)
            return null;
        var length = NameFilter.FoldWord(text).Length;
        if (kind == NameRuleKind.Anywhere && length < NameFilter.MinAnywhereLength)
            return $"Ce mot est trop court pour être interdit au milieu d'un nom : {NameFilter.MinAnywhereLength} lettres au moins.";
        return length < NameFilter.MinWordLength ? $"Ce mot est trop court : {NameFilter.MinWordLength} lettres au moins." : null;
    }

    /// <summary>
    /// Ce qu'interdire ce mot bloquerait, pour la confirmation : un pseudo imposé ne revient pas en arrière.
    /// </summary>
    public async Task<NameRulePreview> PreviewAsync(string callerId, NameRuleKind kind, string? text)
    {
        text = (text ?? "").Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(AdminService.NotAdminMessage, [], 0);
        if (Check(kind, text) is { } error)
            return new(error, [], 0);
        var key = NameFilter.KeyOf(text);
        var rules = await db.NameRules.AsNoTracking().Where(r => r.Key != key).ToListAsync();
        var after = new NameFilter();
        after.Load([.. rules, new NameRule { Kind = kind, Text = text, Key = key }]);
        var userNames = await db.Users.AsNoTracking().Select(u => u.UserName).ToListAsync();
        var pokemon = await db.BankPokemon.AsNoTracking().Where(p => !p.NameHidden)
            .GroupBy(p => new { p.Nickname, p.OriginalTrainer })
            .Select(g => new { g.Key.Nickname, g.Key.OriginalTrainer, Count = g.Count() }).ToListAsync();
        return new(null,
            [.. userNames.OfType<string>().Where(n => AccountService.HasPseudo(n) && after.IsBlocked(n)).Order(StringComparer.CurrentCulture)],
            pokemon.Where(p => after.PokemonProblem(p.Nickname, p.OriginalTrainer) is not null).Sum(p => p.Count));
    }

    /// <summary>Interdit un mot ou permet un nom (remplace la règle du même texte), et l'applique aussitôt.</summary>
    public async Task<AdminResult> AddAsync(string callerId, NameRuleKind kind, string? text)
    {
        text = (text ?? "").Trim();
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        if (Check(kind, text) is { } error)
            return new(false, error);
        var key = NameFilter.KeyOf(text);
        var allowed = kind == NameRuleKind.Allowed;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.NameRules.Where(r => r.Key == key).ExecuteDeleteAsync();
            db.NameRules.Add(new NameRule { Kind = kind, Text = text, Key = key, CreatedAt = DateTime.UtcNow });
            await ModerationService.NoteAsync(db, callerId, NoTarget, allowed ? AdminActionKind.NameAllowed : AdminActionKind.NameForbidden, text, null);
            await tx.CommitAsync();
        }
        await ApplyAsync(db);
        return new(true, allowed ? $"« {text} » est permis." : $"« {text} » est interdit.");
    }

    /// <summary>Retire une règle : seule la liste du site s'applique alors à ce mot ou à ce nom.</summary>
    public async Task<AdminResult> RemoveAsync(string callerId, int ruleId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var rule = await db.NameRules.FirstOrDefaultAsync(r => r.Id == ruleId);
        if (rule is null)
            return new(false, "Cette règle n'existe plus.");
        db.NameRules.Remove(rule);
        await ModerationService.NoteAsync(db, callerId, NoTarget, AdminActionKind.NameRuleRemoved, rule.Text, null); // enregistre les deux
        await ApplyAsync(db);
        return new(true, $"La règle « {rule.Text} » est retirée.");
    }

    /// <summary>Au démarrage : règles chargées, puis appliquées à ce qui est déjà enregistré.</summary>
    public async Task ApplyAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await ApplyAsync(db);
    }

    private async Task ApplyAsync(ApplicationDbContext db)
    {
        names.Load(await db.NameRules.AsNoTracking().ToListAsync());
        await HidePokemonAsync(db);
        await ImposePseudosAsync(db);
        await EndOffersAsync(db);
    }

    /// <summary>Recalcule <see cref="BankPokemon.NameHidden"/> ; n'écrit que ce qui change.</summary>
    private async Task HidePokemonAsync(ApplicationDbContext db)
    {
        var pairs = await db.BankPokemon.AsNoTracking().Select(p => new { p.Nickname, p.OriginalTrainer, p.NameHidden }).Distinct().ToListAsync();
        foreach (var pair in pairs)
        {
            var hidden = names.PokemonProblem(pair.Nickname, pair.OriginalTrainer) is not null;
            if (hidden != pair.NameHidden)
                await db.BankPokemon.Where(p => p.Nickname == pair.Nickname && p.OriginalTrainer == pair.OriginalTrainer)
                    .ExecuteUpdateAsync(u => u.SetProperty(p => p.NameHidden, hidden));
        }
    }

    /// <summary>Les comptes au pseudo insultant doivent en choisir un autre, comme quand un administrateur l'impose.</summary>
    private async Task ImposePseudosAsync(ApplicationDbContext db)
    {
        var users = await db.Users.AsNoTracking().Select(u => new { u.Id, u.UserName }).ToListAsync();
        foreach (var user in users.Where(u => AccountService.HasPseudo(u.UserName) && names.IsBlocked(u.UserName)))
        {
            await ModerationService.ImposePseudoAsync(db, null, new(user.Id, user.UserName), PseudoReason);
            restrictions.RequirePseudoChange(user.Id);
            live.EndSessions(user.Id);
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Compte {User} : nouveau pseudo imposé par la liste des noms interdits.", user.Id);
        }
    }

    /// <summary>Les offres de la GTS au nom insultant sont retirées : leur Pokémon va dans la boîte de réception du déposant.</summary>
    private async Task EndOffersAsync(ApplicationDbContext db)
    {
        var offers = await db.GtsPokemon.AsNoTracking().Where(g => g.Status == GtsStatus.Offered).ToListAsync();
        var blocked = offers.Where(g => names.PokemonProblem(g.Nickname, GtsService.TrainerOf(g)) is not null).ToList();
        var now = DateTime.UtcNow;
        foreach (var offer in blocked)
        {
            var note = $"Son nom ou celui de son dresseur n'est pas permis en multijoueurs : ton offre est retirée, {offer.Nickname} te revient.";
            await db.GtsPokemon.Where(g => g.Id == offer.Id && g.Status == GtsStatus.Offered).ExecuteUpdateAsync(u => u // peut-être acceptée entre-temps
                .SetProperty(g => g.Status, GtsStatus.Cancelled)
                .SetProperty(g => g.ArrivedAt, now)
                .SetProperty(g => g.StoredSaveId, (int?)null)
                .SetProperty(g => g.Note, note));
        }
        foreach (var owner in blocked.Select(o => o.OwnerId).Distinct())
            live.NotifyGts(owner);
    }
}

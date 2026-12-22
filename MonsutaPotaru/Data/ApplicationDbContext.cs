using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MonsutaPotaru.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<BankPokemon> BankPokemon => Set<BankPokemon>();
    public DbSet<StorageGroup> StorageGroups => Set<StorageGroup>();
    public DbSet<StoredSave> StoredSaves => Set<StoredSave>();
    public DbSet<SaveModification> SaveModifications => Set<SaveModification>();
    public DbSet<WalletOperation> WalletOperations => Set<WalletOperation>();
    public DbSet<Park> Parks => Set<Park>();
    public DbSet<ParkMember> ParkMembers => Set<ParkMember>();
    public DbSet<SyncDevice> SyncDevices => Set<SyncDevice>();
    public DbSet<SyncPairingCode> SyncPairingCodes => Set<SyncPairingCode>();
    public DbSet<SyncSaveLocation> SyncSaveLocations => Set<SyncSaveLocation>();
    public DbSet<LivingDex> LivingDexes => Set<LivingDex>();
    public DbSet<Completion> Completions => Set<Completion>();
    public DbSet<RibbonTracker> RibbonTrackers => Set<RibbonTracker>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<FriendRequest> FriendRequests => Set<FriendRequest>();
    public DbSet<PlayerBlock> PlayerBlocks => Set<PlayerBlock>();
    public DbSet<TradeRecord> TradeRecords => Set<TradeRecord>();
    public DbSet<BattleRecord> BattleRecords => Set<BattleRecord>();
    public DbSet<ChessRecord> ChessRecords => Set<ChessRecord>();
    public DbSet<ChessTeamDraft> ChessTeamDrafts => Set<ChessTeamDraft>(); // administration → « Brouillons d'échecs »
    public DbSet<HideSeekRecord> HideSeekRecords => Set<HideSeekRecord>();
    public DbSet<GtsPokemon> GtsPokemon => Set<GtsPokemon>();
    public DbSet<GtsWish> GtsWishes => Set<GtsWish>(); // Pokémon demandés par chaque offre de la GTS (un à trois)
    public DbSet<SupervisionSnapshot> SupervisionSnapshots => Set<SupervisionSnapshot>(); // administration → « Supervision »
    public DbSet<SiteError> SiteErrors => Set<SiteError>(); // administration → « Supervision », onglet « Erreurs »
    public DbSet<PokemonOrigin> PokemonOrigins => Set<PokemonOrigin>(); // vrai jeu d'origine des Pokémon de la 1re et la 2e génération
    public DbSet<Gen2Memory> Gen2Memories => Set<Gen2Memory>(); // ce qu'un Pokémon de la 2G parti en 1G retrouve à son retour
    public DbSet<Gen3Memory> Gen3Memories => Set<Gen3Memory>(); // le Pokémon de la 3G parti en 2G, qu'il redevient au retour
    public DbSet<TransferMemory> TransferMemories => Set<TransferMemory>(); // le Pokémon de la 4G parti en 3G, celui de la 3G monté en 4G et après
    public DbSet<GivenPokemon> GivenPokemon => Set<GivenPokemon>(); // Pokémon donnés à un autre joueur : pas de retour par une vieille sauvegarde
    public DbSet<SaveConflict> SaveConflicts => Set<SaveConflict>(); // administration → « Sauvegardes » : parties refusées, stockées par un autre compte
    public DbSet<InviteCode> InviteCodes => Set<InviteCode>(); // administration → « Général » : codes d'invitation à usage unique
    public DbSet<AdminAction> AdminActions => Set<AdminAction>(); // administration → « Journal » : suspensions, suppressions, rôles
    public DbSet<RefusedUpload> RefusedUploads => Set<RefusedUpload>(); // administration → « Envois refusés » (hackroms, Pokémon modifiés)
    public DbSet<NameRule> NameRules => Set<NameRule>(); // administration → « Noms interdits » : mots interdits, noms permis
    public DbSet<SitePokemon> SitePokemon => Set<SitePokemon>(); // Pokémon écrits par le site, que le contrôle des envois ne juge pas

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRole>().HasData(SiteRoles.All);
        builder.Entity<SiteSetting>(e => e.HasKey(s => s.Key));
        builder.Entity<ApplicationUser>(e => e.HasIndex(u => u.FriendCode).IsUnique());
        builder.Entity<SupervisionSnapshot>(e => e.HasKey(s => s.Day));
        builder.Entity<SiteError>(e => e.HasIndex(s => s.At));
        builder.Entity<NameRule>(e =>
        {
            e.HasIndex(r => r.Key).IsUnique();
            e.Property(r => r.Text).HasMaxLength(NameRule.TextMaxLength);
        });
        builder.Entity<PokemonOrigin>(e => e.HasKey(o => o.Fingerprint));
        builder.Entity<SitePokemon>(e => e.HasKey(p => p.Fingerprint));
        builder.Entity<RefusedUpload>(e =>
        {
            e.HasIndex(u => new { u.Status, u.CreatedAt });
            e.HasIndex(u => new { u.OwnerId, u.IdentityKey });
            e.HasOne(u => u.Owner).WithMany().HasForeignKey(u => u.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(u => u.DeciderPseudo).HasMaxLength(64);
        });
        // Souvenirs : pas de lien vers le compte, les plus anciens n'en ont pas (MemoryOwners) ; effacés avec lui (MemoryOwners.ForgetAsync).
        builder.Entity<Gen2Memory>(e => e.HasKey(m => new { m.OwnerId, m.Fingerprint }));
        builder.Entity<Gen3Memory>(e => e.HasKey(m => new { m.OwnerId, m.Fingerprint }));
        builder.Entity<TransferMemory>(e => e.HasKey(m => new { m.OwnerId, m.Fingerprint, m.Generation }));
        builder.Entity<GivenPokemon>(e =>
        {
            e.HasKey(g => new { g.OwnerId, g.Fingerprint });
            e.HasIndex(g => new { g.HolderId, g.CurrentFingerprint });
            e.HasOne(g => g.Owner).WithMany().HasForeignKey(g => g.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(g => g.Holder).WithMany().HasForeignKey(g => g.HolderId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<SaveConflict>(e =>
        {
            e.HasIndex(c => new { c.StoredSaveId, c.ClaimantId }).IsUnique();
            e.HasOne(c => c.StoredSave).WithMany().HasForeignKey(c => c.StoredSaveId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Claimant).WithMany().HasForeignKey(c => c.ClaimantId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<InviteCode>(e =>
        {
            e.HasIndex(c => c.Code).IsUnique();
            e.Property(c => c.Code).HasMaxLength(32);
            e.HasOne(c => c.UsedBy).WithMany().HasForeignKey(c => c.UsedById).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<AdminAction>(e =>
        {
            e.HasIndex(a => a.At);
            e.Property(a => a.ActorPseudo).HasMaxLength(64);
            e.Property(a => a.TargetPseudo).HasMaxLength(64);
            e.Property(a => a.Detail).HasMaxLength(128);
            e.Property(a => a.Reason).HasMaxLength(500);
            // La ligne reste quand un compte est supprimé : seuls ses liens deviennent null.
            e.HasOne(a => a.Actor).WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.Target).WithMany().HasForeignKey(a => a.TargetId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Friendship>(e =>
        {
            e.HasKey(f => new { f.UserId, f.FriendId });
            e.HasOne(f => f.User).WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.Friend).WithMany().HasForeignKey(f => f.FriendId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TradeRecord>(e =>
        {
            e.HasIndex(t => t.FirstId);
            e.HasIndex(t => t.SecondId);
        });

        builder.Entity<BattleRecord>(e =>
        {
            e.HasIndex(b => b.FirstId);
            e.HasIndex(b => b.SecondId);
        });

        builder.Entity<ChessRecord>(e =>
        {
            e.HasIndex(c => c.WhiteId);
            e.HasIndex(c => c.BlackId);
        });

        builder.Entity<HideSeekRecord>(e =>
        {
            e.HasIndex(h => h.UserId);
            e.HasIndex(h => h.GameId);
        });

        builder.Entity<GtsPokemon>(e =>
        {
            e.HasIndex(g => new { g.Status, g.Species }); // recherche des offres
            e.HasIndex(g => g.OwnerId);
            e.HasIndex(g => g.StoredSaveId);
            e.HasOne(g => g.Owner).WithMany().HasForeignKey(g => g.OwnerId).OnDelete(DeleteBehavior.Cascade);
            // La suppression de la sauvegarde retire d'abord l'offre (StoredSaveService.RemoveAsync) ; le lien tombe ensuite.
            e.HasOne(g => g.StoredSave).WithMany().HasForeignKey(g => g.StoredSaveId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<GtsWish>(e =>
        {
            e.HasIndex(w => w.Species); // « Uniquement si je possède le Pokémon demandé »
            e.HasOne(w => w.GtsPokemon).WithMany(g => g.Wishes).HasForeignKey(w => w.GtsPokemonId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FriendRequest>(e =>
        {
            e.HasIndex(r => new { r.FromId, r.ToId }).IsUnique(); // une demande par sens et par paire
            e.HasIndex(r => r.ToId);
            e.HasOne(r => r.From).WithMany().HasForeignKey(r => r.FromId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.To).WithMany().HasForeignKey(r => r.ToId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PlayerBlock>(e =>
        {
            e.HasKey(b => new { b.BlockerId, b.BlockedId });
            e.HasIndex(b => b.BlockedId); // les effets valent dans les deux sens
            e.HasOne(b => b.Blocker).WithMany().HasForeignKey(b => b.BlockerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(b => b.Blocked).WithMany().HasForeignKey(b => b.BlockedId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BankPokemon>(e =>
        {
            e.HasIndex(p => new { p.OwnerId, p.DepositedAt });
            e.HasIndex(p => new { p.OwnerId, p.Fingerprint }); // doublons (vieille copie d'une sauvegarde)
            e.HasOne(p => p.Owner).WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.StoredSave).WithMany().HasForeignKey(p => p.StoredSaveId).OnDelete(DeleteBehavior.Cascade);
            // Groupe supprimé : ses Pokémon reviennent dans « Stockage interne » (StorageGroupService.DeleteAsync le fait aussi).
            e.HasOne(p => p.StorageGroup).WithMany().HasForeignKey(p => p.StorageGroupId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<StorageGroup>(e =>
        {
            e.HasIndex(g => new { g.OwnerId, g.Name }).IsUnique(); // deux groupes d'un compte n'ont pas le même nom
            e.HasOne(g => g.Owner).WithMany().HasForeignKey(g => g.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StoredSave>(e =>
        {
            e.HasIndex(s => s.IdentityKey).IsUnique(); // une sauvegarde par serveur, tous comptes confondus
            e.HasIndex(s => s.OwnerId);
            e.HasOne(s => s.Owner).WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(s => s.Version).IsConcurrencyToken();
        });

        // Pas de lien vers StoredSave : la trace doit survivre à la suppression de la sauvegarde stockée.
        builder.Entity<SaveModification>(e => e.HasKey(m => m.IdentityKey));

        builder.Entity<WalletOperation>(e =>
        {
            e.HasIndex(o => new { o.OwnerId, o.At });
            e.HasOne(o => o.Owner).WithMany().HasForeignKey(o => o.OwnerId).OnDelete(DeleteBehavior.Cascade);
            // Supprimer une sauvegarde garde l'historique : le libellé reste dans SaveLabel.
            e.HasOne(o => o.StoredSave).WithMany().HasForeignKey(o => o.StoredSaveId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Park>(e =>
        {
            e.HasIndex(p => new { p.OwnerId, p.Landscape }).IsUnique(); // un parc par paysage
            e.HasOne(p => p.Owner).WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ParkMember>(e =>
        {
            e.HasKey(m => m.BankPokemonId); // un Pokémon est dans un parc (un seul) ou dans aucun
            e.HasIndex(m => m.OwnerId);
            e.HasIndex(m => m.ParkId);
            // Le Pokémon disparaît (retiré, sauvegarde supprimée) : il quitte le parc. Sauvegarde remplacée : ParkStays.
            e.HasOne(m => m.BankPokemon).WithOne().HasForeignKey<ParkMember>(m => m.BankPokemonId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Park).WithMany().HasForeignKey(m => m.ParkId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SyncDevice>(e =>
        {
            e.HasIndex(d => d.TokenHash).IsUnique(); // la console est retrouvée par son jeton
            e.HasIndex(d => d.OwnerId);
            e.HasOne(d => d.Owner).WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SyncSaveLocation>(e =>
        {
            e.HasIndex(l => new { l.DeviceId, l.Key }).IsUnique(); // un fichier de la console = une sauvegarde stockée
            e.HasIndex(l => l.StoredSaveId);
            // Console retirée ou sauvegarde supprimée : l'emplacement ne veut plus rien dire.
            e.HasOne(l => l.Device).WithMany().HasForeignKey(l => l.DeviceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.StoredSave).WithMany().HasForeignKey(l => l.StoredSaveId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LivingDex>(e =>
        {
            e.HasIndex(d => new { d.OwnerId, d.Game, d.Shiny }).IsUnique(); // un normal et un chromatique par jeu et par compte
            e.HasIndex(d => d.StoredSaveId).IsUnique(); // une sauvegarde ne sert qu'à un living dex
            e.HasOne(d => d.Owner).WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.Cascade);
            // La sauvegarde est supprimée : son living dex aussi (la confirmation de suppression le signale).
            e.HasOne(d => d.StoredSave).WithMany().HasForeignKey(d => d.StoredSaveId).OnDelete(DeleteBehavior.Cascade);
            // Un groupe ne sert qu'à un living dex ; supprimé, son living dex aussi (la confirmation le signale).
            e.HasIndex(d => d.StorageGroupId).IsUnique();
            e.HasOne(d => d.StorageGroup).WithMany().HasForeignKey(d => d.StorageGroupId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Completion>(e =>
        {
            e.HasIndex(c => new { c.OwnerId, c.Game }).IsUnique(); // une complétion par jeu et par compte
            e.HasIndex(c => c.StoredSaveId).IsUnique(); // une sauvegarde ne sert qu'à une complétion
            e.HasOne(c => c.Owner).WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Cascade);
            // La sauvegarde est supprimée : sa complétion aussi (la confirmation de suppression le signale).
            e.HasOne(c => c.StoredSave).WithMany().HasForeignKey(c => c.StoredSaveId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RibbonTracker>(e =>
        {
            e.HasIndex(r => new { r.OwnerId, r.Fingerprint }).IsUnique(); // un suivi par Pokémon et par compte
            e.HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SyncPairingCode>(e =>
        {
            e.HasKey(c => c.Code);
            e.HasIndex(c => c.OwnerId);
            e.HasOne(c => c.Owner).WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

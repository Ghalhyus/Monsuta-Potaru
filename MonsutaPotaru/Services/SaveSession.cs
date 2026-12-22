using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Pokémon retiré de la sauvegarde, en attente d'être enregistré dans la banque : <see cref="Pokemon"/> pour un jeu,
/// <see cref="Cobblemon"/> pour un monde Minecraft (l'autre est null). <see cref="GroupId"/> : le groupe du stockage
/// interne où il entrera (null : « Stockage interne »), celui affiché au moment du dépôt.
/// </summary>
public sealed record PendingDeposit(PKM? Pokemon, int Box, int Slot, CobblemonPokemon? Cobblemon = null, int? GroupId = null);

/// <summary>
/// Pokémon sorti de la banque et placé dans la sauvegarde, en attente de validation ; <see cref="PpUps"/> : les PP Plus des
/// attaques qu'il y oublie, rangés dans cette sauvegarde (null : aucun).
/// </summary>
public sealed record PendingWithdrawal(int BankId, int Box, int Slot, PpUpsReturn? PpUps = null);

/// <summary>
/// Pokémon du stockage interne qui change de groupe, en attente de validation : <see cref="Entry"/> tel qu'il est dans son
/// groupe de départ, <see cref="GroupId"/> le groupe d'arrivée (null : « Stockage interne »).
/// </summary>
public sealed record PendingMove(BankPokemon Entry, int? GroupId);

/// <summary>
/// Sauvegarde ouverte dans « Transfert » pendant la session de l'utilisateur (un circuit Blazor) : une sauvegarde
/// stockée (<see cref="StoredSaveId"/>), de jeu (<see cref="Save"/>, PKHeX) ou monde Minecraft All the Mons
/// (<see cref="Minecraft"/>, Cobblemon). Les dépôts/retraits restent « en attente » tant que l'utilisateur n'a pas validé
/// (<see cref="BankService.CommitAsync"/>, qui écrit la sauvegarde sur le serveur) : rien n'est perdu ni dupliqué s'il
/// abandonne.
/// <para>
/// Les deux mondes restent séparés : un Pokémon de Minecraft ne retourne que dans Minecraft, un Pokémon des jeux ne va
/// jamais dans Minecraft (<see cref="WithdrawalProblem(BankPokemon)"/>).
/// </para>
/// </summary>
public sealed partial class SaveSession
{
    public SaveFile? Save { get; private set; }
    public CobblemonSave? Minecraft { get; private set; }
    public string FileName { get; private set; } = "";
    public byte[]? OriginalData { get; private set; }

    /// <summary>Sauvegarde stockée ouverte (<see cref="Open"/>) ; null pour un fichier lu par <see cref="TryLoad"/> seul.</summary>
    public int? StoredSaveId { get; private set; }

    /// <summary>
    /// Version de la sauvegarde stockée à son ouverture (<see cref="Data.StoredSave.Version"/>) : la validation est refusée
    /// si elle a changé entre-temps (autre onglet, échange, GTS, mise à jour).
    /// </summary>
    public int StoredVersion { get; private set; }

    public List<PendingDeposit> Deposits { get; } = [];
    public List<PendingWithdrawal> Withdrawals { get; } = [];

    /// <summary>
    /// Déplacements d'un groupe à l'autre (aucune sauvegarde ouverte : les deux colonnes montrent un groupe), écrits par
    /// <see cref="StorageGroupService.MoveAsync"/> à la validation.
    /// </summary>
    public List<PendingMove> Moves { get; } = [];

    /// <summary>
    /// Ce que montrent les deux colonnes de « Transfert » (gauche, droite), gardé d'une visite de la page à l'autre. Au
    /// départ : rien à gauche, « Stockage interne » à droite.
    /// </summary>
    public (TransferPlace Left, TransferPlace Right) Places { get; set; } = (TransferPlace.None, TransferPlace.DefaultGroup);

    /// <summary>
    /// Jeu d'origine connu des Pokémon de la 1re et de la 2e génération du compte, par empreinte
    /// (<see cref="PokemonOrigins.OfOwnerAsync"/>, chargé par <see cref="BankService.OpenAsync"/>) : un transfert vers la 7e
    /// génération et suivantes l'écrit dans le Pokémon.
    /// </summary>
    public IReadOnlyDictionary<string, GameVersion> Origins { get; set; } = new Dictionary<string, GameVersion>();

    /// <summary>
    /// Jeu d'une sauvegarde de la 1re ou de la 2e génération (<see cref="SaveVersion.GameBoyGame"/>), lu à son ouverture :
    /// les Pokémon qui la quittent ne le changent pas (il dépend des espèces du dresseur) ; null pour une autre sauvegarde.
    /// </summary>
    public (GameVersion Version, string Name)? GameBoyOrigin { get; private set; }

    /// <summary>
    /// Souvenirs de la 2e génération des Pokémon de la 1re génération du compte, par empreinte
    /// (<see cref="Gen2Memories.OfOwnerAsync"/>, chargé par <see cref="BankService.OpenAsync"/>) : rendus quand ils quittent
    /// la 1G.
    /// </summary>
    public IReadOnlyDictionary<string, Gen2Memory> Memories { get; set; } = new Dictionary<string, Gen2Memory>();

    /// <summary>Souvenir de la 2G de ce Pokémon de la 1G (<see cref="Memories"/>), null sinon.</summary>
    internal Gen2Memory? MemoryOf(PKM pk) =>
        pk is PK1 && Memories.TryGetValue(PokemonFingerprint.Of(pk), out var memory) ? memory : null;

    /// <summary>
    /// Souvenirs de la 3e génération des Pokémon de la 1re et de la 2e génération du compte, par empreinte
    /// (<see cref="Gen3Memories.OfOwnerAsync"/>, chargé par <see cref="BankService.OpenAsync"/>) : ils redeviennent le
    /// Pokémon de la 3G qu'ils étaient en allant en 3G et après.
    /// </summary>
    public IReadOnlyDictionary<string, Gen3Memory> MemoriesOfGen3 { get; set; } = new Dictionary<string, Gen3Memory>();

    /// <summary>Souvenir de la 3G de ce Pokémon de la 1G ou de la 2G (<see cref="MemoriesOfGen3"/>), null sinon.</summary>
    internal Gen3Memory? Gen3MemoryOf(PKM pk) =>
        pk is GBPKM && MemoriesOfGen3.TryGetValue(PokemonFingerprint.Of(pk), out var memory) ? memory : null;

    /// <summary>
    /// Souvenirs des Pokémon du compte passés entre la 3G, la 4G, la 5G et après, par empreinte et génération
    /// (<see cref="TransferMemories.OfOwnerAsync"/>, chargé par <see cref="BankService.OpenAsync"/>).
    /// </summary>
    public IReadOnlyDictionary<(string Fingerprint, int Generation), TransferMemory> KeptMemories { get; set; } =
        new Dictionary<(string, int), TransferMemory>();

    /// <summary>Les souvenirs qui servent à ce Pokémon pour aller dans ce jeu (<see cref="TransferMemories.ChainFor"/>).</summary>
    internal List<TransferMemory> KeptFor(PKM pk, SaveFile to) => TransferMemories.ChainFor(pk, Gen3MemoryOf(pk), to, KeptMemories);

    /// <summary>Ce que le site sait du passé de ce Pokémon, pour aller dans ce jeu : jeu d'origine et souvenirs.</summary>
    private PokemonPast PastOf(PKM pk, SaveFile to, GameVersion origin) =>
        TransferMemories.PastFor(pk, to, new PokemonPast(origin, MemoryOf(pk), Gen3MemoryOf(pk)), KeptMemories);

    /// <summary>Jeu d'origine connu de ce Pokémon (<see cref="Origins"/>), Any sinon.</summary>
    private GameVersion OriginOf(PKM pk) =>
        pk is GBPKM && Origins.TryGetValue(PokemonFingerprint.Of(pk), out var origin) ? origin : GameVersion.Any;

    /// <summary>
    /// Nom du jeu de la sauvegarde ouverte, exact quand le site le devine (<see cref="SaveVersion.Exact"/> : ses Pokémon,
    /// le nom de son fichier), sinon celui du groupe ; vide sans sauvegarde de jeu.
    /// </summary>
    public string GameName => Save is null ? "" : Names.GameName(Save, FileName);

    public bool IsLoaded => Save is not null || Minecraft is not null;
    public bool HasChanges => Deposits.Count > 0 || Withdrawals.Count > 0 || Moves.Count > 0 || Target?.Transfers.Count > 0;

    /// <summary>Refus d'un Pokémon des jeux dans un monde Minecraft.</summary>
    public const string GameToMinecraftRefusal = "Les Pokémon des jeux ne peuvent pas aller dans Minecraft.";

    /// <summary>Refus d'un Pokémon de Minecraft dans une sauvegarde de jeu.</summary>
    public const string MinecraftToGameRefusal = "Un Pokémon de Minecraft ne peut retourner que dans un monde All the Mons.";

    /// <summary>Refus de toute action pendant la validation (<see cref="IsCommitting"/>).</summary>
    public const string CommittingMessage = "Validation en cours : attends qu'elle soit finie.";

    /// <summary>
    /// Une validation est en cours : rien ne peut changer jusqu'à sa fin. Le bouton grisé n'arrête pas un événement envoyé au
    /// serveur, et une page « Transfert » rouverte entre-temps partage cette session : un Pokémon retiré ou remis dans la
    /// sauvegarde après son écriture y resterait en mémoire, sans plus rien en attente, et la validation suivante l'écrirait
    /// alors qu'il est encore au stockage interne.
    /// </summary>
    public bool IsCommitting { get; private set; }

    /// <summary>
    /// Fige la session le temps d'une validation, jusqu'à ce que l'appelant libère le résultat. Lève une
    /// <see cref="InvalidOperationException"/> au message prêt à afficher si une autre est déjà en cours.
    /// </summary>
    internal IDisposable BeginCommit()
    {
        if (IsCommitting)
            throw new InvalidOperationException(CommittingMessage);
        IsCommitting = true;
        return new CommitLock(this);
    }

    private sealed class CommitLock(SaveSession session) : IDisposable
    {
        public void Dispose() => session.IsCommitting = false;
    }

    /// <summary>Validation en cours : refus, avec le message à afficher.</summary>
    private bool IsFrozen(out string error)
    {
        error = IsCommitting ? CommittingMessage : "";
        return IsCommitting;
    }

    /// <summary>Lit un fichier de sauvegarde (ou le zip d'un monde) qui ne vient pas de « Mes sauvegardes » (tests).</summary>
    public bool TryLoad(byte[] data, string fileName, out string error)
    {
        if (IsFrozen(out error))
            return false;
        StoredSaveId = null;
        return Load(data, fileName, out error);
    }

    private bool Load(byte[] data, string fileName, out string error)
    {
        if (CobblemonSave.IsZip(data))
        {
            if (CobblemonSave.TryRead(data, out error) is not { } world)
                return false;
            // level.dat donne l'identité du monde : sans elle, un monde stocké pourrait passer ici (même règle que les jeux).
            if (!world.HasLevel)
            {
                error = CobblemonSave.NoLevelMessage;
                return false;
            }
            Opened(null, world, data, fileName);
            return true;
        }

        // PKHeX peut modifier le tableau : on lui passe une copie pour garder l'original intact.
        if (!SaveUtil.TryGetSaveFile(data.ToArray(), out var sav, fileName))
        {
            error = "Fichier non reconnu comme une sauvegarde Pokémon.";
            return false;
        }
        if (!sav.HasBox)
        {
            error = "Cette sauvegarde n'a pas de boîtes PC.";
            return false;
        }
        SaveVersion.Refine(sav, fileName); // Vert Feuille, que PKHeX prend pour Rouge Feu

        Opened(sav, null, data, fileName);
        error = "";
        return true;
    }

    /// <summary>Ouvre une sauvegarde stockée (son fichier, tel que le garde « Mes sauvegardes »).</summary>
    public bool Open(int storedSaveId, int version, byte[] data, string fileName, out string error)
    {
        if (IsFrozen(out error) || !Load(data, fileName, out error))
            return false;
        StoredSaveId = storedSaveId;
        StoredVersion = version;
        Target = null; // une autre source : la cible est à choisir de nouveau
        return true;
    }

    private void Opened(SaveFile? sav, CobblemonSave? world, byte[] data, string fileName)
    {
        Save = sav;
        GameBoyOrigin = sav is SAV1 or SAV2 ? PokemonOrigins.GameOf(sav, fileName) : null;
        Minecraft = world;
        FileName = fileName;
        OriginalData = data;
        Deposits.Clear();
        Withdrawals.Clear();
        Moves.Clear();
    }

    /// <summary>Annule toutes les opérations en attente en rechargeant la sauvegarde d'origine.</summary>
    public void Reset()
    {
        if (IsCommitting)
            return;
        if (OriginalData is not null)
            Load(OriginalData, FileName, out _);
        Moves.Clear();
        Target?.Reset();
    }

    public void Close()
    {
        if (IsCommitting)
            return;
        Target = null;
        Save = null;
        Minecraft = null;
        OriginalData = null;
        FileName = "";
        StoredSaveId = null;
        Deposits.Clear();
        Withdrawals.Clear();
        Moves.Clear();
    }

    // ---------- Boîtes (communes aux deux formats) ----------

    /// <summary>Nombre de boîtes ; pour Minecraft, l'équipe (boîte 0) puis les boîtes du PC.</summary>
    public int BoxCount => Save?.BoxCount ?? Minecraft?.PageCount ?? 0;

    /// <summary>
    /// Cette case existe. Le numéro de boîte vient du navigateur, et PKHeX ne le vérifie pas : après la dernière boîte, il lit
    /// (et écrit) le reste du fichier, où le contrôle à l'envoi et la recherche des doublons ne regardent pas.
    /// </summary>
    private bool HasSlot(int box, int slot) => box >= 0 && box < BoxCount && slot >= 0 && slot < SlotCount(box);

    /// <summary>Cases de cette boîte (6 pour l'équipe de Minecraft).</summary>
    public int SlotCount(int box) => Save?.BoxSlotCount ?? Minecraft?.SlotCount(box) ?? 0;

    /// <summary>Nom de la boîte donné dans le jeu, sinon « Boîte 3 » (« Équipe » pour Minecraft).</summary>
    public string BoxName(int box)
    {
        if (Minecraft is { } world)
            return world.PageName(box);
        var name = Save is IBoxDetailName named ? named.GetBoxName(box) : "";
        return string.IsNullOrWhiteSpace(name) ? $"Boîte {box + 1}" : name;
    }

    /// <summary>Le Pokémon de cette case ; null si elle est vide ou n'existe pas (<see cref="HasSlot"/>).</summary>
    public PKM? GetSlot(int box, int slot)
    {
        var pk = HasSlot(box, slot) ? Save?.GetBoxSlotAtIndex(box, slot) : null;
        return pk is null || pk.Species == 0 ? null : pk;
    }

    public CobblemonPokemon? GetCobblemon(int box, int slot) => HasSlot(box, slot) ? Minecraft?.Get(box, slot) : null;

    /// <summary>Case vide (dans l'un ou l'autre format).</summary>
    public bool IsEmpty(int box, int slot) => Minecraft is not null ? GetCobblemon(box, slot) is null : GetSlot(box, slot) is null;

    /// <summary>
    /// Case que le jeu interdit de vider ou de remplir (Boîte Combat ; enclos de Cobblemon), ou qui n'existe pas
    /// (<see cref="HasSlot"/>).
    /// </summary>
    public bool IsLocked(int box, int slot)
    {
        if (!IsLoaded)
            return false;
        if (!HasSlot(box, slot))
            return true;
        return Save is { } sav
            ? sav.IsBoxSlotLocked(box, slot) || sav.IsBoxSlotOverwriteProtected(box, slot)
            : GetCobblemon(box, slot)?.IsTethered == true;
    }

    /// <summary>Raison d'un verrou, prête à afficher.</summary>
    public string LockedMessage => Minecraft is not null
        ? "Ce Pokémon est dans un enclos : reprends-le dans le jeu avant de le déposer."
        : "Cet emplacement est verrouillé par le jeu (Boîte Combat...).";

    public bool IsPendingWithdrawal(int bankId) => Withdrawals.Any(w => w.BankId == bankId);

    /// <summary>Ce Pokémon du stockage interne part déjà : retiré vers la sauvegarde, ou déplacé vers un autre groupe.</summary>
    public bool IsLeavingGroup(int bankId) => IsPendingWithdrawal(bankId) || Moves.Any(m => m.Entry.Id == bankId);

    public bool IsPendingSlot(int box, int slot) => Withdrawals.Any(w => w.Box == box && w.Slot == slot);

    /// <summary>
    /// Identité de la sauvegarde chargée (celle de « Mes sauvegardes ») : refusée ici tant qu'elle y est stockée. Null sans
    /// sauvegarde.
    /// </summary>
    public string? IdentityKey => Minecraft?.IdentityKey ?? (Save is { } sav ? SaveIdentity.Of(sav).Key : null);

    /// <summary>Empreintes de tous les Pokémon de la sauvegarde (refus d'une vieille copie au chargement).</summary>
    public IEnumerable<string> Fingerprints()
    {
        if (Minecraft is { } world)
            return world.All.Select(p => p.Fingerprint);
        return Save is { } sav ? StoredSaveService.ReadAllPokemon(sav).Select(p => PokemonFingerprint.Of(p.Pokemon)) : [];
    }

    // ---------- Dépôts ----------

    /// <summary>Retire un Pokémon de la sauvegarde (en mémoire) pour le déposer dans « Stockage interne ».</summary>
    public bool TryDeposit(int box, int slot, out string error) => TryDeposit(box, slot, null, out error);

    /// <summary>
    /// Retire un Pokémon de la sauvegarde (en mémoire) pour le déposer dans ce groupe du stockage interne (null : « Stockage
    /// interne »). Un Pokémon qui venait d'être retiré y retourne simplement : son retrait est annulé, il reste dans son groupe.
    /// </summary>
    public bool TryDeposit(int box, int slot, int? groupId, out string error)
    {
        if (IsFrozen(out error)) return false;
        if (IsEmpty(box, slot)) { error = "Emplacement vide."; return false; }
        if (IsLocked(box, slot)) { error = LockedMessage; return false; }

        var withdrawn = Withdrawals.FirstOrDefault(w => w.Box == box && w.Slot == slot);
        if (withdrawn is not null)
        {
            UndoWithdrawal(withdrawn); // Il sortait tout juste de la banque : on annule simplement le retrait.
            return true;
        }
        if (Minecraft is { } world)
            Deposits.Add(new PendingDeposit(null, box, slot, world.Get(box, slot)!.Clone(), groupId));
        else
            Deposits.Add(new PendingDeposit(GetSlot(box, slot)!.Clone(), box, slot, GroupId: groupId));

        Clear(box, slot);
        return true;
    }

    /// <summary>
    /// Remet un dépôt en attente dans la sauvegarde ; false s'il n'y a plus de place, ou s'il n'est plus en attente (validé
    /// ou annulé entre-temps : il serait en double).
    /// </summary>
    public bool UndoDeposit(PendingDeposit deposit)
    {
        if (IsCommitting || !Deposits.Contains(deposit)) return false;
        var (box, slot) = IsEmpty(deposit.Box, deposit.Slot) ? (deposit.Box, deposit.Slot) : FirstEmptySlot();
        if (box < 0) return false;
        if (deposit.Cobblemon is { } mon)
            Minecraft!.Set(box, slot, mon);
        else
            Save!.SetBoxSlotAtIndex(deposit.Pokemon!, box, slot);
        Deposits.Remove(deposit);
        return true;
    }

    private void Clear(int box, int slot)
    {
        if (Minecraft is { } world)
            world.Set(box, slot, null);
        else
            Save!.SetBoxSlotAtIndex(Save.BlankPKM, box, slot);
    }

    // ---------- Retraits ----------

    /// <summary>Place un Pokémon de la banque dans le premier emplacement libre de la sauvegarde.</summary>
    public bool TryWithdraw(int bankId, PKM pk, out string error) => TryWithdraw(bankId, pk, -1, -1, out error);

    /// <summary>
    /// Place un Pokémon de la banque dans l'emplacement indiqué (glisser-déposer),
    /// ou dans le premier emplacement libre si <paramref name="box"/> est négatif.
    /// </summary>
    public bool TryWithdraw(int bankId, PKM pk, int box, int slot, out string error)
    {
        if (Minecraft is not null) { error = GameToMinecraftRefusal; return false; }
        if (!CheckTarget(bankId, ref box, ref slot, out error))
            return false;
        if (Prepare(pk, out error) is not { } converted)
            return false;
        if (!FindTarget(ref box, ref slot, out error))
            return false;

        var friendship = PokemonHappiness.Of(pk, PastOf(pk, Save!, OriginOf(pk))); // avant de le ranger : du même format, c'est lui qui l'est
        Save!.SetBoxSlotAtIndex(converted, box, slot);
        PokemonHappiness.Restore(Save, box, slot, friendship);
        Withdrawals.Add(new PendingWithdrawal(bankId, box, slot, PpUpsReturn.Give(Save, pk, converted)));
        return true;
    }

    /// <summary>
    /// Retire ce Pokémon du stockage interne, quel que soit son format (jeu ou Minecraft), dans la case indiquée ou la
    /// première libre si <paramref name="box"/> est négatif. Refusé entre Minecraft et les jeux.
    /// </summary>
    public bool TryWithdraw(BankPokemon entry, int box, int slot, out string error)
    {
        if (!BankService.IsCobblemon(entry))
        {
            if (BankService.ToPkm(entry) is not { } pk) { error = "Données illisibles."; return false; }
            return TryWithdraw(entry.Id, pk, box, slot, out error);
        }

        if (Minecraft is not { } world) { error = MinecraftToGameRefusal; return false; }
        if (!CheckTarget(entry.Id, ref box, ref slot, out error))
            return false;
        if (BankService.ToCobblemon(entry) is not { } mon) { error = "Données illisibles."; return false; }
        if (!FindTarget(ref box, ref slot, out error))
            return false;

        world.Set(box, slot, mon);
        Withdrawals.Add(new PendingWithdrawal(entry.Id, box, slot));
        return true;
    }

    /// <summary>Validation en cours, déjà retiré, case choisie verrouillée ou occupée : refus.</summary>
    private bool CheckTarget(int bankId, ref int box, ref int slot, out string error)
    {
        if (IsFrozen(out error)) return false;
        if (IsPendingWithdrawal(bankId)) { error = "Déjà retiré."; return false; }
        if (box >= 0)
        {
            if (IsLocked(box, slot)) { error = LockedMessage; return false; }
            if (!IsEmpty(box, slot)) { error = "Cet emplacement est déjà occupé."; return false; }
        }
        return true;
    }

    /// <summary>Sans case choisie, la première libre.</summary>
    private bool FindTarget(ref int box, ref int slot, out string error)
    {
        error = "";
        if (box >= 0)
            return true;
        (box, slot) = FirstEmptySlot();
        if (box >= 0)
            return true;
        error = "Aucun emplacement libre dans les boîtes.";
        return false;
    }

    /// <summary>
    /// Raison pour laquelle ce Pokémon ne peut pas aller dans la sauvegarde chargée (« Transfert » le grise), ou
    /// null s'il le peut ; rien n'est écrit. Mêmes vérifications que <see cref="TryWithdraw(int, PKM, int, int, out string)"/>.
    /// </summary>
    public string? WithdrawalProblem(PKM pk)
    {
        if (Minecraft is not null)
            return GameToMinecraftRefusal;
        return Prepare(pk, out var error) is null ? error : null;
    }

    /// <summary>
    /// <see cref="WithdrawalProblem(PKM)"/> pour un Pokémon du stockage interne, quel que soit son format (null sans
    /// sauvegarde chargée).
    /// </summary>
    public string? WithdrawalProblem(BankPokemon entry)
    {
        if (!IsLoaded)
            return null;
        if (BankService.IsCobblemon(entry))
            return Minecraft is null ? MinecraftToGameRefusal : null;
        return BankService.ToPkm(entry) is { } pk ? WithdrawalProblem(pk) : "Données illisibles.";
    }

    private PKM? Prepare(PKM pk, out string error)
    {
        if (PrepareFor(Save!, pk, transfer: false, PastOf(pk, Save!, OriginOf(pk)), out error) is not { } converted)
            return null;
        if (PpUpsReturn.Problem(Save!, GameName, pk, converted) is not { } full)
            return converted;
        error = full;
        return null;
    }

    /// <summary>
    /// Le Pokémon au format de <paramref name="sav"/> (converti au besoin), ou null avec la raison du refus : les règles d'un
    /// retrait du stockage interne (aussi celles de la boîte de réception de la GTS). <paramref name="origin"/> : le jeu
    /// Game Boy d'où vient un Pokémon de la 1re ou de la 2e génération (<see cref="PokemonOrigins"/>) ;
    /// <paramref name="memory"/> : le souvenir de la 2G d'un Pokémon de la 1re (<see cref="Gen2Memories"/>) ;
    /// <paramref name="gen3"/> : le souvenir de la 3G d'un Pokémon de la 1re ou de la 2e (<see cref="Gen3Memories"/>) ;
    /// <paramref name="kept"/> : celui de la 3G, de la 4G ou de la 5G qui sert pour aller dans ce jeu (<see cref="TransferMemories"/>).
    /// </summary>
    internal static PKM? PrepareFor(SaveFile sav, PKM pk, out string error, GameVersion origin = GameVersion.Any, Gen2Memory? memory = null,
        Gen3Memory? gen3 = null, TransferMemory? kept = null) =>
        PrepareFor(sav, pk, new(origin, memory, gen3, kept is null ? null : [kept]), out error);

    /// <summary>De même, avec tout ce que le site sait du passé de ce Pokémon (<paramref name="past"/>).</summary>
    internal static PKM? PrepareFor(SaveFile sav, PKM pk, PokemonPast past, out string error) =>
        PrepareFor(sav, pk, transfer: false, past, out error);

    /// <summary>
    /// Comme <see cref="PrepareFor(SaveFile, PKM, out string)"/> ; avec <paramref name="transfer"/> (page « Transfert »,
    /// sauvegarde vers sauvegarde), un Pokémon déjà au format du jeu suit aussi les règles de HOME
    /// (<see cref="GenerationTransfer.Finish"/> : attaques absentes du jeu oubliées, traceur), sans toucher à l'original.
    /// </summary>
    private static PKM? PrepareFor(SaveFile sav, PKM pk, bool transfer, PokemonPast past, out string error)
    {
        error = "";
        if (pk.Species > sav.MaxSpeciesID)
        {
            // Dès la 7e génération, un jeu n'a pas toujours tout le Pokédex : Meltan (Let's Go) manque à Ultra-Soleil, Brindibou
            // (7G) à Diamant Étincelant (8G).
            error = sav.Generation >= 8 || (sav.Generation == 7 && pk.Species <= LastGen7Species) ? SpeciesAbsentRefusal : $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).";
            return null;
        }

        var converted = pk.GetType() == sav.PKMType ? SameFormat(sav, pk, transfer, past) : Convert(sav, pk, past, out error);
        if (converted is null)
            return null;

        var problems = Incompatibilities(sav, converted);
        if (problems.Count > 0)
        {
            error = string.Join(" ", problems);
            return null;
        }
        return converted;
    }

    /// <summary>
    /// Un Pokémon déjà au format de <paramref name="sav"/> : tel quel, moins les attaques que le jeu n'a pas (une copie :
    /// Lame Pangéenne d'un Groudon de Rubis Oméga vers Y) ; au transfert de la page « Transfert », une copie suit les
    /// règles de HOME (choix de l'utilisateur, 2026-12-08 : Noire → Noire 2, Épée → Bouclier…). Dans les deux cas, un Pikachu
    /// Cosplay quitte son costume pour X / Y et le remet dans Rubis Oméga / Saphir Alpha, comme les formes que Diamant / Perle et Noire /
    /// Blanche n'ont pas (<see cref="TransferMemories.Dress"/>). Un œuf, que HOME ne prend pas, y va comme par un échange, sans traceur.
    /// </summary>
    private static PKM SameFormat(SaveFile sav, PKM pk, bool transfer, PokemonPast past)
    {
        var dressed = TransferMemories.Dress(pk, sav, past);
        if (!transfer || pk.IsEgg)
        {
            if (GenerationTransfer.LosesZCrystal(dressed, sav)) // d'Ultra-Soleil vers Soleil
            {
                dressed = dressed.Clone();
                dressed.HeldItem = 0;
            }
            return GenerationTransfer.WithoutAbsentMoves(dressed, sav);
        }
        var copy = dressed.Clone();
        GenerationTransfer.Finish(pk, copy, sav);
        return copy;
    }

    /// <summary>
    /// Conversion de PKHeX vers le format de <paramref name="sav"/>, ou null avec la raison du refus. Transfert pris en
    /// charge vers une génération plus récente (3G → 4G, 4G → 5G, 6G → 7G, 7G → 8G ou 9G, 8G → 9G…) : fait comme le Parc des
    /// Amis, Pokémon Bank ou HOME (<see cref="GenerationTransfer.Complete"/>), refusé si l'objet tenu n'existe pas dans le
    /// jeu (la conversion le perdrait) ; une Lettre de la 2e ou de la 3e génération : <see cref="GenerationTransfer.LostItemRefusal"/>.
    /// De la 2e génération vers la 3e, la conversion est celle du site (<see cref="Gen2Transfer"/>).
    /// </summary>
    private static PKM? Convert(SaveFile sav, PKM pk, PokemonPast past, out string error)
    {
        error = "";
        var converted = GenerationTransfer.Convert(pk, sav, out var result, past);
        if (converted is null || !result.IsSuccess)
        {
            error = ConversionRefusal(pk, sav, result);
            return null;
        }
        if (GenerationTransfer.IsSupportedTransfer(pk, sav) && !GenerationTransfer.Complete(pk, converted, sav))
        {
            error = GenerationTransfer.HoldsLostItem(pk, sav)
                ? GenerationTransfer.LostItemRefusal(pk, sav)
                : $"Objet tenu absent de ce jeu : {Names.ItemName(SaveBag.HeldItem(pk))}.";
            return null;
        }
        return converted;
    }

    /// <summary>
    /// Pourquoi PKHeX n'a pas pu convertir, en français : espèce ou forme absente (un Pikachu Cosplay de la 6e génération a
    /// les numéros de forme des Pikachu à casquette de la 7e : PKHeX le refuse ; le Pichu Troizépi n'existe qu'en 4e
    /// génération), sinon le code de PKHeX.
    /// </summary>
    private static string ConversionRefusal(PKM pk, SaveFile sav, EntityConverterResult result) => result switch
    {
        EntityConverterResult.IncompatibleSpecies => SpeciesAbsentRefusal,
        EntityConverterResult.IncompatibleForm when pk is { Species: (ushort)Species.Pichu, Form: not 0, Context: EntityContext.Gen4 } => SpikyPichuRefusal,
        EntityConverterResult.IncompatibleForm => FormAbsentRefusal,
        EntityConverterResult.IncompatibleLanguageGB when Gen7Transfer.IsChinese(pk) => ChineseRefusal,
        EntityConverterResult.IncompatibleLanguageGB when pk is { Format: >= 4 and <= 9, Language: (int)LanguageID.Korean } =>
            sav.Generation == 3 ? Gen4KoreanRefusal : Gen4KoreanToGameBoyRefusal,
        EntityConverterResult.IncompatibleLanguageGB when pk.Format is >= 3 and <= 9 => Gen3RegionRefusal,
        EntityConverterResult.IncompatibleLanguageGB when sav is SAV1 => TimeCapsuleRegionRefusal,
        EntityConverterResult.IncompatibleLanguageGB when pk is PK2 { Korean: true } => KoreanRefusal,
        EntityConverterResult.IncompatibleLanguageGB when pk is PK1 => TimeCapsuleRegionRefusal,
        EntityConverterResult.NoTransferRoute when pk.IsEgg => EggTransferRefusal,
        _ => $"Conversion {pk.Extension.ToUpperInvariant()} → {sav.BlankPKM.Extension.ToUpperInvariant()} impossible ({result}).",
    };

    /// <summary>Refus d'un Pokémon d'une cartouche coréenne (Or / Argent) vers la 3e génération, qui n'a aucun jeu en coréen.</summary>
    public const string KoreanRefusal = "Un Pokémon d'Or ou d'Argent coréen ne peut pas aller en 3e génération : aucun jeu de la 3G n'est en coréen.";

    /// <summary>
    /// Refus d'un Pokémon entre la 1re génération et la 2e (dans un sens ou dans l'autre) entre une cartouche japonaise et
    /// une non japonaise, ou avec Or / Argent coréens : le vrai Time Capsule ne le fait pas.
    /// </summary>
    public const string TimeCapsuleRegionRefusal =
        "Le Time Capsule n'échange pas entre une cartouche japonaise et une non japonaise, ni avec Or ou Argent coréen : ce Pokémon ne peut pas y aller.";

    /// <summary>
    /// Refus d'un Pokémon de la 3e à la 8e génération vers la 2e ou la 1re entre une cartouche japonaise et une non japonaise (comme
    /// le Time Capsule), ou vers Or / Argent coréens, qu'aucun jeu de la 3G (jamais en coréen) ne rejoint.
    /// </summary>
    public const string Gen3RegionRefusal =
        "Un Pokémon japonais ne va que dans un jeu japonais, et inversement ; aucun ne va dans Or ou Argent coréen.";

    /// <summary>Refus d'un Pokémon coréen de la 4e à la 8e génération vers la 3e, qui n'a aucun jeu en coréen.</summary>
    public const string Gen4KoreanRefusal = "Un Pokémon coréen ne peut pas aller en 3e génération : aucun jeu de la 3G n'est en coréen.";

    /// <summary>Refus d'un Pokémon coréen de la 4e à la 8e génération vers la 2e (ses jeux coréens, Or et Argent, ne sont pas pris en charge à l'arrivée).</summary>
    public const string Gen4KoreanToGameBoyRefusal = "Un Pokémon coréen de la 4G à la 9G ne peut pas aller dans un jeu Game Boy.";

    /// <summary>Refus d'un Pokémon chinois de la 7e génération vers une plus ancienne : aucun jeu n'y est en chinois (choix de l'utilisateur, 2026-12-20).</summary>
    public const string ChineseRefusal = "Un Pokémon chinois ne peut pas descendre sous la 7e génération : aucun jeu plus ancien n'est en chinois.";

    /// <summary>Melmetal : la dernière espèce de la 7e génération, dans Let's Go seulement.</summary>
    private const ushort LastGen7Species = (ushort)Species.Melmetal;

    /// <summary>Refus d'une espèce que le jeu n'a pas (même si son numéro y existe).</summary>
    public const string SpeciesAbsentRefusal = "Cette espèce n'existe pas dans ce jeu.";

    /// <summary>Refus d'un Pichu Troizépi de HeartGold / SoulSilver, que le vrai Poké Transfer refuse aussi.</summary>
    public const string SpikyPichuRefusal = "Un Pichu Troizépi ne peut pas quitter la 4e génération.";

    /// <summary>Refus d'une forme que le jeu n'a pas.</summary>
    private const string FormAbsentRefusal = "Cette forme n'existe pas dans ce jeu.";

    /// <summary>Noms français des objets, capacités et talents cités dans les refus.</summary>
    private static readonly PokemonInfo Names = new();

    /// <summary>
    /// Ce qui empêche <paramref name="pk"/> (déjà au format de <paramref name="sav"/>) d'aller dans ce jeu, en phrases
    /// françaises. Les contrôles de <c>SaveFile.EvaluateCompatibility</c> (PKHeX, messages en anglais : objet, forme,
    /// capacités, talent), plus la présence de l'espèce dans le jeu : un numéro d'espèce du jeu ne suffit pas (Plumeline et
    /// Flabébé dans Épée / Bouclier).
    /// </summary>
    private static List<string> Incompatibilities(SaveFile sav, PKM pk)
    {
        if (!HasSpecies(sav, pk.Species))
            return [SpeciesAbsentRefusal];

        var problems = new List<string>();
        if (!IsFormInGame(sav, pk))
            problems.Add(FormAbsentRefusal);
        var held = (ushort)pk.HeldItem;
        if (sav.Generation > 1 && held != 0 && (held > sav.MaxItemID || !sav.HeldItems.Contains(held)))
            problems.Add($"Objet tenu absent de ce jeu : {Names.ItemName(held)}.");
        foreach (var move in new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m > sav.MaxMoveID))
            problems.Add($"Capacité absente de ce jeu : {Names.MoveName(move)}.");
        if (pk.Ability > sav.MaxAbilityID)
            problems.Add($"Talent absent de ce jeu : {Names.AbilityName(pk.Ability)}.");

        // Un contrôle de PKHeX que la liste ci-dessus n'a pas encore : refusé quand même, sans son message anglais.
        if (problems.Count == 0 && sav.EvaluateCompatibility(pk).Count > 0)
            problems.Add("Ce Pokémon ne peut pas aller dans ce jeu.");
        return problems;
    }

    /// <summary>
    /// Le jeu a l'espèce, sous une forme au moins : Légendes Arceus n'a pas la forme normale de Caninos, de Zorua ou de Bargantua,
    /// seulement celle de Hisui (refusés à tort jusqu'au 2026-12-21).
    /// </summary>
    internal static bool HasSpecies(SaveFile sav, ushort species) =>
        Enumerable.Range(0, sav.Generation < 8 ? 1 : sav.Personal[species].FormCount).Any(form => sav.Personal.IsPresentInGame(species, (byte)form));

    /// <summary>
    /// La forme existe pour l'espèce (les formes seulement cosmétiques de Zarbi... sont hors de la table des espèces) ; dès
    /// la 8e génération, elle est aussi dans le jeu (Pikachu Partenaire pas dans Épée). Avant, la table de PKHeX marque
    /// absents des motifs d'événement de Prismillon : seul le numéro de forme compte.
    /// </summary>
    private static bool IsFormInGame(SaveFile sav, PKM pk)
    {
        var exists = sav.Personal[pk.Species].IsFormWithinRange(pk.Form) || FormInfo.IsValidOutOfBoundsForm(pk.Species, pk.Form, pk.Generation);
        return exists && (sav.Generation < 8 || sav.Personal.IsPresentInGame(pk.Species, pk.Form));
    }

    /// <summary>Annule un retrait en attente ; rien s'il ne l'est plus (validé entre-temps : le Pokémon serait perdu).</summary>
    public void UndoWithdrawal(PendingWithdrawal withdrawal)
    {
        if (IsCommitting || !Withdrawals.Contains(withdrawal))
            return;
        Clear(withdrawal.Box, withdrawal.Slot);
        if (Save is { } sav)
            withdrawal.PpUps?.TakeBack(sav);
        Withdrawals.Remove(withdrawal);
    }

    // ---------- Déplacements entre groupes ----------

    /// <summary>Déplace un Pokémon du stockage interne vers ce groupe, en attente ; false s'il part déjà ou s'il y est déjà.</summary>
    public bool TryMove(BankPokemon entry, int? groupId)
    {
        if (IsCommitting || IsLeavingGroup(entry.Id) || entry.StorageGroupId == groupId)
            return false;
        Moves.Add(new PendingMove(entry, groupId));
        return true;
    }

    public void UndoMove(PendingMove move)
    {
        if (!IsCommitting)
            Moves.Remove(move);
    }

    // ---------- Validation ----------

    /// <summary>Le fichier modifié à rendre au joueur (sauvegarde du jeu, ou zip du dossier « pokemon »).</summary>
    public byte[] Write() =>
        Minecraft is { } world ? world.Write()
        : Save?.Write().ToArray() ?? throw new InvalidOperationException("Aucune sauvegarde chargée.");

    /// <summary>
    /// Le fichier à stocker : la sauvegarde du jeu, ou pour un monde tous ses fichiers gardés (level.dat, stats...) avec
    /// l'équipe et le PC à jour (<see cref="CobblemonSave.Bundle"/>).
    /// </summary>
    public byte[] WriteStored() =>
        Minecraft is { } world ? world.Bundle()
        : Save?.Write().ToArray() ?? throw new InvalidOperationException("Aucune sauvegarde chargée.");

    /// <summary>
    /// Appelé après validation en base : la sauvegarde modifiée (<see cref="WriteStored"/>) devient la nouvelle référence,
    /// à la nouvelle <paramref name="version"/> de la sauvegarde stockée.
    /// </summary>
    public void MarkCommitted(byte[] newData, int version)
    {
        OriginalData = newData;
        StoredVersion = version;
        Deposits.Clear();
        Withdrawals.Clear();
    }

    /// <summary>
    /// <see cref="MarkCommitted(byte[], int)"/>, plus la sauvegarde cible d'un transfert (<see cref="Target"/>), réécrite
    /// dans la même validation.
    /// </summary>
    public void MarkCommitted(byte[] newData, int version, byte[] targetData, int targetVersion)
    {
        MarkCommitted(newData, version);
        Target?.MarkCommitted(targetData, targetVersion);
    }

    /// <summary>
    /// Case d'où partir pour placer un retrait sans case choisie : la première ; pour Minecraft, celle du PC (l'équipe
    /// en dernier recours).
    /// </summary>
    public (int Box, int Slot) DefaultStart => (Minecraft is not null && BoxCount > 1 ? 1 : 0, 0);

    private (int Box, int Slot) FirstEmptySlot() => FindEmptySlot(DefaultStart.Box, DefaultStart.Slot);

    /// <summary>
    /// Premier emplacement libre à partir de (<paramref name="fromBox"/>, <paramref name="fromSlot"/>) inclus,
    /// en parcourant les boîtes dans l'ordre puis en reprenant au début ; (-1, -1) si tout est plein.
    /// </summary>
    public (int Box, int Slot) FindEmptySlot(int fromBox, int fromSlot)
    {
        int boxes = BoxCount;
        if (boxes == 0)
            return (-1, -1);
        fromBox = Math.Clamp(fromBox, 0, boxes - 1);
        fromSlot = Math.Clamp(fromSlot, 0, SlotCount(fromBox) - 1);
        // Toutes les cases, boîte après boîte, en partant de (fromBox, fromSlot) et en revenant au début.
        for (int i = 0; i <= boxes; i++)
        {
            int b = (fromBox + i) % boxes;
            int first = i == 0 ? fromSlot : 0, last = i == boxes ? fromSlot : SlotCount(b);
            for (int s = first; s < last; s++)
                if (IsEmpty(b, s) && !IsLocked(b, s))
                    return (b, s);
        }
        return (-1, -1);
    }
}

/// <summary>
/// Ce que le site sait du passé d'un Pokémon, rendu au passage : son vrai jeu d'origine s'il vient de la 1re ou de la 2e
/// génération (<see cref="PokemonOrigins"/> ; Any s'il est inconnu), son souvenir de la 2G (<see cref="Gen2Memories"/>), celui
/// de la 3G (<see cref="Gen3Memories"/>), et <see cref="Kept"/>, ceux de la 3G à la 8G qui servent pour aller
/// dans le jeu d'arrivée (<see cref="TransferMemories.ChainFor"/>). À part, hors de cette chaîne (<see cref="TransferMemories.PastFor"/>) :
/// <see cref="GameBoy"/>, le Pokémon de la 2G qu'il était avant de monter (<see cref="TransferMemories.GameBoy"/>) ; <see cref="Form"/>, la
/// forme qu'il a laissée dans un jeu qui ne l'a pas ; <see cref="Ball"/>, sa vraie Ball, que Let's Go n'a pas.
/// </summary>
public readonly record struct PokemonPast(GameVersion Origin = GameVersion.Any, Gen2Memory? Gen2 = null, Gen3Memory? Gen3 = null,
    IReadOnlyList<TransferMemory>? Kept = null, TransferMemory? GameBoy = null, byte? Form = null, byte? Ball = null)
{
    /// <summary>Le souvenir de cette génération parmi ceux qui servent (<see cref="Kept"/>), null sinon.</summary>
    public TransferMemory? KeptOf(int generation) => Kept?.FirstOrDefault(m => m.Generation == generation);

    /// <summary>
    /// Ce qu'il était en quittant la 8G ou la 9G pour une plus ancienne : le souvenir du dernier de ces jeux (celui du jeu d'arrivée, s'il
    /// est autre, vient après) ; null sans lui.
    /// </summary>
    public TransferMemory? LastOnSwitch => Kept?.FirstOrDefault(m => TransferMemories.FormatOf(m) >= 8);
}

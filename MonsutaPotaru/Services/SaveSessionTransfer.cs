using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Pokémon transféré de la sauvegarde ouverte vers la sauvegarde cible, en attente de validation : <see cref="Original"/>
/// tel qu'il était dans sa case (<see cref="FromBox"/>, <see cref="FromSlot"/>), déjà converti dans la case cible
/// (<see cref="Box"/>, <see cref="Slot"/>). <see cref="ReturnedItem"/> : objet tenu inconnu du jeu cible, rendu au sac de la
/// sauvegarde ouverte (0 : aucun). <see cref="Restored"/> : le souvenir de la 2G qu'un Pokémon de la 1G retrouve en la
/// quittant (<see cref="Gen2Memories"/> ; null : aucun). <see cref="Restored3"/> : le souvenir de la 3G qu'un Pokémon de la 1G
/// ou de la 2G retrouve en allant en 3G et après (<see cref="Gen3Memories"/> ; null : aucun). <see cref="Kept"/> : celui de la
/// 4G à la 9G qu'il redevient en y remontant, ou de la 3G à la 8G dont il reprend ce qu'il y avait en y redescendant
/// (<see cref="TransferMemories"/> ; null : aucun). <see cref="Home"/> : pour un Pokémon qui remonte, la
/// génération du jeu où il était avant de descendre, s'il vient de la Game Boy ou s'il n'a fait que passer par la génération
/// d'arrivée (3 à 8, ou les numéros à part de Let's Go et de la 8G : <see cref="TransferMemories.GenerationOf"/> ; 0 sinon). <see cref="PpUps"/> : les PP Plus des attaques oubliées, rendus à la sauvegarde ouverte (null :
/// aucun).
/// </summary>
public sealed record PendingTransfer(PKM Original, int FromBox, int FromSlot, int Box, int Slot, int ReturnedItem, Gen2Memory? Restored = null,
    Gen3Memory? Restored3 = null, TransferMemory? Kept = null, int Home = 0, PpUpsReturn? PpUps = null);

/// <summary>
/// Sauvegarde stockée choisie comme cible d'un transfert entre générations dans « Transfert » (à la place du stockage
/// interne) : ses boîtes en mémoire, avec les Pokémon transférés en attente.
/// </summary>
public sealed class TransferTarget
{
    private byte[] originalData;

    internal TransferTarget(SaveFile save, int storedSaveId, int version, byte[] data, string fileName)
    {
        Save = save;
        StoredSaveId = storedSaveId;
        StoredVersion = version;
        originalData = data;
        FileName = fileName;
    }

    public SaveFile Save { get; private set; }
    public int StoredSaveId { get; }

    /// <summary>Version de la sauvegarde stockée à son ouverture : la validation est refusée si elle a changé.</summary>
    public int StoredVersion { get; private set; }

    public string FileName { get; }

    /// <summary>Le fichier tel qu'ouvert (ou après la dernière validation), sans les transferts en attente.</summary>
    internal byte[] OriginalData => originalData;

    /// <summary>Nom de son jeu, exact quand le site le devine (<see cref="SaveVersion.Exact"/>).</summary>
    public string GameName => Names.GameName(Save, FileName);

    private static readonly PokemonInfo Names = new();

    public List<PendingTransfer> Transfers { get; } = [];

    public int BoxCount => Save.BoxCount;
    public int SlotCount => Save.BoxSlotCount;

    /// <summary>Nom de la boîte donné dans le jeu, sinon « Boîte 3 ».</summary>
    public string BoxName(int box)
    {
        var name = Save is IBoxDetailName named ? named.GetBoxName(box) : "";
        return string.IsNullOrWhiteSpace(name) ? $"Boîte {box + 1}" : name;
    }

    /// <summary>Cette case existe : le numéro de boîte vient du navigateur (voir <c>SaveSession.HasSlot</c>).</summary>
    private bool HasSlot(int box, int slot) => box >= 0 && box < BoxCount && slot >= 0 && slot < SlotCount;

    /// <summary>Le Pokémon de cette case ; null si elle est vide ou n'existe pas.</summary>
    public PKM? GetSlot(int box, int slot)
    {
        if (!HasSlot(box, slot))
            return null;
        var pk = Save.GetBoxSlotAtIndex(box, slot);
        return pk.Species == 0 ? null : pk;
    }

    /// <summary>Case verrouillée par le jeu, ou qui n'existe pas.</summary>
    public bool IsLocked(int box, int slot) => !HasSlot(box, slot) || Save.IsBoxSlotLocked(box, slot) || Save.IsBoxSlotOverwriteProtected(box, slot);

    /// <summary>Case libre où poser un Pokémon : vide et pas verrouillée.</summary>
    public bool IsFree(int box, int slot) => GetSlot(box, slot) is null && !IsLocked(box, slot);

    public bool IsPendingSlot(int box, int slot) => Transfers.Any(t => t.Box == box && t.Slot == slot);

    /// <summary>Première case libre à partir de (<paramref name="fromBox"/>, <paramref name="fromSlot"/>), en revenant au début ; (-1, -1) si tout est plein.</summary>
    public (int Box, int Slot) FindFreeSlot(int fromBox, int fromSlot)
    {
        int total = BoxCount * SlotCount, start = Math.Clamp(fromBox, 0, BoxCount - 1) * SlotCount + Math.Clamp(fromSlot, 0, SlotCount - 1);
        for (int i = 0; i < total; i++)
        {
            int index = (start + i) % total, box = index / SlotCount, slot = index % SlotCount;
            if (IsFree(box, slot))
                return (box, slot);
        }
        return (-1, -1);
    }

    /// <summary>La sauvegarde cible modifiée, à stocker.</summary>
    public byte[] Write() => Save.Write().ToArray();

    internal void Put(PKM pk, int box, int slot) => Save.SetBoxSlotAtIndex(pk, box, slot);

    internal void Clear(int box, int slot) => Save.SetBoxSlotAtIndex(Save.BlankPKM, box, slot);

    /// <summary>Annule tout : la sauvegarde cible est relue telle qu'à son ouverture.</summary>
    internal void Reset()
    {
        Save = SaveSession.ReadGameSave(originalData, FileName) ?? Save;
        Transfers.Clear();
    }

    internal void MarkCommitted(byte[] data, int version)
    {
        originalData = data;
        StoredVersion = version;
        Transfers.Clear();
    }
}

/// <summary>
/// Transfert entre générations dans « Transfert » : la colonne de droite peut être une autre sauvegarde stockée
/// (<see cref="Target"/>) au lieu du stockage interne ; un Pokémon y passe directement, converti comme par Pokémon HOME
/// (<see cref="GenerationTransfer"/>). Son objet tenu le suit si le jeu cible le connaît, sinon il retourne dans le sac de la
/// sauvegarde ouverte. Les deux sauvegardes sont réécrites ensemble à la validation (<see cref="BankService.CommitAsync"/>).
/// </summary>
public sealed partial class SaveSession
{
    /// <summary>Sauvegarde cible d'un transfert entre générations ; null quand la cible est le stockage interne.</summary>
    public TransferTarget? Target { get; private set; }

    /// <summary>Refus d'un œuf vers un autre format : HOME ne prend pas les œufs. Entre jeux du même, il passe (choix de l'utilisateur, 2026-12-22).</summary>
    public const string EggTransferRefusal = "Un œuf ne peut pas changer de génération : fais-le éclore d'abord.";

    /// <summary>Refus d'un Œuf raté de la 3e génération (données abîmées) : le vrai Parc des Amis ne le prend pas.</summary>
    public const string BadEggTransferRefusal = "Un Œuf raté (données abîmées) ne peut pas changer de génération.";

    /// <summary>Sauvegarde de jeu lue par PKHeX (sur une copie : PKHeX écrit dans le tableau), ou null si non reconnue.</summary>
    internal static SaveFile? ReadGameSave(byte[] data, string fileName)
    {
        if (!SaveUtil.TryGetSaveFile(data.ToArray(), out var sav, fileName))
            return null;
        SaveVersion.Refine(sav, fileName); // Vert Feuille, que PKHeX prend pour Rouge Feu
        return sav;
    }

    /// <summary>
    /// Choisit cette sauvegarde stockée comme cible : seulement une sauvegarde de jeu vers laquelle la sauvegarde ouverte
    /// peut transférer (<see cref="GenerationTransfer.CanTransfer"/>). Refusé avec des transferts en attente.
    /// </summary>
    public bool OpenTarget(int storedSaveId, int version, byte[] data, string fileName, out string error)
    {
        if (IsFrozen(out error))
            return false;
        if (Save is null)
            error = "Choisis d'abord ta sauvegarde.";
        else if (Target?.Transfers.Count > 0)
            error = "Valide ou annule d'abord les transferts en attente.";
        else if (storedSaveId == StoredSaveId)
            error = "Choisis une autre sauvegarde que celle ouverte.";
        else if (ReadGameSave(data, fileName) is not { } sav)
            error = "Fichier non reconnu comme une sauvegarde Pokémon.";
        else if (!GenerationTransfer.CanTransfer(Save, sav))
            error = $"Le transfert {De(GameName)} vers {Names.GameName(sav, fileName)} n'est pas encore possible.";
        else
            Target = new TransferTarget(sav, storedSaveId, version, data, fileName);
        return error.Length == 0;
    }

    /// <summary>
    /// Les deux mêmes sauvegardes, rôles échangés (la cible ouverte, celle-ci en cible), telles qu'ouvertes, avec les mêmes
    /// souvenirs : la page « Transfert » y lit quels Pokémon de la cible ne pourraient pas faire le trajet inverse (choix de
    /// l'utilisateur, 2026-12-20 : grisés eux aussi). Null sans cible, ou si l'autre sens n'existe pas.
    /// </summary>
    public SaveSession? Reversed()
    {
        if (Target is not { } target || OriginalData is null || StoredSaveId is not { } id)
            return null;
        var mirror = new SaveSession { Origins = Origins, Memories = Memories, MemoriesOfGen3 = MemoriesOfGen3, KeptMemories = KeptMemories };
        return mirror.Open(target.StoredSaveId, target.StoredVersion, target.OriginalData, target.FileName, out _)
            && mirror.OpenTarget(id, StoredVersion, OriginalData, FileName, out _) ? mirror : null;
    }

    /// <summary>« de Noire », « d'Écarlate » : élision devant une voyelle.</summary>
    private static string De(string game) =>
        game.Length > 0 && "AEIOUYÉÈÊaeiouyéèê".Contains(game[0]) ? $"d'{game}" : $"de {game}";

    /// <summary>Revient au stockage interne comme cible ; refusé avec des transferts en attente ou pendant la validation.</summary>
    public bool CloseTarget()
    {
        if (IsCommitting || Target?.Transfers.Count > 0)
            return false;
        Target = null;
        return true;
    }

    /// <summary>
    /// Pourquoi le Pokémon de cette case ne peut pas aller dans la sauvegarde cible (la page le grise), ou null s'il le peut ;
    /// null aussi sans cible ou pour une case vide. Rien n'est écrit.
    /// </summary>
    public string? TransferProblem(int box, int slot)
    {
        if (Target is null || GetSlot(box, slot) is not { } pk)
            return null;
        if (IsLocked(box, slot))
            return LockedMessage;
        return PrepareTransfer(pk, out _, out var error) is null ? error : null;
    }

    /// <summary>
    /// Transfère le Pokémon de cette case vers la sauvegarde cible, dans la case indiquée ou la première libre si
    /// <paramref name="targetBox"/> est négatif (en attente de validation). Un objet tenu inconnu du jeu cible va dans le sac,
    /// comme les PP Plus des attaques oubliées (<see cref="PpUpsReturn"/>).
    /// </summary>
    public bool TryTransfer(int box, int slot, int targetBox, int targetSlot, out string error)
    {
        if (IsFrozen(out error)) return false;
        if (Target is not { } target || Save is null) { error = "Choisis d'abord la sauvegarde cible."; return false; }
        if (GetSlot(box, slot) is not { } pk) { error = "Emplacement vide."; return false; }
        if (IsLocked(box, slot)) { error = LockedMessage; return false; }
        if (PrepareTransfer(pk, out var returned, out error) is not { } converted)
            return false;
        if (targetBox >= 0 && !target.IsFree(targetBox, targetSlot)) { error = "Cet emplacement est déjà occupé."; return false; }
        if (targetBox < 0)
            (targetBox, targetSlot) = target.FindFreeSlot(0, 0);
        if (targetBox < 0) { error = "Aucun emplacement libre dans les boîtes de la sauvegarde cible."; return false; }
        if (returned != 0 && SaveBag.Deposit(Save, InBag(returned), _ => Names.ItemName(returned), GameName) is { } refused)
        {
            error = refused;
            return false;
        }
        if (PpUpsReturn.Problem(Save, GameName, pk, converted) is { } full) // l'objet rendu a pu prendre la dernière place
        {
            TakeBack(returned);
            error = full;
            return false;
        }
        var ppUps = PpUpsReturn.Give(Save, pk, converted);

        target.Put(converted, targetBox, targetSlot);
        PokemonHappiness.Restore(target.Save, targetBox, targetSlot, PokemonHappiness.Of(pk, PastOf(pk, target.Save, TransferOrigin(pk))));
        var restored = target.Save.Generation > 1 ? MemoryOf(pk) : null;
        // En montant depuis la 1G ou la 2G : vers la 3G et après, il redevient le Pokémon de la 3G ; en 2G, il y reprend son bonheur.
        var restored3 = target.Save.Generation > Save.Generation ? Gen3MemoryOf(pk) : null;
        var kept = KeptMemory(pk, target.Save);
        target.Transfers.Add(new PendingTransfer(pk.Clone(), box, slot, targetBox, targetSlot, returned, restored, restored3, kept, Home(restored3, kept), ppUps));
        Clear(box, slot);
        return true;
    }

    /// <summary>
    /// Le souvenir qui compte à l'arrivée (<see cref="PendingTransfer.Kept"/>) : en montant, celui du Pokémon qu'il redevient ;
    /// en descendant, celui de la génération d'arrivée, dont il reprend le lieu de capture (pas celui d'une étape d'avant, ni d'une
    /// génération plus ancienne que lui : il n'y a pas été capturé) ; de la 9G vers la 8G, celui qu'il y redevient.
    /// </summary>
    private TransferMemory? KeptMemory(PKM pk, SaveFile to) =>
        KeptFor(pk, to).LastOrDefault(m => to.Generation >= pk.Format || (pk is PK9 && to.Generation == 8)
            || (TransferMemories.FormatOf(m) == Math.Max((int)to.Generation, 3) && TransferMemories.FormatOf(m) >= pk.Generation));

    /// <summary>
    /// Génération du jeu d'où est descendu ce Pokémon (<see cref="PendingTransfer.Home"/>) : celle du souvenir
    /// rendu (<paramref name="kept"/>), ou, pour un Pokémon de la Game Boy qui ne dépasse pas la 3G, celle de son souvenir de la
    /// 3G (<paramref name="gen3"/>) ; s'il n'a fait qu'y passer, la première génération plus récente où il a vraiment été. 0 sans
    /// souvenir.
    /// </summary>
    private int Home(Gen3Memory? gen3, TransferMemory? kept)
    {
        if (kept is not null)
            return TransferMemories.HomeOf(kept, KeptMemories);
        if (gen3 is null)
            return 0;
        if (!Gen3Memories.NeverInGen3(gen3))
            return 3;
        var key = (PokemonFingerprint.Of(new PK3(gen3.Data.ToArray())), 4);
        return KeptMemories.TryGetValue(key, out var gen4) ? TransferMemories.HomeOf(gen4, KeptMemories) : 4;
    }

    /// <summary>
    /// Remet un Pokémon transféré dans sa case (ou la première libre), son objet et ses PP Plus sur lui. False s'il n'y a plus
    /// de place, ou si le transfert n'est plus en attente (validé entre-temps : le Pokémon serait dans les deux sauvegardes).
    /// </summary>
    public bool UndoTransfer(PendingTransfer transfer)
    {
        if (IsCommitting || Target is not { } target || Save is null || !target.Transfers.Contains(transfer))
            return false;
        var (box, slot) = IsEmpty(transfer.FromBox, transfer.FromSlot) ? (transfer.FromBox, transfer.FromSlot) : FirstEmptySlot();
        if (box < 0)
            return false;
        TakeBack(transfer.ReturnedItem);
        transfer.PpUps?.TakeBack(Save);
        Save.SetBoxSlotAtIndex(transfer.Original, box, slot);
        target.Clear(transfer.Box, transfer.Slot);
        target.Transfers.Remove(transfer);
        return true;
    }

    /// <summary>Reprend au sac l'objet tenu qu'un transfert vient d'y déposer, en mémoire : toujours là (0 : aucun).</summary>
    private void TakeBack(int returnedItem)
    {
        if (returnedItem != 0)
            SaveBag.Withdraw(Save!, InBag(returnedItem), _ => Names.ItemName(returnedItem));
    }

    /// <summary>Un exemplaire de l'objet tenu <paramref name="item"/>, sous sa clé dans le sac de la sauvegarde ouverte (une CT : sa capacité).</summary>
    private Dictionary<int, int> InBag(int item) => new() { [SaveBag.BagKey(Save!, item)] = 1 };

    /// <summary>
    /// Le Pokémon converti pour la sauvegarde cible, ou null avec la raison du refus ; <paramref name="returnedItem"/> : son
    /// objet (numéro de la 4e génération et suivantes, comme le sac), s'il doit retourner dans le sac (le jeu cible ne le
    /// connaît pas), à condition que le sac ait la place.
    /// </summary>
    private PKM? PrepareTransfer(PKM pk, out int returnedItem, out string error)
    {
        returnedItem = 0;
        error = pk switch
        {
            PK3 { FlagIsBadEgg: true } => BadEggTransferRefusal,
            { IsEgg: true } when pk.GetType() != Target!.Save.PKMType => EggTransferRefusal,
            _ => "",
        };
        if (error.Length > 0)
            return null;
        var moving = pk.Clone();
        if (!GenerationTransfer.KeepsHeldItemOf(pk, Target!.Save))
        {
            returnedItem = SaveBag.HeldItem(pk);
            moving.HeldItem = 0;
        }
        if (PrepareFor(Target.Save, moving, transfer: true, PastOf(pk, Target.Save, TransferOrigin(pk)), out error) is not { } converted)
            return null;
        if (returnedItem != 0 && BagProblem(returnedItem) is { } full)
        {
            error = full;
            return null;
        }
        if (PpUpsReturn.Problem(Save!, GameName, pk, converted) is { } noRoom)
        {
            error = noRoom;
            return null;
        }
        return converted;
    }

    /// <summary>
    /// Jeu d'origine d'un Pokémon de la sauvegarde ouverte : celui que le site connaît (<see cref="Origins"/>), sinon, pour
    /// une sauvegarde de la 1re ou de la 2e génération, son jeu (<see cref="GameBoyOrigin"/>).
    /// </summary>
    private GameVersion TransferOrigin(PKM pk)
    {
        if (OriginOf(pk) is not GameVersion.Any and var known)
            return known;
        return GameBoyOrigin?.Version ?? GameVersion.Any;
    }

    /// <summary>Pourquoi cet objet ne peut pas retourner dans le sac de la sauvegarde ouverte, ou null s'il le peut.</summary>
    private string? BagProblem(int item)
    {
        var name = Names.ItemName(item);
        var key = SaveBag.BagKey(Save!, item);
        if (!SaveBag.Capacity(Save!).TryGetValue(key, out var max))
            return $"Son objet ({name}) n'existe pas dans {Target!.GameName} et ne peut pas revenir dans ton sac.";
        return SaveBag.ReadItems(Save!, BagPlace.Bag).GetValueOrDefault(key) < max
            ? null
            : $"Son objet ({name}) n'existe pas dans {Target!.GameName} et ton sac en est déjà plein.";
    }
}

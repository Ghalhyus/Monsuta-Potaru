using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>Place d'un Pokémon dans une sauvegarde : équipe (<see cref="Box"/> = -1) ou boîte.</summary>
public readonly record struct TradeSlot(int Box, int Slot)
{
    public bool InParty => Box < 0;
    public static TradeSlot Party(int index) => new(-1, index);
}

/// <summary>
/// Pokémon qu'une sauvegarde peut recevoir de l'autre : de quoi l'afficher, sa place, et son empreinte
/// (<see cref="TradeService.FingerprintOf"/>) pour vérifier au moment de l'échange qu'il n'a pas changé entre-temps.
/// <see cref="SpriteUrl"/> : l'image de l'œuf pour un œuf (celle de l'espèce révélerait ce qu'il contient, et s'il est
/// chromatique).
/// </summary>
/// <param name="Problem">Pourquoi ce Pokémon ne peut pas être choisi : objet tenu vers la 1G, PP Plus d'une attaque oubliée
/// sans place dans le jeu qui donne, et, pour l'échange interne, une équipe qui garderait seulement des œufs ; null s'il peut l'être.</param>
/// <param name="Traits">Ce que regardent la recherche et les filtres de « Ma collection » au-dessus de la grille.</param>
public sealed record TradeCandidate(TradeSlot Slot, string Fingerprint, ushort Species, string Name, string SpeciesName, int Level,
    bool IsEgg, bool IsShiny, string SpriteUrl, string Location, PokemonFilterTraits Traits, string? Problem = null);

/// <summary>Deux sauvegardes qui peuvent échanger (<see cref="TradeFamily.CanTradeWith"/>) : la mienne et celle de l'ami.</summary>
public sealed record TradeSavePair(StoredSaveInfo Mine, StoredSaveInfo Theirs);

/// <summary>Un côté d'un échange : le joueur, sa sauvegarde, et le Pokémon qu'elle donne.</summary>
public sealed record TradeSide(string UserId, int SaveId, TradeCandidate Gives);

/// <summary>Résultat d'un échange ; <see cref="FirstMessage"/> et <see cref="SecondMessage"/> : ce que chacun a reçu.</summary>
/// <param name="Retry">Échec qui permet de choisir de nouveau (un Pokémon a changé, sauvegarde modifiée entre-temps).</param>
/// <param name="FirstShow">Animation d'échange du premier (null en cas d'échec) ; <paramref name="SecondShow"/> : celle du second.</param>
public sealed record TradeOutcome(bool Ok, string FirstMessage, string SecondMessage, bool Retry = false,
    TradeShow? FirstShow = null, TradeShow? SecondShow = null)
{
    public static TradeOutcome Failed(string message, bool retry = true) => new(false, message, message, retry);
}

/// <summary>Statistiques d'échange d'un joueur (pour les futurs succès).</summary>
public sealed record TradeStats(int Total, int Partners);

/// <summary>Région d'une cartouche de 1re ou 2e génération : une japonaise n'échange qu'avec une japonaise.</summary>
public enum GameBoyRegion { International, Japanese, Korean }

/// <summary>
/// Ce qui décide si deux sauvegardes peuvent échanger, comme sur la console d'origine (même règle pour l'échange entre amis
/// et l'échange interne) : le contexte de jeu de PKHeX (Noire ↔ Noire 2, Platine ↔ HeartGold, Rubis ↔ Rouge Feu ; pas
/// Let's Go ↔ Soleil), plus le Time Capsule (Rouge / Bleu / Jaune ↔ Or / Argent / Cristal). En Game Boy, pas d'échange
/// entre cartouches japonaises et non japonaises, et les coréennes (Or / Argent) n'ont pas de Time Capsule.
/// </summary>
public readonly record struct TradeFamily(EntityContext Context, GameBoyRegion Region)
{
    public static TradeFamily Of(SaveFile sav) => new(sav.Context, sav switch
    {
        SAV1 { Japanese: true } or SAV2 { Japanese: true } => GameBoyRegion.Japanese,
        SAV2 { Korean: true } => GameBoyRegion.Korean,
        _ => GameBoyRegion.International,
    });

    /// <summary>
    /// Famille d'un Pokémon du stockage interne (GTS) : celle de son format, et pour la 1re et la 2e génération la région
    /// de sa cartouche.
    /// </summary>
    public static TradeFamily Of(PKM pk) => new(pk.Context, pk switch
    {
        GBPKM { Japanese: true } => GameBoyRegion.Japanese,
        PK2 { Korean: true } => GameBoyRegion.Korean,
        _ => GameBoyRegion.International,
    });

    private bool GameBoy => Context is EntityContext.Gen1 or EntityContext.Gen2;

    public bool CanTradeWith(TradeFamily other)
    {
        if (!GameBoy || !other.GameBoy)
            return Context == other.Context;
        if (Region == other.Region)
            return true; // même génération, ou Time Capsule entre deux cartouches de même région
        // Or / Argent coréens ↔ Or / Argent / Cristal non japonais (sans Time Capsule).
        return Context == EntityContext.Gen2 && other.Context == EntityContext.Gen2
            && Region != GameBoyRegion.Japanese && other.Region != GameBoyRegion.Japanese;
    }
}

/// <summary>Une sauvegarde du joueur et ce qui décide avec quels jeux elle échange (échanges publics).</summary>
public sealed record PublicTradeSave(StoredSaveInfo Save, TradeFamily Family);

/// <summary>Une sauvegarde du joueur, et ses autres sauvegardes avec lesquelles elle peut échanger (échange interne).</summary>
public sealed record InternalTradeSave(StoredSaveInfo Save, IReadOnlyList<int> Partners);

/// <summary>
/// Ce que donnera l'échange interne choisi : <see cref="Problem"/> s'il ne peut plus se faire (avec <see cref="Retry"/> :
/// choisir de nouveau), sinon les évolutions annoncées (« Kadabra évoluera en Alakazam... »), null s'il n'y en a pas.
/// <see cref="FirstEvolution"/> : le Pokémon envoyé par la première sauvegarde.
/// </summary>
/// <param name="PpUps">PP Plus des attaques oubliées, rendus au jeu qui donne (<see cref="PpUpsReturn"/>) ; null s'il n'y en a pas.</param>
public sealed record TradePreview(string? Problem, bool Retry, string? FirstEvolution, string? SecondEvolution, string? PpUps = null);

/// <summary>
/// Échanges de Pokémon entre deux sauvegardes stockées : celles de deux amis (Multijoueurs → Échanges ; le déroulé en direct
/// est dans <see cref="TradeHub"/>), ou deux sauvegardes du même compte (« Échange interne »). Deux sauvegardes échangent
/// si la console d'origine le permet (<see cref="TradeFamily"/>). Chaque Pokémon reçu prend la place de celui qui part,
/// évolue si l'échange le fait évoluer (<see cref="EvolveByTrade"/>), entre au Pokédex ; les deux sauvegardes sont écrites
/// ensemble et marquées « modifiées sur le serveur » (à télécharger, comme après un retrait).
/// </summary>
public sealed class TradeService(IDbContextFactory<ApplicationDbContext> dbFactory, StoredSaveService storedSaves, PokemonInfo info,
    SaveSummaryCache summaries, ILogger<TradeService> logger)
{
    /// <summary>
    /// Paires de sauvegardes (la mienne, celle de l'ami) qui peuvent échanger, les plus récentes d'abord. Vide si
    /// <paramref name="friendId"/> n'est pas (ou plus) un ami : la page ne propose que ses amis, mais l'identifiant vient
    /// du navigateur, et la liste montre les sauvegardes de l'autre (jeu, dresseur).
    /// </summary>
    public async Task<List<TradeSavePair>> SavePairsAsync(string userId, string friendId)
    {
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            if (await FriendService.RelationAsync(db, userId, friendId) != PlayerRelation.Friend)
                return [];
        }
        var mine = await storedSaves.ListAsync(userId);
        var theirs = await storedSaves.ListAsync(friendId);
        var families = await FamiliesAsync(mine.Select(s => s.Id).Concat(theirs.Select(s => s.Id)));
        return [.. from m in mine
                   from t in theirs
                   where !m.NameHidden && !t.NameHidden && CanTrade(families, m.Id, t.Id)
                   orderby m.UpdatedAt descending, t.UpdatedAt descending
                   select new TradeSavePair(m, t)];
    }

    /// <summary>
    /// Échange interne : les sauvegardes stockées du joueur (ordre de « Mes sauvegardes »), chacune avec les autres avec
    /// lesquelles elle peut échanger (deux parties du même jeu comprises, jamais elle-même).
    /// </summary>
    public async Task<List<InternalTradeSave>> InternalSavesAsync(string userId)
    {
        // Pas les mondes Minecraft (génération 0) : ils ne s'échangent avec aucun jeu.
        var saves = (await storedSaves.ListAsync(userId)).Where(s => s.Generation > 0).ToList();
        var families = await FamiliesAsync(saves.Select(s => s.Id));
        return [.. saves.Select(s => new InternalTradeSave(s,
            [.. saves.Where(o => o.Id != s.Id && CanTrade(families, s.Id, o.Id)).Select(o => o.Id)]))];
    }

    /// <summary>
    /// Échanges publics : les sauvegardes stockées du joueur qui peuvent échanger (ordre de « Mes sauvegardes » ; ni monde
    /// Minecraft, ni sauvegarde illisible), avec leur famille. Relue à l'ouverture et à chaque demande : l'identifiant de
    /// la sauvegarde choisie vient du navigateur.
    /// </summary>
    public async Task<List<PublicTradeSave>> PublicSavesAsync(string userId)
    {
        var saves = (await storedSaves.ListAsync(userId)).Where(s => s.Generation > 0 && !s.NameHidden).ToList();
        var families = await FamiliesAsync(saves.Select(s => s.Id));
        return [.. saves.Where(s => families.ContainsKey(s.Id)).Select(s => new PublicTradeSave(s, families[s.Id]))];
    }

    /// <summary>
    /// « Recommencer » un échange public : la paire relue (sauvegardes encore là, aux mêmes comptes, toujours compatibles),
    /// sans exiger d'amitié ; null sinon.
    /// </summary>
    public async Task<TradeSavePair?> PublicPairAsync(string userId, int mySaveId, string otherId, int otherSaveId)
    {
        if (await ReadPairAsync(userId, mySaveId, otherId, otherSaveId) is null)
            return null;
        var mine = (await storedSaves.ListAsync(userId)).Find(s => s.Id == mySaveId);
        var theirs = (await storedSaves.ListAsync(otherId)).Find(s => s.Id == otherSaveId);
        return mine is null || theirs is null ? null : new TradeSavePair(mine, theirs);
    }

    private static bool CanTrade(Dictionary<int, TradeFamily> families, int a, int b) =>
        families.TryGetValue(a, out var fa) && families.TryGetValue(b, out var fb) && fa.CanTradeWith(fb);

    private async Task<Dictionary<int, TradeFamily>> FamiliesAsync(IEnumerable<int> saveIds)
    {
        var ids = saveIds.ToList();
        await using var db = await dbFactory.CreateDbContextAsync();
        return await summaries.FamiliesAsync(db, db.StoredSaves.Where(s => ids.Contains(s.Id)));
    }

    /// <summary>Deux sauvegardes lues, avec leur ligne en base.</summary>
    private sealed record SavePair(StoredSave FromSave, SaveFile From, StoredSave ToSave, SaveFile To);

    /// <summary>
    /// Les deux sauvegardes lues, si elles existent, sont à ces comptes, différentes, et peuvent échanger ; null sinon. Entre
    /// deux joueurs, pas celle d'un dresseur au nom insultant.
    /// </summary>
    private async Task<SavePair?> ReadPairAsync(string ownerId, int ownerSaveId, string receiverId, int receiverSaveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var owner = await db.StoredSaves.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ownerSaveId && s.OwnerId == ownerId);
        var receiver = await db.StoredSaves.AsNoTracking().FirstOrDefaultAsync(s => s.Id == receiverSaveId && s.OwnerId == receiverId);
        if (owner is null || receiver is null || owner.Id == receiver.Id
            || !StoredSaveService.TryRead(owner.Data, owner.FileName, out var from)
            || !StoredSaveService.TryRead(receiver.Data, receiver.FileName, out var to)
            || !TradeFamily.Of(from).CanTradeWith(TradeFamily.Of(to))
            || (ownerId != receiverId && (info.Names.IsBlocked(owner.TrainerName) || info.Names.IsBlocked(receiver.TrainerName))))
            return null;
        return new(owner, from, receiver, to);
    }

    /// <summary>
    /// Pokémon de la sauvegarde de <paramref name="ownerId"/> que celle de <paramref name="receiverId"/> peut recevoir
    /// (équipe puis boîtes ; ni cases verrouillées, ni Pokémon que l'autre jeu ne connaît pas : espèce, forme, objet,
    /// capacité, attaques ; pas d'œuf vers la 1re génération ; entre deux joueurs, pas ceux au nom insultant). Vide si l'une
    /// des deux n'existe plus.
    /// </summary>
    public async Task<List<TradeCandidate>> CandidatesAsync(string ownerId, int ownerSaveId, string receiverId, int receiverSaveId)
    {
        var pair = await ReadPairAsync(ownerId, ownerSaveId, receiverId, receiverSaveId);
        return pair is null ? [] : Candidates(pair, (_, _) => null, betweenPlayers: ownerId != receiverId);
    }

    /// <summary>
    /// Fiche d'un Pokémon de la grille (double clic), relu dans la sauvegarde de <paramref name="ownerId"/> avec la même
    /// règle que la liste (<see cref="CandidatesAsync"/>) : null si les deux sauvegardes ne peuvent plus échanger, ou si
    /// ce Pokémon a changé depuis (empreinte).
    /// </summary>
    public async Task<PokemonView?> CardAsync(string ownerId, int ownerSaveId, string receiverId, int receiverSaveId, TradeCandidate candidate)
    {
        var pair = await ReadPairAsync(ownerId, ownerSaveId, receiverId, receiverSaveId);
        return pair is not null && Get(pair.From, candidate.Slot) is { Species: > 0 } pk && FingerprintOf(pk) == candidate.Fingerprint
            && (ownerId == receiverId || info.NameProblem(pk) is null)
            ? info.Describe(pk)
            : null;
    }

    /// <summary>
    /// Échange interne, troisième étape : les Pokémon de la seconde sauvegarde que la première peut recevoir à la place de
    /// <paramref name="firstGives"/>. Ceux qui laisseraient une équipe avec seulement des œufs restent dans la liste, avec la
    /// raison (<see cref="TradeCandidate.Problem"/>).
    /// </summary>
    public async Task<List<TradeCandidate>> InternalReceivableAsync(string userId, int firstSaveId, TradeCandidate firstGives, int secondSaveId)
    {
        if (await ReadPairAsync(userId, secondSaveId, userId, firstSaveId) is not { } pair)
            return [];
        var (second, first) = (pair.From, pair.To);
        var sent = Get(first, firstGives.Slot) is { Species: > 0 } pk && FingerprintOf(pk) == firstGives.Fingerprint ? pk : null;
        var sentIsEgg = sent?.IsEgg ?? firstGives.IsEgg;
        return Candidates(pair, (slot, received) =>
        {
            if (!LeavesAPokemon(first, firstGives.Slot, received.IsEgg))
                return $"L'équipe de « {Label(pair.ToSave)} » garderait seulement des œufs.";
            return LeavesAPokemon(second, slot, sentIsEgg) ? null : $"L'équipe de « {Label(pair.FromSave)} » garderait seulement des œufs.";
        });
    }

    /// <summary>« Noire — Ghal », comme <see cref="StoredSaveInfo.Label"/>.</summary>
    private static string Label(StoredSave save) => $"{save.GameName} — {save.TrainerName}";

    private List<TradeCandidate> Candidates(SavePair pair, Func<TradeSlot, PKM, string?> problem, bool betweenPlayers = false)
    {
        var (from, to) = (pair.From, pair.To);
        var candidates = new List<TradeCandidate>();
        foreach (var (slot, pk) in Pokemon(from))
        {
            var view = info.Describe(pk);
            if (betweenPlayers && view.NameProblem is not null)
                continue;
            // Vers la 1G, un Pokémon qui tient un objet est montré grisé : il passerait sans son objet.
            var itemProblem = HeldItemProblem(pk, to, view.HeldItem);
            if (ConvertFor(itemProblem is null ? pk : WithoutHeldItem(pk), to) is not { } converted)
                continue;
            var refusal = itemProblem ?? PpUpsReturn.Problem(from, Label(pair.FromSave), pk, converted);
            var location = slot.InParty ? $"Équipe {slot.Slot + 1}" : $"Boîte {slot.Box + 1}, case {slot.Slot + 1}";
            candidates.Add(new TradeCandidate(slot, FingerprintOf(pk), pk.Species, view.Nickname,
                pk.IsEgg ? "" : view.SpeciesName, pk.IsEgg ? 0 : pk.CurrentLevel, pk.IsEgg, pk.IsShiny && !pk.IsEgg,
                PokemonSprites.Url(pk), location, PokemonFilterTraits.Of(pk, view), refusal ?? problem(slot, pk)));
        }
        return candidates;
    }

    /// <summary>
    /// Pourquoi un Pokémon de la 2G ne peut pas aller en 1G par le Time Capsule : il tient un objet (<paramref name="itemName"/>),
    /// que la 1G ne connaît pas et qu'un échange ne peut pas rendre au sac (choix de l'utilisateur, 2026-12-18) ; null sinon.
    /// </summary>
    internal static string? HeldItemProblem(PKM pk, SaveFile to, string itemName) =>
        pk is PK2 { HeldItem: not 0 } && to is SAV1 ? $"Retire d'abord son objet ({itemName}) : la 1re génération n'en tient pas." : null;

    /// <summary>Une copie du Pokémon, sans objet tenu.</summary>
    private static PKM WithoutHeldItem(PKM pk)
    {
        var copy = pk.Clone();
        copy.HeldItem = 0;
        return copy;
    }

    /// <summary>
    /// Empreinte d'un Pokémon proposé à l'échange : son identité (<see cref="PokemonFingerprint"/>) et un hachage de toutes
    /// ses données. L'identité seule ne suffit pas : une sauvegarde mise à jour pendant l'échange pourrait mettre à sa place
    /// un autre Pokémon (autre espèce, niveau, objet) avec les mêmes PID et ID de dresseur.
    /// </summary>
    internal static string FingerprintOf(PKM pk) =>
        $"{PokemonFingerprint.Of(pk)}:{Convert.ToHexString(SHA256.HashData(BankService.StoredData(pk)))}";

    /// <summary>Pokémon de l'équipe puis des boîtes (cases verrouillées exclues : Boîte Combat, équipe de combat...).</summary>
    private static IEnumerable<(TradeSlot Slot, PKM Pokemon)> Pokemon(SaveFile sav)
    {
        for (int i = 0; i < sav.PartyCount; i++)
        {
            if (sav.GetPartySlotAtIndex(i) is { Species: > 0 } pk)
                yield return (TradeSlot.Party(i), pk);
        }
        for (int box = 0; box < sav.BoxCount; box++)
        {
            for (int slot = 0; slot < sav.BoxSlotCount; slot++)
            {
                if (!sav.IsBoxSlotLocked(box, slot) && sav.GetBoxSlotAtIndex(box, slot) is { Species: > 0 } pk)
                    yield return (new TradeSlot(box, slot), pk);
            }
        }
    }

    internal static PKM? Get(SaveFile sav, TradeSlot slot)
    {
        if (slot.InParty)
            return slot.Slot >= 0 && slot.Slot < sav.PartyCount ? sav.GetPartySlotAtIndex(slot.Slot) : null;
        var inBox = slot.Box < sav.BoxCount && slot.Slot >= 0 && slot.Slot < sav.BoxSlotCount && !sav.IsBoxSlotLocked(slot.Box, slot.Slot);
        return inBox ? sav.GetBoxSlotAtIndex(slot.Box, slot.Slot) : null;
    }

    /// <summary>
    /// Le Pokémon au format de l'autre sauvegarde, s'il peut y aller ; null sinon. Time Capsule : vers la 1re génération,
    /// seulement les espèces et les attaques qu'elle connaît, et pas d'œuf. Entre jeux du même format, une attaque que
    /// l'autre jeu n'a pas est oubliée (choix de l'utilisateur, 2026-12-08 : Lame Pangéenne d'un Groudon de Rubis Oméga vers Y).
    /// Time Capsule de la 2G vers la 1G, mêmes règles que « Transfert » (choix de l'utilisateur, 2026-12-18) : attaques de la
    /// 2G oubliées, un Pokémon qui tient un objet refusé (un échange ne peut pas le rendre au sac : <see cref="HeldItemProblem"/>).
    /// <paramref name="memory"/> : le souvenir de la 2G d'un Pokémon de la 1G (<see cref="Gen2Memories"/>), rendu à l'arrivée en 2G ;
    /// <paramref name="gen3"/> : son souvenir de la 3G (<see cref="Gen3Memories"/>), dont il reprend en 2G le bonheur et le Pokérus.
    /// </summary>
    internal static PKM? ConvertFor(PKM pk, SaveFile to, Gen2Memory? memory = null, Gen3Memory? gen3 = null)
    {
        if (pk.IsEgg && to.Generation == 1)
            return null;
        var converted = pk.GetType() == to.PKMType
            ? GenerationTransfer.WithoutAbsentMoves(pk.Clone(), to)
            : GenerationTransfer.Convert(pk, to, out _, new PokemonPast(Gen2: memory, Gen3: gen3));
        // Comme Pokémon Bank ou HOME (traceur, objet tenu remis) ; refusé si l'objet tenu n'existe pas dans l'autre jeu.
        if (converted is not null && GenerationTransfer.IsSupportedTransfer(pk, to) && !GenerationTransfer.Complete(pk, converted, to))
            return null;
        if (converted is null || converted.Species > to.MaxSpeciesID
            || converted.Move1 > to.MaxMoveID || converted.Move2 > to.MaxMoveID || converted.Move3 > to.MaxMoveID || converted.Move4 > to.MaxMoveID)
            return null;
        return to.IsCompatiblePKM(converted) ? converted : null;
    }

    /// <summary>
    /// Une équipe garde au moins un Pokémon qui n'est pas un œuf : on ne donne pas son dernier contre un œuf.
    /// </summary>
    private static bool LeavesAPokemon(SaveFile sav, TradeSlot gives, bool receivesAnEgg)
    {
        if (!gives.InParty || !receivesAnEgg)
            return true;
        for (int i = 0; i < sav.PartyCount; i++)
        {
            if (i != gives.Slot && sav.GetPartySlotAtIndex(i) is { Species: > 0, IsEgg: false })
                return true;
        }
        return false;
    }

    /// <summary>Pierre Stase, selon la numérotation des objets de chaque génération (pas d'objet tenu en 1re génération).</summary>
    private static int Everstone(PKM pk) => pk.Format switch { 1 => -1, 2 => 112, 3 => 195, _ => 229 };

    private const ushort Karrablast = 588, Shelmet = 616;

    /// <summary>
    /// Fait évoluer un Pokémon qui vient d'être échangé, selon les évolutions de son jeu (PKHeX) : par échange (Kadabra),
    /// avec un objet tenu, consommé (Onix et Peau Métal), ou contre l'autre de la paire Carabing / Escargaume. Ni un œuf, ni
    /// un Pokémon qui tient une Pierre Stase. Renvoie la nouvelle espèce, ou null s'il n'évolue pas.
    /// </summary>
    public static ushort? EvolveByTrade(PKM pk, ushort partnerSpecies)
    {
        if (pk.IsEgg || pk.HeldItem == Everstone(pk))
            return null;
        var tree = EvolutionTree.GetEvolutionTree(pk.Context);
        foreach (var evo in tree.Forward.GetForward(pk.Species, pk.Form).Span)
        {
            if (!EvolvesByTrade(pk, evo, partnerSpecies))
                continue;
            Evolve(pk, evo);
            return evo.Species;
        }
        return null;
    }

    /// <summary>Cette évolution se fait-elle par cet échange (contre <paramref name="partnerSpecies"/>) ?</summary>
    private static bool EvolvesByTrade(PKM pk, EvolutionMethod evo, ushort partnerSpecies) => evo.Method switch
    {
        EvolutionType.Trade => true,
        EvolutionType.TradeHeldItem => pk.HeldItem == evo.Argument,
        EvolutionType.TradeShelmetKarrablast => partnerSpecies == (pk.Species == Karrablast ? Shelmet : Karrablast),
        _ => false,
    };

    /// <summary>Fait évoluer le Pokémon : objet consommé, nouvelle espèce (et son nom s'il n'a pas de surnom), talent, stats.</summary>
    private static void Evolve(PKM pk, EvolutionMethod evo)
    {
        if (evo.Method == EvolutionType.TradeHeldItem)
            pk.HeldItem = 0; // l'objet est consommé
        var wasNicknamed = pk.IsNicknamed;
        pk.Species = evo.Species;
        pk.Form = evo.GetDestinationForm(pk.Form);
        if (!wasNicknamed)
            pk.ClearNickname(); // le nom de la nouvelle espèce
        if (pk.Format >= 3)
            pk.RefreshAbility(pk.AbilityNumber >> 1);
        pk.ResetPartyStats();
    }

    /// <summary>
    /// Un échange prêt à écrire : les deux sauvegardes (suivies par le contexte), les Pokémon qui partent, et ce que chacune
    /// reçoit, déjà converti et évolué (<c>ReceivedByA</c> : son nom avant l'évolution). Pour l'animation : <c>SentByA</c>, le
    /// Pokémon que donne A tel qu'il part, et <c>ArrivingA</c>, celui que reçoit A, avec son évolution. <c>PpUpsA</c> : ce que
    /// A récupère pour les attaques que son Pokémon oublie, déjà rangé dans sa sauvegarde (<see cref="PpUpsReturn"/>).
    /// </summary>
    private sealed record Prepared(StoredSave SaveA, SaveFile SavA, PKM PkA, PKM ToA, string ReceivedByA, ushort? EvolvedToA,
        StoredSave SaveB, SaveFile SavB, PKM PkB, PKM ToB, string ReceivedByB, ushort? EvolvedToB,
        TradeShowPokemon SentByA, TradeShowPokemon ArrivingA, TradeShowPokemon SentByB, TradeShowPokemon ArrivingB,
        PpUpsReturn? PpUpsA, PpUpsReturn? PpUpsB)
    {
        /// <summary>Ce que voit A : le Pokémon qu'il envoie, celui qu'il reçoit (et son évolution).</summary>
        public TradeShow ShowA(string partner) => new(partner, SentByA, ArrivingA);

        public TradeShow ShowB(string partner) => new(partner, SentByB, ArrivingB);

        /// <summary>Échange interne : le joueur voit aussi l'évolution du Pokémon envoyé, à son arrivée dans l'autre sauvegarde.</summary>
        public TradeShow InternalShow(string partner) => new(partner,
            SentByA with { EvolvedSpecies = ArrivingB.EvolvedSpecies, EvolvedSpriteUrl = ArrivingB.EvolvedSpriteUrl }, ArrivingA);
    }

    /// <summary>
    /// Relit les deux sauvegardes et prépare l'échange : <paramref name="first"/> donne <c>first.Gives</c> à la sauvegarde
    /// de <paramref name="second"/>, et inversement. Refus si une sauvegarde manque (ou les deux sont la même), si un Pokémon
    /// a changé depuis le choix (empreinte), si une équipe garderait seulement des œufs, ou si un Pokémon ne peut plus aller
    /// dans l'autre jeu.
    /// </summary>
    private async Task<(Prepared? Ready, TradeOutcome? Failure)> PrepareAsync(ApplicationDbContext db, TradeSide first, TradeSide second)
    {
        if (first.SaveId == second.SaveId)
            return (null, TradeOutcome.Failed("Une sauvegarde ne peut pas échanger avec elle-même : choisis-en deux.", retry: false));
        var saveA = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == first.SaveId && s.OwnerId == first.UserId);
        var saveB = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == second.SaveId && s.OwnerId == second.UserId);
        if (saveA is null || saveB is null)
            return (null, TradeOutcome.Failed("Une des deux sauvegardes n'existe plus : l'échange est annulé.", retry: false));
        if (!StoredSaveService.TryRead(saveA.Data, saveA.FileName, out var savA) || !StoredSaveService.TryRead(saveB.Data, saveB.FileName, out var savB)
            || !TradeFamily.Of(savA).CanTradeWith(TradeFamily.Of(savB)))
            return (null, TradeOutcome.Failed("Une des deux sauvegardes ne peut plus être lue : l'échange est annulé.", retry: false));

        var pkA = Get(savA, first.Gives.Slot);
        var pkB = Get(savB, second.Gives.Slot);
        if (pkA is not { Species: > 0 } || FingerprintOf(pkA) != first.Gives.Fingerprint
            || pkB is not { Species: > 0 } || FingerprintOf(pkB) != second.Gives.Fingerprint)
            return (null, TradeOutcome.Failed("Une des sauvegardes a changé depuis le choix (mise à jour, autre échange) : choisis de nouveau."));
        if (first.UserId != second.UserId && (info.NameProblem(pkA) ?? info.NameProblem(pkB)) is not null)
            return (null, TradeOutcome.Failed("Le nom d'un des deux Pokémon, ou de son dresseur, n'est pas permis en multijoueurs : choisis-en un autre."));
        if (!LeavesAPokemon(savA, first.Gives.Slot, pkB.IsEgg) || !LeavesAPokemon(savB, second.Gives.Slot, pkA.IsEgg))
            return (null, TradeOutcome.Failed("Une équipe garderait seulement des œufs : choisis un autre Pokémon."));

        // Souvenir de la 2G d'un Pokémon de la 1G, rendu s'il part en 2G (Time Capsule).
        var toB = ConvertFor(pkA, savB, await Gen2Memories.OfAsync(db, first.UserId, pkA), await Gen3Memories.OfAsync(db, first.UserId, pkA));
        var toA = ConvertFor(pkB, savA, await Gen2Memories.OfAsync(db, second.UserId, pkB), await Gen3Memories.OfAsync(db, second.UserId, pkB));
        if (toA is null || toB is null)
            return (null, TradeOutcome.Failed("Un des deux Pokémon ne peut plus aller dans l'autre jeu : choisis-en un autre."));
        // PP Plus des attaques oubliées : au jeu qui donne.
        if ((PpUpsReturn.Problem(savA, Label(saveA), pkA, toB) ?? PpUpsReturn.Problem(savB, Label(saveB), pkB, toA)) is { } full)
            return (null, TradeOutcome.Failed(full));
        var ppUpsA = PpUpsReturn.Give(savA, pkA, toB);
        var ppUpsB = PpUpsReturn.Give(savB, pkB, toA);
        var receivedByA = ReceivedName(toA); // avant l'évolution : « tu as reçu Kadabra, qui a évolué en Alakazam »
        var receivedByB = ReceivedName(toB);
        var arrivingA = TradeShowPokemon.Of(info, toA);
        var arrivingB = TradeShowPokemon.Of(info, toB);
        var evolvedToB = EvolveByTrade(toB, pkB.Species);
        var evolvedToA = EvolveByTrade(toA, pkA.Species);
        return (new Prepared(saveA, savA, pkA, toA, receivedByA, evolvedToA, saveB, savB, pkB, toB, receivedByB, evolvedToB,
            TradeShowPokemon.Of(info, pkA), arrivingA.Evolving(info, toA, evolvedToA),
            TradeShowPokemon.Of(info, pkB), arrivingB.Evolving(info, toB, evolvedToB), ppUpsA, ppUpsB), null);
    }

    /// <summary>
    /// Écrit l'échange préparé : chaque Pokémon à la place de l'autre, les deux sauvegardes dans une même transaction
    /// (copies de sécurité avant et après), marquées modifiées sur le serveur ; <paramref name="record"/> : la ligne des
    /// statistiques (échange entre amis seulement). Renvoie un échec si une sauvegarde a changé entre-temps, null sinon.
    /// </summary>
    private async Task<TradeOutcome?> WriteAsync(ApplicationDbContext db, Prepared p, TradeSide first, TradeSide second, TradeRecord? record)
    {
        Set(p.SavA, first.Gives.Slot, p.ToA);
        Set(p.SavB, second.Gives.Slot, p.ToB);
        if (first.UserId == second.UserId) // Échange interne : le Pokémon ne change pas de joueur, il garde son bonheur
        {
            PokemonHappiness.Restore(p.SavA, first.Gives.Slot, PokemonHappiness.Of(p.PkB));
            PokemonHappiness.Restore(p.SavB, second.Gives.Slot, PokemonHappiness.Of(p.PkA));
        }
        var dataA = p.SavA.Write().ToArray();
        var dataB = p.SavB.Write().ToArray();

        await storedSaves.WriteBackupAsync(first.UserId, p.SaveA, "echange-avant");
        await storedSaves.WriteBackupAsync(second.UserId, p.SaveB, "echange-avant");
        var now = DateTime.UtcNow;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            if (first.UserId != second.UserId) // avant leur arrivée : leurs souvenirs les suivent, et ils ne reviendront pas par une vieille sauvegarde
            {
                await PokemonGifts.GiveAsync(db, p.PkA, first.UserId, second.UserId, now);
                await PokemonGifts.GiveAsync(db, p.PkB, second.UserId, first.UserId, now);
            }
            await storedSaves.ApplyServerVersionAsync(db, p.SaveA, p.SavA, dataA, m => m.PokemonTraded = true, now);
            await storedSaves.ApplyServerVersionAsync(db, p.SaveB, p.SavB, dataB, m => m.PokemonTraded = true, now);
            await Gen2Memories.RecordAsync(db, second.UserId, [(p.PkA, p.ToB)], now); // souvenir de la 2G (Time Capsule), chez celui qui reçoit
            await Gen2Memories.RecordAsync(db, first.UserId, [(p.PkB, p.ToA)], now);
            if (record is not null)
            {
                record.At = now;
                db.TradeRecords.Add(record);
            }
            try
            {
                await db.SaveChangesAsync(); // jeton de concurrence : échoue si une sauvegarde a changé depuis sa lecture
            }
            catch (DbUpdateConcurrencyException)
            {
                return TradeOutcome.Failed("Une des sauvegardes vient d'être modifiée ailleurs : choisis de nouveau.");
            }
            await tx.CommitAsync();
        }
        await storedSaves.WriteBackupAsync(first.UserId, p.SaveA, "echange-apres");
        await storedSaves.WriteBackupAsync(second.UserId, p.SaveB, "echange-apres");
        return null;
    }

    /// <summary>
    /// Fait l'échange entre amis : chacun reçoit le Pokémon qu'il a choisi chez l'autre, à la place de celui qu'il donne.
    /// Tout ou rien ; compté dans les statistiques (<see cref="StatsAsync"/>).
    /// </summary>
    public async Task<TradeOutcome> ExecuteAsync(TradeSide first, TradeSide second)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var (p, failure) = await PrepareAsync(db, first, second);
        if (p is null)
            return failure!;
        var record = new TradeRecord
        {
            FirstId = first.UserId,
            SecondId = second.UserId,
            FirstGave = p.PkA.Species,
            FirstGaveEvolvedTo = p.EvolvedToB,
            SecondGave = p.PkB.Species,
            SecondGaveEvolvedTo = p.EvolvedToA,
        };
        if (await WriteAsync(db, p, first, second, record) is { } conflict)
            return conflict;
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Échange entre les comptes {First} (sauvegarde {SaveA}) et {Second} (sauvegarde {SaveB}).",
                first.UserId, p.SaveA.Id, second.UserId, p.SaveB.Id);

        var pseudos = await db.Users.AsNoTracking().Where(u => u.Id == first.UserId || u.Id == second.UserId)
            .ToDictionaryAsync(u => u.Id, u => u.UserName);
        string PseudoOf(string id) => pseudos.GetValueOrDefault(id) is { } name && AccountService.HasPseudo(name) ? name : "ton ami";
        return new(true, Received(p.ReceivedByA, p.ToA, p.EvolvedToA, p.SaveA, p.PpUpsA), Received(p.ReceivedByB, p.ToB, p.EvolvedToB, p.SaveB, p.PpUpsB),
            FirstShow: p.ShowA(PseudoOf(second.UserId)), SecondShow: p.ShowB(PseudoOf(first.UserId)));
    }

    /// <summary>
    /// Échange interne, dernière étape : ce que donnera l'échange (évolutions annoncées), ou pourquoi il ne peut plus se
    /// faire. Rien n'est écrit.
    /// </summary>
    public async Task<TradePreview> InternalPreviewAsync(string userId, int firstSaveId, TradeCandidate firstGives, int secondSaveId, TradeCandidate secondGives)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var (p, failure) = await PrepareAsync(db, new TradeSide(userId, firstSaveId, firstGives), new TradeSide(userId, secondSaveId, secondGives));
        if (p is null)
            return new(failure!.FirstMessage, failure.Retry, null, null);
        return new(null, false, Evolution(p.ReceivedByB, p.ToB, p.EvolvedToB, p.SaveB), Evolution(p.ReceivedByA, p.ToA, p.EvolvedToA, p.SaveA), PpUps(p));
    }

    /// <summary>Échange interne : les PP Plus rendus à chaque sauvegarde (une phrase chacune) ; null s'il n'y en a pas.</summary>
    private static string? PpUps(Prepared p)
    {
        var sentences = new[] { p.PpUpsA?.Describe(Label(p.SaveA)), p.PpUpsB?.Describe(Label(p.SaveB)) }.OfType<string>().ToList();
        return sentences.Count == 0 ? null : string.Join(' ', sentences);
    }

    /// <summary>« Kadabra évoluera en Alakazam en arrivant dans « Noire 2 — Ghal ». » ; null sans évolution.</summary>
    private string? Evolution(string name, PKM evolved, ushort? evolvedTo, StoredSave arrival) => evolvedTo is null ? null
        : $"{name} évoluera en {info.Describe(evolved).SpeciesName} en arrivant dans « {Label(arrival)} ».";

    /// <summary>
    /// Fait l'échange interne : la première sauvegarde donne <paramref name="firstGives"/> à la seconde, qui lui donne
    /// <paramref name="secondGives"/>. Mêmes règles et même écriture qu'un échange entre amis (sauvegardes revérifiées : au
    /// compte, différentes, compatibles), mais pas compté dans les statistiques.
    /// </summary>
    public async Task<TradeOutcome> ExecuteInternalAsync(string userId, int firstSaveId, TradeCandidate firstGives, int secondSaveId, TradeCandidate secondGives)
    {
        var first = new TradeSide(userId, firstSaveId, firstGives);
        var second = new TradeSide(userId, secondSaveId, secondGives);
        await using var db = await dbFactory.CreateDbContextAsync();
        var (p, failure) = await PrepareAsync(db, first, second);
        if (p is null)
            return failure!;
        if (await WriteAsync(db, p, first, second, record: null) is { } conflict)
            return conflict;
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Échange interne du compte {User} entre les sauvegardes {SaveA} et {SaveB}.", userId, p.SaveA.Id, p.SaveB.Id);

        var message = $"Échange réussi : « {Label(p.SaveA)} » a reçu {p.ReceivedByA}{Evolved(p.ToA, p.EvolvedToA)}, "
            + $"et « {Label(p.SaveB)} » a reçu {p.ReceivedByB}{Evolved(p.ToB, p.EvolvedToB)}. "
            + (PpUps(p) is { } ppUps ? $"{ppUps} " : "")
            + "Télécharge les deux sauvegardes (« Mes sauvegardes », ou « Récupérer » depuis ta 3DS) et remets-les dans tes jeux.";
        var show = p.InternalShow($"« {Label(p.SaveB)} »");
        return new(true, message, message, FirstShow: show, SecondShow: show);
    }

    internal static void Set(SaveFile sav, TradeSlot slot, PKM pk)
    {
        if (slot.InParty)
            sav.SetPartySlotAtIndex(pk, slot.Slot, EntityImportSettings.All); // dresseur actuel, Pokédex
        else
            sav.SetBoxSlotAtIndex(pk, slot.Box, slot.Slot, EntityImportSettings.All);
    }

    /// <summary>« Kadabra », « Bob (Kadabra) » pour un Pokémon surnommé, « un œuf ».</summary>
    private string ReceivedName(PKM pk)
    {
        if (pk.IsEgg)
            return "un œuf";
        var view = info.Describe(pk);
        return view.Nickname == view.SpeciesName ? view.SpeciesName : $"{view.Nickname} ({view.SpeciesName})";
    }

    /// <summary>« , qui a évolué en Alakazam » ; vide sans évolution.</summary>
    private string Evolved(PKM pk, ushort? evolvedTo) => evolvedTo is null ? "" : $", qui a évolué en {info.Describe(pk).SpeciesName}";

    /// <summary>Ce que voit un joueur après l'échange ; <paramref name="ppUps"/> : ceux que sa sauvegarde récupère.</summary>
    private string Received(string name, PKM pk, ushort? evolvedTo, StoredSave save, PpUpsReturn? ppUps) =>
        $"Échange réussi : tu as reçu {name}{Evolved(pk, evolvedTo)} dans « {Label(save)} ». "
        + (ppUps is null ? "" : $"{ppUps.Describe(Label(save))} ")
        + "Télécharge cette sauvegarde (« Mes sauvegardes », ou « Récupérer » depuis ta 3DS) et remets-la dans ton jeu.";

    /// <summary>
    /// Échanges réussis du joueur avec d'autres joueurs, amis et GTS (pas les échanges internes) : en tout, et avec combien de
    /// partenaires.
    /// </summary>
    public async Task<TradeStats> StatsAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var partners = await db.TradeRecords.AsNoTracking()
            .Where(t => t.FirstId == userId || t.SecondId == userId)
            .Select(t => t.FirstId == userId ? t.SecondId : t.FirstId)
            .ToListAsync();
        return new(partners.Count, partners.Distinct().Count());
    }
}

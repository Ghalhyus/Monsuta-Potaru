using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Vraies sauvegardes de jeu, déposées dans <c>MonsutaPotaru.Tests/Sauvegardes/</c> (versionnées malgré la règle *.sav) :
/// chaque fichier du dossier passe tout le parcours du site. Sans fichier, ces tests ne vérifient rien.
/// </summary>
public sealed class RealSavesTests : IDisposable
{
    private static readonly bool[] NormalAndShiny = [false, true];

    private const string Owner = "sacha";
    private readonly TestDatabase _db = new(Owner);

    public void Dispose() => _db.Dispose();

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Sauvegardes");

    /// <summary>
    /// Noms des sauvegardes de jeu du dossier ; « » seul quand il n'y en a pas (xUnit refuse une liste vide). Sans les zips
    /// des mondes Minecraft (<c>all-the-mons.zip</c>), testés par <see cref="CobblemonTests"/>.
    /// </summary>
    public static TheoryData<string> Files()
    {
        var files = Directory.Exists(Folder)
            ? Directory.GetFiles(Folder).Select(Path.GetFileName).OfType<string>().Where(f => !f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).Order().ToList()
            : [];
        return new TheoryData<string>(files.Count > 0 ? files : [""]);
    }

    /// <summary>Contenu du fichier, null pour la ligne vide de <see cref="Files"/>.</summary>
    private static byte[]? Read(string file) => file == "" ? null : File.ReadAllBytes(Path.Combine(Folder, file));

    private static SaveFile Open(byte[] data, string file)
    {
        // PKHeX écrit dans le tableau qu'on lui donne : une copie laisse l'original intact.
        Assert.True(SaveUtil.TryGetSaveFile(data.ToArray(), out var sav, file), $"{file} : illisible par PKHeX");
        return sav!;
    }

    private async Task<int> Store(string file, byte[] data)
    {
        var result = await _db.StoredSaves().AddAsync(Owner, file, data);
        Assert.True(result.Ok, $"{file} : {result.Message}");
        return (await _db.StoredSaves().ListAsync(Owner)).Single().Id;
    }

    private async Task<SaveFile> Stored(int saveId, string file)
    {
        using var db = _db.NewContext();
        return Open((await db.StoredSaves.SingleAsync(s => s.Id == saveId)).Data, file);
    }

    /// <summary>Emplacements remplis de toutes les poches (sac et PC) : poche, numéro d'objet dans le jeu, quantité.</summary>
    private static List<(InventoryType, int, int)> Slots(SaveFile sav) =>
        sav.Inventory.Pouches.SelectMany(p => p.Items.Where(i => i.Index != 0 && i.Count > 0).Select(i => (p.Type, (int)i.Index, i.Count))).ToList();

    /// <summary>Chaque élément de <paramref name="part"/> est dans <paramref name="whole"/> (multi-ensembles).</summary>
    private static void AssertContained(List<(InventoryType, int, int)> part, List<(InventoryType, int, int)> whole, string file)
    {
        var left = whole.ToList();
        foreach (var slot in part)
            Assert.True(left.Remove(slot), $"{file} : {slot} a changé");
    }

    /// <summary>
    /// Contrôle des hackroms et des Pokémon modifiés (<see cref="SaveScreening"/>) : aucune vraie sauvegarde n'est refusée,
    /// sauf rubis.sav, dont 5 Deoxys sur 6 sont au nom du joueur (AAAAAAA), niveau 100, PID 00000000, rencontrés au niveau 0
    /// au lieu 0 : fabriqués (impossible dans Rubis), refusés pour les rencontres impossibles (analysé le 2026-12-18, seuils
    /// gardés). Région de la console (ultra-soleil.sav, rubis-omega.sav) et langue ne comptent pas.
    /// </summary>
    [Theory]
    [MemberData(nameof(Files))]
    public void Screening_PassesEveryRealSave_ExceptTheForgedDeoxysOfRuby(string file)
    {
        if (Read(file) is not { } data)
            return;
        var sav = Open(data, file);

        var report = SaveScreening.Analyze(sav, StoredSaveService.ReadAllPokemon(sav).ToList(), new HashSet<string>(), new PokemonInfo());

        if (file == "rubis.sav")
        {
            Assert.Equal(5, report.Issues.Count);
            Assert.All(report.Issues, i => Assert.Equal((ScreeningReason.ImpossibleEncounter, "Deoxys"), (i.Reason, i.What)));
        }
        else
            Assert.False(report.Refused, $"{file} : {SaveScreening.Describe(report.Issues, report.Caught, 50)}");
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Save_IsRead_AndRewrittenIdentically(string file)
    {
        if (Read(file) is not { } data)
            return;
        var sav = Open(data, file);
        // 4e génération : les blocs annexes (Tour de Combat, vidéos de combat...) que le jeu n'a jamais écrits restent à zéro,
        // sans somme de contrôle valide (soulsilver.sav) ; seuls les deux blocs principaux comptent.
        Assert.True(sav.ChecksumsValid || sav is SAV4 && !sav.ChecksumInfo.Contains("block checksum is invalid"),
            $"{file} : {sav.ChecksumInfo}");
        var written = sav.Write().ToArray();
        // 1re et 2e génération : le jeu ne prépare ses boîtes qu'au premier changement de boîte (zone à FF jusque-là) et
        // garde la boîte en cours à part ; PKHeX écrit des boîtes vides en règle et resynchronise la boîte en cours.
        // Le fichier change donc, pas son contenu.
        // 4e génération : PKHeX donne leur somme de contrôle aux blocs annexes que le jeu n'a jamais écrits (Panthéon de
        // perle.sav) et, en HeartGold / SoulSilver, marque toutes les boîtes comme modifiées (le jeu n'enregistre que
        // celles-là) ; le fichier change la première fois, puis plus.
        if (sav is SAV4)
            Assert.True(Open(written.ToArray(), file).Write().Span.SequenceEqual(written), $"{file} : réécrit différemment par PKHeX");
        else if (sav.Generation >= 3)
            Assert.True(written.AsSpan().SequenceEqual(data), $"{file} : réécrit différemment par PKHeX");
        var again = Open(written, file);
        Assert.Equal(SaveIdentity.Of(sav).Key, SaveIdentity.Of(again).Key);
        Assert.Equal(sav.Money, again.Money);
        Assert.Equal(Contents(sav), Contents(again));
        Assert.Null(SaveBag.Unsupported(sav));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Items_AllHaveAnImage(string file)
    {
        if (Read(file) is not { } data)
            return;
        var missing = SaveBag.ReadItems(Open(data, file)).Keys
            .Where(item => !File.Exists(Path.Combine(WebRootWithImages(), PokemonInfo.ItemSpriteUrl(item))))
            .ToList();
        Assert.True(missing.Count == 0, $"{file} : objets sans image (outils/images.py) : {string.Join(", ", missing)}");
    }

    /// <summary>Images du site (outils/images.py) : chaque espèce connue de PKHeX a la sienne, normale et chromatique.</summary>
    /// <summary>
    /// Objet tenu : nommé par son numéro de 4e génération et suivantes, comme dans l'inventaire. Un Pokémon de 2e ou de 3e
    /// génération garde le numéro de son jeu (139 : Baie Oran en 3e génération, Lettre Invit ensuite).
    /// </summary>
    [Fact]
    public void HeldItem_IsNamedLikeInTheBag_WhateverTheGameNumbers()
    {
        var info = new PokemonInfo();
        var strings = GameInfo.GetStrings("fr");
        var french = strings.itemlist;
        string[] Held(string file, params ushort[] species)
        {
            var sav = Open(Read(file)!, file);
            var all = sav.PartyData.Concat(sav.BoxData).ToList();
            return [.. species.Select(s => all.FirstOrDefault(p => p.Species == s && p.HeldItem != 0) is { } pk ? info.Describe(pk, isLegal: true).HeldItem : "(sans objet)")];
        }
        // Vert Feuille : Rondoudou (139 dans le jeu) et Paras (103)
        Assert.Equal([french[155], french[86]], Held("vert-feuille.sav", 39, 46));
        // Argent : Florizarre (117), Octillery (107), Rhinoféros (73), Insolourdo (173, la « Baie » devenue Baie Oran)
        Assert.Equal([french[239], french[246], french[217], french[155]], Held("argent.sav", 3, 224, 112, 206));
        // 4e génération et suivantes : le numéro du jeu est déjà le bon
        Assert.Equal([french[296], french[223]], Held("perle.sav", 406, 395));

        // Appât Ball d'Or/Argent/Cristal (160), que PKHeX ne convertit pas ; objet sans équivalent ensuite : son nom dans son jeu
        var pk2 = new PK2 { Species = 25, HeldItem = 160 };
        Assert.Equal((494, french[494]), (SaveBag.HeldItem(pk2), info.Describe(pk2, isLegal: true).HeldItem));
        var own = strings.GetItemStrings(pk2.Context, pk2.Version);
        pk2.HeldItem = Enumerable.Range(1, 255).First(i => i != 160 && ItemConverter.GetItemFuture2((byte)i) == 128 && !string.IsNullOrWhiteSpace(own[i]));
        Assert.Equal((0, own[pk2.HeldItem]), (SaveBag.HeldItem(pk2), info.Describe(pk2, isLegal: true).HeldItem));
        // Rien à tenir en 1re génération, ni sans objet
        Assert.Equal((0, "—"), (SaveBag.HeldItem(new PK1 { Species = 25 }), info.Describe(new PK4 { Species = 25 }, isLegal: true).HeldItem));
        Assert.Equal(155, SaveBag.HeldItem(new PK3 { Species = 39, HeldItem = 139 }));
    }

    [Fact]
    public void Pokemon_AllSpeciesHaveAnImage()
    {
        var missing = Enumerable.Range(1, (int)Species.MAX_COUNT - 1)
            .SelectMany(s => NormalAndShiny.Select(shiny => PokemonSprites.Url((ushort)s, 0, EntityContext.Gen9, false, 0, shiny)))
            .Where(url => !File.Exists(Path.Combine(WebRootWithImages(), url)))
            .ToList();
        Assert.True(missing.Count == 0, $"images manquantes (outils/images.py) : {string.Join(", ", missing.Take(10))}");
    }

    /// <summary>Dossier wwwroot du site, retrouvé depuis ce fichier source (les tests peuvent être compilés ailleurs).</summary>
    internal static string WebRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "..", "MonsutaPotaru", "wwwroot");

    /// <summary>
    /// <see cref="WebRoot"/>, en échouant avec un message clair si les images n'y sont pas : elles ne sont pas dans le dépôt
    /// Git (stockées sur le serveur), il faut les récupérer après avoir cloné.
    /// </summary>
    internal static string WebRootWithImages([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var root = WebRoot(source);
        Assert.True(Directory.Exists(Path.Combine(root, "images", "pokemon")) && Directory.Exists(Path.Combine(root, "images", "objets")),
            @"Images absentes de MonsutaPotaru\wwwroot\images : lance outils\recuperer-images.cmd debian@IP_DU_VPS (ou python outils/images.py).");
        return root;
    }

    /// <summary>Octets de chaque Pokémon de l'équipe et des boîtes, dans l'ordre.</summary>
    private static List<string> Contents(SaveFile sav) =>
        sav.PartyData.Concat(Enumerable.Range(0, sav.BoxCount).SelectMany(sav.GetBoxData))
            .Select(pk => pk.Species == 0 ? "" : Convert.ToHexString(BankService.StoredData(pk))).ToList();

    [Theory]
    [MemberData(nameof(Files))]
    public async Task Transfer_DepositsAPokemon_ThenWithdrawsItBack(string file)
    {
        if (Read(file) is not { } data)
            return;
        data = WithABoxedPokemon(data, file);
        var saveId = await Store(file, data.ToArray());
        var session = new SaveSession();
        Assert.Null(await _db.Bank().OpenAsync(Owner, saveId, session));
        var before = Boxed(session.Save!);
        var (box, slot) = Enumerable.Range(0, session.Save!.BoxCount)
            .SelectMany(b => Enumerable.Range(0, session.Save.BoxSlotCount).Select(s => (b, s)))
            .First(p => session.GetSlot(p.b, p.s) is not null && !session.IsLocked(p.b, p.s));
        var original = Key(session.GetSlot(box, slot)!);
        Assert.True(session.TryDeposit(box, slot, out var error), $"{file} : {error}");
        await _db.Bank().CommitAsync(Owner, session);

        var deposited = Boxed(await Stored(saveId, file));
        Assert.Equal(before.Count - 1, deposited.Count);
        Assert.Equal(before.Count(k => k == original) - 1, deposited.Count(k => k == original));
        var entry = (await _db.Bank().ListAsync(Owner)).Single();
        Assert.Equal(original, Key(BankService.ToPkm(entry)!));

        // Retour à la même case. En 1re et 2e génération, une boîte est une liste sans trou, tassée à l'écriture (comme
        // le fait le jeu) : la case s'est remplie avec le Pokémon suivant, il revient donc à la première case libre.
        session = new SaveSession();
        Assert.Null(await _db.Bank().OpenAsync(Owner, saveId, session));
        var target = session.GetSlot(box, slot) is null ? (box, slot) : session.FindEmptySlot(box, 0);
        Assert.True(session.TryWithdraw(entry.Id, BankService.ToPkm(entry)!, target.Item1, target.Item2, out error), $"{file} : {error}");
        await _db.Bank().CommitAsync(Owner, session);
        var back = await Stored(saveId, file);
        Assert.Equal(before.Order(), Boxed(back).Order());
        if (back.Generation >= 3)
            Assert.Equal(original, Key(back.GetBoxSlotAtIndex(box, slot)));
        Assert.Empty(await _db.Bank().ListAsync(Owner));
    }

    /// <summary>
    /// La sauvegarde, avec au moins un Pokémon en boîte : une partie dont les boîtes sont vides (rubis.sav, équipe seule)
    /// reçoit une copie du premier Pokémon de son équipe dans la première case, pour que le dépôt ait quelque chose à prendre.
    /// </summary>
    private static byte[] WithABoxedPokemon(byte[] data, string file)
    {
        var sav = Open(data, file);
        if (Enumerable.Range(0, sav.BoxCount).SelectMany(sav.GetBoxData).Any(pk => pk.Species != 0))
            return data;
        sav.SetBoxSlotAtIndex(sav.PartyData[0].Clone(), 0, 0);
        return sav.Write().ToArray();
    }

    /// <summary>
    /// Tout Pokémon d'une vraie partie peut y retourner : les refus (espèce ou forme absente du jeu, objet, capacité,
    /// talent) ne grisent pas à tort ce que le jeu contient vraiment.
    /// </summary>
    [Theory]
    [MemberData(nameof(Files))]
    public void EveryPokemonOfTheGame_CanGoBackIntoIt(string file)
    {
        if (Read(file) is not { } data)
            return;
        var sav = Open(data, file);
        var refused = sav.PartyData.Concat(Enumerable.Range(0, sav.BoxCount).SelectMany(sav.GetBoxData))
            .Where(pk => pk.Species != 0 && !pk.IsEgg)
            .Select(pk => SaveSession.PrepareFor(sav, pk.Clone(), out var error) is null ? $"{pk.Species}-{pk.Form} : {error}" : null)
            .OfType<string>().ToList();
        Assert.True(refused.Count == 0, $"{file} : {string.Join(" / ", refused)}");
    }

    /// <summary>Ce qui distingue un Pokémon (espèce, PID, constante de chiffrement, expérience, IV, dresseur d'origine).</summary>
    private static string Key(PKM pk) =>
        $"{pk.Species}|{pk.PID}|{pk.EncryptionConstant}|{pk.EXP}|{pk.IVTotal}|{pk.OriginalTrainerName}";

    /// <summary>Pokémon des boîtes, quel que soit leur emplacement.</summary>
    private static List<string> Boxed(SaveFile sav) =>
        Enumerable.Range(0, sav.BoxCount).SelectMany(sav.GetBoxData).Where(pk => pk.Species != 0).Select(Key).ToList();

    [Theory]
    [MemberData(nameof(Files))]
    public async Task StoredSave_ShowsAllItsPokemon_ItsMoneyAndBattlePoints_AndPays(string file)
    {
        if (Read(file) is not { } data)
            return;
        var sav = Open(data, file);
        var inBoxes = Enumerable.Range(0, sav.BoxCount).Sum(b => sav.GetBoxData(b).Count(pk => pk.Species != 0));
        var id = await Store(file, data);
        var stored = (await _db.StoredSaves().ListAsync(Owner)).Single();
        Assert.True(stored.PokemonCount >= sav.PartyCount + inBoxes, $"{file} : {stored.PokemonCount} Pokémon lus");
        Assert.Equal(stored.PokemonCount, await _db.Bank().CountAsync(Owner, filter: CollectionFilter.Save(id)));

        // Argent et PCo recopiés en colonnes (totaux de l'inventaire, choix de la sauvegarde qui paie)
        var info = Assert.Single((await _db.Inventory().MoneyAsync(Owner)).Saves);
        Assert.Equal((sav.Money, SaveMoney.BattlePoints(sav)), (info.Money, info.BattlePoints));

        var amount = Math.Min(1000, sav.Money); // au plus ce que contient la sauvegarde (rouge-feu.sav : 18 ₽)
        var result = await _db.PayAsync(Owner, id, amount);
        Assert.True(result.Ok, $"{file} : {result.Error}");
        var paid = await Stored(id, file);
        Assert.Equal(sav.Money - amount, paid.Money);
        Assert.Equal(SaveMoney.BattlePoints(sav), SaveMoney.BattlePoints(paid)); // PCo intacts
        Assert.Equal(sav.Money - amount, await _db.Inventory().TotalMoneyAsync(Owner));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public async Task Items_AllTakenOut_ThenAllPutBack(string file)
    {
        // Ce que fait « Transfert entre sauvegardes » de chaque côté (SaveBag.Withdraw / Deposit), sur chaque vraie partie.
        if (Read(file) is not { } data)
            return;
        var id = await Store(file, data);
        var gameName = (await _db.StoredSaves().ListAsync(Owner)).Single().GameName;
        var before = await Stored(id, file);
        var bag = SaveBag.ReadItems(before, BagPlace.Bag);
        var pc = SaveBag.ReadItems(before, BagPlace.Pc); // PC d'objets : 1re à 3e génération
        Assert.NotEmpty(SaveBag.ReadItems(before));
        Assert.Equal(SaveBag.HasPc(before), before.Generation <= 3);
        var names = new PokemonInfo();

        var emptied = Open(data, file);
        Assert.Null(SaveBag.Withdraw(emptied, bag, names.ItemName));
        if (pc.Count > 0)
            Assert.Null(SaveBag.Withdraw(emptied, pc, names.ItemName, BagPlace.Pc));
        emptied = Open(emptied.Write().ToArray(), file);
        Assert.Empty(SaveBag.ReadItems(emptied));
        // Ce qui reste (objets rares, CS, Lettres...) n'a pas bougé d'un exemplaire.
        var untouched = Slots(emptied);
        AssertContained(untouched, Slots(before), file);

        Assert.Null(SaveBag.Deposit(emptied, bag, names.ItemName, gameName));
        if (pc.Count > 0)
            Assert.Null(SaveBag.Deposit(emptied, pc, names.ItemName, gameName, BagPlace.Pc));
        var after = Open(emptied.Write().ToArray(), file);
        Assert.Equal(bag.OrderBy(i => i.Key), SaveBag.ReadItems(after, BagPlace.Bag).OrderBy(i => i.Key));
        Assert.Equal(pc.OrderBy(i => i.Key), SaveBag.ReadItems(after, BagPlace.Pc).OrderBy(i => i.Key));
        AssertContained(untouched, Slots(after), file);
    }
}

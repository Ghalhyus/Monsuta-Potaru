using Bunit;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// PP Plus des attaques oubliées (choix de l'utilisateur, 2026-12-20) : un Pokémon qui change de jeu et y oublie une attaque
/// rend les PP Plus qu'elle avait reçus. « Transfert » et échanges : au jeu d'où il part ; stockage interne et GTS : au jeu
/// où il arrive. Au sac, sinon au PC d'objets (1G à 3G), sinon refus ; perdus si le jeu n'a pas de PP Plus (Légendes
/// Arceus). Ronflex d'Argent (Malédiction, 2G) vers Rouge, vraies sauvegardes ; Groudon de Rubis Oméga vers Y.
/// </summary>
public sealed class PpUpsReturnTests : PageTestContext
{
    private const ushort Snorlax = 143, Groudon = 383, Tackle = 33, Curse = 174, Crunch = 242, PrecipiceBlades = 619, Pursuit = 228;

    /// <summary>Numéro des PP Plus : de la 4e génération à aujourd'hui, en 1re, en 2e et en 3e.</summary>
    private const int PpUp = 51, PpUp1 = 79, PpUp2 = 62, PpUp3 = 69;

    private const int Leftovers = 234;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    /// <summary>PP Plus du sac (ou du PC d'objets), lus directement dans les poches de PKHeX.</summary>
    private static int PpUps(SaveFile sav, bool pc = false)
    {
        var index = sav.Generation switch { 1 => PpUp1, 2 => PpUp2, 3 => PpUp3, _ => PpUp };
        return sav.Inventory.Pouches.Where(p => p.Type == InventoryType.PCItems == pc).SelectMany(p => p.Items).Where(i => i.Index == index).Sum(i => i.Count);
    }

    /// <summary>Ronflex de « LUDO » : Charge (2 PP Plus, gardée en 1G) et Malédiction (3 PP Plus, oubliée).</summary>
    private static PK2 SilverSnorlax(int item = 0, int curse = 3, int crunch = 0)
    {
        var pk = new PK2
        {
            Species = Snorlax, CurrentLevel = 30, Nickname = "RONFLEX", OriginalTrainerName = "LUDO", TID16 = 4321, HeldItem = item == 0 ? 0 : ItemConverter.GetItemOld2((ushort)item),
            Move1 = Tackle, Move2 = Curse, Move3 = Crunch, Move1_PPUps = 2, Move2_PPUps = curse, Move3_PPUps = crunch,
        };
        pk.HealPP();
        return pk;
    }

    /// <summary>La sauvegarde avec ce Pokémon dans la première case vide de ses boîtes, et cette case.</summary>
    private static (int Box, int Slot) Put(SaveFile sav, PKM pk)
    {
        var index = Enumerable.Range(0, sav.SlotCount).First(i => sav.GetBoxSlotAtIndex(i).Species == 0);
        sav.SetBoxSlotAtIndex(pk, index);
        return (index / sav.BoxSlotCount, index % sav.BoxSlotCount);
    }

    private static (SaveSession Session, int Box, int Slot) Open(SaveFile source, SaveFile target, PKM pk)
    {
        var (box, slot) = Put(source, pk);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), source is SAV2 ? "argent.sav" : "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, target.Write().ToArray(), "cible", out error), error);
        return (session, box, slot);
    }

    /// <summary>Remplit tous les emplacements du sac ou du PC d'objets de la 2G (sans PP Plus), moins <paramref name="free"/>.</summary>
    private static SaveFile Filled(SaveFile sav, BagPlace place, int free = 0)
    {
        if (place == BagPlace.Pc && PpUps(sav, pc: true) is > 0 and var already) // ils s'empileraient
            Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [PpUp] = already }, k => k.ToString(), place));
        var added = new List<int>();
        foreach (var item in SaveBag.Capacity(sav, place).Keys.Where(k => k is not PpUp and not Leftovers && SaveBag.CategoryOf(k) == ItemCategory.Medicine))
            if (SaveBag.Deposit(sav, new Dictionary<int, int> { [item] = 1 }, k => k.ToString(), "jeu", place) is null && !added.Contains(item))
                added.Add(item);
        foreach (var item in SaveBag.Capacity(sav, place).Keys.Where(k => k is not PpUp and not Leftovers && SaveBag.CategoryOf(k) is ItemCategory.Items or ItemCategory.Berries))
            SaveBag.Deposit(sav, new Dictionary<int, int> { [item] = 1 }, k => k.ToString(), "jeu", place);
        foreach (var item in added.Take(free))
            Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [item] = SaveBag.ReadItems(sav, place)[item] }, k => k.ToString(), place));
        return sav;
    }

    /// <summary>Texte de la fenêtre de confirmation.</summary>
    private string Confirmation(SaveSession session) => Render<TransferConfirmation>(p => p.Add(c => c.Target, session.Target!)
        .Add(c => c.Source, session.Save!).Add(c => c.SourceGameName, session.GameName)).Text();

    // ---------- « Transfert » : au jeu d'origine ----------

    [Fact]
    public void Transfer_GivesThePpUpsOfTheForgottenMovesBackToTheSource_AndUndoTakesThemAgain()
    {
        var (session, box, slot) = Open(Silver(), Red(), SilverSnorlax(curse: 3, crunch: 1));
        var before = PpUps(session.Save!);
        var target = PpUps(session.Target!.Save);

        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target.Transfers);
        Assert.Equal(before + 4, PpUps(session.Save!)); // Malédiction 3, Mâchouille 1 ; les 2 de Charge restent sur lui
        Assert.Equal(target, PpUps(session.Target.Save));
        Assert.Equal(2, session.Target.GetSlot(transfer.Box, transfer.Slot)!.Move1_PPUps);
        Assert.True(SaveUtil.TryGetSaveFile(session.Write(), out var written));
        Assert.Equal(before + 4, PpUps(written!)); // écrits dans le fichier

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(before, PpUps(session.Save!));
    }

    [Fact]
    public void Transfer_WithoutPpUpsOnTheForgottenMove_GivesNothing()
    {
        var (session, box, slot) = Open(Silver(), Red(), SilverSnorlax(curse: 0));
        var before = PpUps(session.Save!);
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        Assert.Equal(before, PpUps(session.Save!)); // les 2 PP Plus de Charge, gardée, ne sont pas rendus
    }

    [Fact]
    public void Transfer_WithAFullBag_PutsThemInThePc_ThenIsRefused()
    {
        var (session, box, slot) = Open(Filled(Silver(), BagPlace.Bag), Red(), SilverSnorlax());
        Assert.Equal((0, 1), (PpUps(session.Save!), PpUps(session.Save!, pc: true))); // la vraie sauvegarde en a un au PC
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        Assert.Equal((0, 4), (PpUps(session.Save!), PpUps(session.Save!, pc: true)));
        Assert.Contains("PP Plus rendus à ton PC d'objets : 3", Confirmation(session));
        Assert.True(session.UndoTransfer(session.Target!.Transfers[0]));
        Assert.Equal((0, 1), (PpUps(session.Save!), PpUps(session.Save!, pc: true)));

        (session, box, slot) = Open(Filled(Filled(Silver(), BagPlace.Bag), BagPlace.Pc), Red(), SilverSnorlax());
        const string refusal = "Ses 3 PP Plus (attaque oubliée) n'ont plus de place dans le sac ni dans le PC de « Argent ».";
        Assert.Equal(refusal, session.TransferProblem(box, slot)); // grisé
        Assert.False(session.TryTransfer(box, slot, -1, -1, out error));
        Assert.Equal(refusal, error);
        Assert.NotNull(session.GetSlot(box, slot));
        Assert.Empty(session.Target!.Transfers);
    }

    [Fact]
    public void Transfer_WhenTheHeldItemTakesTheLastPlaces_RefusesAndLeavesTheBagAsItWas()
    {
        // Une place au sac, aucune au PC : les Restes la prennent, les PP Plus n'en ont plus.
        var (session, box, slot) = Open(Filled(Filled(Silver(), BagPlace.Bag, free: 1), BagPlace.Pc), Red(), SilverSnorlax(Leftovers));
        var bag = SaveBag.ReadItems(session.Save!);
        Assert.False(session.TryTransfer(box, slot, -1, -1, out var error));
        Assert.Equal("Ses 3 PP Plus (attaque oubliée) n'ont plus de place dans le sac ni dans le PC de « Argent ».", error);
        Assert.Equal(bag, SaveBag.ReadItems(session.Save!));
        Assert.NotNull(session.GetSlot(box, slot));
    }

    [Fact]
    public void Transfer_FromLetsGo_UsesItsOwnPouch_FromArceus_LosesThem()
    {
        // Poursuite : retirée d'Épée, connue de Let's Go et de Légendes Arceus par son numéro.
        foreach (var (source, returned) in new[] { (SwitchSaves.LetsGo(), 3), (SwitchSaves.Arceus(), 0) })
        {
            var pk = SwitchSaves.Legal(source, 25);
            pk.SetMoves([98, Pursuit]);
            pk.Move2_PPUps = 3;
            var (session, box, slot) = Open(source, SwitchSaves.Sword(), pk);
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
            if (returned > 0)
                Assert.Equal(returned, PpUps(session.Save!));
            var text = Confirmation(session);
            Assert.True(text.Contains(returned > 0 ? "PP Plus rendus à ton sac : 3" : "PP Plus perdus : 3 (objet absent de Légendes: Arceus)", StringComparison.Ordinal), text);
            Assert.DoesNotContain("Arrive tel quel", text);
        }
    }

    // ---------- Stockage interne : au jeu d'arrivée ----------

    [Fact]
    public void Withdrawal_GivesThemToTheGameOfArrival_AndUndoTakesThemAgain()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(Red().Write().ToArray(), "rouge.sav", out var error), error);
        var before = PpUps(session.Save!);

        Assert.True(session.TryWithdraw(1, SilverSnorlax(), out error), error);
        Assert.Equal(before + 3, PpUps(session.Save!));
        session.UndoWithdrawal(session.Withdrawals[0]);
        Assert.Equal(before, PpUps(session.Save!));

        // Remis au stockage en le glissant : le retrait est annulé, les PP Plus aussi.
        Assert.True(session.TryWithdraw(1, SilverSnorlax(), out error), error);
        var withdrawal = session.Withdrawals[0];
        Assert.True(session.TryDeposit(withdrawal.Box, withdrawal.Slot, out error), error);
        Assert.Equal(before, PpUps(session.Save!));
    }

    [Fact]
    public void Withdrawal_WithoutRoom_IsRefused()
    {
        var red = Filled(Filled(Red(), BagPlace.Bag), BagPlace.Pc);
        var session = new SaveSession();
        Assert.True(session.TryLoad(red.Write().ToArray(), "rouge.sav", out var error), error);
        const string refusal = "Ses 3 PP Plus (attaque oubliée) n'ont plus de place dans le sac ni dans le PC de « Rouge ».";
        Assert.Equal(refusal, session.WithdrawalProblem(SilverSnorlax()));
        Assert.False(session.TryWithdraw(1, SilverSnorlax(), out error));
        Assert.Equal(refusal, error);
        Assert.Empty(session.Withdrawals);
    }

    // ---------- Échanges : au jeu qui donne ----------

    private async Task<int> Store(string owner, string file, SaveFile sav)
    {
        var result = await StoredSaves.AddAsync(owner, file, sav.Write().ToArray());
        Assert.True(result.Ok, result.Message);
        return Db.StoredSaveId(owner, file);
    }

    private SaveFile Read(string owner, string file)
    {
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId(owner, file)).ToArray(), out var sav, file));
        return sav!;
    }

    [Theory]
    [InlineData("sacha")] // échange interne
    [InlineData("ondine")] // échange entre amis
    public async Task Trade_GivesThemBackToTheGivingGame(string other)
    {
        var source = Silver();
        Put(source, SilverSnorlax());
        var silver = await Store("sacha", "argent.sav", source);
        var red = await Store(other, "rouge.sav", Red());
        var trades = Db.Trades();
        var snorlax = Assert.Single(await trades.CandidatesAsync("sacha", silver, other, red), c => c.Species == Snorlax && c.Problem is null);
        var received = (await trades.CandidatesAsync(other, red, "sacha", silver)).First(c => c.Problem is null);
        var (silverBefore, redBefore) = (PpUps(Read("sacha", "argent.sav")), PpUps(Read(other, "rouge.sav")));
        const string sentence = "3 PP Plus (attaque oubliée) vont dans le sac de « Argent — ";

        if (other == "sacha")
            Assert.Contains(sentence, (await trades.InternalPreviewAsync("sacha", silver, snorlax, red, received)).PpUps);
        var outcome = other == "sacha"
            ? await trades.ExecuteInternalAsync("sacha", silver, snorlax, red, received)
            : await trades.ExecuteAsync(new("sacha", silver, snorlax), new(other, red, received));

        Assert.True(outcome.Ok, outcome.FirstMessage);
        Assert.Equal(silverBefore + 3, PpUps(Read("sacha", "argent.sav")));
        Assert.Equal(redBefore, PpUps(Read(other, "rouge.sav")));
        Assert.Contains(sentence, outcome.FirstMessage);
        Assert.Equal(other == "sacha", outcome.SecondMessage.Contains("PP Plus", StringComparison.Ordinal)); // l'ami n'a rien récupéré
    }

    [Fact]
    public async Task Trade_WithoutRoom_IsGreyedAndRefused()
    {
        var source = Filled(Filled(Silver(), BagPlace.Bag), BagPlace.Pc);
        Put(source, SilverSnorlax());
        var silver = await Store("sacha", "argent.sav", source);
        var red = await Store("sacha", "rouge.sav", Red());
        var trades = Db.Trades();
        var snorlax = Assert.Single(await trades.CandidatesAsync("sacha", silver, "sacha", red), c => c.Problem?.Contains("PP Plus", StringComparison.Ordinal) == true);
        Assert.StartsWith("Ses 3 PP Plus (attaque oubliée) n'ont plus de place dans le sac ni dans le PC de « Argent — ", snorlax.Problem);
        var received = (await trades.CandidatesAsync("sacha", red, "sacha", silver)).First(c => c.Problem is null);
        var before = Db.StoredData(silver);

        // Le navigateur peut envoyer un Pokémon grisé : revérifié, dans les deux sens de l'échange.
        Assert.Equal(TradeOutcome.Failed(snorlax.Problem!), await trades.ExecuteInternalAsync("sacha", silver, snorlax, red, received));
        Assert.Equal(TradeOutcome.Failed(snorlax.Problem!), await trades.ExecuteInternalAsync("sacha", red, received, silver, snorlax));
        Assert.Equal(before, Db.StoredData(silver));
    }

    // ---------- GTS : au jeu d'arrivée ----------

    /// <summary>Groudon de Rubis Oméga, Lame Pangéenne (absente de Y) avec 2 PP Plus.</summary>
    private static PKM OmegaGroudon()
    {
        var pk = SwitchSaves.Legal(SwitchSaves.OmegaRuby(), Groudon);
        pk.SetMoves([89, PrecipiceBlades]);
        pk.Move2_PPUps = 2;
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Met ce Pokémon sur la GTS : offre de <paramref name="owner"/> contre un Pikachu, ou déjà dans sa boîte de réception.</summary>
    private int PutOnGts(string owner, PKM pk, GtsStatus status)
    {
        using var db = Db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), pk, owner, DateTime.UtcNow);
        db.BankPokemon.Add(entry);
        db.SaveChanges();
        var offered = Db.Gts(new GtsEvents()).DepositAsync(owner, entry.Id, [new GtsWanted(25)]).GetAwaiter().GetResult();
        Assert.True(offered.Ok, offered.Message);
        db.ChangeTracker.Clear();
        var row = db.GtsPokemon.Single(g => g.OwnerId == owner);
        row.Status = status;
        db.SaveChanges();
        return row.Id;
    }

    [Fact]
    public async Task GtsInbox_GivesThemToTheGameOfArrival()
    {
        var y = await Store("sacha", "y.sav", SwitchSaves.Y());
        var before = PpUps(Read("sacha", "y.sav"));
        var row = PutOnGts("sacha", OmegaGroudon(), GtsStatus.Received);

        var result = await Db.Gts(new GtsEvents()).RetrieveAsync("sacha", row, y);

        Assert.True(result.Ok, result.Message);
        Assert.Contains("2 PP Plus (attaque oubliée) vont dans le sac de « Y — ", result.Message);
        Assert.Equal(before + 2, PpUps(Read("sacha", "y.sav")));
    }

    [Fact]
    public async Task GtsAccept_FromASave_GivesThemToTheGameOfArrival()
    {
        var source = SwitchSaves.Y();
        Put(source, SwitchSaves.Legal(source, 25));
        await Store("sacha", "y.sav", source);
        var before = PpUps(Read("sacha", "y.sav"));
        var offer = PutOnGts("ondine", OmegaGroudon(), GtsStatus.Offered);
        var gts = Db.Gts(new GtsEvents());
        var given = (await gts.CandidatesAsync("sacha", offer)).First(c => c.Problem is null);

        Assert.Contains("2 PP Plus (attaque oubliée) vont dans le sac de « Y — ", (await gts.PreviewAsync("sacha", offer, given.BankId)).PpUps);
        var result = await gts.AcceptAsync("sacha", offer, given.BankId);

        Assert.True(result.Ok, result.Message);
        Assert.Contains("2 PP Plus (attaque oubliée) vont dans le sac de « Y — ", result.Message);
        Assert.Equal(before + 2, PpUps(Read("sacha", "y.sav")));
    }

    // ---------- Pages ----------

    [Fact]
    public async Task TransferPage_FromTheInternalStorage_SaysWhereThePpUpsGo_AndStoresThem()
    {
        await Store("sacha", "rouge.sav", Red());
        await using (var db = Db.NewContext())
        {
            db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), SilverSnorlax(), "sacha", DateTime.UtcNow));
            await db.SaveChangesAsync();
        }
        var before = PpUps(Read("sacha", "rouge.sav"));
        var cut = Render<Bank>();
        await cut.Find("#transfert-gauche").FocusInAsync(new());
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = "rouge" });
        await cut.Find(".save-combobox-list [role=option]").MouseDownAsync(new());
        cut.WaitForText("Sauvegarde ouverte");

        await cut.Find(".bank-zone .slot:not(.empty)").ClickAsync(new());
        await cut.Click("Retirer (1)");
        cut.WaitForText("3 PP Plus (attaque oubliée) vont dans le sac de « Rouge ».");
        await cut.Find(".pending-undo").ClickAsync(new());
        await cut.Find(".bank-zone .slot:not(.empty)").ClickAsync(new());
        await cut.Click("Retirer (1)");
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur.");

        Assert.Equal(before + 3, PpUps(Read("sacha", "rouge.sav"))); // une seule fois, malgré le retrait annulé
    }

    [Fact]
    public async Task InternalTradePage_AnnouncesThemBeforeTheTrade()
    {
        var source = Silver();
        Put(source, SilverSnorlax());
        var silver = await Store("sacha", "argent.sav", source);
        var red = await Store("sacha", "rouge.sav", Red());
        var cut = Render<InternalTrade>();
        await cut.Find("select.internal-trade-first").ChangeAsync(new() { Value = silver.ToString() });
        await cut.Find("select.internal-trade-second").ChangeAsync(new() { Value = red.ToString() });
        await cut.Click("Valider");
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        await cut.FindAll(".trade-candidate").First(b => b.TextContent.Contains("RONFLEX", StringComparison.OrdinalIgnoreCase)).ClickAsync(new());
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        await cut.FindAll(".trade-candidate:not([disabled])")[0].ClickAsync(new());
        await cut.Click("Valider");
        cut.WaitForText("4. Confirme l'échange");

        cut.WaitForAssertion(() => Assert.StartsWith("3 PP Plus (attaque oubliée) vont dans le sac de « Argent — ", cut.Find(".pp-ups-return").TextContent));
    }

    // ---------- Tous les jeux ----------

    public static TheoryData<string> Games => [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Sauvegardes"), "*.sav").Select(f => Path.GetFileName(f)!), "sun", "lets-go", "sword", "diamond", "scarlet"];

    [Theory]
    [MemberData(nameof(Games))]
    public void EveryGameWithPpUps_TakesThem_AndGivesThemBack_WithoutTouchingTheRestOfTheBag(string game)
    {
        var sav = game switch
        {
            "sun" => SwitchSaves.Sun(), "lets-go" => SwitchSaves.LetsGo(), "sword" => SwitchSaves.Sword(),
            "diamond" => SwitchSaves.BrilliantDiamond(), "scarlet" => SwitchSaves.Scarlet(), _ => SwitchSaves.Old(game),
        };
        static List<(InventoryType, int, int)> All(SaveFile sav) =>
            [.. sav.Inventory.Pouches.SelectMany(p => p.Items.Where(i => i.Count > 0 && i.Index != 0).Select(i => (p.Type, i.Index, i.Count))).Order()];
        var before = All(sav);
        var ups = PpUps(sav);

        Assert.Equal(BagPlace.Bag, SaveBag.GivePpUps(sav, 3));
        Assert.Equal(ups + 3, PpUps(sav));
        SaveBag.TakePpUps(sav, 3, BagPlace.Bag);

        Assert.Equal(before, All(sav));
    }

    [Fact]
    public void ArceusAndZa_HaveNoPpUps()
    {
        // PKHeX ne range les PP Plus (51) dans aucune poche de ces deux jeux.
        var types = Enum.GetValues<InventoryType>();
        foreach (IItemStorage items in new IItemStorage[] { ItemStorage8LA.Instance, ItemStorage9ZA.Instance })
            Assert.DoesNotContain(types, t => Contains(items, t));
        Assert.Contains(types, t => Contains(ItemStorage9SV.Instance, t));
        Assert.False(SaveBag.HasPpUps(SwitchSaves.Arceus()));
        Assert.False(SaveBag.HasPpUps(new SAV9ZA()));
        Assert.True(SaveBag.HasPpUps(SwitchSaves.Scarlet()));

        static bool Contains(IItemStorage items, InventoryType type)
        {
            try { return items.GetItems(type).Contains((ushort)PpUp); }
            catch (ArgumentOutOfRangeException) { return false; } // poche absente du jeu
        }
    }

    [Theory]
    [InlineData(1, BagPlace.Bag, "1 PP Plus (attaque oubliée) va dans le sac de « Argent ».")]
    [InlineData(2, BagPlace.Pc, "2 PP Plus (attaque oubliée) vont dans le PC de « Argent ».")]
    [InlineData(1, null, "1 PP Plus (attaque oubliée) est perdu : « Argent » n'a pas cet objet.")]
    [InlineData(6, null, "6 PP Plus (attaque oubliée) sont perdus : « Argent » n'a pas cet objet.")]
    public void Describe_ReadsWell(int count, BagPlace? place, string expected) => Assert.Equal(expected, new PpUpsReturn(count, place).Describe("Argent"));
}

using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Bloquer un joueur (<see cref="BlockService"/>) : introuvables l'un pour l'autre, dans les deux sens ; amitié, demandes,
/// GTS, échanges et parties coupés, sans jamais le dire au joueur bloqué ; déblocage ; pages « Amis » et profil.
/// </summary>
public sealed class PlayerBlockTests : PageTestContext
{
    private BlockService Blocks => Services.GetRequiredService<BlockService>();
    private FriendService Friends => Services.GetRequiredService<FriendService>();
    private PlayerService Players => Services.GetRequiredService<PlayerService>();
    private GtsService Gts => Services.GetRequiredService<GtsService>();
    private TradeHub Trades => Services.GetRequiredService<TradeHub>();
    private ChessHub Chess => Services.GetRequiredService<ChessHub>();
    private Microsoft.AspNetCore.Components.NavigationManager Navigation => Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
    private HideSeekHub HideSeek => Services.GetRequiredService<HideSeekHub>();

    private static readonly TradeFamily Gen5 = new(EntityContext.Gen5, GameBoyRegion.International);
    private static readonly HideSeekSettings PublicRoom = new(Public: true);

    private static TradeParty Trader(string id) => new(id, id, 1, "Noire");
    private static ChessParty Player(string id) => new(id, id);
    private static HideSeekParty Seeker(string id) => new(id, id);

    private async Task Block(string blocker, string blocked)
    {
        var result = await Blocks.BlockAsync(blocker, blocked);
        Assert.True(result.Ok, result.Message);
    }

    // ---------- Service ----------

    [Fact]
    public async Task Block_HidesBothPlayersFromEachOther_ButNotFromTheOthers()
    {
        Assert.Equal(new AccountResult(true, "Tu as bloqué ondine : vous ne pouvez plus vous voir ni vous contacter."),
            await Blocks.BlockAsync("sacha", "ondine"));

        foreach (var (viewer, other) in new[] { ("sacha", "ondine"), ("ondine", "sacha") })
        {
            Assert.Empty(await Players.SearchAsync(viewer, other));
            Assert.Null(await Players.FindAsync(viewer, other));
            Assert.Null(await Players.FindAsync(viewer, other, PublicPages.Collection));
            Assert.Equal([other], await Players.SearchAsync("pierre", other)); // un troisième joueur les voit toujours
            Assert.NotNull(await Players.FindAsync("pierre", other));
        }

        // Seul celui qui a bloqué a l'autre dans sa liste.
        Assert.Equal("ondine", Assert.Single(await Blocks.ListAsync("sacha")).Pseudo);
        Assert.Empty(await Blocks.ListAsync("ondine"));
    }

    [Fact]
    public async Task Block_EndsTheFriendshipAndTheRequests_AndRefusesNewOnes_LikeAMissingPlayer()
    {
        await MakeFriends("sacha", "ondine");
        Assert.True((await Friends.RequestAsync("pierre", "sacha")).Ok);
        Assert.True((await Friends.RequestAsync("sacha", "pierre")).Ok); // croisées : amis
        await Block("sacha", "ondine");

        Assert.Equal(["pierre"], (await Friends.ListAsync("sacha")).Friends.Select(f => f.UserId)); // les autres amis restent
        Assert.Empty((await Friends.ListAsync("ondine")).Friends);
        foreach (var (from, to) in new[] { ("sacha", "ondine"), ("ondine", "sacha") })
        {
            Assert.Equal(new AccountResult(false, PlayerService.HiddenMessage), await Friends.RequestAsync(from, to));
            Assert.Equal(new AccountResult(false, "Aucun joueur n'a ce code ami."), await Friends.RequestByCodeAsync(from, await Friends.CodeAsync(to)));
        }
        Assert.Empty(Rows<FriendRequest>());
    }

    [Fact]
    public async Task Block_DropsAPendingRequest_AndItCanNoLongerBeAccepted()
    {
        Assert.True((await Friends.RequestAsync("ondine", "sacha")).Ok);
        var request = Assert.Single((await Friends.ListAsync("sacha")).Received).RequestId;

        await Block("sacha", "ondine");

        Assert.Equal(0, await Friends.PendingCountAsync("sacha"));
        Assert.Empty((await Friends.ListAsync("ondine")).Sent);
        Assert.Equal(new AccountResult(false, "Cette demande n'existe plus."), await Friends.AcceptAsync("sacha", request));
        Assert.Empty(Rows<Friendship>());
    }

    [Fact]
    public async Task Unblock_MakesThemVisibleAgain_ButNotFriends()
    {
        await MakeFriends("sacha", "ondine");
        await Block("sacha", "ondine");
        Assert.Equal(new AccountResult(false, "Ce joueur n'est pas (ou plus) bloqué."), await Blocks.UnblockAsync("ondine", "sacha")); // pas au bloqué de lever
        Assert.Null(await Players.FindAsync("ondine", "sacha"));

        Assert.Equal(new AccountResult(true, "Tu as débloqué ondine. Pour être amis, il faut une nouvelle demande."), await Blocks.UnblockAsync("sacha", "ondine"));

        Assert.Equal(PlayerRelation.None, (await Players.FindAsync("ondine", "sacha"))!.Relation);
        Assert.Empty(await Blocks.ListAsync("sacha"));
        Assert.False(Services.GetRequiredService<PlayerBlocks>().Between("sacha", "ondine"));
        Assert.True((await Friends.RequestAsync("sacha", "ondine")).Ok);
    }

    [Fact]
    public async Task BothBlocked_UnblockingOnOneSide_KeepsTheOther()
    {
        await Block("sacha", "ondine");
        await Block("ondine", "sacha");
        await Block("sacha", "ondine"); // deux fois (deux onglets) : une seule ligne

        Assert.Equal(2, Rows<PlayerBlock>().Count);
        Assert.True((await Blocks.UnblockAsync("sacha", "ondine")).Ok);

        Assert.Null(await Players.FindAsync("sacha", "ondine"));
        Assert.True(Services.GetRequiredService<PlayerBlocks>().Between("sacha", "ondine"));
    }

    [Fact]
    public async Task Block_RefusesOneselfAndAMissingPlayer()
    {
        Assert.Equal(new AccountResult(false, "Tu ne peux pas te bloquer toi-même."), await Blocks.BlockAsync("sacha", "sacha"));
        Assert.Equal(new AccountResult(false, "Ce joueur n'existe plus."), await Blocks.BlockAsync("sacha", "personne"));
        Assert.Empty(Rows<PlayerBlock>());
    }

    [Fact]
    public async Task Blocks_AreReadAgainAtStartup_AndLeaveWithTheAccount()
    {
        await Block("sacha", "ondine");
        var restarted = new PlayerBlocks();
        using var db = Db.NewContext();
        await restarted.LoadAsync(db);
        Assert.True(restarted.Between("ondine", "sacha"));
        Assert.False(restarted.Between("ondine", "pierre"));

        await db.Users.Where(u => u.Id == "ondine").ExecuteDeleteAsync();
        Assert.Empty(Rows<PlayerBlock>());
    }

    // ---------- GTS ----------

    [Theory]
    [InlineData("sacha", "ondine")]
    [InlineData("ondine", "sacha")]
    public async Task Gts_HidesAndRefusesTheOffers_WhoeverBlocked(string blocker, string blocked)
    {
        Assert.True((await Gts.DepositAsync("ondine", AddToBank("ondine", 120)[0], [new GtsWanted(25)])).Ok);
        var offer = Assert.Single(await Gts.SearchAsync("sacha", new GtsWanted(null), false)).Id;
        var pikachu = AddToBank("sacha", 25)[0];
        Assert.Null((await Gts.PreviewAsync("sacha", offer, pikachu)).Problem);

        await Block(blocker, blocked);

        Assert.Empty(await Gts.SearchAsync("sacha", new GtsWanted(null), false));
        Assert.Null(await Gts.OfferAsync("sacha", offer));
        Assert.Empty(await Gts.CandidatesAsync("sacha", offer));
        Assert.False((await Gts.AcceptAsync("sacha", offer, pikachu)).Ok); // page ouverte avant le blocage
        Assert.Single(await Gts.SearchAsync("pierre", new GtsWanted(null), false)); // en ligne pour les autres
        Assert.Equal(GtsStatus.Offered, Assert.Single(Rows<GtsPokemon>()).Status);
    }

    // ---------- Échanges et parties en direct ----------

    [Theory]
    [InlineData("sacha", "ondine")]
    [InlineData("ondine", "sacha")]
    public async Task PublicTradesAndGames_AreHiddenAndRefused_WhoeverBlocked(string blocker, string blocked)
    {
        var trade = Trades.OpenPublic(Trader("ondine"), Gen5, null).Session!;
        var chess = Chess.CreateWithCode(Player("ondine"), 60, isPublic: true).Session!;
        var room = HideSeek.Create(Seeker("ondine"), PublicRoom).Session!;
        Assert.Single(Trades.PublicTrades("sacha"));
        Assert.Single(Chess.PublicGames("sacha"));
        Assert.Single(HideSeek.PublicGames("sacha"));
        var refreshed = 0;
        Trades.PublicTradesChanged += () => refreshed++;
        Chess.PublicGamesChanged += () => refreshed++;
        HideSeek.PublicGamesChanged += () => refreshed++;

        await Block(blocker, blocked);

        Assert.Equal(3, refreshed); // les listes ouvertes se relisent
        Assert.Empty(Trades.PublicTrades("sacha"));
        Assert.Empty(Chess.PublicGames("sacha"));
        Assert.Empty(HideSeek.PublicGames("sacha"));
        // Les refus ne disent rien du blocage : ceux d'une partie qui n'existe pas.
        Assert.Equal("Cet échange public n'est plus ouvert.", Trades.RequestJoin(trade, Trader("sacha"), Gen5).Message);
        Assert.StartsWith("Cette partie n'attend plus d'adversaire", Chess.JoinPublic(chess.Id, Player("sacha")).Error);
        Assert.Equal(Chess.JoinWithCode("ZZZZ2222", Player("sacha")).Error, Chess.JoinWithCode(chess.Code, Player("sacha")).Error);
        Assert.Equal(HideSeek.JoinWithCode("ZZZZ2222", Seeker("sacha")).Error, HideSeek.JoinWithCode(room.Code, Seeker("sacha")).Error);
        Assert.Equal(HideSeek.JoinPublic(Guid.NewGuid(), Seeker("sacha")).Error, HideSeek.JoinPublic(room.Id, Seeker("sacha")).Error);

        // Pour un troisième joueur, rien ne change.
        Assert.Single(Trades.PublicTrades("pierre"));
        Assert.Null(Chess.JoinPublic(chess.Id, Player("pierre")).Error);
        Assert.Null(HideSeek.JoinWithCode(room.Code, Seeker("pierre")).Error);
    }

    [Fact]
    public async Task Invitations_FromAStalePage_AreRefused()
    {
        await Block("ondine", "sacha");

        // Les mots d'un joueur occupé (Pierre, qui l'est vraiment) : rien ne dit à Sacha qu'il est bloqué.
        Assert.Null(Trades.Accept(Trades.Request(Trader("arbitre"), Trader("pierre")).Session!, "pierre"));
        Assert.Null(Chess.Accept(Chess.Request(Player("arbitre"), Player("pierre"), 60).Session!, "pierre"));
        HideSeek.Create(Seeker("pierre"), new HideSeekSettings());
        var room = HideSeek.Create(Seeker("sacha"), new HideSeekSettings()).Session!;

        Assert.Equal(Trades.Request(Trader("sacha"), Trader("pierre")).Message.Replace("pierre", "ondine"),
            Trades.Request(Trader("sacha"), Trader("ondine")).Message);
        Assert.Equal(Chess.Request(Player("sacha"), Player("pierre"), 60).Message.Replace("pierre", "ondine"),
            Chess.Request(Player("sacha"), Player("ondine"), 60).Message);
        Assert.Equal((false, HideSeek.Invite(room, "sacha", Seeker("pierre")).Message.Replace("pierre", "ondine")),
            HideSeek.Invite(room, "sacha", Seeker("ondine")));
        Assert.Empty(Trades.Incoming("ondine"));
        Assert.Empty(Chess.Incoming("ondine"));
        Assert.Empty(HideSeek.Incoming("ondine"));
    }

    [Fact]
    public async Task PendingRequests_Fall_WithTheUsualMessages()
    {
        // Ondine a demandé un échange, une partie d'échecs et invité au cache-cache ; Sacha la bloque.
        var trade = Trades.Request(Trader("ondine"), Trader("sacha")).Session!;
        var chess = Chess.Request(Player("ondine"), Player("sacha"), 60).Session!;
        var room = HideSeek.Create(Seeker("ondine"), new HideSeekSettings()).Session!;
        Assert.True(HideSeek.Invite(room, "ondine", Seeker("sacha")).Ok);

        await Block("sacha", "ondine");

        Assert.Equal((TradeStage.Cancelled, "sacha a refusé la demande d'échange."), (trade.Stage, trade.Notice));
        Assert.Equal((ChessStage.Cancelled, "sacha a refusé la partie."), (chess.Stage, chess.Notice));
        Assert.Empty(HideSeek.Incoming("sacha"));
        Assert.Equal(HideSeekStage.Lobby, room.Stage); // la salle d'Ondine reste ouverte aux autres
    }

    [Fact]
    public async Task PublicTrade_JoinRequestsBetweenThem_Fall_OnBothSides()
    {
        // Ondine demande à rejoindre l'échange public de Sacha, Pierre aussi.
        var mine = Trades.OpenPublic(Trader("sacha"), Gen5, null).Session!;
        var join = Trades.RequestJoin(mine, Trader("ondine"), Gen5).Request!;
        Trades.RequestJoin(mine, Trader("pierre"), Gen5);
        await Block("sacha", "ondine");
        Assert.Equal((TradeJoinStatus.Refused, "sacha a refusé ta demande."), (join.Status, join.Notice));
        Assert.Equal("pierre", Assert.Single(Trades.JoinRequests(mine)).Party.UserId);
        Assert.Equal(TradeStage.Open, mine.Stage);

        // Et l'inverse : Pierre bloque l'hôte dont il voulait rejoindre l'échange.
        await Block("pierre", "sacha");
        Assert.Null(Trades.PendingJoin("pierre"));
        Assert.Empty(Trades.JoinRequests(mine));
    }

    [Fact]
    public async Task AGameInProgress_IsLostByTheBlocker_AndCannotBeRestarted()
    {
        var game = Chess.Request(Player("ondine"), Player("sacha"), 60).Session!;
        Assert.Null(Chess.Accept(game, "sacha"));
        Assert.Null(Chess.ChooseTeam(game, "ondine", "feu"));
        Assert.Null(Chess.ChooseTeam(game, "sacha", "psy"));

        await Block("sacha", "ondine");

        var snapshot = game.Snapshot("ondine");
        Assert.Equal((ChessStage.Done, ChessEnd.Left, game.ColorOf("ondine")), (snapshot.Stage, snapshot.End, snapshot.Winner));
        Assert.Equal("sacha a quitté la partie.", game.Notice);
        Assert.Equal((null, "Cette partie ne peut pas être recommencée : crée une nouvelle partie."), Chess.Rematch(game, "ondine"));
    }

    [Fact]
    public async Task AnotherPlayersRoom_KeepsThemTogether_AndGamesWithOthersGoOn()
    {
        // Chez un troisième joueur, les deux restent (choix de l'utilisateur : seul l'hôte compte).
        var room = HideSeek.Create(Seeker("pierre"), PublicRoom).Session!;
        Assert.Null(HideSeek.JoinPublic(room.Id, Seeker("sacha")).Error);
        var chess = Chess.Request(Player("sacha"), Player("pierre"), 60).Session!;

        await Block("sacha", "ondine");

        Assert.Null(HideSeek.JoinPublic(room.Id, Seeker("ondine")).Error);
        Assert.Equal(["pierre", "sacha", "ondine"], room.PlayersNow().Select(p => p.UserId));
        Assert.Equal(ChessStage.Requested, chess.Stage);
    }

    [Fact]
    public async Task HideSeekRoom_IsLeft_WhenOneOfThemIsTheHost()
    {
        var room = HideSeek.Create(Seeker("ondine"), PublicRoom).Session!;
        Assert.Null(HideSeek.JoinPublic(room.Id, Seeker("sacha")).Error);
        await Block("sacha", "ondine");
        Assert.Equal(["ondine"], room.PlayersNow().Select(p => p.UserId));
        Assert.Equal(HideSeekStage.Lobby, room.Stage);

        // L'hôte bloque un joueur invité dans sa salle : il la ferme.
        var mine = HideSeek.Create(Seeker("sacha"), new HideSeekSettings()).Session!;
        Assert.True(HideSeek.Invite(mine, "sacha", Seeker("pierre")).Ok);
        await Block("sacha", "pierre");
        Assert.Equal(HideSeekStage.Cancelled, mine.Stage);
        Assert.Empty(HideSeek.Incoming("pierre"));
    }

    // ---------- Pages ----------

    [Fact]
    public async Task Profile_BlocksAfterConfirmation_ThenGoesToTheBlockedList()
    {
        var cut = Render<PlayerProfilePage>(p => p.Add(x => x.Pseudo, "ondine"));
        cut.WaitForText("Demander en ami");
        await cut.Click("Bloquer");
        Assert.Contains("Bloquer ondine ? Vous ne pourrez plus vous voir ni vous contacter. Ce joueur ne sera pas prévenu.", cut.Text());
        Assert.Empty(Rows<PlayerBlock>());
        await cut.Click("Annuler");
        Assert.DoesNotContain("Ce joueur ne sera pas prévenu", cut.Text());

        await cut.Click("Bloquer");
        await cut.Click("Oui, bloquer");

        Assert.EndsWith("amis?onglet=bloques", Navigation.Uri);
        var hers = RenderAs<PlayerProfilePage>("ondine", p => p.Add(x => x.Pseudo, "sacha"));
        hers.WaitForText(PlayerService.HiddenMessage);
        Assert.False(Render<PlayerProfilePage>(p => p.Add(x => x.Pseudo, "sacha")).HasButton("Bloquer")); // pas soi-même
    }

    [Fact]
    public async Task Friends_BlockAFriendOrARequest_ThenUnblock()
    {
        await MakeFriends("sacha", "ondine");
        Assert.True((await Friends.RequestAsync("pierre", "sacha")).Ok);
        var cut = Render<Friends>();
        cut.WaitForText("ami depuis le");
        Assert.Empty(cut.FindAll("[role=tab]")[2].QuerySelectorAll(".badge"));
        await cut.Click("Bloquer");
        await cut.Click("Oui, bloquer");
        cut.WaitForText("Tu as bloqué ondine : vous ne pouvez plus vous voir ni vous contacter.");
        Assert.Contains("Tu n'as pas encore d'ami.", cut.Text());

        await cut.Click("Demandes");
        await cut.Click("Bloquer");
        await cut.Click("Oui, bloquer");
        cut.WaitForText("Aucune demande reçue.");

        await cut.FindAll("[role=tab]")[2].ClickAsync(new());
        Assert.EndsWith("?onglet=bloques", Navigation.Uri);
        Assert.Equal("Bloqués 2", PageTestExtensions.Normalize(cut.Find("[role=tab][aria-selected=true]").TextContent));
        Assert.Equal(["pierre", "ondine"], cut.FindAll(".blocked-players .fw-semibold").Select(p => p.TextContent)); // le dernier d'abord
        await cut.ClickOn(".blocked-players button", 1);
        cut.WaitForText("Tu as débloqué ondine.");
        Assert.Equal(["pierre"], cut.FindAll(".blocked-players .fw-semibold").Select(p => p.TextContent));
        await cut.ClickOn(".blocked-players button");
        cut.WaitForText("Tu n'as bloqué aucun joueur.");
    }

    [Fact]
    public async Task Search_DoesNotFindABlockedPlayer()
    {
        await Block("ondine", "sacha");
        var cut = Render<PlayerSearch>();
        await cut.InputOn(".player-search", "ondine");
        cut.WaitForText("Aucun joueur trouvé.");
        await cut.InputOn(".player-search", "pierre");
        cut.WaitForAssertion(() => Assert.Equal("pierre", cut.Find(".player-results a").TextContent));
    }
}

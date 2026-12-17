using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Échanges en direct : demande, acceptation, choix, validation (refus et double accord), annulation, expiration.</summary>
public sealed class TradeHubTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualTime _time = new();
    private readonly TradeHub _hub;
    private static readonly TradeParty Sacha = new("sacha", "Sacha", 1, "Noire 2 — Sacha");
    private static readonly TradeParty Ondine = new("ondine", "Ondine", 2, "Blanche 2 — Ondine");
    private static readonly TradeParty Pierre = new("pierre", "Pierre", 3, "Noire — Pierre");

    public TradeHubTests() => _hub = new TradeHub(_time);

    public void Dispose() => _hub.Dispose();

    private static TradeCandidate Pokemon(ushort species) =>
        new(new TradeSlot(0, species), $"empreinte-{species}", species, $"n°{species}", $"n°{species}", 10, false, false, "", "Boîte 1",
            new PokemonFilterTraits(species, false, $"n°{species}", $"n°{species}", 10, 0, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, FormKind.Standard, false));

    /// <summary>Validation de <paramref name="userId"/>, devant ce que sa page affiche à ce moment-là.</summary>
    private bool Confirm(TradeSession session, string userId) =>
        _hub.Confirm(session, userId, true, session.Wants(userId), session.WantedFromMe(userId));

    private TradeSession Started()
    {
        var (session, _) = _hub.Request(Sacha, Ondine);
        Assert.NotNull(session);
        Assert.Null(_hub.Accept(session, "ondine"));
        return session;
    }

    [Fact]
    public void Request_IsSeenByTheOther_UntilAccepted()
    {
        var changed = new List<string>();
        _hub.RequestsChanged += changed.Add;
        var (session, message) = _hub.Request(Sacha, Ondine);
        Assert.Contains("Ondine", message);
        Assert.Same(session, Assert.Single(_hub.Incoming("ondine")));
        Assert.Same(session, _hub.Active("sacha"));
        Assert.Null(_hub.Active("ondine")); // une demande reçue n'est pas encore un échange
        Assert.Equal(["ondine"], changed);

        Assert.Null(_hub.Request(Sacha, Pierre).Session); // un échange à la fois
        Assert.NotNull(_hub.Accept(session!, "sacha")); // pas la sienne à accepter
        Assert.Null(_hub.Accept(session!, "ondine"));
        Assert.Equal(TradeStage.Choosing, session!.Stage);
        Assert.Same(session, _hub.Active("ondine"));
        Assert.Empty(_hub.Incoming("ondine"));
        Assert.Null(_hub.Request(Pierre, Ondine).Session); // Ondine échange déjà
    }

    [Fact]
    public void BothChoose_ThenARefusal_GoesBackToChoosing()
    {
        var session = Started();
        _hub.Choose(session, "sacha", Pokemon(120));
        Assert.Equal(TradeStage.Choosing, session.Stage);
        _hub.Choose(session, "ondine", Pokemon(64));
        Assert.Equal(TradeStage.Confirming, session.Stage);
        Assert.Equal(64, session.WantedFromMe("sacha")!.Species);

        Assert.False(Confirm(session, "sacha"));
        Assert.True(session.Confirmed("sacha"));
        Assert.False(_hub.Confirm(session, "ondine", false, null, null)); // refus
        Assert.Equal(TradeStage.Choosing, session.Stage);
        Assert.Null(session.FirstWants);
        Assert.False(session.Confirmed("sacha"));
        Assert.Contains("Ondine a refusé", session.Notice);
    }

    [Fact]
    public void Confirm_OfAnOfferThatChanged_IsIgnored()
    {
        var session = Started();
        _hub.Choose(session, "sacha", Pokemon(120));
        _hub.Choose(session, "ondine", Pokemon(64));
        var (seenWants, seenGives) = (session.Wants("sacha"), session.WantedFromMe("sacha")); // la page de Sacha

        // Ondine choisit un autre Pokémon de Sacha pendant que son clic sur « Valider l'échange » arrive.
        _hub.Choose(session, "ondine", Pokemon(150));
        Assert.False(_hub.Confirm(session, "sacha", true, seenWants, seenGives));
        Assert.False(session.Confirmed("sacha")); // Sacha n'a pas validé ce qu'il n'a pas vu
        Assert.False(Confirm(session, "ondine"));
        Assert.Equal(TradeStage.Confirming, session.Stage);

        Assert.True(Confirm(session, "sacha")); // devant la nouvelle offre
        Assert.Equal(TradeStage.Trading, session.Stage);
    }

    [Fact]
    public void BothConfirm_TheSecondExecutes_ThenItIsDone()
    {
        var session = Started();
        _hub.Choose(session, "sacha", Pokemon(120));
        _hub.Choose(session, "ondine", Pokemon(64));
        Assert.False(Confirm(session, "ondine"));
        Assert.True(Confirm(session, "sacha")); // le second à valider fait l'échange
        Assert.Equal(TradeStage.Trading, session.Stage);
        _hub.Cancel(session, "ondine"); // trop tard : l'écriture est en cours
        Assert.Equal(TradeStage.Trading, session.Stage);

        _hub.Complete(session, new TradeOutcome(true, "reçu Kadabra", "reçu Stari"));
        Assert.Equal(TradeStage.Done, session.Stage);
        Assert.Null(_hub.Active("sacha"));
        Assert.NotNull(_hub.Request(Sacha, Ondine).Session); // un nouvel échange est possible
    }

    [Fact]
    public void FailedTrade_RetryGoesBackToChoosing_OtherwiseCancels()
    {
        var session = Started();
        _hub.Choose(session, "sacha", Pokemon(120));
        _hub.Choose(session, "ondine", Pokemon(64));
        Confirm(session, "sacha");
        Confirm(session, "ondine");
        _hub.Complete(session, TradeOutcome.Failed("a changé"));
        Assert.Equal(TradeStage.Choosing, session.Stage);
        Assert.Equal("a changé", session.Notice);
    }

    [Fact]
    public void Cancel_EndsItForBoth_AndRequestsExpire()
    {
        var session = Started();
        var notified = 0;
        session.Changed += () => notified++;
        _hub.Cancel(session, "ondine");
        Assert.Equal(TradeStage.Cancelled, session.Stage);
        Assert.Equal("Ondine a annulé l'échange.", session.Notice);
        Assert.Equal(1, notified);
        Assert.Null(_hub.Active("sacha"));

        var (request, _) = _hub.Request(Sacha, Ondine);
        _time.Now += TradeHub.RequestLifetime - TimeSpan.FromSeconds(1);
        _hub.ExpireRequests();
        Assert.Equal(TradeStage.Requested, request!.Stage);
        _time.Now += TimeSpan.FromSeconds(2);
        _hub.ExpireRequests();
        Assert.Equal(TradeStage.Cancelled, request.Stage);
        Assert.Contains("expiré", request.Notice);
        Assert.Empty(_hub.Incoming("ondine"));

        var (declined, _) = _hub.Request(Sacha, Ondine);
        _hub.Cancel(declined!, "ondine"); // refuser une demande reçue
        Assert.Equal("Ondine a refusé la demande d'échange.", declined!.Notice);
    }

    private TradeSession Finished()
    {
        var session = Started();
        _hub.Choose(session, "sacha", Pokemon(120));
        _hub.Choose(session, "ondine", Pokemon(64));
        Confirm(session, "sacha");
        Confirm(session, "ondine");
        _hub.Complete(session, new TradeOutcome(true, "reçu Kadabra", "reçu Stari"));
        return session;
    }

    [Fact]
    public void Rematch_IsAnOfferToTheSameFriend_SeenOnTheirEndScreen()
    {
        var previous = Finished();
        var changed = new List<string>();
        _hub.RequestsChanged += changed.Add;

        // Ondine propose : c'est elle qui demande (First), avec les mêmes sauvegardes
        var (rematch, message) = _hub.Rematch(previous, Ondine, Sacha);
        Assert.NotNull(rematch);
        Assert.Equal("Demande envoyée à Sacha : en attente de sa réponse.", message);
        Assert.Equal(previous.Id, rematch.RematchOf);
        Assert.Equal(Ondine, rematch.First);
        Assert.Equal(TradeStage.Requested, rematch.Stage);
        Assert.Equal(["sacha"], changed);
        Assert.Same(rematch, _hub.RematchOffer(previous, "sacha")); // sur l'écran de fin de Sacha
        Assert.Null(_hub.RematchOffer(previous, "ondine")); // pas chez celle qui propose
        Assert.Same(rematch, Assert.Single(_hub.Incoming("sacha"))); // et dans ses demandes reçues, s'il est parti

        Assert.Null(_hub.Accept(rematch, "sacha"));
        Assert.Equal(TradeStage.Choosing, rematch.Stage);
        Assert.Null(_hub.RematchOffer(previous, "sacha"));
    }

    [Fact]
    public void Rematch_BothAtOnce_TheSecondAcceptsTheFirst()
    {
        var previous = Finished();
        var (first, _) = _hub.Rematch(previous, Sacha, Ondine);
        var (second, message) = _hub.Rematch(previous, Ondine, Sacha);
        Assert.Same(first, second);
        Assert.Equal("", message);
        Assert.Equal(TradeStage.Choosing, first!.Stage);
        Assert.Same(first, _hub.Active("ondine"));
    }

    [Fact]
    public void Rematch_OnlyAfterAnAcceptedTradeThatIsOver()
    {
        var running = Started();
        Assert.Null(_hub.Rematch(running, Sacha, Ondine).Session); // pas fini
        _hub.Cancel(running, "ondine"); // annulé en cours de route : on peut recommencer
        Assert.True(running.Accepted);
        Assert.NotNull(_hub.Rematch(running, Sacha, Ondine).Session);
        _hub.Cancel(_hub.Active("sacha")!, "sacha");

        var (refused, _) = _hub.Request(Sacha, Ondine);
        _hub.Cancel(refused!, "ondine");
        Assert.False(refused!.Accepted);
        var (none, message) = _hub.Rematch(refused, Sacha, Ondine); // demande refusée : on ne relance pas
        Assert.Null(none);
        Assert.Contains("ne peut pas être recommencé", message);

        var previous = Finished();
        Assert.Null(_hub.Rematch(previous, Pierre, Ondine).Session); // Pierre n'y était pas
        Assert.Null(_hub.Rematch(previous, Sacha, Pierre).Session); // pas avec un autre
    }

    [Fact]
    public void Rematch_RefusedOrBusy_SaysWhy()
    {
        var previous = Finished();
        var (rematch, _) = _hub.Rematch(previous, Sacha, Ondine);
        _hub.Cancel(rematch!, "ondine");
        Assert.Equal("Ondine a refusé la demande d'échange.", rematch!.Notice);
        Assert.Null(_hub.RematchOffer(previous, "ondine"));

        var (other, _) = _hub.Request(Pierre, Ondine);
        _hub.Accept(other!, "ondine");
        var (none, message) = _hub.Rematch(previous, Sacha, Ondine);
        Assert.Null(none);
        Assert.Equal("Ondine est déjà en train d'échanger : réessaie plus tard.", message);
    }

    // ---------- Échanges publics ----------

    private static readonly TradeFamily Gen5 = new(PKHeX.Core.EntityContext.Gen5, GameBoyRegion.International);
    private static readonly TradeFamily Gen4 = new(PKHeX.Core.EntityContext.Gen4, GameBoyRegion.International);

    private TradeSession OpenedBySacha(string? note = null)
    {
        var (session, message) = _hub.OpenPublic(Sacha, Gen5, note);
        Assert.Equal("Ton échange public est ouvert : attends qu'un joueur demande à échanger avec toi.", message);
        return session!;
    }

    [Fact]
    public void PublicTrade_IsListed_ThenTheHostChoosesAmongTheRequests()
    {
        var listChanged = 0;
        _hub.PublicTradesChanged += () => listChanged++;
        var session = OpenedBySacha("  Je cherche\n un Ectoplasma  ");
        Assert.Equal(1, listChanged);
        Assert.Equal((TradeStage.Open, true, "Je cherche un Ectoplasma"), (session.Stage, session.IsPublic, session.PublicMessage));
        Assert.Same(session, Assert.Single(_hub.PublicTrades("ondine")));
        Assert.Empty(_hub.PublicTrades("sacha")); // pas le sien
        Assert.Same(session, _hub.Active("sacha"));
        Assert.Null(_hub.Request(Sacha, Ondine).Session); // un échange à la fois
        Assert.Equal("Tu as déjà un échange en cours.", _hub.OpenPublic(Sacha, Gen5, null).Message);

        var changes = 0;
        session.Changed += () => changes++;
        var (ondine, sent) = _hub.RequestJoin(session, Ondine, Gen5);
        Assert.Equal("Demande envoyée à Sacha : en attente de sa réponse.", sent);
        var (pierre, _) = _hub.RequestJoin(session, Pierre, Gen5);
        Assert.Equal(2, changes); // la page de l'hôte voit chaque demande
        Assert.Equal([ondine, pierre], _hub.JoinRequests(session));
        Assert.Same(ondine, _hub.PendingJoin("ondine"));
        Assert.Null(_hub.Request(Ondine, Sacha).Session); // en attente : pas d'autre échange
        Assert.Equal("Tu as déjà un échange en cours.", _hub.RequestJoin(session, Ondine, Gen5).Message);

        Assert.Equal("Cette demande n'est plus valable.", _hub.AcceptJoin(pierre!, "ondine")); // seul l'hôte accepte
        Assert.Null(_hub.AcceptJoin(pierre!, "sacha"));
        Assert.Equal((TradeStage.Choosing, true, Pierre), (session.Stage, session.Accepted, session.Second));
        Assert.Equal((TradeJoinStatus.Accepted, TradeJoinStatus.Refused), (pierre!.Status, ondine!.Status));
        Assert.Equal("Sacha a choisi un autre joueur.", ondine.Notice);
        Assert.Same(session, _hub.Active("pierre"));
        Assert.Null(_hub.Active("ondine"));
        Assert.Null(_hub.PendingJoin("ondine"));
        Assert.Empty(_hub.JoinRequests(session));
        Assert.Empty(_hub.PublicTrades("ondine")); // il a trouvé son joueur
        Assert.Equal(2, listChanged);
        Assert.Equal("Cette demande n'est plus valable.", _hub.AcceptJoin(ondine, "sacha"));
        Assert.NotNull(_hub.Request(Ondine, Pierre with { UserId = "brock" }).Session); // Ondine est de nouveau libre
    }

    [Fact]
    public void PublicTrade_RefusesAnIncompatibleSave_ItsHost_AndATooLongMessage()
    {
        Assert.Equal(("Ton message dépasse 80 caractères : raccourcis-le.", null),
            (_hub.OpenPublic(Sacha, Gen5, new string('a', 81)).Message, _hub.OpenPublic(Sacha, Gen5, new string('a', 81)).Session));
        Assert.Null(_hub.Active("sacha"));
        var session = OpenedBySacha(new string('a', 80));
        Assert.Equal(new string('a', 80), session.PublicMessage);

        Assert.Equal((null, "Ta sauvegarde « Blanche 2 — Ondine » ne peut pas échanger avec celle de Sacha."),
            _hub.RequestJoin(session, Ondine, Gen4));
        Assert.Equal((null, "C'est ton propre échange public."), _hub.RequestJoin(session, Sacha, Gen5));
        Assert.Empty(_hub.JoinRequests(session));
        Assert.Null(_hub.PendingJoin("ondine"));
    }

    [Fact]
    public void PublicTrade_RefusedOrWithdrawnRequest_KeepsItOpen_AndItNeverExpires()
    {
        var session = OpenedBySacha();
        Assert.Null(session.PublicMessage); // message vide : aucun
        var (ondine, _) = _hub.RequestJoin(session, Ondine, Gen5);
        _hub.RefuseJoin(ondine!, "ondine"); // pas l'hôte : sans effet
        Assert.Equal(TradeJoinStatus.Pending, ondine!.Status);
        _hub.RefuseJoin(ondine, "sacha");
        Assert.Equal((TradeJoinStatus.Refused, "Sacha a refusé ta demande."), (ondine.Status, ondine.Notice));
        Assert.Null(_hub.PendingJoin("ondine"));

        var (pierre, _) = _hub.RequestJoin(session, Pierre, Gen5);
        _hub.WithdrawJoin(pierre!, "sacha"); // pas son auteur : sans effet
        Assert.Same(pierre, _hub.PendingJoin("pierre"));
        _hub.WithdrawJoin(pierre!, "pierre");
        Assert.Equal((TradeJoinStatus.Refused, null), (pierre!.Status, pierre.Notice));
        Assert.Empty(_hub.JoinRequests(session));

        _time.Now += TimeSpan.FromDays(1);
        _hub.ExpireRequests();
        Assert.Equal(TradeStage.Open, session.Stage);
        Assert.Same(session, Assert.Single(_hub.PublicTrades("ondine")));
    }

    [Fact]
    public void PublicTrade_ClosedByItsHost_DropsTheRequests_AndLeavesTheList()
    {
        var session = OpenedBySacha();
        var (ondine, _) = _hub.RequestJoin(session, Ondine, Gen5);
        var listChanged = 0;
        _hub.PublicTradesChanged += () => listChanged++;
        _hub.Cancel(session, "ondine"); // une demande ne donne pas le droit de fermer
        _hub.Cancel(session, ""); // ni l'identifiant vide de la place encore libre
        Assert.Equal(TradeStage.Open, session.Stage);

        _hub.Cancel(session, "sacha");
        Assert.Equal(TradeStage.Cancelled, session.Stage);
        Assert.Equal((TradeJoinStatus.Refused, "Sacha a fermé son échange public."), (ondine!.Status, ondine.Notice));
        Assert.Equal(1, listChanged);
        Assert.Empty(_hub.PublicTrades("ondine"));
        Assert.Null(_hub.PendingJoin("ondine"));
        Assert.Null(_hub.Active("sacha"));
        Assert.Equal("Cet échange public n'est plus ouvert.", _hub.RequestJoin(session, Pierre, Gen5).Message);
    }

    [Fact]
    public void PublicTrade_Rematch_StaysPublic()
    {
        var session = OpenedBySacha();
        var (ondine, _) = _hub.RequestJoin(session, Ondine, Gen5);
        Assert.Null(_hub.AcceptJoin(ondine!, "sacha"));
        _hub.Cancel(session, "ondine");

        var (rematch, _) = _hub.Rematch(session, Ondine, Sacha);
        Assert.True(rematch!.IsPublic); // « Recommencer » sans être amis
        Assert.Equal(TradeStage.Requested, rematch.Stage);
        Assert.Null(rematch.PublicFamily); // une demande ordinaire, pas dans la liste
        Assert.Empty(_hub.PublicTrades("pierre"));
        Assert.False(_hub.Request(Pierre, Pierre with { UserId = "brock" }).Session!.IsPublic); // entre amis : jamais public
    }
}

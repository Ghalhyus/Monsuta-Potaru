using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Parties d'échecs en direct (<see cref="ChessHub"/>) : invitation, choix des équipes (à l'aveugle ; la même : gardée
/// ou changée), coups vérifiés, aperçu pendant le tour adverse,
/// temps écoulé, abandon, page quittée, invitation expirée ; résultats enregistrés (<see cref="ChessRecorder"/>) et
/// comptés pour les statistiques (<see cref="ChessService"/>).
/// </summary>
public sealed class ChessHubTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualTime _time = new();
    private readonly ChessHub _hub;
    private readonly TestDatabase _db = new("sacha", "ondine", "pierre");
    private static readonly ChessParty Sacha = new("sacha", "Sacha");
    private static readonly ChessParty Ondine = new("ondine", "Ondine");
    private static readonly ChessParty Pierre = new("pierre", "Pierre");

    public ChessHubTests() => _hub = new ChessHub(_time, ticking: false);

    public void Dispose()
    {
        _hub.Dispose();
        _db.Dispose();
    }

    private static int Sq(string name) => ChessGame.Square(name[1] - '1', name[0] - 'a');

    private static ChessMove Move(string from, string to) => new(Sq(from), Sq(to));

    private ChessSession Playing(int seconds = 60)
    {
        var (session, _) = _hub.Request(Sacha, Ondine, seconds);
        Assert.NotNull(session);
        Assert.Null(_hub.Accept(session, "ondine"));
        Assert.Null(_hub.ChooseTeam(session, "ondine", "feu"));
        Assert.Null(_hub.ChooseTeam(session, "sacha", "psy"));
        Assert.Equal(ChessStage.Playing, session.Stage);
        return session;
    }

    [Fact]
    public void Request_ChecksTimeAndBusyPlayers()
    {
        Assert.Null(_hub.Request(Sacha, Ondine, 45).Session); // temps trafiqué
        Assert.Null(_hub.Request(Sacha, Sacha, 60).Session);
        var (session, message) = _hub.Request(Sacha, Ondine, 60);
        Assert.NotNull(session);
        Assert.Contains("Invitation envoyée à Ondine", message);
        Assert.Same(session, _hub.Incoming("ondine").Single());
        Assert.Same(session, _hub.Active("sacha"));
        Assert.Null(_hub.Active("ondine")); // une invitation reçue n'est pas encore sa partie
        Assert.Equal("Tu as déjà une partie en cours.", _hub.Request(Sacha, Pierre, 60).Message);
        Assert.Equal("Cette invitation n'est plus valable.", _hub.Accept(session, "pierre"));
    }

    [Fact]
    public void Teams_AreChosenBlind_AndHostPlaysWhite()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, 120);
        Assert.Null(_hub.Accept(session!, "ondine"));
        Assert.Equal("Cette équipe n'existe pas.", _hub.ChooseTeam(session!, "ondine", "pirate"));
        Assert.Null(_hub.ChooseTeam(session!, "ondine", "feu"));
        Assert.Equal("Tu as déjà choisi ton équipe.", _hub.ChooseTeam(session!, "ondine", "psy"));

        // Sacha sait qu'Ondine a choisi, pas laquelle
        Assert.Equal(new ChessTeamChoice(null, true, null, ChessSameDecision.None, null, false), session!.TeamChoice("sacha"));
        Assert.Equal("feu", session.TeamChoice("ondine").Mine!.Id);
        Assert.False(session.TeamChoice("ondine").OtherChose);

        // Ondine revient sur son choix tant que Sacha n'a pas choisi
        Assert.Equal("Tu n'as pas encore choisi d'équipe.", _hub.ClearTeam(session, "sacha"));
        Assert.Equal("Cette partie n'attend plus d'équipe.", _hub.ClearTeam(session, "pierre"));
        Assert.Equal("Cette partie n'attend plus d'équipe.", _hub.KeepTeam(session, "pierre"));
        Assert.Contains("vous n'avez plus la même", _hub.KeepTeam(session, "ondine")); // pas la même : rien à garder
        var changed = 0;
        session.Changed += () => changed++;
        Assert.Null(_hub.ClearTeam(session, "ondine"));
        Assert.Equal(1, changed);
        Assert.False(session.TeamChoice("sacha").OtherChose);
        Assert.False(session.TeamChoice("sacha").OtherChanging); // pas de même équipe : rien à annoncer
        Assert.Null(session.TeamOf("ondine"));
        Assert.Null(_hub.ChooseTeam(session, "ondine", "feu"));
        Assert.Null(_hub.ChooseTeam(session, "sacha", "electrique"));
        Assert.Equal(ChessStage.Playing, session.Stage);
        Assert.Contains("la partie a commencé, ton équipe ne change plus", _hub.ClearTeam(session, "ondine"));
        Assert.Equal("feu", session.TeamOf("ondine")!.Id);
        Assert.Equal(ChessColor.White, session.ColorOf("sacha"));
        Assert.Equal("Pikachu", session.At(Sq("e2"))!.Mon.Name);
        Assert.Equal("Salamèche", session.At(Sq("e7"))!.Mon.Name);
        Assert.True(session.Snapshot("sacha").MyTurn);
        Assert.False(session.Snapshot("ondine").MyTurn);
        Assert.Equal(_time.Now.UtcDateTime + ChessTiming.Margin + TimeSpan.FromSeconds(120), session.Snapshot("sacha").Deadline);
        Assert.False(session.SameTeams);
        Assert.DoesNotContain(session.Units(), u => u.Shiny);
    }

    [Fact]
    public void SameTeam_IsKeptByBoth_OrChanged()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, 120);
        Assert.Null(_hub.Accept(session!, "ondine"));
        Assert.Null(_hub.ChooseTeam(session!, "ondine", "feu"));
        Assert.Null(_hub.ChooseTeam(session!, "sacha", "feu"));

        // La même : elle se dévoile aux deux, la partie attend
        Assert.Equal(ChessStage.TeamChoice, session!.Stage);
        Assert.Equal("feu", session.TeamChoice("sacha").Same!.Id);
        Assert.Equal("feu", session.TeamChoice("ondine").Same!.Id);

        // Sacha la garde : Ondine n'en sait rien tant qu'elle n'a pas décidé (demandé le 2026-11-25)
        var feu = ChessTeams.Find("feu");
        Assert.Null(_hub.KeepTeam(session, "sacha"));
        Assert.Equal(ChessSameDecision.Keep, session.TeamChoice("sacha").MyDecision);
        Assert.Equal(new ChessTeamChoice(feu, true, feu, ChessSameDecision.None, null, false), session.TeamChoice("ondine"));
        Assert.Equal("Tu as déjà décidé : attends la décision de Ondine.", _hub.KeepTeam(session, "sacha"));
        Assert.Equal("Tu as déjà décidé : attends la décision de Ondine.", _hub.ClearTeam(session, "sacha"));

        // Ondine en change : les deux décisions se dévoilent. Ondine rechoisit en sachant que Sacha garde la sienne ;
        // Sacha apprend qu'elle change, et peut garder la sienne ou changer aussi
        Assert.Null(_hub.ClearTeam(session, "ondine"));
        Assert.Equal(new ChessTeamChoice(feu, false, null, ChessSameDecision.None, null, true), session.TeamChoice("sacha"));
        Assert.Equal(new ChessTeamChoice(null, true, null, ChessSameDecision.None, feu, false), session.TeamChoice("ondine"));

        // Sacha change aussi : les deux rechoisissent, plus rien à annoncer
        Assert.Null(_hub.ClearTeam(session, "sacha"));
        Assert.Equal(new ChessTeamChoice(null, false, null, ChessSameDecision.None, null, false), session.TeamChoice("sacha"));
        Assert.Equal(new ChessTeamChoice(null, false, null, ChessSameDecision.None, null, false), session.TeamChoice("ondine"));

        // Encore la même (Poison) : les deux en changent sans le savoir, les deux rechoisissent
        Assert.Null(_hub.ChooseTeam(session, "sacha", "poison"));
        Assert.Null(_hub.ChooseTeam(session, "ondine", "poison"));
        Assert.Null(_hub.ClearTeam(session, "ondine"));
        Assert.Equal("poison", session.TeamOf("ondine")!.Id); // pas encore dévoilé
        Assert.Null(_hub.ClearTeam(session, "sacha"));
        Assert.Equal((null, null), (session.TeamOf("sacha"), session.TeamOf("ondine")));
        Assert.Null(session.TeamChoice("sacha").OtherKept);

        // Encore Poison : les deux la gardent, la partie commence, les noirs en chromatique
        Assert.Null(_hub.ChooseTeam(session, "sacha", "poison"));
        Assert.Null(_hub.ChooseTeam(session, "ondine", "poison"));
        Assert.Null(_hub.KeepTeam(session, "ondine"));
        Assert.Equal(ChessStage.TeamChoice, session.Stage);
        Assert.Null(_hub.KeepTeam(session, "sacha"));
        Assert.Equal(ChessStage.Playing, session.Stage);
        Assert.True(session.SameTeams);
        Assert.Equal("poison", session.TeamOf("ondine")!.Id);
        Assert.All(session.Units(), u => Assert.Equal(u.Color == ChessColor.Black, u.Shiny));
        var blackKing = session.Units().Single(u => u is { Color: ChessColor.Black, Piece: ChessPiece.King });
        Assert.Equal((blackKing.Mon.DonjonFolderOf(true), blackKing.Mon.SpriteUrlOf(true)), (blackKing.DonjonFolder, blackKing.SpriteUrl));
        var whiteKing = session.Units().Single(u => u is { Color: ChessColor.White, Piece: ChessPiece.King });
        Assert.Equal(whiteKing.Mon.SpriteUrl, whiteKing.SpriteUrl);
        Assert.Equal("Cette partie n'attend plus d'équipe.", _hub.KeepTeam(session, "sacha"));
    }

    [Fact]
    public void SameTeam_TakenAgainAfterTheOtherKeptIt_Starts()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, 120);
        Assert.Null(_hub.Accept(session!, "ondine"));
        Assert.Null(_hub.ChooseTeam(session!, "ondine", "feu"));
        Assert.Null(_hub.ChooseTeam(session!, "sacha", "feu"));
        Assert.Null(_hub.ClearTeam(session!, "sacha"));
        Assert.Null(_hub.KeepTeam(session!, "ondine"));

        // Sacha reprend l'équipe qu'Ondine a gardée : elle l'avait acceptée, la partie commence
        Assert.Equal("feu", session!.TeamChoice("sacha").OtherKept!.Id);
        Assert.Null(_hub.ChooseTeam(session, "sacha", "feu"));
        Assert.Equal(ChessStage.Playing, session.Stage);
        Assert.True(session.SameTeams);
    }

    [Fact]
    public void Threats_OfAnOpponentPiece_MarkMyPieces()
    {
        var session = Playing(); // Sacha (Psy, blancs) contre Ondine (Feu, noirs)
        // Ondine regarde Tarsal (Psy, e2, à Sacha) : ses Démolosse (Ténèbres, b8 et g8) et Goupelin (Psy, d8) lui résistent
        var threats = session.Threats("ondine", Sq("e2"));
        Assert.Empty(threats.Targets);
        Assert.Empty(threats.Blocked);
        Assert.Equal([Sq("b8"), Sq("d8"), Sq("g8")], threats.Matchups.Select(m => m.Square).Order());
        Assert.All(threats.Matchups, m => Assert.True(m.Effect < 1));
        // Hoopa Enchaîné (Spectre, c1) : Goupelin (Psy) est en danger
        Assert.Contains(session.Threats("ondine", Sq("c1")).Matchups, m => m.Square == Sq("d8") && m.Effect > 1);
        // Une de ses propres pièces, une case vide, quelqu'un d'autre : rien
        Assert.Empty(session.Threats("ondine", Sq("e7")).Matchups);
        Assert.Empty(session.Threats("ondine", Sq("e4")).Matchups);
        Assert.Empty(session.Threats("pierre", Sq("e2")).Matchups);
    }

    [Fact]
    public void Options_PreviewOwnPieces_DuringTheOtherTurn()
    {
        var session = Playing(); // Sacha (Psy, blancs) contre Ondine (Feu, noirs) : aux blancs
        // Ondine regarde son pion e7 (Salamèche, Feu) : ni cases ni échange (elle ne peut pas jouer) ; pas les pièces de Sacha
        var preview = session.Options("ondine", Sq("e7"));
        Assert.Empty(preview.Targets);
        Assert.Empty(preview.Swaps);
        Assert.Empty(session.Options("ondine", Sq("e2")).Targets);
        Assert.Equal("Ce n'est pas à toi de jouer.", _hub.Play(session, "ondine", Move("e7", "e5")));

        // Cadres : Salamèche (Feu) contre l'équipe Gallame, sur tout le plateau. Tarsal (Psy), Gallame (Combat), Gardevoir
        // (Fée), Rhinolove (Vol), Hoopa Enchaîné (Spectre) : neutres ; aucune ne lui résiste ; les pions Lippouti (Glace,
        // b2, d2, f2, h2) et les tours Archéodong (Acier, a1, h1) lui sont faibles (×2)
        var matchups = preview.Matchups;
        Assert.All(matchups, m => Assert.NotEqual(1, m.Effect));
        Assert.DoesNotContain(matchups, m => m.Effect < 1);
        Assert.Equal([Sq("a1"), Sq("h1"), Sq("b2"), Sq("d2"), Sq("f2"), Sq("h2")], matchups.Where(m => m.Effect > 1).Select(m => m.Square).Order());
    }

    [Fact]
    public void Play_ChecksTurnAndRules()
    {
        var session = Playing();
        Assert.Equal("Ce n'est pas à toi de jouer.", _hub.Play(session, "ondine", Move("e7", "e5")));
        Assert.Equal("Ce coup n'est pas permis.", _hub.Play(session, "sacha", Move("e2", "e5")));
        Assert.Equal("Ce coup n'est pas permis.", _hub.Play(session, "sacha", Move("e7", "e5"))); // pièce de l'autre
        Assert.Equal("La partie n'est pas en cours.", _hub.Play(session, "pierre", Move("e2", "e4")));
        Assert.Empty(session.Options("ondine", Sq("e7")).Swaps); // pas son tour : un aperçu seulement
        Assert.Equal(2, session.Options("sacha", Sq("e2")).Targets.Count);

        var changed = 0;
        session.Changed += () => changed++;
        Assert.Null(_hub.Play(session, "sacha", Move("e2", "e4")));
        Assert.Equal(1, changed);
        var step = Assert.Single(session.Steps(0));
        Assert.Equal("Tarsal va en e4.", step.Text);
        var snapshot = session.Snapshot("ondine");
        Assert.True(snapshot.MyTurn);
        Assert.Equal(_time.Now.UtcDateTime + ChessTiming.Playback(step) + TimeSpan.FromSeconds(60), snapshot.Deadline);
    }

    [Fact]
    public void Timeout_LosesTheGame()
    {
        var session = Playing(30);
        ChessSession? finished = null;
        _hub.Finished += s => finished = s;
        _time.Now += TimeSpan.FromSeconds(30);
        _hub.Tick();
        Assert.Equal(ChessStage.Playing, session.Stage); // la marge du début
        _time.Now += TimeSpan.FromSeconds(2);
        _hub.Tick();
        Assert.Equal(ChessStage.Done, session.Stage);
        var snapshot = session.Snapshot("ondine");
        Assert.Equal((ChessColor.Black, ChessEnd.Timeout), (snapshot.Winner, snapshot.End));
        Assert.Contains("Sacha n'a pas joué à temps", snapshot.Notice);
        Assert.Same(session, finished);
        Assert.Null(_hub.Active("sacha"));
    }

    [Fact]
    public void Forfeit_AndLeaving()
    {
        var session = Playing();
        _hub.Forfeit(session, "ondine");
        Assert.Equal((ChessColor.White, ChessEnd.Forfeit), (session.Snapshot("sacha").Winner, session.Snapshot("sacha").End));
        Assert.Equal("Ondine abandonne la partie.", session.Notice);

        _hub.Leave(session, "sacha"); // finie : sans effet
        Assert.Equal(ChessEnd.Forfeit, session.Snapshot("sacha").End);

        var other = Playing();
        _hub.Leave(other, "sacha", "Sacha a quitté la partie.");
        Assert.Equal((ChessColor.Black, ChessEnd.Left), (other.Snapshot("sacha").Winner, other.Snapshot("sacha").End));
    }

    [Fact]
    public async Task Leave_WhileTheTeamsAreBeingChosen_WaitsForTheChoice()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, 60);
        _hub.Accept(session!, "ondine");
        Assert.Null(_hub.ChooseTeam(session!, "ondine", "feu"));

        // Sacha choisit son équipe dans un onglet (le choix tient le verrou de la partie) pendant qu'il annule dans
        // l'autre : l'annulation attend la fin du choix, sinon la partie commencerait sans être suivie (ni délai par coup,
        // ni moyen d'en sortir sans perdre).
        Task leave;
        lock (session!.Gate)
        {
            leave = Task.Run(() => _hub.Leave(session, "sacha"));
            Assert.False(SpinWait.SpinUntil(() => leave.IsCompleted, TimeSpan.FromMilliseconds(200)));
            Assert.Equal(ChessStage.TeamChoice, session.Stage);
            Assert.Null(_hub.ChooseTeam(session, "sacha", "psy")); // la partie commence
        }
        await leave;

        // Partie commencée : quitter, c'est abandonner ; elle est finie, et plus suivie.
        Assert.Equal(ChessStage.Done, session.Stage);
        Assert.Equal("Sacha a quitté la partie.", session.Notice);
        Assert.Null(_hub.Active("sacha"));
        Assert.Null(_hub.Active("ondine"));
    }

    [Fact]
    public void Invitation_RefusedCancelledOrExpired()
    {
        var (refused, _) = _hub.Request(Sacha, Ondine, 60);
        _hub.Leave(refused!, "ondine");
        Assert.Equal((ChessStage.Cancelled, "Ondine a refusé la partie."), (refused!.Stage, refused.Notice));

        var (choosing, _) = _hub.Request(Sacha, Ondine, 60);
        _hub.Accept(choosing!, "ondine");
        _hub.Leave(choosing!, "sacha");
        Assert.Equal((ChessStage.Cancelled, "Sacha a annulé la partie."), (choosing!.Stage, choosing.Notice));

        var (expired, _) = _hub.Request(Sacha, Ondine, 60);
        var requests = new List<string>();
        _hub.RequestsChanged += requests.Add;
        _time.Now += ChessHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal(ChessStage.Cancelled, expired!.Stage);
        Assert.Contains("l'invitation a expiré", expired.Notice);
        Assert.Equal(["ondine"], requests);
        Assert.Empty(_hub.Incoming("ondine"));
    }

    [Fact]
    public void PrivateGame_IsJoinedOnceByItsCode()
    {
        Assert.Null(_hub.CreateWithCode(Sacha, 45, false).Session); // temps trafiqué
        var (session, message) = _hub.CreateWithCode(Sacha, 60, false);
        Assert.NotNull(session);
        var code = session.Code!;
        Assert.Equal(ChessHub.CodeLength, code.Length);
        Assert.All(code, c => Assert.Contains(c, ChessHub.CodeAlphabet));
        Assert.Contains($"donne le code {ChessHub.FormatCode(code)}", message);
        Assert.True(session.HasCode);
        Assert.False(session.IsPublic); // privée : seulement par son code
        Assert.Same(session, _hub.Active("sacha"));
        Assert.False(session.Involves("")); // pas encore d'adversaire
        Assert.Equal("Tu as déjà une partie en cours.", _hub.CreateWithCode(Sacha, 60, false).Message);
        Assert.Empty(_hub.Incoming("ondine")); // une partie à code n'est l'invitation de personne
        Assert.Empty(_hub.PublicGames("ondine")); // privée : pas dans la liste

        // Code mal tapé, trop court, ou son propre code
        Assert.Equal("Le code a 8 caractères : vérifie-le.", _hub.JoinWithCode("ABC", Ondine).Error);
        var other = code[0] == 'A' ? "B" + code[1..] : "A" + code[1..];
        Assert.Contains("Aucune partie n'attend avec ce code", _hub.JoinWithCode(other, Ondine).Error);
        Assert.Equal("C'est ta propre partie : donne ce code à ton adversaire.", _hub.JoinWithCode(code, Sacha).Error);

        // Saisi en minuscules, avec un tiret et des espaces : rejoint ; l'invité joue les noirs
        var guestId = ChessHub.NewGuestId();
        var typed = $" {code[..4].ToLowerInvariant()}-{code[4..]} ";
        var (joined, error) = _hub.JoinWithCode(typed, new ChessParty(guestId, "Léo (invité)"));
        Assert.Null(error);
        Assert.Same(session, joined);
        Assert.Equal((ChessStage.TeamChoice, "Léo (invité)"), (session.Stage, session.Guest.Pseudo));
        Assert.Equal(ChessColor.Black, session.ColorOf(guestId));
        Assert.Same(session, _hub.Active(guestId));

        // Une seule fois
        Assert.Contains("Aucune partie n'attend avec ce code", _hub.JoinWithCode(code, Ondine).Error);
        Assert.Null(_hub.ChooseTeam(session, guestId, "feu"));
        Assert.Null(_hub.ChooseTeam(session, "sacha", "psy"));
        Assert.Equal(ChessStage.Playing, session.Stage);
    }

    [Fact]
    public void CodeGame_Expires_AndBusyPlayersCannotJoin()
    {
        var (busy, _) = _hub.Request(Pierre, Ondine, 60);
        Assert.Null(_hub.Accept(busy!, "ondine"));
        var (session, _) = _hub.CreateWithCode(Sacha, 60, false);
        Assert.Equal("Tu as déjà une partie en cours.", _hub.JoinWithCode(session!.Code, Ondine).Error);

        _time.Now += ChessHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal((ChessStage.Cancelled, "Personne n'a rejoint la partie à temps : le code a expiré."), (session.Stage, session.Notice));
        Assert.Contains("Aucune partie n'attend avec ce code", _hub.JoinWithCode(session.Code, new ChessParty(ChessHub.NewGuestId(), "Léo (invité)")).Error);
        Assert.Null(_hub.Active("sacha"));
    }

    [Fact]
    public void PublicGame_IsListed_ThenJoinedOnceFromTheList()
    {
        var changes = 0;
        _hub.PublicGamesChanged += () => changes++;
        var (session, message) = _hub.CreateWithCode(Sacha, 120, true);
        Assert.NotNull(session);
        Assert.True(session.IsPublic);
        Assert.Contains("dans la liste des parties publiques", message);
        Assert.Contains(ChessHub.FormatCode(session.Code!), message);
        Assert.Equal(1, changes);

        // Dans la liste des autres, pas dans la sienne ; une invitation à un ami n'y est jamais
        Assert.Same(session, _hub.PublicGames("ondine").Single());
        Assert.Empty(_hub.PublicGames("sacha"));
        Assert.NotNull(_hub.Request(Pierre, new ChessParty("regis", "Régis"), 60).Session);
        Assert.Same(session, _hub.PublicGames("ondine").Single());

        // Refusés : sans compte (il passe par le code), sa propre partie, un joueur déjà occupé, un identifiant inconnu
        Assert.Equal("Connecte-toi pour rejoindre une partie publique, ou saisis son code.",
            _hub.JoinPublic(session.Id, new ChessParty(ChessHub.NewGuestId(), "Léo (invité)")).Error);
        Assert.Equal("C'est ta propre partie.", _hub.JoinPublic(session.Id, Sacha).Error);
        Assert.Equal("Tu as déjà une partie en cours.", _hub.JoinPublic(session.Id, Pierre).Error);
        Assert.Contains("n'attend plus d'adversaire", _hub.JoinPublic(Guid.NewGuid(), Ondine).Error);

        // Ondine la rejoint : choix des équipes, et la partie quitte la liste
        var (joined, error) = _hub.JoinPublic(session.Id, Ondine);
        Assert.Null(error);
        Assert.Same(session, joined);
        Assert.Equal((ChessStage.TeamChoice, "Ondine", ChessColor.Black), (session.Stage, session.Guest.Pseudo, session.ColorOf("ondine")));
        Assert.True(session.Accepted);
        Assert.Empty(_hub.PublicGames("regis"));
        Assert.Equal(2, changes);

        // Une seule fois, ni par la liste ni par le code
        Assert.Contains("n'attend plus d'adversaire", _hub.JoinPublic(session.Id, new ChessParty("regis", "Régis")).Error);
        Assert.Contains("Aucune partie n'attend avec ce code", _hub.JoinWithCode(session.Code, new ChessParty("regis", "Régis")).Error);

        // Annulée une fois rejointe : elle n'était plus dans la liste, la liste ne bouge pas
        _hub.Leave(session, "sacha");
        Assert.Equal(2, changes);
    }

    [Fact]
    public void PublicGame_StillJoinsByItsCode_EvenWithoutAccount()
    {
        var session = _hub.CreateWithCode(Sacha, 60, true).Session!;
        var guestId = ChessHub.NewGuestId();
        Assert.Same(session, _hub.JoinWithCode(session.Code, new ChessParty(guestId, "Léo (invité)")).Session);
        Assert.Equal("Léo (invité)", session.Guest.Pseudo);
        Assert.Empty(_hub.PublicGames("ondine"));
    }

    [Fact]
    public void PublicGame_LeavesTheList_WhenCancelledOrExpired()
    {
        var changes = 0;
        _hub.PublicGamesChanged += () => changes++;
        var cancelled = _hub.CreateWithCode(Sacha, 60, true).Session!;
        _hub.Leave(cancelled, "sacha");
        Assert.Empty(_hub.PublicGames("ondine"));
        Assert.Equal(2, changes);
        Assert.Contains("n'attend plus d'adversaire", _hub.JoinPublic(cancelled.Id, Ondine).Error);

        var expired = _hub.CreateWithCode(Sacha, 60, true).Session!;
        _time.Now += ChessHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal("Personne n'a rejoint la partie à temps : le code a expiré.", expired.Notice);
        Assert.Empty(_hub.PublicGames("ondine"));
        Assert.Equal(4, changes);

        // Une partie privée qui expire ne touche pas à la liste
        _hub.CreateWithCode(Sacha, 60, false);
        _time.Now += ChessHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal(4, changes);
    }

    [Fact]
    public void Rematch_ColorsSwap_WhoeverProposes()
    {
        var previous = Playing(seconds: 300);
        _hub.Forfeit(previous, "ondine");
        var requests = new List<string>();
        _hub.RequestsChanged += requests.Add;

        // Sacha avait les blancs et propose : il invite, mais Ondine prend les blancs (l'hôte)
        var (rematch, message) = _hub.Rematch(previous, "sacha");
        Assert.NotNull(rematch);
        Assert.Equal("Invitation envoyée à Ondine : en attente de sa réponse.", message);
        Assert.Equal((previous.Id, 300, false), (rematch.RematchOf, rematch.MoveSeconds, rematch.IsPublic));
        Assert.Equal((Ondine, Sacha), (rematch.Host, rematch.Guest));
        Assert.Equal((Sacha, Ondine), (rematch.Inviter, rematch.Invitee));
        Assert.Equal((ChessColor.White, ChessColor.Black), (rematch.ColorOf("ondine"), rematch.ColorOf("sacha")));
        Assert.Equal(["ondine"], requests);
        Assert.Same(rematch, _hub.Active("sacha")); // celui qui invite l'attend
        Assert.Null(_hub.Active("ondine"));
        Assert.Same(rematch, _hub.Incoming("ondine").Single());
        Assert.Same(rematch, _hub.RematchOffer(previous, "ondine"));
        Assert.Null(_hub.RematchOffer(previous, "sacha"));
        Assert.Equal("Cette invitation n'est plus valable.", _hub.Accept(rematch, "sacha")); // pas la sienne à accepter

        Assert.Null(_hub.Accept(rematch, "ondine"));
        Assert.Equal(ChessStage.TeamChoice, rematch.Stage);
        Assert.Null(rematch.TeamOf("sacha")); // équipes à rechoisir
        Assert.Null(_hub.ChooseTeam(rematch, "sacha", "psy"));
        Assert.Null(_hub.ChooseTeam(rematch, "ondine", "feu"));
        Assert.Equal("Ce n'est pas à toi de jouer.", _hub.Play(rematch, "sacha", Move("e7", "e5")));
        Assert.Null(_hub.Play(rematch, "ondine", Move("e2", "e4"))); // les blancs commencent : Ondine

        // Revanche de la revanche, proposée par Ondine (les blancs) : Sacha reprend les blancs
        _hub.Forfeit(rematch, "sacha");
        var (third, _) = _hub.Rematch(rematch, "ondine");
        Assert.Equal((Sacha, Ondine, Ondine), (third!.Host, third.Guest, third.Inviter));
    }

    [Fact]
    public void Rematch_RefusedExpiredOrCrossed()
    {
        var previous = Playing();
        _hub.Forfeit(previous, "sacha");

        // Ondine avait les noirs : elle invite et prend les blancs
        var (rematch, _) = _hub.Rematch(previous, "ondine");
        Assert.Equal((Ondine, Ondine), (rematch!.Host, rematch.Inviter));
        _hub.Leave(rematch, "sacha");
        Assert.Equal((ChessStage.Cancelled, "Sacha a refusé la partie."), (rematch.Stage, rematch.Notice));
        Assert.Null(_hub.Rematch(rematch, "ondine").Session); // une invitation refusée ne se relance pas

        var (late, _) = _hub.Rematch(previous, "sacha");
        _time.Now += ChessHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal("Ondine n'a pas répondu à temps : l'invitation a expiré.", late!.Notice);

        // Les deux cliquent : la seconde demande accepte la première
        var (first, _) = _hub.Rematch(previous, "sacha");
        var (second, message) = _hub.Rematch(previous, "ondine");
        Assert.Same(first, second);
        Assert.Equal("", message);
        Assert.Equal(ChessStage.TeamChoice, first!.Stage);
    }

    [Fact]
    public void Rematch_OnlyAfterAnAcceptedGame_EvenAgainstAGuest()
    {
        var playing = Playing();
        Assert.Contains("ne peut pas être recommencée", _hub.Rematch(playing, "sacha").Message); // pas finie
        Assert.Null(_hub.Rematch(playing, "pierre").Session);
        _hub.Forfeit(playing, "sacha");
        Assert.Null(_hub.Rematch(playing, "pierre").Session); // il n'y jouait pas

        var (refused, _) = _hub.Request(Sacha, Ondine, 60);
        _hub.Leave(refused!, "ondine");
        Assert.Null(_hub.Rematch(refused!, "sacha").Session);

        var (waiting, _) = _hub.CreateWithCode(Sacha, 60, false);
        _hub.Leave(waiting!, "sacha"); // personne n'avait rejoint
        Assert.Null(_hub.Rematch(waiting!, "sacha").Session);

        // Partie publique contre un invité sans compte : revanche possible, l'invité prend les blancs
        var guestId = ChessHub.NewGuestId();
        var open = _hub.CreateWithCode(Sacha, 120, false).Session!;
        Assert.Null(_hub.JoinWithCode(open.Code, new ChessParty(guestId, "Léo (invité)")).Error);
        _hub.Leave(open, guestId); // parti pendant le choix des équipes
        var (rematch, message) = _hub.Rematch(open, "sacha");
        Assert.Equal("Invitation envoyée à Léo (invité) : en attente de sa réponse.", message);
        Assert.Equal((guestId, ChessColor.White), (rematch!.Host.UserId, rematch.ColorOf(guestId)));
        Assert.Same(rematch, _hub.RematchOffer(open, guestId));
        _hub.Leave(rematch, guestId, "Léo (invité) a quitté la page.");
        Assert.Equal("Léo (invité) a quitté la page.", rematch.Notice);

        // L'adversaire joue déjà avec un autre
        var previous = Playing();
        _hub.Forfeit(previous, "ondine");
        _hub.Accept(_hub.Request(Pierre, Ondine, 60).Session!, "ondine");
        var (none, busy) = _hub.Rematch(previous, "sacha");
        Assert.Null(none);
        Assert.Equal("Ondine est déjà en train de jouer : réessaie plus tard.", busy);
    }

    [Theory]
    [InlineData("Léo", "Léo (invité)")]
    [InlineData("  Marie   Ève ", "Marie Ève (invité)")]
    [InlineData("O'Neil-Jr.", "O'Neil-Jr. (invité)")]
    [InlineData("L", null)]
    [InlineData("Un prénom bien trop long", null)]
    [InlineData("<script>", null)]
    [InlineData(null, null)]
    public void GuestPseudo_IsChecked(string? typed, string? expected)
    {
        var (pseudo, error) = ChessHub.GuestPseudo(typed, new NameFilter());
        Assert.Equal(expected, pseudo);
        Assert.Equal(expected is null, error is not null);
    }

    [Fact]
    public void Codes_AreNormalizedAndFormatted()
    {
        Assert.Equal("K7MPQ2XA", ChessHub.NormalizeCode(" k7mp-q2xa\t"));
        Assert.Equal("K7MP Q2XA", ChessHub.FormatCode("K7MPQ2XA"));
        Assert.StartsWith(ChessHub.GuestIdPrefix, ChessHub.NewGuestId());
        Assert.NotEqual(ChessHub.NewGuestId(), ChessHub.NewGuestId());
    }

    [Fact]
    public async Task FinishedGames_AreRecordedAndCounted()
    {
        var won = Playing();
        Assert.Null(_hub.Play(won, "sacha", Move("e2", "e4")));
        _hub.Forfeit(won, "ondine");
        await ChessRecorder.RecordAsync(_db.Factory, won, DateTime.UtcNow);

        var cancelled = _hub.Request(Sacha, Ondine, 60).Session!;
        _hub.Leave(cancelled, "sacha");
        await ChessRecorder.RecordAsync(_db.Factory, cancelled, DateTime.UtcNow); // pas de partie : rien

        using (var db = _db.NewContext())
        {
            var record = Assert.Single(db.ChessRecords);
            Assert.Equal(("sacha", "ondine", "psy", "feu", 1, "Forfeit", "sacha"),
                (record.WhiteId, record.BlackId, record.WhiteTeam, record.BlackTeam, record.Moves, record.End, record.WinnerId));
        }
        var stats = new ChessService(_db.Factory);
        async Task<(int, int, int, int, int, int, string?)> Counts(string userId)
        {
            var c = await stats.StatsAsync(userId);
            return (c.Games.Won, c.Games.Lost, c.Games.Draws, c.Games.Players, c.PiecesTaken, c.PiecesLost, c.FavoriteTeam?.Id);
        }
        Assert.Equal((1, 0, 0, 1, 0, 0, "psy"), await Counts("sacha"));
        Assert.Equal((0, 1, 0, 1, 0, 0, "feu"), await Counts("ondine"));
        Assert.Equal((0, 0, 0, 0, 0, 0, null), await Counts("pierre"));

        // Partie publique contre un invité sans compte : comptée pour l'hôte (l'invité n'a pas de statistiques)
        var guestId = ChessHub.NewGuestId();
        var open = _hub.CreateWithCode(Sacha, 60, false).Session!;
        Assert.Null(_hub.JoinWithCode(open.Code, new ChessParty(guestId, "Léo (invité)")).Error);
        Assert.Null(_hub.ChooseTeam(open, guestId, "feu"));
        Assert.Null(_hub.ChooseTeam(open, "sacha", "psy"));
        // Tarsal (Psy) mange Salamèche (Feu) : une pièce prise par les blancs
        Assert.Null(_hub.Play(open, "sacha", Move("e2", "e4")));
        Assert.Null(_hub.Play(open, guestId, Move("d7", "d5")));
        Assert.Null(_hub.Play(open, "sacha", Move("e4", "d5")));
        _hub.Forfeit(open, "sacha");
        await ChessRecorder.RecordAsync(_db.Factory, open, DateTime.UtcNow);
        using (var db = _db.NewContext())
            Assert.Single(db.ChessRecords, r => r.BlackId == guestId && r.WinnerId == guestId && r.WhiteCaptures == 1 && r.BlackCaptures == 0);
        Assert.Equal((1, 1, 0, 1, 1, 0, "psy"), await Counts("sacha")); // l'invité n'est pas un adversaire différent
    }
}

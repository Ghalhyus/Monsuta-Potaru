using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Combats en direct (<see cref="BattleHub"/>, vrai simulateur) : demande, équipes, choix vérifiés, temps écoulé, abandon,
/// annulation ; et <see cref="BattleService"/> : sauvegardes qui peuvent combattre, Pokémon proposés, équipe vérifiée.
/// </summary>
public sealed class BattleHubTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private const string Format = "gen3customgame";
    private readonly ManualTime _time = new();
    private readonly BattleHub _hub;
    private static readonly BattleParty Sacha = new("sacha", "Sacha", 1, "Vert Feuille — David");
    private static readonly BattleParty Ondine = new("ondine", "Ondine", 2, "Rouge Feu — Carfil");

    // Graine fixe : le combat se déroule toujours pareil. Au hasard, un coup critique de Bulbidou au tour 1 mettait parfois
    // (3 fois sur 40) le premier Pokémon d'Ondine K.O. : Ondine devait le remplacer, Sacha attendait, et le « tour 2 » où
    // tous deux choisissent n'arrivait jamais.
    public BattleHubTests() => _hub = new BattleHub(_time, BattleTests.Showdown(), NullLogger.Instance, ticking: false, seed: [1, 2, 3, 4]);

    public void Dispose() => _hub.Dispose();

    private static BattlePlayer Team(string pseudo, string file)
    {
        Assert.True(SaveUtil.TryGetSaveFile(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file)), out var sav, file));
        return new BattlePlayer(pseudo, Enumerable.Range(0, sav!.PartyCount).Select(i => BattleTeam.ToSet(sav.GetPartySlotAtIndex(i), sav)).ToList());
    }

    /// <summary>Attend qu'une condition soit vraie : le simulateur répond sur son propre fil.</summary>
    private static void WaitUntil(Func<bool> condition, string what)
    {
        var limit = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, $"délai dépassé : {what}");
            Thread.Sleep(20);
        }
    }

    private static bool ReadyToChoose(BattleSession s, string userId) => s.Snapshot(userId) is { Request.MustAct: true, Chosen: false };

    private BattleSession Fighting()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, Format);
        Assert.NotNull(session);
        Assert.Null(_hub.Accept(session, "ondine"));
        Assert.Equal(BattleStage.TeamBuilding, session.Stage);
        Assert.Null(_hub.SubmitTeam(session, "sacha", Team("Sacha", "vert-feuille.sav"), 0));
        Assert.Equal(BattleStage.TeamBuilding, session.Stage); // l'équipe d'Ondine manque
        Assert.Null(_hub.SubmitTeam(session, "ondine", Team("Ondine", "rouge-feu.sav"), 2));
        Assert.Equal(BattleStage.Fighting, session.Stage);
        WaitUntil(() => ReadyToChoose(session, "sacha") && ReadyToChoose(session, "ondine"), "premières requêtes");
        return session;
    }

    [Fact]
    public void Battle_ChoicesAreChecked_ThenTheLatePlayerLoses()
    {
        var finished = new List<BattleSession>();
        _hub.Finished += finished.Add;
        var session = Fighting();
        Assert.Equal(2, session.OtherIllegal("sacha")); // montré à Sacha : l'équipe d'Ondine en a 2
        Assert.Contains("Go ! Bulbidou !", session.Steps("sacha", 0).Select(s => s.Text));
        Assert.Contains("Sacha envoie Bulbidou !", session.Steps("ondine", 0).Select(s => s.Text));

        // Choix vérifiés avant d'aller au simulateur.
        Assert.Equal("Cette capacité n'existe pas.", BattleHub.Choose(session, "sacha", BattleChoice.Move(9)));
        Assert.Equal("Ce Pokémon est déjà au combat.", BattleHub.Choose(session, "sacha", BattleChoice.SwitchTo(1)));
        Assert.Equal("Le combat n'est pas en cours.", BattleHub.Choose(session, "pierre", BattleChoice.Move(1)));

        // Un tour : chacun attaque ; le temps pour choisir commence après les étapes à jouer.
        Assert.Null(BattleHub.Choose(session, "sacha", BattleChoice.Move(1)));
        Assert.Equal("Ce n'est pas le moment de choisir.", BattleHub.Choose(session, "sacha", BattleChoice.Move(1))); // déjà choisi
        Assert.Null(BattleHub.Choose(session, "ondine", BattleChoice.Move(1)));
        WaitUntil(() => session.Snapshot("sacha").Scene is not null && ReadyToChoose(session, "sacha") && ReadyToChoose(session, "ondine"), "tour 2");
        Assert.Contains("Bulbidou utilise Charge !", session.Steps("sacha", 0).Select(s => s.Text));
        var deadline = session.Snapshot("sacha").Deadline!.Value;
        Assert.True(deadline > _time.GetUtcNow().UtcDateTime + BattleTiming.Decision); // + la durée des étapes du tour

        // Personne ne choisit : à l'échéance, Sacha (le premier en retard) perd.
        _hub.Tick();
        Assert.Equal(BattleStage.Fighting, session.Stage);
        _time.Now = deadline.AddSeconds(1);
        _hub.Tick();
        WaitUntil(() => session.Stage == BattleStage.Done, "fin du combat");
        Assert.Equal((BattleOutcome.Lost, BattleOutcome.Won), (session.Snapshot("sacha").Outcome, session.Snapshot("ondine").Outcome));
        Assert.Contains("Temps écoulé ! Sacha n'a pas choisi à temps et perd le combat.", session.Steps("ondine", 0).Select(s => s.Text));
        Assert.Equal([session], finished);
        Assert.Null(_hub.Active("sacha"));
    }

    [Fact]
    public void Leave_WhileTheSimulatorStarts_ForfeitsInsteadOfLeavingItRunning()
    {
        var (session, _) = _hub.Request(Sacha, Ondine, Format);
        Assert.Null(_hub.Accept(session!, "ondine"));
        Assert.Null(_hub.SubmitTeam(session!, "sacha", Team("Sacha", "vert-feuille.sav"), 0));

        // « Annuler le combat » arrive pendant que le simulateur se lance (le hub est alors verrouillé).
        Thread? leaving = null;
        _hub.Starting = _ =>
        {
            leaving = new Thread(() => _hub.Leave(session!, "sacha"));
            leaving.Start();
            leaving.Join(TimeSpan.FromMilliseconds(300)); // bloqué par le verrou : il passera après le lancement
        };
        Assert.Null(_hub.SubmitTeam(session!, "ondine", Team("Ondine", "rouge-feu.sav"), 0));
        Assert.True(leaving!.Join(TimeSpan.FromSeconds(10)));

        // Le combat avait commencé : c'est un abandon, le simulateur finit le combat et s'arrête.
        WaitUntil(() => session!.Stage == BattleStage.Done, "fin du combat");
        Assert.Equal(BattleOutcome.Lost, session!.Snapshot("sacha").Outcome);
    }

    [Fact]
    public void Battles_AreLimitedOnTheWholeSite()
    {
        using var hub = new BattleHub(_time, BattleTests.Showdown(), NullLogger.Instance, ticking: false, seed: [1, 2, 3, 4], maxBattles: 1);
        BattleSession Ready(BattleParty first, BattleParty second)
        {
            var (session, _) = hub.Request(first, second, Format);
            Assert.Null(hub.Accept(session!, second.UserId));
            Assert.Null(hub.SubmitTeam(session!, first.UserId, Team(first.Pseudo, "vert-feuille.sav"), 0));
            return session!;
        }
        var one = Ready(Sacha, Ondine);
        Assert.Null(hub.SubmitTeam(one, "ondine", Team("Ondine", "rouge-feu.sav"), 0));
        var two = Ready(new("pierre", "Pierre", 3, "Vert Feuille"), new("flora", "Flora", 4, "Rouge Feu"));

        Assert.Equal("Trop de combats en cours sur le site : réessaie dans un moment.",
            hub.SubmitTeam(two, "flora", Team("Flora", "rouge-feu.sav"), 0));
        Assert.Equal(BattleStage.TeamBuilding, two.Stage);

        BattleHub.Forfeit(one, "sacha"); // un combat se termine : la place se libère
        WaitUntil(() => one.Stage == BattleStage.Done, "fin du premier combat");
        Assert.Null(hub.SubmitTeam(two, "flora", Team("Flora", "rouge-feu.sav"), 0));
        Assert.Equal(BattleStage.Fighting, two.Stage);
    }

    [Fact]
    public void Battle_EndsInADraw_AtTheTurnLimit()
    {
        using var hub = new BattleHub(_time, BattleTests.Showdown(), NullLogger.Instance, ticking: false, seed: [1, 2, 3, 4], maxTurns: 2);
        var (session, _) = hub.Request(Sacha, Ondine, Format);
        Assert.Null(hub.Accept(session!, "ondine"));
        Assert.Null(hub.SubmitTeam(session!, "sacha", Team("Sacha", "vert-feuille.sav"), 0));
        Assert.Null(hub.SubmitTeam(session!, "ondine", Team("Ondine", "rouge-feu.sav"), 0));
        WaitUntil(() => ReadyToChoose(session!, "sacha") && ReadyToChoose(session!, "ondine"), "premières requêtes");

        Assert.Null(BattleHub.Choose(session!, "sacha", BattleChoice.Move(1)));
        Assert.Null(BattleHub.Choose(session!, "ondine", BattleChoice.Move(1)));
        WaitUntil(() => session!.Stage == BattleStage.Done, "égalité au tour 2");
        Assert.Equal(BattleOutcome.Draw, session!.Snapshot("sacha").Outcome);
    }

    [Fact]
    public void Forfeit_TheOtherWins()
    {
        var session = Fighting();
        BattleHub.Forfeit(session, "ondine");
        WaitUntil(() => session.Stage == BattleStage.Done, "fin du combat");
        Assert.Equal(BattleOutcome.Won, session.Snapshot("sacha").Outcome);
        Assert.Contains("Ondine abandonne le combat.", session.Steps("sacha", 0).Select(s => s.Text));
        Assert.Contains("Tu as battu Ondine !", session.Steps("sacha", 0).Select(s => s.Text));

        // Quitter la page pendant le combat, c'est abandonner.
        var again = Fighting();
        _hub.Leave(again, "sacha", "Sacha a quitté le combat.");
        WaitUntil(() => again.Stage == BattleStage.Done, "fin du combat");
        Assert.Equal(BattleOutcome.Lost, again.Snapshot("sacha").Outcome);
    }

    [Fact]
    public void Request_RefusedCancelledOrExpired_AndOneBattleAtATime()
    {
        var changed = new List<string>();
        _hub.RequestsChanged += changed.Add;
        var (session, message) = _hub.Request(Sacha, Ondine, Format);
        Assert.Equal("Demande envoyée à Ondine : en attente de sa réponse.", message);
        Assert.NotNull(session);
        Assert.Equal([session], _hub.Incoming("ondine"));
        Assert.Equal(["ondine"], changed);
        Assert.Equal("Tu as déjà un combat en cours.", _hub.Request(Sacha, Ondine, Format).Message);

        _hub.Leave(session!, "ondine"); // refus
        Assert.Equal((BattleStage.Cancelled, "Ondine a refusé le combat."), (session!.Stage, session.Notice));
        Assert.Empty(_hub.Incoming("ondine"));

        var (late, _) = _hub.Request(Sacha, Ondine, Format);
        _time.Now += BattleHub.RequestLifetime;
        _hub.Tick();
        Assert.Equal((BattleStage.Cancelled, "Ondine n'a pas répondu à temps : la demande a expiré."), (late!.Stage, late.Notice));

        var (building, _) = _hub.Request(Sacha, Ondine, Format);
        Assert.Null(_hub.Accept(building!, "ondine"));
        _hub.Leave(building!, "sacha");
        Assert.Equal((BattleStage.Cancelled, "Sacha a annulé le combat."), (building!.Stage, building.Notice));
        Assert.Equal("Ce combat n'attend plus d'équipe.", _hub.SubmitTeam(building, "ondine", Team("Ondine", "rouge-feu.sav"), 0));
    }

    [Fact]
    public void Rematch_AfterTheBattle_SameSaves_TeamsChosenAgain()
    {
        var previous = Fighting();
        BattleHub.Forfeit(previous, "ondine");
        WaitUntil(() => previous.Stage == BattleStage.Done, "fin du combat");

        var (rematch, message) = _hub.Rematch(previous, Ondine, Sacha, Format);
        Assert.Equal("Demande envoyée à Sacha : en attente de sa réponse.", message);
        Assert.NotNull(rematch);
        Assert.Equal((previous.Id, Ondine, Sacha, Format), (rematch.RematchOf, rematch.First, rematch.Second, rematch.Format));
        Assert.Same(rematch, _hub.RematchOffer(previous, "sacha"));
        Assert.Null(_hub.RematchOffer(previous, "ondine"));

        // Sacha propose aussi, au même moment : c'est accepté
        var (same, crossed) = _hub.Rematch(previous, Sacha, Ondine, Format);
        Assert.Same(rematch, same);
        Assert.Equal("", crossed);
        Assert.Equal(BattleStage.TeamBuilding, rematch.Stage);
        Assert.False(rematch.TeamReady("sacha")); // équipes à rechoisir
        Assert.False(rematch.TeamReady("ondine"));
        _hub.Leave(rematch, "sacha");
    }

    [Fact]
    public void Rematch_OnlyAfterAnAcceptedBattle()
    {
        var (refused, _) = _hub.Request(Sacha, Ondine, Format);
        _hub.Leave(refused!, "ondine");
        var (none, message) = _hub.Rematch(refused!, Sacha, Ondine, Format);
        Assert.Null(none);
        Assert.Equal("Ce combat ne peut pas être recommencé : propose un nouveau combat.", message);

        var (building, _) = _hub.Request(Sacha, Ondine, Format);
        _hub.Accept(building!, "ondine");
        Assert.Null(_hub.Rematch(building!, Sacha, Ondine, Format).Session); // pas fini
        _hub.Leave(building!, "ondine"); // annulé pendant le choix des équipes : on peut recommencer
        var (rematch, _) = _hub.Rematch(building!, Sacha, Ondine, Format);
        Assert.NotNull(rematch);
        _hub.Leave(rematch, "ondine");
        Assert.Equal("Ondine a refusé le combat.", rematch.Notice);
        Assert.Null(_hub.RematchOffer(building!, "ondine"));
    }

    // ---------- BattleService ----------

    [Fact]
    public async Task Service_PairsOfFriends_Candidates_AndCheckedTeam()
    {
        using var db = new TestDatabase("sacha", "ondine", "pierre");
        await using (var context = db.NewContext())
        {
            context.Friendships.AddRange(
                new Friendship { UserId = "sacha", FriendId = "ondine", Since = DateTime.UtcNow },
                new Friendship { UserId = "ondine", FriendId = "sacha", Since = DateTime.UtcNow });
            await context.SaveChangesAsync();
        }
        var saves = db.StoredSaves();
        async Task<int> Store(string owner, string file)
        {
            var result = await saves.AddAsync(owner, file, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file)));
            Assert.True(result.Ok, result.Message);
            return (await saves.ListAsync(owner)).Single(s => s.FileName == file).Id;
        }
        var leafGreen = await Store("sacha", "vert-feuille.sav");
        await Store("sacha", "noire-2.sav"); // 5e génération : pas encore de combats
        var fireRed = await Store("ondine", "rouge-feu.sav");
        var service = new BattleService(db.Factory, saves, new PokemonInfo());

        var pair = Assert.Single(await service.SavePairsAsync("sacha", "ondine"));
        Assert.Equal((leafGreen, fireRed, "gen3customgame"), (pair.Mine.Id, pair.Theirs.Id, pair.Format));
        Assert.Empty(await service.SavePairsAsync("sacha", "pierre")); // pas son ami

        var candidates = await service.CandidatesAsync("sacha", leafGreen);
        Assert.Equal(27, candidates.Count);
        Assert.Equal(("Bulbidou", "Équipe 1"), (candidates[0].Name, candidates[0].Location));
        Assert.Empty(await service.CandidatesAsync("ondine", leafGreen)); // pas la sienne
        Assert.Equal(6, BattleService.TeamSize(candidates.Count));
        Assert.Equal(4, BattleService.TeamSize(4));

        Assert.Equal("Choisis 6 Pokémon différents.", (await service.TeamAsync("sacha", leafGreen, "Sacha", candidates.Take(5).ToList())).Error);
        Assert.Equal("Choisis 6 Pokémon différents.", (await service.TeamAsync("sacha", leafGreen, "Sacha", [.. candidates.Take(5), candidates[0]])).Error);
        var changed = candidates.Take(6).Select((c, i) => i == 2 ? c with { Fingerprint = "autre" } : c).ToList();
        Assert.Contains("a changé", (await service.TeamAsync("sacha", leafGreen, "Sacha", changed)).Error);

        var chosen = candidates.Skip(3).Take(6).ToList(); // l'ordre choisi : le premier entre en combat
        var team = await service.TeamAsync("sacha", leafGreen, "Sacha", chosen);
        Assert.Null(team.Error);
        Assert.Equal("Sacha", team.Team!.Name);
        Assert.Equal(chosen.Select(c => (int)c.Species), team.Team.Team.Select(t => t.Species));
        Assert.Equal(chosen.Count(c => !c.IsLegal), team.Illegal);
        Assert.Equal("images/livingdex/rouge-feu-vert-feuille/", team.Sprites!.Folder); // ceux de son jeu
    }

    [Fact]
    public async Task Results_RecordedForBothPlayers_InTheirStatistics()
    {
        using var db = new TestDatabase("sacha", "ondine", "pierre");
        var service = new BattleService(db.Factory, db.StoredSaves(), new PokemonInfo());
        var at = DateTime.UtcNow;

        var won = Fighting();
        BattleHub.Forfeit(won, "ondine");
        WaitUntil(() => won.Stage == BattleStage.Done, "fin du combat");
        await BattleRecorder.RecordAsync(db.Factory, won, at);

        var lost = Fighting();
        _hub.Leave(lost, "sacha", "Sacha a quitté le combat."); // perdu pour Sacha
        WaitUntil(() => lost.Stage == BattleStage.Done, "fin du combat");
        await BattleRecorder.RecordAsync(db.Factory, lost, at);

        await using (var context = db.NewContext())
        {
            context.BattleRecords.Add(new BattleRecord { At = at, FirstId = "pierre", SecondId = "sacha", Format = Format }); // nul
            await context.SaveChangesAsync();
        }

        Assert.Equal(new BattleRecordStats(1, 1, 1, 2), await service.StatsAsync("sacha"));
        Assert.Equal(new BattleRecordStats(1, 1, 0, 1), await service.StatsAsync("ondine"));
        Assert.Equal(new BattleRecordStats(0, 0, 0, 0), await service.StatsAsync("personne"));
        await using (var context = db.NewContext())
        {
            var first = context.BattleRecords.OrderBy(b => b.Id).First();
            Assert.Equal(("sacha", "ondine", "sacha", Format), (first.FirstId, first.SecondId, first.WinnerId, first.Format));
        }
    }

    [Fact]
    public async Task Recorder_WritesEachFinishedBattle()
    {
        using var db = new TestDatabase("sacha", "ondine");
        var factory = new SignalingFactory(db.Factory);
        var recorder = new BattleRecorder(_hub, factory, NullLogger<BattleRecorder>.Instance);
        await recorder.StartAsync(CancellationToken.None);
        var session = Fighting();
        BattleHub.Forfeit(session, "sacha");
        await factory.Saved.Task.WaitAsync(TimeSpan.FromSeconds(15)); // combat enregistré, sans lire la base pendant l'écriture
        await recorder.StopAsync(CancellationToken.None);
        await using var check = db.NewContext();
        Assert.Equal("ondine", check.BattleRecords.Single().WinnerId);
    }

    // ---------- Simulateur muet ----------

    /// <summary>Un simulateur qui tourne sans jamais rien dire (erreur au milieu d'un combat).</summary>
    private static ShowdownOptions SilentSimulator(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "combat.js"), "process.stdin.on('end', () => process.exit(0)).resume();");
        return new ShowdownOptions("node", folder);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // abandon : la fin demandée au simulateur n'arrive jamais non plus
    public void ASilentSimulator_CancelsTheBattle_AndFreesBothPlayers(bool forfeit)
    {
        var folder = Path.Combine(Path.GetTempPath(), "monsuta-potaru-tests", Guid.NewGuid().ToString("N"));
        try
        {
            using var hub = new BattleHub(_time, SilentSimulator(folder), NullLogger.Instance, ticking: false, seed: [1, 2, 3, 4]);
            var session = hub.Request(Sacha, Ondine, Format).Session!;
            Assert.Null(hub.Accept(session, "ondine"));
            Assert.Null(hub.SubmitTeam(session, "sacha", Team("Sacha", "vert-feuille.sav"), 0));
            Assert.Null(hub.SubmitTeam(session, "ondine", Team("Ondine", "rouge-feu.sav"), 0));
            if (forfeit)
                BattleHub.Forfeit(session, "sacha");
            hub.Tick();
            Assert.Equal(BattleStage.Fighting, session.Stage); // il a le temps de répondre

            _time.Now += TimeSpan.FromMinutes(2);
            hub.Tick();

            Assert.Equal((BattleStage.Cancelled, "Le combat s'est arrêté à cause d'une erreur du serveur."), (session.Stage, session.Notice));
            Assert.NotNull(hub.Request(Sacha, Ondine, Format).Session); // libres d'en recommencer un
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); }
            catch (IOException) { /* processus pas encore arrêté : dossier temporaire */ }
        }
    }

    /// <summary>Une équipe que le simulateur ne sait pas lire arrête son processus, au lieu de le laisser tourner sans rien dire.</summary>
    [Fact]
    public async Task ASetupTheSimulatorCannotRead_StopsItsProcess()
    {
        var team = Team("Sacha", "vert-feuille.sav");
        var unknown = team with { Team = [team.Team[0] with { Species = 9999 }] };
        var stopped = new TaskCompletionSource();
        await using var battle = ShowdownBattle.Start(BattleTests.Showdown(), new BattleSetup(Format, [1, 2, 3, 4], unknown, team), NullLogger.Instance);
        battle.Exited += stopped.SetResult;
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }
}

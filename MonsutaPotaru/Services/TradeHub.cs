namespace MonsutaPotaru.Services;

/// <summary>
/// Étape d'un échange en direct. <see cref="Open"/> : échange public qui attend un joueur (l'hôte accepte une des demandes
/// reçues, <see cref="TradeHub.AcceptJoin"/>).
/// </summary>
public enum TradeStage { Requested, Open, Choosing, Confirming, Trading, Done, Cancelled }

/// <summary>Où en est une demande pour rejoindre un échange public.</summary>
public enum TradeJoinStatus { Pending, Accepted, Refused }

/// <summary>
/// Demande d'un joueur pour rejoindre l'échange public <see cref="Session"/>, avec sa sauvegarde. La page du joueur suit
/// <see cref="TradeSession.Changed"/> de cette session : acceptée, elle y entre ; refusée, elle affiche <see cref="Notice"/>.
/// </summary>
public sealed class TradeJoinRequest(TradeSession session, TradeParty party, DateTime at)
{
    public TradeSession Session { get; } = session;
    public TradeParty Party { get; } = party;
    public DateTime At { get; } = at;
    public TradeJoinStatus Status { get; internal set; }
    /// <summary>Pourquoi la demande est tombée (« … a choisi un autre joueur. ») ; null si son auteur l'a annulée.</summary>
    public string? Notice { get; internal set; }
}

/// <summary>Un joueur dans un échange : compte, pseudo, sauvegarde.</summary>
public sealed record TradeParty(string UserId, string Pseudo, int SaveId, string SaveLabel);

/// <summary>
/// Un échange en cours entre deux joueurs connectés (<see cref="TradeHub"/>). Les deux pages s'abonnent à
/// <see cref="Changed"/> ; tout changement passe par le hub (verrou), jamais directement.
/// </summary>
public sealed class TradeSession(TradeParty first, TradeParty second, DateTime createdAt)
{
    public Guid Id { get; } = Guid.NewGuid();
    /// <summary>Celui qui a demandé l'échange.</summary>
    public TradeParty First { get; } = first;
    /// <summary>L'autre joueur ; pour un échange public encore ouvert, personne (<see cref="TradeHub.NoOne"/>).</summary>
    public TradeParty Second { get; internal set; } = second;
    public DateTime CreatedAt { get; } = createdAt;
    public DateTime ExpiresAt => CreatedAt + TradeHub.RequestLifetime;
    /// <summary>Échange fini dont celui-ci est la revanche (« Recommencer »), null pour une demande ordinaire.</summary>
    public Guid? RematchOf { get; internal init; }
    /// <summary>La demande a été acceptée : une fois l'échange fini (ou annulé en cours de route), on peut le recommencer.</summary>
    public bool Accepted { get; internal set; }
    /// <summary>
    /// Échange public, ou « Recommencer » d'un échange public : les deux joueurs n'ont pas besoin d'être amis (la paire de
    /// sauvegardes est quand même revérifiée, <see cref="TradeService.PublicPairAsync"/>).
    /// </summary>
    public bool IsPublic { get; internal init; }
    /// <summary>Échange public : jeux avec lesquels la sauvegarde de l'hôte échange (liste et demandes filtrées).</summary>
    public TradeFamily? PublicFamily { get; internal init; }
    /// <summary>Échange public : message de l'hôte (<see cref="TradeHub.PublicMessageLength"/> caractères au plus), ou null.</summary>
    public string? PublicMessage { get; internal init; }

    public TradeStage Stage { get; internal set; }
    /// <summary>Pokémon de <see cref="Second"/> que <see cref="First"/> veut recevoir (et l'inverse).</summary>
    public TradeCandidate? FirstWants { get; internal set; }
    public TradeCandidate? SecondWants { get; internal set; }
    public bool FirstConfirmed { get; internal set; }
    public bool SecondConfirmed { get; internal set; }
    /// <summary>Dernier événement à montrer aux deux (refus, annulation, échec) ; pour la fin, voir <see cref="Outcome"/>.</summary>
    public string? Notice { get; internal set; }
    public TradeOutcome? Outcome { get; internal set; }

    public bool IsOver => Stage is TradeStage.Done or TradeStage.Cancelled;
    public bool Involves(string userId) => First.UserId == userId || Second.UserId == userId;
    public bool IsFirst(string userId) => First.UserId == userId;
    public TradeParty Me(string userId) => IsFirst(userId) ? First : Second;
    public TradeParty Other(string userId) => IsFirst(userId) ? Second : First;
    public TradeCandidate? Wants(string userId) => IsFirst(userId) ? FirstWants : SecondWants;
    public TradeCandidate? WantedFromMe(string userId) => IsFirst(userId) ? SecondWants : FirstWants;
    public bool Confirmed(string userId) => IsFirst(userId) ? FirstConfirmed : SecondConfirmed;
    public bool OtherConfirmed(string userId) => IsFirst(userId) ? SecondConfirmed : FirstConfirmed;

    /// <summary>Quelque chose a changé : les pages se redessinent.</summary>
    public event Action? Changed;
    internal void Notify() => Changed?.Invoke();
}

/// <summary>
/// Échanges en direct (Multijoueurs → Échanges), en mémoire : un redémarrage du serveur les annule. Un joueur ne fait
/// qu'un échange à la fois. Une demande vaut <see cref="RequestLifetime"/>, tant que son auteur reste sur la page ; puis
/// chacun choisit le Pokémon de l'autre qu'il veut, les deux valident (un refus ramène au choix), et l'échange est fait
/// par la page du dernier à valider (<see cref="TradeService.ExecuteAsync"/>, résultat rendu par <see cref="Complete"/>).
/// </summary>
public sealed class TradeHub : IDisposable
{
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(10);
    /// <summary>Longueur maximale du message d'un échange public.</summary>
    public const int PublicMessageLength = 80;
    /// <summary>L'autre joueur d'un échange public tant que personne n'a été accepté.</summary>
    public static readonly TradeParty NoOne = new("", "", 0, "");

    private readonly Lock gate = new();
    private readonly List<TradeSession> sessions = [];
    private readonly List<TradeJoinRequest> joins = [];
    private readonly Timer expiry;
    private readonly TimeProvider time;
    private readonly PlayerBlocks? blocks;

    public TradeHub() : this(TimeProvider.System) { }

    /// <param name="blocks">Joueurs bloqués : échanges publics cachés et refusés entre eux (null dans un test : aucun).</param>
    public TradeHub(TimeProvider time, PlayerBlocks? blocks = null)
    {
        this.time = time;
        this.blocks = blocks;
        if (blocks is not null)
            blocks.Changed += () => PublicTradesChanged?.Invoke();
        expiry = new Timer(_ => ExpireRequests(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    /// <summary>Demandes reçues ou annulées pour ce compte (compteur du menu, liste de la page « Échanges »).</summary>
    public event Action<string>? RequestsChanged;

    /// <summary>Un échange public vient d'ouvrir, d'être fermé ou de trouver son joueur : les pages relisent <see cref="PublicTrades"/>.</summary>
    public event Action? PublicTradesChanged;

    /// <summary>L'un des deux a bloqué l'autre (<see cref="PlayerBlocks"/>).</summary>
    private bool Blocked(string a, string b) => blocks?.Between(a, b) == true;

    /// <summary>Échange en cours de ce joueur (demande comprise), s'il en a un.</summary>
    public TradeSession? Active(string userId)
    {
        lock (gate)
            return sessions.FirstOrDefault(s => !s.IsOver && s.Involves(userId) && (s.Stage != TradeStage.Requested || s.IsFirst(userId)));
    }

    /// <summary>Demandes d'échange reçues, en attente de réponse.</summary>
    public List<TradeSession> Incoming(string userId)
    {
        lock (gate)
            return sessions.Where(s => s.Stage == TradeStage.Requested && s.Second.UserId == userId).ToList();
    }

    /// <summary>Envoie une demande d'échange (l'appelant a vérifié l'amitié et les sauvegardes).</summary>
    public (TradeSession? Session, string Message) Request(TradeParty first, TradeParty second) => Create(first, second, null, false);

    /// <summary>
    /// « Recommencer » : nouvelle demande au même ami, entre les mêmes sauvegardes (l'appelant a revérifié l'amitié et la
    /// paire, <see cref="TradeService.SavePairsAsync"/>), après un échange accepté puis fini ou annulé. Si l'ami a déjà
    /// proposé de recommencer celui-ci, sa demande est acceptée à la place (message vide).
    /// </summary>
    public (TradeSession? Session, string Message) Rematch(TradeSession previous, TradeParty first, TradeParty second)
    {
        TradeSession? offer;
        lock (gate)
        {
            if (!previous.IsOver || !previous.Accepted || !previous.Involves(first.UserId) || previous.Other(first.UserId).UserId != second.UserId)
                return (null, "Cet échange ne peut pas être recommencé : propose un nouvel échange.");
            offer = OfferLocked(previous, first.UserId);
        }
        if (offer is null)
            return Create(first, second, previous.Id, previous.IsPublic);
        return Accept(offer, first.UserId) is { } error ? (null, error) : (offer, "");
    }

    /// <summary>Proposition de l'autre joueur de recommencer cet échange fini, adressée à ce joueur et pas encore acceptée.</summary>
    public TradeSession? RematchOffer(TradeSession previous, string userId)
    {
        lock (gate)
            return OfferLocked(previous, userId);
    }

    private TradeSession? OfferLocked(TradeSession previous, string userId) =>
        sessions.FirstOrDefault(s => s.Stage == TradeStage.Requested && s.RematchOf == previous.Id && s.Second.UserId == userId);

    private (TradeSession? Session, string Message) Create(TradeParty first, TradeParty second, Guid? rematchOf, bool isPublic)
    {
        TradeSession session;
        lock (gate)
        {
            if (Busy(first.UserId))
                return (null, "Tu as déjà un échange en cours.");
            // Joueur bloqué : les mots d'un joueur occupé, pour ne pas dire qu'il l'a été
            if (Blocked(first.UserId, second.UserId) || sessions.Any(s => !s.IsOver && s.Stage != TradeStage.Requested && s.Involves(second.UserId)))
                return (null, $"{second.Pseudo} est déjà en train d'échanger : réessaie plus tard.");
            session = new TradeSession(first, second, time.GetUtcNow().UtcDateTime) { RematchOf = rematchOf, IsPublic = isPublic };
            sessions.Add(session);
        }
        RequestsChanged?.Invoke(second.UserId);
        return (session, $"Demande envoyée à {second.Pseudo} : en attente de sa réponse.");
    }

    /// <summary>Un échange en cours (demande envoyée et échange public ouvert compris), ou une demande pour en rejoindre un.</summary>
    private bool Busy(string userId) =>
        sessions.Any(s => !s.IsOver && s.Involves(userId) && (s.Stage != TradeStage.Requested || s.IsFirst(userId)))
        || joins.Exists(j => j.Party.UserId == userId);

    // ---------- Échanges publics ----------

    /// <summary>
    /// Ouvre un échange public : la sauvegarde de <paramref name="host"/> (l'appelant l'a relue sur le serveur, d'où
    /// <paramref name="family"/>) attend un joueur, sans limite de temps, tant que l'hôte reste sur la page.
    /// </summary>
    public (TradeSession? Session, string Message) OpenPublic(TradeParty host, TradeFamily family, string? note)
    {
        var text = new string([.. (note ?? "").Where(c => !char.IsControl(c))]).Trim();
        if (text.Length > PublicMessageLength)
            return (null, $"Ton message dépasse {PublicMessageLength} caractères : raccourcis-le.");
        TradeSession session;
        lock (gate)
        {
            if (Busy(host.UserId))
                return (null, "Tu as déjà un échange en cours.");
            session = new TradeSession(host, NoOne, time.GetUtcNow().UtcDateTime)
            {
                Stage = TradeStage.Open, IsPublic = true, PublicFamily = family, PublicMessage = text.Length == 0 ? null : text,
            };
            sessions.Add(session);
        }
        PublicTradesChanged?.Invoke();
        return (session, "Ton échange public est ouvert : attends qu'un joueur demande à échanger avec toi.");
    }

    /// <summary>Échanges publics ouverts, sauf le sien et ceux d'un joueur bloqué (dans un sens ou l'autre), les plus anciens d'abord (la page garde ceux de ses jeux).</summary>
    public List<TradeSession> PublicTrades(string userId)
    {
        lock (gate)
            return [.. sessions.Where(s => s.Stage == TradeStage.Open && s.First.UserId != userId && !Blocked(s.First.UserId, userId)).OrderBy(s => s.CreatedAt)];
    }

    /// <summary>
    /// Demande à rejoindre un échange public avec la sauvegarde de <paramref name="joiner"/> (relue sur le serveur par
    /// l'appelant, d'où <paramref name="family"/>) ; l'hôte l'accepte ou la refuse.
    /// </summary>
    public (TradeJoinRequest? Request, string Message) RequestJoin(TradeSession session, TradeParty joiner, TradeFamily family)
    {
        TradeJoinRequest request;
        lock (gate)
        {
            if (session.Stage != TradeStage.Open || Blocked(session.First.UserId, joiner.UserId))
                return (null, "Cet échange public n'est plus ouvert.");
            if (session.IsFirst(joiner.UserId))
                return (null, "C'est ton propre échange public.");
            if (session.PublicFamily is not { } hostFamily || !family.CanTradeWith(hostFamily))
                return (null, $"Ta sauvegarde « {joiner.SaveLabel} » ne peut pas échanger avec celle de {session.First.Pseudo}.");
            if (Busy(joiner.UserId))
                return (null, "Tu as déjà un échange en cours.");
            request = new TradeJoinRequest(session, joiner, time.GetUtcNow().UtcDateTime);
            joins.Add(request);
        }
        session.Notify();
        return (request, $"Demande envoyée à {session.First.Pseudo} : en attente de sa réponse.");
    }

    /// <summary>Demandes reçues par un échange public ouvert, les plus anciennes d'abord.</summary>
    public List<TradeJoinRequest> JoinRequests(TradeSession session)
    {
        lock (gate)
            return [.. joins.Where(j => j.Session == session).OrderBy(j => j.At)];
    }

    /// <summary>Demande de ce joueur pour rejoindre un échange public, en attente de réponse, s'il en a une.</summary>
    public TradeJoinRequest? PendingJoin(string userId)
    {
        lock (gate)
            return joins.Find(j => j.Party.UserId == userId);
    }

    /// <summary>L'hôte accepte une demande : on passe au choix des Pokémon ; les autres demandes tombent.</summary>
    public string? AcceptJoin(TradeJoinRequest request, string hostId)
    {
        var session = request.Session;
        lock (gate)
        {
            if (request.Status != TradeJoinStatus.Pending || session.Stage != TradeStage.Open || !session.IsFirst(hostId))
                return "Cette demande n'est plus valable.";
            session.Second = request.Party;
            session.Stage = TradeStage.Choosing;
            session.Accepted = true;
            session.Notice = null;
            request.Status = TradeJoinStatus.Accepted;
            DropJoinsLocked(session, $"{session.First.Pseudo} a choisi un autre joueur.");
        }
        session.Notify();
        PublicTradesChanged?.Invoke();
        return null;
    }

    /// <summary>L'hôte refuse une demande : l'échange public reste ouvert.</summary>
    public void RefuseJoin(TradeJoinRequest request, string hostId)
    {
        lock (gate)
        {
            if (request.Status != TradeJoinStatus.Pending || !request.Session.IsFirst(hostId))
                return;
            request.Status = TradeJoinStatus.Refused;
            request.Notice = $"{request.Session.First.Pseudo} a refusé ta demande.";
            joins.Remove(request);
        }
        request.Session.Notify();
    }

    /// <summary>Son auteur annule sa demande (bouton, page quittée).</summary>
    public void WithdrawJoin(TradeJoinRequest request, string userId)
    {
        lock (gate)
        {
            if (request.Status != TradeJoinStatus.Pending || request.Party.UserId != userId)
                return;
            request.Status = TradeJoinStatus.Refused;
            joins.Remove(request);
        }
        request.Session.Notify();
    }

    /// <summary>Fait tomber les demandes encore en attente de cet échange public, avec la raison.</summary>
    private void DropJoinsLocked(TradeSession session, string notice)
    {
        foreach (var other in joins.Where(j => j.Session == session && j.Status == TradeJoinStatus.Pending))
        {
            other.Status = TradeJoinStatus.Refused;
            other.Notice = notice;
        }
        joins.RemoveAll(j => j.Session == session);
    }

    /// <summary>Accepte une demande reçue : les autres demandes reçues restent, mais on ne peut plus en accepter.</summary>
    public string? Accept(TradeSession session, string userId)
    {
        lock (gate)
        {
            if (session.Stage != TradeStage.Requested || session.Second.UserId != userId)
                return "Cette demande n'est plus valable.";
            if (Busy(userId))
                return "Tu as déjà un échange en cours.";
            session.Stage = TradeStage.Choosing;
            session.Accepted = true;
            session.Notice = null;
        }
        session.Notify();
        RequestsChanged?.Invoke(userId);
        return null;
    }

    /// <summary>Choix du Pokémon de l'autre qu'on veut recevoir ; quand les deux ont choisi, place à la validation.</summary>
    public void Choose(TradeSession session, string userId, TradeCandidate wanted)
    {
        lock (gate)
        {
            if (session.Stage is not (TradeStage.Choosing or TradeStage.Confirming) || !session.Involves(userId))
                return;
            if (session.IsFirst(userId))
                session.FirstWants = wanted;
            else
                session.SecondWants = wanted;
            session.FirstConfirmed = session.SecondConfirmed = false;
            session.Stage = session.FirstWants is not null && session.SecondWants is not null ? TradeStage.Confirming : TradeStage.Choosing;
            session.Notice = null;
        }
        session.Notify();
    }

    /// <summary>
    /// Validation (ou refus, qui ramène les deux au choix). Vrai quand l'appelant est le second à valider : c'est à lui de
    /// faire l'échange, puis de rendre le résultat par <see cref="Complete"/>. Une validation porte sur l'offre que la page
    /// affichait (<paramref name="seenWants"/> reçu, <paramref name="seenGives"/> donné) : si l'autre a choisi un autre
    /// Pokémon pendant le clic, elle est ignorée (la page montre la nouvelle offre, à valider de nouveau).
    /// </summary>
    public bool Confirm(TradeSession session, string userId, bool accept, TradeCandidate? seenWants, TradeCandidate? seenGives)
    {
        bool execute = false;
        lock (gate)
        {
            if (session.Stage != TradeStage.Confirming || !session.Involves(userId))
                return false;
            if (accept && (!Equals(session.Wants(userId), seenWants) || !Equals(session.WantedFromMe(userId), seenGives)))
                return false;
            if (!accept)
            {
                session.Stage = TradeStage.Choosing;
                session.FirstWants = session.SecondWants = null;
                session.FirstConfirmed = session.SecondConfirmed = false;
                session.Notice = $"{session.Me(userId).Pseudo} a refusé l'échange : choisissez de nouveau.";
            }
            else
            {
                if (session.IsFirst(userId))
                    session.FirstConfirmed = true;
                else
                    session.SecondConfirmed = true;
                if (session.FirstConfirmed && session.SecondConfirmed)
                {
                    session.Stage = TradeStage.Trading;
                    execute = true;
                }
            }
        }
        session.Notify();
        return execute;
    }

    /// <summary>Résultat de l'échange : terminé, ou retour au choix (un Pokémon a changé...), ou annulé.</summary>
    public void Complete(TradeSession session, TradeOutcome outcome)
    {
        lock (gate)
        {
            if (session.Stage != TradeStage.Trading)
                return;
            if (outcome.Ok)
            {
                session.Stage = TradeStage.Done;
                session.Outcome = outcome;
            }
            else if (outcome.Retry)
            {
                session.Stage = TradeStage.Choosing;
                session.FirstWants = session.SecondWants = null;
                session.FirstConfirmed = session.SecondConfirmed = false;
                session.Notice = outcome.FirstMessage;
            }
            else
            {
                session.Stage = TradeStage.Cancelled;
                session.Notice = outcome.FirstMessage;
            }
            Forget(session);
        }
        session.Notify();
    }

    /// <summary>
    /// Annule (bouton « Annuler », page quittée, demande refusée, échange public fermé) ; sans effet sur un échange fini ou
    /// en cours d'écriture.
    /// </summary>
    public void Cancel(TradeSession session, string userId, string? reason = null)
    {
        bool wasOpen;
        lock (gate)
        {
            if (session.IsOver || session.Stage == TradeStage.Trading || !session.Involves(userId) || userId.Length == 0)
                return;
            wasOpen = session.Stage == TradeStage.Open;
            if (wasOpen)
                DropJoinsLocked(session, $"{session.First.Pseudo} a fermé son échange public.");
            var refused = session.Stage == TradeStage.Requested && !session.IsFirst(userId);
            session.Stage = TradeStage.Cancelled;
            session.Notice = reason ?? (refused ? $"{session.Me(userId).Pseudo} a refusé la demande d'échange."
                : $"{session.Me(userId).Pseudo} a annulé l'échange.");
            Forget(session);
        }
        session.Notify();
        if (wasOpen)
            PublicTradesChanged?.Invoke();
        else
            RequestsChanged?.Invoke(session.Second.UserId);
    }

    /// <summary>Demandes restées sans réponse trop longtemps : annulées.</summary>
    public void ExpireRequests()
    {
        List<TradeSession> expired;
        var now = time.GetUtcNow().UtcDateTime;
        lock (gate)
        {
            expired = sessions.Where(s => s.Stage == TradeStage.Requested && s.ExpiresAt <= now).ToList();
            foreach (var s in expired)
            {
                s.Stage = TradeStage.Cancelled;
                s.Notice = $"{s.Second.Pseudo} n'a pas répondu à temps : la demande a expiré.";
                Forget(s);
            }
        }
        foreach (var s in expired)
        {
            s.Notify();
            RequestsChanged?.Invoke(s.Second.UserId);
        }
    }

    private void Forget(TradeSession session) => sessions.Remove(session); // les pages gardent leur référence pour le message de fin

    public void Dispose() => expiry.Dispose();
}

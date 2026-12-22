using System.Security.Cryptography;

namespace MonsutaPotaru.Services;

/// <summary>Étape d'une partie d'échecs en direct.</summary>
public enum ChessStage { Requested, TeamChoice, Playing, Done, Cancelled }

/// <summary>Un joueur d'une partie : compte (ou identifiant d'invité, <see cref="ChessHub.NewGuestId"/>) et pseudo.</summary>
public sealed record ChessParty(string UserId, string Pseudo);

/// <summary>
/// Rythme d'une partie : temps par coup (choisi par l'hôte parmi <see cref="MoveSeconds"/>) et durée des animations du
/// plateau (echecs.js, qui reçoit ces valeurs) : le temps du joueur suivant ne court qu'après elles (<see cref="Playback"/>).
/// </summary>
public static class ChessTiming
{
    public static readonly IReadOnlyList<int> MoveSeconds = [30, 60, 120, 300, 600];
    public const int DefaultMoveSeconds = 120;

    /// <summary>Marche d'une case.</summary>
    public static readonly TimeSpan WalkPerSquare = TimeSpan.FromMilliseconds(350);
    /// <summary>Attaque et blessure (la marche du Pokémon mangé vers les K.O. est comptée à part).</summary>
    public static readonly TimeSpan Strike = TimeSpan.FromMilliseconds(1600);
    /// <summary>Marge (le réseau, la page qui lance l'animation).</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Durée de l'animation d'un coup : la marche de la pièce, l'attaque, la marche du Pokémon mangé jusqu'aux K.O., et
    /// l'échange du pion au bout avec le Pokémon K.O. qui revient (les deux marchent en même temps : la plus longue).
    /// </summary>
    public static TimeSpan Playback(ChessStep step)
    {
        var after = step.After;
        double squares = step.Squares;
        if (step.CapturedId is { } victim)
        {
            var (color, index) = KoPlace(after, victim);
            if (index >= 0)
                squares += KoWalkSquares(step.CapturedSquare, color, index);
        }
        var (side, pawnIndex) = step.RevivedId is null ? (ChessColor.White, -1) : KoPlace(after, step.UnitId);
        if (pawnIndex >= 0)
        {
            // Le revenu part de sa place d'avant le coup, inconnue ici : la plus longue des places possibles (il y en a
            // autant qu'après le coup, le pion ayant pris la sienne)
            var count = (side == ChessColor.White ? after.WhiteKo : after.BlackKo).Count;
            squares += Math.Max(KoWalkSquares(step.Move.To, side, pawnIndex),
                Enumerable.Range(0, count).Max(i => KoWalkSquares(step.Move.To, side, i)));
        }
        return WalkPerSquare * squares + (step.CapturedId is null ? TimeSpan.Zero : Strike) + Margin;
    }

    /// <summary>Camp et place d'un Pokémon chez les K.O. (place -1 : il n'y est pas, le roi mangé par exemple).</summary>
    private static (ChessColor Color, int Index) KoPlace(ChessPosition position, int id) =>
        position.WhiteKo.Contains(id) ? (ChessColor.White, position.WhiteKo.ToList().IndexOf(id))
            : (ChessColor.Black, position.BlackKo.ToList().IndexOf(id));

    // Géométrie du plateau, en pixels : la même que wwwroot/js/echecs.js (cases de 32, cadre de 10, espace de 8, panneaux
    // de deux colonnes de huit places)
    private const int Sq = 32, Border = 10, Gap = 8, KoRows = 8, KoCols = 2;
    private const int Panel = KoCols * Sq, Frame = 8 * Sq + 2 * Border, Width = Panel + Gap + Frame + Gap + Panel, BoardX = Panel + Gap;

    /// <summary>
    /// Cases parcourues par un Pokémon qui va de cette case à cette place des K.O. de son camp, du côté du joueur qui a
    /// la plus longue marche (le plateau est retourné pour les noirs : la place n'est pas à la même hauteur).
    /// </summary>
    public static double KoWalkSquares(int square, ChessColor color, int index) =>
        Math.Max(KoRoutePixels(square, index, flip: false, mine: color == ChessColor.White),
            KoRoutePixels(square, index, flip: true, mine: color == ChessColor.Black)) / Sq;

    /// <summary>
    /// Longueur du chemin de koRoute (echecs.js) : demi-case vers la ligne entre deux rangées, cette ligne jusqu'à
    /// l'espace entre le plateau et le panneau, cet espace jusqu'à la ligne voisine de la place, puis la place.
    /// </summary>
    internal static double KoRoutePixels(int square, int index, bool flip, bool mine)
    {
        int rank = square >> 3, file = square & 7;
        int col = flip ? 7 - file : file, row = flip ? rank : 7 - rank;
        int slotRow = index % KoRows, slotCol = index / KoRows % KoCols;
        double startX = BoardX + Border + col * Sq + Sq / 2.0;
        double slotX = (mine ? Width - Panel : 0) + slotCol * Sq + Sq / 2.0;
        double gapX = mine ? BoardX + Frame + Gap / 2.0 : Panel + Gap / 2.0;
        int line1 = slotRow >= row ? row + 1 : row;
        int line2 = line1;
        if (slotRow > row)
            line2 = slotRow;
        else if (slotRow < row)
            line2 = slotRow + 1;
        return Sq / 2.0 + Math.Abs(gapX - startX) + Math.Abs(line2 - line1) * Sq + Math.Abs(slotX - gapX) + Sq / 2.0;
    }

    /// <summary>« 30 s », « 2 min ».</summary>
    public static string Label(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";
}

/// <summary>
/// Une partie (<see cref="ChessHub"/>) : l'hôte (<see cref="Host"/>, qui a invité un ami ou créé une partie publique) joue
/// les blancs, son adversaire (<see cref="Guest"/>) les noirs ; pour une revanche, les couleurs s'inversent : celui qui
/// invite (<see cref="Inviter"/>) peut alors être l'adversaire. Une partie à code (<see cref="Code"/>) n'a pas encore
/// d'adversaire tant que personne n'a saisi son code (ou, publique, ne l'a choisie dans la liste). Les deux pages s'abonnent à <see cref="Changed"/> et lisent la partie
/// par les méthodes de la session (verrou : l'autre joueur et le minuteur la changent sur d'autres fils).
/// </summary>
public sealed class ChessSession(ChessParty host, ChessParty guest, int moveSeconds, DateTime createdAt, string? code = null,
    bool isPublic = false)
{
    internal readonly object Gate = new();

    public Guid Id { get; } = Guid.NewGuid();
    public ChessParty Host { get; } = host;
    /// <summary>L'adversaire ; pour une partie à code, personne (identifiant vide) jusqu'à ce qu'on la rejoigne.</summary>
    public ChessParty Guest { get; internal set; } = guest;
    /// <summary>Code d'une partie créée par « Créer une partie » (8 caractères, <see cref="ChessHub.CodeAlphabet"/>) ; null pour une invitation.</summary>
    public string? Code { get; } = code;
    public bool HasCode => Code is not null;
    /// <summary>
    /// Partie publique : dans la liste « Parties publiques » des joueurs connectés (<see cref="ChessHub.PublicGames"/>)
    /// tant que personne ne l'a rejointe ; privée (faux) : seulement par son code. Une invitation à un ami n'est jamais publique.
    /// </summary>
    public bool IsPublic { get; } = isPublic && code is not null;
    /// <summary>Temps pour jouer un coup, en secondes (choisi par l'hôte).</summary>
    public int MoveSeconds { get; } = moveSeconds;
    public DateTime CreatedAt { get; } = createdAt;
    public DateTime ExpiresAt => CreatedAt + ChessHub.RequestLifetime;
    /// <summary>Partie finie dont celle-ci est la revanche (« Recommencer »), null pour une invitation ordinaire.</summary>
    public Guid? RematchOf { get; internal init; }
    /// <summary>Revanche proposée par celui qui avait les blancs : il prend les noirs (<see cref="Guest"/>) et c'est lui qui invite.</summary>
    internal bool InvitedByGuest { get; init; }
    /// <summary>Celui qui a invité (ou créé la partie publique) : l'hôte, sauf pour une revanche proposée par les anciens blancs.</summary>
    public ChessParty Inviter => InvitedByGuest ? Guest : Host;
    /// <summary>Celui qui reçoit l'invitation.</summary>
    public ChessParty Invitee => InvitedByGuest ? Host : Guest;
    public bool IsInviter(string userId) => Inviter.UserId == userId;
    /// <summary>L'invitation a été acceptée (ou le code saisi) : une fois la partie finie (ou annulée en cours de route), on peut la recommencer.</summary>
    public bool Accepted { get; internal set; }

    public ChessStage Stage { get; internal set; }
    /// <summary>Dernier événement à montrer aux deux (refus, annulation, abandon, temps écoulé).</summary>
    public string? Notice { get; internal set; }

    internal string? HostTeam, GuestTeam;
    // Même équipe prise par les deux : chacun décide en secret de la garder ou d'en changer (demandé le 2026-11-25 : avant,
    // l'autre voyait qui la gardait et pouvait choisir une équipe contre elle) ; rien n'est dévoilé avant les deux décisions.
    // Ensuite, celui qui l'a gardée (HostKept / GuestKept) attend que l'autre rechoisisse.
    internal ChessSameDecision HostDecision, GuestDecision;
    internal bool HostKept, GuestKept;
    internal ChessGame? Game;
    internal DateTime? Deadline;

    public bool IsOver => Stage is ChessStage.Done or ChessStage.Cancelled;
    public bool Involves(string userId) => userId.Length > 0 && (Host.UserId == userId || Guest.UserId == userId);
    public bool IsHost(string userId) => Host.UserId == userId;
    public ChessParty Me(string userId) => IsHost(userId) ? Host : Guest;
    public ChessParty Other(string userId) => IsHost(userId) ? Guest : Host;
    public ChessColor ColorOf(string userId) => IsHost(userId) ? ChessColor.White : ChessColor.Black;
    public ChessParty Player(ChessColor color) => color == ChessColor.White ? Host : Guest;

    /// <summary>Équipe choisie par ce joueur (null : pas encore).</summary>
    public ChessTeam? TeamOf(string userId)
    {
        lock (Gate)
            return ChessTeams.Find(IsHost(userId) ? HostTeam : GuestTeam);
    }

    /// <summary>
    /// Le choix des équipes vu par ce joueur : la sienne, et de l'autre seulement s'il a choisi (pas laquelle), sauf s'ils
    /// ont pris la même (<see cref="ChessTeamChoice.Same"/>) : à chacun de la garder ou d'en changer, sans savoir ce que
    /// fait l'autre ; puis ce qu'ont donné les deux décisions (<see cref="ChessTeamChoice.OtherKept"/>,
    /// <see cref="ChessTeamChoice.OtherChanging"/>).
    /// </summary>
    public ChessTeamChoice TeamChoice(string userId)
    {
        lock (Gate)
        {
            var isHost = IsHost(userId);
            var (mine, theirs) = isHost ? (HostTeam, GuestTeam) : (GuestTeam, HostTeam);
            var (iKept, otherKept) = isHost ? (HostKept, GuestKept) : (GuestKept, HostKept);
            var same = Stage == ChessStage.TeamChoice && mine is not null && mine == theirs ? ChessTeams.Find(mine) : null;
            return new ChessTeamChoice(ChessTeams.Find(mine), theirs is not null, same, isHost ? HostDecision : GuestDecision,
                mine is null && otherKept ? ChessTeams.Find(theirs) : null, iKept && theirs is null);
        }
    }

    /// <summary>La partie a commencé avec la même équipe des deux côtés (gardée par les deux) : les noirs sont chromatiques.</summary>
    public bool SameTeams
    {
        get
        {
            lock (Gate)
                return Game?.SameTeams == true;
        }
    }

    /// <summary>Les coups joués, à partir du n° <paramref name="from"/> (la page les anime un à un).</summary>
    public IReadOnlyList<ChessStep> Steps(int from)
    {
        lock (Gate)
            return Game is null || from >= Game.Steps.Count ? [] : [.. Game.Steps.Skip(from)];
    }

    public ChessSnapshot Snapshot(string userId)
    {
        lock (Gate)
        {
            var game = Game;
            var color = ColorOf(userId);
            return new ChessSnapshot(Stage, game?.Steps.Count ?? 0, game?.Turn, game is not null && !game.IsOver && game.Turn == color,
                game?.BonusSquare, Deadline, game?.Winner, game?.End ?? ChessEnd.None, game?.Position(), Notice, game?.CanPass ?? false);
        }
    }

    /// <summary>Toutes les pièces de la partie (numéro → Pokémon), pour le plateau et la fenêtre « Pièces ».</summary>
    public IReadOnlyList<ChessUnit> Units()
    {
        lock (Gate)
            return Game is null ? [] : [.. Game.Units.OrderBy(u => u.Id)];
    }

    /// <summary>
    /// Ce que la pièce de cette case peut faire, si c'est une pièce de ce joueur (sinon rien) ; pendant le tour adverse,
    /// un aperçu : ses cadres et ses croix, mais ni cases ni échange de pion (rien ne peut s'y jouer : demandé par
    /// l'utilisateur, 2026-11-23 ; <see cref="ChessHub.Play"/> revérifie le tour).
    /// </summary>
    public ChessOptions Options(string userId, int square)
    {
        lock (Gate)
        {
            if (Game is not { } game || Stage != ChessStage.Playing || game.At(square)?.Color != ColorOf(userId))
                return ChessOptions.None;
            var myTurn = game.Turn == ColorOf(userId);
            return new ChessOptions(myTurn ? game.Targets(square) : [], game.Blocked(square), myTurn ? game.SwapsFrom(square) : [],
                game.Matchups(square));
        }
    }

    /// <summary>
    /// Une pièce de l'autre joueur, regardée par celui-ci (demandé le 2026-11-25) : ses pièces à lui auxquelles elle est
    /// super efficace (en danger) ou qui lui résistent, sur tout le plateau, d'après les types seulement (ni cases, ni
    /// prises). Rien si la case n'a pas de pièce adverse (case venue du navigateur).
    /// </summary>
    public ChessOptions Threats(string userId, int square)
    {
        lock (Gate)
        {
            if (Game is not { } game || Stage != ChessStage.Playing || !Involves(userId) || game.At(square) is not { } unit
                || unit.Color == ColorOf(userId))
                return ChessOptions.None;
            return ChessOptions.None with { Matchups = game.Matchups(square) };
        }
    }

    /// <summary>La pièce de cette case (null : case vide, ou partie pas commencée).</summary>
    public ChessUnit? At(int square)
    {
        lock (Gate)
            return Game?.At(square);
    }

    /// <summary>Quelque chose a changé : les pages se redessinent.</summary>
    public event Action? Changed;
    internal void Notify() => Changed?.Invoke();
}

/// <summary>
/// Ce qu'une page montre d'une partie, à un instant (copie : la partie change sur un autre fil). <see cref="CanPass"/> :
/// le tour bonus en cours peut être passé (pas quand le roi de celui qui rejoue est en échec).
/// </summary>
public sealed record ChessSnapshot(
    ChessStage Stage, int StepCount, ChessColor? Turn, bool MyTurn, int? BonusSquare, DateTime? Deadline, ChessColor? Winner,
    ChessEnd End, ChessPosition? Position, string? Notice, bool CanPass);

/// <summary>Décision d'un joueur quand les deux ont pris la même équipe (secrète jusqu'à celle de l'autre).</summary>
public enum ChessSameDecision { None, Keep, Change }

/// <summary>
/// Le choix des équipes vu par un joueur : la sienne (<see cref="Mine"/>), si l'autre a choisi (sans dire laquelle), la
/// même équipe prise par les deux (<see cref="Same"/> : chacun la garde ou en change ; on ne voit que sa propre décision,
/// <see cref="MyDecision"/>). Une fois les deux décidés : l'équipe que l'autre a gardée pendant que je rechoisis
/// (<see cref="OtherKept"/> ; la reprendre lance la partie), ou l'autre qui rechoisit pendant que je garde la mienne
/// (<see cref="OtherChanging"/>).
/// </summary>
public sealed record ChessTeamChoice(ChessTeam? Mine, bool OtherChose, ChessTeam? Same, ChessSameDecision MyDecision,
    ChessTeam? OtherKept, bool OtherChanging);

/// <summary>
/// Ce que peut faire la pièce choisie : ses cases, les pièces qu'elle atteint sans pouvoir les manger, ses échanges avec un
/// K.O., et les pièces adverses qui lui sont faibles ou lui résistent (<see cref="Matchups"/>, tout le plateau).
/// </summary>
public sealed record ChessOptions(IReadOnlyList<ChessTarget> Targets, IReadOnlyList<ChessBlocked> Blocked, IReadOnlyList<int> Swaps,
    IReadOnlyList<ChessMatchup> Matchups)
{
    public static readonly ChessOptions None = new([], [], [], []);
    public bool Any => Targets.Count > 0 || Swaps.Count > 0;
}

/// <summary>
/// Parties d'échecs Pokémon en direct (Mini-jeux → Échecs), en mémoire : un redémarrage du serveur les arrête. Un joueur
/// ne joue qu'une partie à la fois. Une invitation (à un ami) ou une partie à code (rejointe par son code, avec ou sans
/// compte ; publique, aussi depuis la liste des parties publiques, avec un compte) vaut <see cref="RequestLifetime"/>, tant que son auteur reste sur la page ; puis chacun choisit une équipe sans
/// voir celle de l'autre (la même : chacun la garde ou en change, <see cref="KeepTeam"/>), et la partie commence. Chaque coup est vérifié ici
/// (<see cref="ChessGame"/>) ; un joueur qui ne joue pas dans le temps choisi par l'hôte perd (<see cref="Tick"/>), comme
/// celui qui abandonne ou quitte la page.
/// </summary>
public sealed class ChessHub : IDisposable
{
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Longueur du code d'une partie publique.</summary>
    public const int CodeLength = 8;

    /// <summary>Caractères des codes : sans 0, O, 1, I ni L, qui se confondent à la lecture (31 caractères : 31⁸ codes).</summary>
    public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Longueur permise du pseudo d'un invité sans compte.</summary>
    public const int GuestNameMin = 2, GuestNameMax = 20;

    /// <summary>Préfixe des identifiants d'invités sans compte (jamais celui d'un compte : ceux-ci sont des GUID).</summary>
    public const string GuestIdPrefix = "invite-";

    private const string AlreadyPlaying = "Tu as déjà une partie en cours.";
    private const string NoTeamExpected = "Cette partie n'attend plus d'équipe.";

    private readonly Lock gate = new();
    private readonly List<ChessSession> sessions = [];
    private readonly Timer? timer;
    private readonly TimeProvider time;
    private readonly PlayerBlocks? blocks;

    public ChessHub() : this(TimeProvider.System) { }

    /// <param name="ticking">Faux pour les tests : <see cref="Tick"/> est alors appelé à la main.</param>
    /// <param name="blocks">Joueurs bloqués : parties publiques cachées et parties refusées entre eux (null dans un test : aucun).</param>
    public ChessHub(TimeProvider time, bool ticking = true, PlayerBlocks? blocks = null)
    {
        this.time = time;
        this.blocks = blocks;
        if (blocks is not null)
            blocks.Changed += () => PublicGamesChanged?.Invoke();
        if (ticking)
            timer = new Timer(_ => Tick(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    /// <summary>Invitations reçues ou annulées pour ce compte (pastille du menu, liste de la page).</summary>
    public event Action<string>? RequestsChanged;

    /// <summary>La liste des parties publiques a changé (créée, rejointe, annulée, expirée) : les pages la relisent.</summary>
    public event Action? PublicGamesChanged;

    /// <summary>Partie terminée (victoire, défaite ou nulle) : pour les statistiques.</summary>
    public event Action<ChessSession>? Finished;

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>L'un des deux a bloqué l'autre (<see cref="PlayerBlocks"/>).</summary>
    private bool Blocked(string a, string b) => blocks?.Between(a, b) == true;

    /// <summary>Partie en cours de ce joueur (invitation envoyée comprise), s'il en a une.</summary>
    public ChessSession? Active(string userId)
    {
        lock (gate)
            return sessions.FirstOrDefault(s => !s.IsOver && s.Involves(userId) && (s.Stage != ChessStage.Requested || s.IsInviter(userId)));
    }

    /// <summary>Invitations reçues, en attente de réponse.</summary>
    public List<ChessSession> Incoming(string userId)
    {
        lock (gate)
            return sessions.Where(s => s.Stage == ChessStage.Requested && s.Invitee.UserId == userId).ToList();
    }

    /// <summary>
    /// Parties publiques qui attendent un adversaire (les plus anciennes d'abord), sauf celle de ce joueur et celles d'un
    /// joueur bloqué (dans un sens ou l'autre) : la liste « Parties publiques » de la page.
    /// </summary>
    public List<ChessSession> PublicGames(string userId)
    {
        lock (gate)
            return sessions.Where(s => s.Stage == ChessStage.Requested && s.IsPublic && !s.IsHost(userId) && !Blocked(s.Host.UserId, userId)).OrderBy(s => s.CreatedAt).ToList();
    }

    /// <summary>Identifiant d'un invité sans compte, tiré par le serveur pour la durée de sa page.</summary>
    public static string NewGuestId() => GuestIdPrefix + Guid.NewGuid().ToString("N");

    /// <summary>Code tel que saisi (minuscules, espaces, tirets) ramené à sa forme : « k7mp-q2xa » → « K7MPQ2XA ».</summary>
    public static string NormalizeCode(string? raw) =>
        new((raw ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());

    /// <summary>Code affiché en deux groupes : « K7MP Q2XA ».</summary>
    public static string FormatCode(string code) => code.Length == CodeLength ? $"{code[..4]} {code[4..]}" : code;

    /// <summary>
    /// Pseudo d'un invité sans compte (venu du navigateur) : 2 à 20 caractères, lettres, chiffres, espaces, tirets,
    /// apostrophes et points, pas de nom insultant. Rend le pseudo affiché (« Léo (invité) ») ou un message d'erreur.
    /// </summary>
    public static (string? Pseudo, string? Error) GuestPseudo(string? raw, NameFilter names)
    {
        var name = string.Join(' ', (raw ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (name.Length is < GuestNameMin or > GuestNameMax)
            return (null, $"Ton pseudo doit faire de {GuestNameMin} à {GuestNameMax} caractères.");
        if (!name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '\'' or '’' or '.'))
            return (null, "Ton pseudo ne peut contenir que des lettres, des chiffres, des espaces, des tirets, des apostrophes et des points.");
        if (names.IsBlocked(name))
            return (null, NameFilter.RefusedMessage);
        return ($"{name} (invité)", null);
    }

    private bool Busy(string userId) =>
        sessions.Any(s => !s.IsOver && s.Involves(userId) && (s.Stage != ChessStage.Requested || s.IsInviter(userId)));

    /// <summary>
    /// Invite un ami (l'appelant a vérifié l'amitié : la page ne propose que ses amis). Le temps par coup vient du
    /// navigateur : il doit être l'un de <see cref="ChessTiming.MoveSeconds"/>.
    /// </summary>
    public (ChessSession? Session, string Message) Request(ChessParty host, ChessParty guest, int moveSeconds)
    {
        if (!ChessTiming.MoveSeconds.Contains(moveSeconds))
            return (null, "Ce temps par coup n'est pas proposé.");
        if (host.UserId == guest.UserId)
            return (null, "Tu ne peux pas jouer contre toi-même.");
        ChessSession session;
        lock (gate)
        {
            if (Busy(host.UserId))
                return (null, AlreadyPlaying);
            // Joueur bloqué : les mots d'un joueur occupé, pour ne pas dire qu'il l'a été
            if (Blocked(host.UserId, guest.UserId) || sessions.Any(s => !s.IsOver && s.Stage != ChessStage.Requested && s.Involves(guest.UserId)))
                return (null, $"{guest.Pseudo} est déjà en train de jouer : réessaie plus tard.");
            session = new ChessSession(host, guest, moveSeconds, Now);
            sessions.Add(session);
        }
        RequestsChanged?.Invoke(guest.UserId);
        return (session, $"Invitation envoyée à {guest.Pseudo} : en attente de sa réponse.");
    }

    /// <summary>
    /// « Recommencer » : invite l'adversaire d'une partie acceptée puis finie ou annulée (ami, joueur d'une partie publique,
    /// invité sans compte), au même temps par coup ; les couleurs s'inversent (les noirs prennent les blancs) et les équipes
    /// se choisissent de nouveau. Si l'adversaire a déjà proposé de recommencer celle-ci, son invitation est acceptée à la
    /// place (message vide).
    /// </summary>
    public (ChessSession? Session, string Message) Rematch(ChessSession previous, string userId)
    {
        ChessSession? offer;
        ChessSession session;
        var other = previous.Other(userId);
        lock (gate)
        {
            if (!previous.IsOver || !previous.Accepted || !previous.Involves(userId) || other.UserId.Length == 0 || Blocked(userId, other.UserId))
                return (null, "Cette partie ne peut pas être recommencée : crée une nouvelle partie.");
            offer = OfferLocked(previous, userId);
            if (offer is null)
            {
                if (Busy(userId))
                    return (null, AlreadyPlaying);
                if (sessions.Any(s => !s.IsOver && s.Stage != ChessStage.Requested && s.Involves(other.UserId)))
                    return (null, $"{other.Pseudo} est déjà en train de jouer : réessaie plus tard.");
                session = new ChessSession(previous.Guest, previous.Host, previous.MoveSeconds, Now)
                {
                    RematchOf = previous.Id,
                    InvitedByGuest = previous.IsHost(userId),
                };
                sessions.Add(session);
            }
            else
                session = offer;
        }
        if (offer is not null)
            return Accept(offer, userId) is { } error ? (null, error) : (offer, "");
        RequestsChanged?.Invoke(other.UserId);
        return (session, $"Invitation envoyée à {other.Pseudo} : en attente de sa réponse.");
    }

    /// <summary>Proposition de l'adversaire de recommencer cette partie finie, adressée à ce joueur et pas encore acceptée.</summary>
    public ChessSession? RematchOffer(ChessSession previous, string userId)
    {
        lock (gate)
            return OfferLocked(previous, userId);
    }

    private ChessSession? OfferLocked(ChessSession previous, string userId) =>
        sessions.FirstOrDefault(s => s.Stage == ChessStage.Requested && s.RematchOf == previous.Id && s.Invitee.UserId == userId);

    /// <summary>
    /// « Créer une partie » : un code de <see cref="CodeLength"/> caractères, à donner à l'adversaire (avec ou sans
    /// compte), qui le saisit dans sa page (<see cref="JoinWithCode"/>) ; publique, elle est aussi dans la liste des
    /// parties publiques (<see cref="PublicGames"/>, <see cref="JoinPublic"/>). Le temps par coup vient du navigateur.
    /// </summary>
    public (ChessSession? Session, string Message) CreateWithCode(ChessParty host, int moveSeconds, bool isPublic)
    {
        if (!ChessTiming.MoveSeconds.Contains(moveSeconds))
            return (null, "Ce temps par coup n'est pas proposé.");
        ChessSession session;
        lock (gate)
        {
            if (Busy(host.UserId))
                return (null, AlreadyPlaying);
            string code;
            do
                code = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);
            while (sessions.Any(s => s.Code == code));
            session = new ChessSession(host, new ChessParty("", ""), moveSeconds, Now, code, isPublic);
            sessions.Add(session);
        }
        if (!isPublic)
            return (session, $"Partie privée créée : donne le code {FormatCode(session.Code!)} à ton adversaire.");
        PublicGamesChanged?.Invoke();
        return (session, $"Partie publique créée : elle est dans la liste des parties publiques ; tu peux aussi donner le code {FormatCode(session.Code!)}.");
    }

    /// <summary>
    /// Rejoint la partie de ce code, publique ou privée (saisi dans le navigateur : l'appelant limite les essais par
    /// adresse IP, <see cref="AccountLimiter.TryChessCode"/>) : les deux joueurs passent au choix de leur équipe.
    /// </summary>
    public (ChessSession? Session, string? Error) JoinWithCode(string? code, ChessParty player)
    {
        var key = NormalizeCode(code);
        if (key.Length != CodeLength)
            return (null, $"Le code a {CodeLength} caractères : vérifie-le.");
        ChessSession? found;
        lock (gate)
        {
            found = sessions.FirstOrDefault(s => s.Stage == ChessStage.Requested && s.Code == key);
            if (found is null || Blocked(found.Host.UserId, player.UserId))
                return (null, "Aucune partie n'attend avec ce code : vérifie-le, ou demande un nouveau code.");
            if (found.Host.UserId == player.UserId)
                return (null, "C'est ta propre partie : donne ce code à ton adversaire.");
            if (Busy(player.UserId))
                return (null, AlreadyPlaying);
            Seat(found, player);
        }
        return Joined(found);
    }

    /// <summary>
    /// Rejoint une partie publique choisie dans la liste (identifiant venu du navigateur : revérifié). Avec un compte
    /// seulement : un visiteur sans compte ne voit pas la liste, il rejoint par un code.
    /// </summary>
    public (ChessSession? Session, string? Error) JoinPublic(Guid sessionId, ChessParty player)
    {
        if (MiniGamePlay.AccountOrNull(player.UserId) is null)
            return (null, "Connecte-toi pour rejoindre une partie publique, ou saisis son code.");
        ChessSession? found;
        lock (gate)
        {
            found = sessions.FirstOrDefault(s => s.Id == sessionId && s.Stage == ChessStage.Requested && s.IsPublic);
            if (found is null || Blocked(found.Host.UserId, player.UserId))
                return (null, "Cette partie n'attend plus d'adversaire : quelqu'un l'a rejointe, ou elle a été annulée.");
            if (found.Host.UserId == player.UserId)
                return (null, "C'est ta propre partie.");
            if (Busy(player.UserId))
                return (null, AlreadyPlaying);
            Seat(found, player);
        }
        return Joined(found);
    }

    /// <summary>L'adversaire prend la place libre d'une partie à code (sous le verrou du hub).</summary>
    private static void Seat(ChessSession found, ChessParty player)
    {
        lock (found.Gate)
        {
            found.Guest = player;
            found.Stage = ChessStage.TeamChoice;
            found.Accepted = true;
            found.Notice = null;
        }
    }

    private (ChessSession? Session, string? Error) Joined(ChessSession found)
    {
        found.Notify();
        if (found.IsPublic)
            PublicGamesChanged?.Invoke();
        return (found, null);
    }

    /// <summary>Accepte une invitation reçue : les deux joueurs passent au choix de leur équipe.</summary>
    public string? Accept(ChessSession session, string userId)
    {
        lock (gate)
        {
            if (session.Stage != ChessStage.Requested || session.Invitee.UserId != userId)
                return "Cette invitation n'est plus valable.";
            if (Busy(userId))
                return AlreadyPlaying;
            session.Stage = ChessStage.TeamChoice;
            session.Accepted = true;
            session.Notice = null;
        }
        session.Notify();
        RequestsChanged?.Invoke(userId);
        return null;
    }

    /// <summary>
    /// Équipe choisie par ce joueur (identifiant venu du navigateur : revérifié), sans voir celle de l'autre (demandé par
    /// l'utilisateur, 2026-11-22 ; avant, celle de l'autre était grisée). Quand les deux sont choisies : différentes, la
    /// partie commence (aux blancs, l'hôte, de jouer) ; la même, chacun la garde ou en change en secret
    /// (<see cref="KeepTeam"/>, <see cref="ClearTeam"/>), sauf si l'autre l'avait déjà gardée : la partie commence.
    /// </summary>
    public string? ChooseTeam(ChessSession session, string userId, string teamId)
    {
        if (ChessTeams.Find(teamId) is not { } team)
            return "Cette équipe n'existe pas.";
        lock (session.Gate)
        {
            if (session.Stage != ChessStage.TeamChoice || !session.Involves(userId))
                return NoTeamExpected;
            var host = session.IsHost(userId);
            if ((host ? session.HostTeam : session.GuestTeam) is not null)
                return "Tu as déjà choisi ton équipe.";
            if (host)
                (session.HostTeam, session.HostKept) = (team.Id, false);
            else
                (session.GuestTeam, session.GuestKept) = (team.Id, false);
            (session.HostDecision, session.GuestDecision) = (ChessSameDecision.None, ChessSameDecision.None);
            var otherKept = host ? session.GuestKept : session.HostKept;
            // La même que celle que l'autre a gardée : il l'a déjà acceptée, la partie commence (sinon : chacun décide)
            if (session.HostTeam is not null && session.GuestTeam is not null && (session.HostTeam != session.GuestTeam || otherKept))
                Start(session);
        }
        session.Notify();
        return null;
    }

    /// <summary>
    /// Les deux ont pris la même équipe : ce joueur la garde, sans que l'autre le sache avant d'avoir décidé aussi. Les deux
    /// la gardent : la partie commence avec la même équipe des deux côtés (les noirs en chromatique). Message d'erreur, ou null.
    /// </summary>
    public string? KeepTeam(ChessSession session, string userId) => Decide(session, userId, ChessSameDecision.Keep);

    /// <summary>
    /// Décision secrète d'un joueur devant la même équipe ; quand les deux ont décidé : deux « garder », la partie
    /// commence ; sinon celui qui change rechoisit (les deux, s'ils changent tous les deux), l'autre garde la sienne.
    /// </summary>
    private string? Decide(ChessSession session, string userId, ChessSameDecision decision)
    {
        lock (session.Gate)
        {
            if (session.Stage != ChessStage.TeamChoice || !session.Involves(userId))
                return NoTeamExpected;
            if (session.HostTeam is null || session.HostTeam != session.GuestTeam)
                return $"{session.Other(userId).Pseudo} a changé d'équipe : vous n'avez plus la même.";
            var host = session.IsHost(userId);
            if ((host ? session.HostDecision : session.GuestDecision) != ChessSameDecision.None)
                return $"Tu as déjà décidé : attends la décision de {session.Other(userId).Pseudo}.";
            if (host)
                session.HostDecision = decision;
            else
                session.GuestDecision = decision;
            if (session.HostDecision != ChessSameDecision.None && session.GuestDecision != ChessSameDecision.None)
                Reveal(session);
        }
        session.Notify();
        return null;
    }

    /// <summary>Les deux ont décidé devant la même équipe : la partie commence, ou ceux qui changent rechoisissent.</summary>
    private void Reveal(ChessSession session)
    {
        if (session.HostDecision == ChessSameDecision.Keep && session.GuestDecision == ChessSameDecision.Keep)
        {
            Start(session);
            return;
        }
        session.HostKept = session.HostDecision == ChessSameDecision.Keep;
        session.GuestKept = session.GuestDecision == ChessSameDecision.Keep;
        if (!session.HostKept)
            session.HostTeam = null;
        if (!session.GuestKept)
            session.GuestTeam = null;
        (session.HostDecision, session.GuestDecision) = (ChessSameDecision.None, ChessSameDecision.None);
    }

    /// <summary>Les deux équipes sont choisies (et gardées, si c'est la même) : la partie commence, aux blancs de jouer.</summary>
    private void Start(ChessSession session)
    {
        session.Game = new ChessGame(ChessTeams.Find(session.HostTeam)!, ChessTeams.Find(session.GuestTeam)!);
        session.Stage = ChessStage.Playing;
        (session.HostDecision, session.GuestDecision) = (ChessSameDecision.None, ChessSameDecision.None);
        (session.HostKept, session.GuestKept) = (false, false);
        session.Deadline = Now + ChessTiming.Margin + TimeSpan.FromSeconds(session.MoveSeconds);
    }

    /// <summary>
    /// Ce joueur revient sur son choix d'équipe : possible tant que l'autre n'a pas choisi la sienne (deux équipes
    /// différentes : la partie commence). Devant la même équipe, c'est sa décision secrète d'en changer (l'autre ne
    /// l'apprend qu'une fois sa propre décision prise). Message d'erreur, ou null.
    /// </summary>
    public string? ClearTeam(ChessSession session, string userId)
    {
        bool same;
        lock (session.Gate)
        {
            if (!session.Involves(userId))
                return NoTeamExpected;
            if (session.Stage != ChessStage.TeamChoice)
                return session.Stage == ChessStage.Playing
                    ? $"{session.Other(userId).Pseudo} a choisi son équipe : la partie a commencé, ton équipe ne change plus."
                    : NoTeamExpected;
            var host = session.IsHost(userId);
            if ((host ? session.HostTeam : session.GuestTeam) is null)
                return "Tu n'as pas encore choisi d'équipe.";
            same = session.HostTeam == session.GuestTeam;
            if (!same && host)
                (session.HostTeam, session.HostKept) = (null, false);
            else if (!same)
                (session.GuestTeam, session.GuestKept) = (null, false);
        }
        // La même équipe : une décision secrète (Decide revérifie tout sous le verrou)
        if (same)
            return Decide(session, userId, ChessSameDecision.Change);
        session.Notify();
        return null;
    }

    /// <summary>Coup de ce joueur (case de départ et d'arrivée venues du navigateur : vérifié par les règles). Message d'erreur, ou null.</summary>
    public string? Play(ChessSession session, string userId, ChessMove move)
    {
        ChessStep? step;
        lock (session.Gate)
        {
            if (session.Stage != ChessStage.Playing || !session.Involves(userId) || session.Game is not { } game)
                return "La partie n'est pas en cours.";
            if (game.Turn != session.ColorOf(userId))
                return "Ce n'est pas à toi de jouer.";
            step = game.Play(move);
            if (step is null)
                return "Ce coup n'est pas permis.";
            session.Deadline = game.IsOver ? null : Now + ChessTiming.Playback(step) + TimeSpan.FromSeconds(session.MoveSeconds);
            if (game.IsOver)
                session.Stage = ChessStage.Done;
        }
        if (step.End != ChessEnd.None)
            Finish(session);
        session.Notify();
        return null;
    }

    /// <summary>Le joueur abandonne : l'autre gagne.</summary>
    public void Forfeit(ChessSession session, string userId) =>
        ForceLoss(session, userId, ChessEnd.Forfeit, $"{session.Me(userId).Pseudo} abandonne la partie.");

    private void ForceLoss(ChessSession session, string userId, ChessEnd reason, string notice)
    {
        lock (session.Gate)
        {
            if (session.Stage != ChessStage.Playing || !session.Involves(userId) || session.Game is not { } game)
                return;
            game.Resign(session.ColorOf(userId), reason);
            session.Stage = ChessStage.Done;
            session.Deadline = null;
            session.Notice = notice;
        }
        Finish(session);
        session.Notify();
    }

    private void Finish(ChessSession session)
    {
        lock (gate)
            sessions.Remove(session); // les pages gardent leur référence pour la fin de la partie
        Finished?.Invoke(session);
    }

    /// <summary>
    /// Annule (bouton « Annuler », invitation refusée) ou, pendant la partie, abandonne (page quittée, onglet fermé) ; sans
    /// effet sur une partie finie.
    /// </summary>
    public void Leave(ChessSession session, string userId, string? reason = null)
    {
        // Les deux verrous, dans l'ordre de Tick : l'annulation ne se glisse pas entre la vérification d'un choix d'équipe
        // et le début de la partie (ChooseTeam, Decide), qui ne tiennent que celui de la partie.
        bool playing;
        lock (gate)
        {
            lock (session.Gate)
            {
                if (session.IsOver || !session.Involves(userId))
                    return;
                playing = session.Stage == ChessStage.Playing;
                if (!playing)
                {
                    var refused = session.Stage == ChessStage.Requested && !session.IsInviter(userId);
                    session.Stage = ChessStage.Cancelled;
                    session.Notice = reason ?? (refused ? $"{session.Me(userId).Pseudo} a refusé la partie." : $"{session.Me(userId).Pseudo} a annulé la partie.");
                    sessions.Remove(session);
                }
            }
        }
        if (playing)
        {
            ForceLoss(session, userId, ChessEnd.Left, reason ?? $"{session.Me(userId).Pseudo} a quitté la partie.");
            return;
        }
        session.Notify();
        RequestsChanged?.Invoke(session.Invitee.UserId);
        if (session.IsPublic && !session.Accepted)
            PublicGamesChanged?.Invoke();
    }

    /// <summary>Chaque seconde : invitations expirées, et joueur qui n'a pas joué à temps (défaite).</summary>
    public void Tick()
    {
        var now = Now;
        List<ChessSession> expired;
        List<(ChessSession Session, string UserId)> late = [];
        lock (gate)
        {
            expired = sessions.Where(s => s.Stage == ChessStage.Requested && s.ExpiresAt <= now).ToList();
            foreach (var s in expired)
            {
                s.Stage = ChessStage.Cancelled;
                s.Notice = s.HasCode
                    ? "Personne n'a rejoint la partie à temps : le code a expiré."
                    : $"{s.Invitee.Pseudo} n'a pas répondu à temps : l'invitation a expiré.";
                sessions.Remove(s);
            }
            foreach (var s in sessions.Where(s => s.Stage == ChessStage.Playing))
            {
                lock (s.Gate)
                {
                    if (s.Deadline <= now && s.Game is { IsOver: false } game)
                        late.Add((s, s.Player(game.Turn).UserId));
                }
            }
        }
        foreach (var s in expired)
        {
            s.Notify();
            RequestsChanged?.Invoke(s.Invitee.UserId);
        }
        if (expired.Any(s => s.IsPublic))
            PublicGamesChanged?.Invoke();
        foreach (var (s, userId) in late)
            ForceLoss(s, userId, ChessEnd.Timeout, $"Temps écoulé ! {s.Me(userId).Pseudo} n'a pas joué à temps et perd la partie.");
    }

    public void Dispose() => timer?.Dispose();
}

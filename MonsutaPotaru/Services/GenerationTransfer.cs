using System.Security.Cryptography;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Transfert d'un Pokémon vers une génération plus récente (et de la 2e vers la 1re, par le Time Capsule :
/// <see cref="ToGen1"/> ; de la 3e vers la 2e, par le site seul : <see cref="Gen3Transfer"/>, et vers la 1re, de même puis
/// par le Time Capsule ; de la 4e vers la 3e, par le site seul : <see cref="Gen4Transfer"/>, et vers la 2e ou la 1re, de même puis
/// comme depuis la 3e ; de la 5e vers la 4e, par le site seul : <see cref="Gen5Transfer"/>, et vers la 3e, la 2e ou la 1re, de même
/// puis comme depuis la 4e ; de la 6e vers la 5e, par le site seul : <see cref="Gen6Transfer"/>, et vers la 4e,
/// la 3e, la 2e ou la 1re, de même puis comme depuis la 5e), fait comme le vrai jeu (fiche <c>docs/claude/collection.md</c>,
/// « Transfert entre générations ») : conversion de PKHeX, puis, vers la 8e génération et au-delà, <b>traceur HOME</b>,
/// sans lequel PKHeX juge illégal un Pokémon venu d'un autre jeu. Le dresseur actuel (celui de la sauvegarde d'arrivée)
/// est noté par PKHeX quand le Pokémon est rangé dans la sauvegarde (<c>SetBoxSlotAtIndex</c>, réglages par défaut).
/// <para>
/// Pris en charge pour l'instant (<see cref="Routes"/>) : la 1re génération (Rouge, Bleu, Vert, Jaune) vers la 2e (Or,
/// Argent, Cristal), comme par le Time Capsule (conversion de PKHeX, sans l'objet qu'il tire du taux de capture, attaques
/// gardées ; pas entre cartouches japonaises et non japonaises, ni vers Or / Argent coréens), et vers la 3e à la 9e (Let's Go compris ; règles
/// de HOME dès la 8e ; Écarlate / Violet seulement en 9e), qu'aucun vrai jeu ne fait (sauf la Console virtuelle vers la 7e et après, dont le site n'imite de Poké Transporter que le jeu d'origine noté : <see cref="PokemonOrigins"/>) : le Time Capsule puis les règles de la 2e, sans objet (<see cref="FromGen1"/>) ; la 2e génération (Or, Argent, Cristal) vers la 3e (Rubis /
/// Saphir, Émeraude, Rouge Feu / Vert Feuille ; ni Colosseum, ni XD, ni Pokémon Box), vers la 4e (Diamant / Perle,
/// Platine, HeartGold / SoulSilver), vers la 5e (Noire / Blanche, Noire 2 / Blanche 2), vers la 6e (X / Y, Rubis Oméga /
/// Saphir Alpha), vers la 7e (Soleil / Lune / Ultra ; Let's Go, espèces de Kanto seulement), vers la 8e (Épée /
/// Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus, traceur HOME) et vers Écarlate / Violet (de même),
/// qu'aucun vrai jeu ne fait (sauf la Console virtuelle vers la 7G et après, dont l'utilisateur a choisi de garder les règles du site, hormis le jeu d'origine noté) : conversion du site
/// (<see cref="Gen2Transfer"/>, PKHeX ne la fait pas), objet tenu traduit ou rendu au sac, toutes les attaques gardées
/// (sauf celles que le jeu n'a plus, dès la 8e) ; la 3e génération (Rubis / Saphir, Émeraude, Rouge Feu / Vert
/// Feuille) vers la 4e (Diamant / Perle, Platine, HeartGold / SoulSilver), comme par le Parc des Amis : objet tenu gardé,
/// sous son numéro de la 4e génération (<see cref="HeldItemIn"/>), sauf une Lettre, que le vrai jeu refuse aussi
/// (<see cref="MailRefusal"/>), et CS gardées (choix de l'utilisateur, 2026-12-09 : le vrai jeu les refuse ; la conversion
/// de PKHeX les retire, <see cref="Finish"/> les remet) ; ni Colosseum, ni XD, ni Pokémon Box comme jeu de départ ; et
/// vers la 5e (Noire / Blanche, Noire 2 / Blanche 2), puis par Poké Transfer, mêmes règles (une CT tenue, qui ne se tient
/// plus en 5G, retourne au sac), et vers la 6e (X / Y, Rubis Oméga / Saphir Alpha), puis par Poké Transporter, mêmes
/// règles (un Multi Exp, objet rare en 6G, retourne aussi au sac), et vers la 7e (Soleil / Lune / Ultra), puis par Pokémon
/// Bank, mêmes règles, et Let's Go comme depuis la 4e ;
/// la 4e génération (Diamant / Perle, Platine, HeartGold /
/// SoulSilver) vers la 5e (Noire / Blanche, Noire 2 / Blanche 2), comme par Poké Transfer, mais objet tenu gardé s'il
/// existe dans le jeu (une CT tenue retourne au sac) et CS gardées (choix de l'utilisateur, 2026-12-09 : le vrai jeu
/// renvoie l'objet au sac et refuse les CS ; PKHeX juge ces Pokémon légaux), vers la 6e (X / Y, Rubis Oméga / Saphir
/// Alpha), comme par Poké Transfer puis Poké Transporter, et vers la 7e (Soleil / Lune / Ultra, puis par Pokémon Bank ; et
/// Let's Go, que le vrai jeu n'accepte pas), mêmes règles, et vers la 8e (Épée / Bouclier, Diamant Étincelant / Perle
/// Scintillante, Légendes Arceus) et vers Écarlate / Violet, puis par HOME : traceur HOME ;
/// la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) vers la 6e
/// (X / Y, Rubis Oméga / Saphir Alpha) et la 7e (Soleil / Lune / Ultra, et Let's Go, que le vrai jeu n'accepte pas), par
/// Poké Transporter et Pokémon Bank, objet tenu gardé (choix de l'utilisateur), et vers la 8e et Écarlate / Violet (par
/// Pokémon Bank puis HOME) ;
/// la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) vers la 7e
/// (Soleil / Lune / Ultra par Pokémon Bank, et Let's Go, que le vrai jeu n'accepte pas : <see cref="ArrivesIllegal"/>),
/// vers la 8e et vers Écarlate / Violet (par Pokémon Bank puis HOME) ;
/// la 7e (Soleil, Lune, Ultra-Soleil, Ultra-Lune ; Let's Go Pikachu / Évoli) vers la 8e (Épée / Bouclier, Diamant
/// Étincelant / Perle Scintillante, Légendes Arceus) et vers Écarlate / Violet, et, par le site seul, vers la 6e
/// (<see cref="Gen7Transfer"/>), la 5e, la 4e, la 3e, la 2e et la 1re (de même puis comme depuis la 6e) ; la 8e vers Écarlate / Violet, et, par le site
/// seul, vers la 7e, Let's Go compris (<see cref="Gen8Transfer"/>), la 6e, la 5e, la 4e, la 3e, la 2e et la 1re (de même puis comme depuis la 7e) ; Écarlate /
    /// Violet vers la 8e, comme HOME (<see cref="Gen9Transfer"/>), et, par le site seul, vers la 7e, Let's Go compris (<see cref="Gen8Transfer"/>), la 6e, la 5e, la 4e, la 3e, la 2e et la 1re (de même puis comme depuis la 7e). Les autres
/// conversions restent celles de PKHeX seul, jusqu'à leur tour.
/// </para>
/// <para>
/// Même génération (choix de l'utilisateur, 2026-12-08), de la 1re à la 9e : entre jeux du même format (Rouge → Bleu,
/// Noire → Noire 2, Épée → Bouclier…), sans conversion, avec les règles de HOME sur la page « Transfert » seulement
/// (<see cref="Finish"/>) ; la 8e génération entre elle (comme HOME) ; Soleil / Lune / Ultra → Let's Go (comme depuis la 6e).
/// Let's Go → Soleil / Lune / Ultra, que PKHeX ne sait pas faire (« NoTransferRoute ») : par le site seul, comme depuis la 8e
/// (<see cref="Gen8Transfer"/>, 2026-12-21).
/// </para>
/// </summary>
public static class GenerationTransfer
{
    /// <summary>
    /// Jeux d'arrivée par HOME, depuis la 7e génération, la 6e, la 5e, la 4e et la 3e : la 8e (Épée / Bouclier, Légendes Arceus, Diamant
    /// Étincelant / Perle Scintillante) et Écarlate / Violet.
    /// </summary>
    private static readonly EntityContext[] FromGen7 =
        [EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9];

    /// <summary>
    /// Transferts pris en charge entre formats différents : contexte du jeu d'origine → contextes des jeux d'arrivée.
    /// Écarlate / Violet seulement en 9e génération (Légendes Z-A viendra à part). Entre jeux du même format : <see cref="SameFormat"/>.
    /// </summary>
    private static readonly Dictionary<EntityContext, EntityContext[]> Routes = new()
    {
        [EntityContext.Gen1] = [EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen2] = [EntityContext.Gen1, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen3] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen4] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen5] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen6] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen7] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen7b] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, .. FromGen7],
        [EntityContext.Gen8] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen8a] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen8b] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen9],
        [EntityContext.Gen9] = [EntityContext.Gen1, EntityContext.Gen2, EntityContext.Gen3, EntityContext.Gen4, EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b],
    };

    /// <summary>
    /// Transferts voulus par l'utilisateur qu'aucun vrai jeu ne fait (3G, 4G, 5G, 6G ou 7G → Let's Go, qui ne reçoit que
    /// de Pokémon GO, et Let's Go → Soleil à Ultra-Lune ; 1G et 2G → 3G à 9G, les jeux Game Boy n'échangeant pas avec ceux de la GBA, de la DS ni de la 3DS, sauf la
    /// Console virtuelle vers la 7G, dont le site n'imite pas Poké Transporter ; et vers une génération plus ancienne, sauf la 2G
    /// vers la 1G : choix de l'utilisateur) : le Pokémon
    /// arrive illégal pour PKHeX.
    /// </summary>
    private static readonly HashSet<(EntityContext From, EntityContext To)> Unofficial =
        [(EntityContext.Gen1, EntityContext.Gen3), (EntityContext.Gen1, EntityContext.Gen4), (EntityContext.Gen1, EntityContext.Gen5), (EntityContext.Gen1, EntityContext.Gen6), (EntityContext.Gen1, EntityContext.Gen7), (EntityContext.Gen1, EntityContext.Gen7b), (EntityContext.Gen1, EntityContext.Gen8), (EntityContext.Gen1, EntityContext.Gen8a), (EntityContext.Gen1, EntityContext.Gen8b), (EntityContext.Gen1, EntityContext.Gen9), (EntityContext.Gen2, EntityContext.Gen3), (EntityContext.Gen2, EntityContext.Gen4), (EntityContext.Gen2, EntityContext.Gen5), (EntityContext.Gen2, EntityContext.Gen6), (EntityContext.Gen2, EntityContext.Gen7), (EntityContext.Gen2, EntityContext.Gen7b), (EntityContext.Gen2, EntityContext.Gen8), (EntityContext.Gen2, EntityContext.Gen8a), (EntityContext.Gen2, EntityContext.Gen8b), (EntityContext.Gen2, EntityContext.Gen9), (EntityContext.Gen3, EntityContext.Gen1), (EntityContext.Gen3, EntityContext.Gen2), (EntityContext.Gen3, EntityContext.Gen7b), (EntityContext.Gen4, EntityContext.Gen1), (EntityContext.Gen4, EntityContext.Gen2), (EntityContext.Gen4, EntityContext.Gen3), (EntityContext.Gen4, EntityContext.Gen7b), (EntityContext.Gen5, EntityContext.Gen1), (EntityContext.Gen5, EntityContext.Gen2), (EntityContext.Gen5, EntityContext.Gen3), (EntityContext.Gen5, EntityContext.Gen4), (EntityContext.Gen6, EntityContext.Gen1), (EntityContext.Gen6, EntityContext.Gen2), (EntityContext.Gen6, EntityContext.Gen3), (EntityContext.Gen6, EntityContext.Gen4), (EntityContext.Gen6, EntityContext.Gen5), (EntityContext.Gen5, EntityContext.Gen7b), (EntityContext.Gen6, EntityContext.Gen7b), (EntityContext.Gen7, EntityContext.Gen7b), (EntityContext.Gen7b, EntityContext.Gen7), (EntityContext.Gen7, EntityContext.Gen6), (EntityContext.Gen7b, EntityContext.Gen6), (EntityContext.Gen7, EntityContext.Gen5), (EntityContext.Gen7b, EntityContext.Gen5), (EntityContext.Gen7, EntityContext.Gen4), (EntityContext.Gen7b, EntityContext.Gen4), (EntityContext.Gen7, EntityContext.Gen3), (EntityContext.Gen7b, EntityContext.Gen3), (EntityContext.Gen7, EntityContext.Gen2), (EntityContext.Gen7b, EntityContext.Gen2), (EntityContext.Gen7, EntityContext.Gen1), (EntityContext.Gen7b, EntityContext.Gen1),
            (EntityContext.Gen8, EntityContext.Gen7), (EntityContext.Gen8a, EntityContext.Gen7), (EntityContext.Gen8b, EntityContext.Gen7),
            (EntityContext.Gen8, EntityContext.Gen7b), (EntityContext.Gen8a, EntityContext.Gen7b), (EntityContext.Gen8b, EntityContext.Gen7b),
            (EntityContext.Gen8, EntityContext.Gen6), (EntityContext.Gen8a, EntityContext.Gen6), (EntityContext.Gen8b, EntityContext.Gen6),
            (EntityContext.Gen8, EntityContext.Gen5), (EntityContext.Gen8a, EntityContext.Gen5), (EntityContext.Gen8b, EntityContext.Gen5),
            (EntityContext.Gen8, EntityContext.Gen4), (EntityContext.Gen8a, EntityContext.Gen4), (EntityContext.Gen8b, EntityContext.Gen4),
            (EntityContext.Gen8, EntityContext.Gen3), (EntityContext.Gen8a, EntityContext.Gen3), (EntityContext.Gen8b, EntityContext.Gen3),
            (EntityContext.Gen8, EntityContext.Gen2), (EntityContext.Gen8a, EntityContext.Gen2), (EntityContext.Gen8b, EntityContext.Gen2),
            (EntityContext.Gen8, EntityContext.Gen1), (EntityContext.Gen8a, EntityContext.Gen1), (EntityContext.Gen8b, EntityContext.Gen1),
            (EntityContext.Gen9, EntityContext.Gen7), (EntityContext.Gen9, EntityContext.Gen7b), (EntityContext.Gen9, EntityContext.Gen6), (EntityContext.Gen9, EntityContext.Gen5), (EntityContext.Gen9, EntityContext.Gen4), (EntityContext.Gen9, EntityContext.Gen3), (EntityContext.Gen9, EntityContext.Gen2), (EntityContext.Gen9, EntityContext.Gen1)];

    /// <summary>
    /// Versions des jeux principaux de chaque format, pour reconnaître les sauvegardes stockées par leur nom de jeu ; une
    /// sauvegarde de Rouge / Bleu, d'Or / Argent, de Rubis / Saphir, de Diamant / Perle ou de HeartGold / SoulSilver ne dit
    /// parfois pas lequel des deux (versions de groupe). Ni Colosseum, ni XD, ni Pokémon Box, ni Légendes Z-A.
    /// </summary>
    private static readonly Dictionary<EntityContext, GameVersion[]> Games = new()
    {
        [EntityContext.Gen1] = [GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB],
        [EntityContext.Gen2] = [GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS],
        [EntityContext.Gen3] = [GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG],
        [EntityContext.Gen4] = [GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS],
        [EntityContext.Gen5] = [GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2],
        [EntityContext.Gen6] = [GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS],
        [EntityContext.Gen7] = [GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM],
        [EntityContext.Gen7b] = [GameVersion.GP, GameVersion.GE],
        [EntityContext.Gen8] = [GameVersion.SW, GameVersion.SH],
        [EntityContext.Gen8a] = [GameVersion.PLA],
        [EntityContext.Gen8b] = [GameVersion.BD, GameVersion.SP],
        [EntityContext.Gen9] = [GameVersion.SL, GameVersion.VL],
    };

    /// <summary>
    /// Les Pokémon d'une sauvegarde stockée de ce jeu (<see cref="StoredSaveInfo.GameName"/>) peuvent sans doute aller dans une
    /// sauvegarde de cet autre jeu : la page « Transfert » s'en sert pour proposer la sauvegarde et choisir le sens du transfert
    /// avant d'ouvrir les deux. L'ouverture vérifie le reste (cartouches coréennes, langues).
    /// </summary>
    public static bool MayLead(string fromGame, string toGame) =>
        ContextOfGame(fromGame) is { } from && ContextOfGame(toGame) is { } to
        && (from == to || (Routes.TryGetValue(from, out var targets) && targets.Contains(to)));

    /// <summary>Le format d'un jeu principal, d'après son nom (<see cref="PokemonOrigins.GameName"/>) ; null pour un autre.</summary>
    private static EntityContext? ContextOfGame(string game) => Games
        .Where(g => g.Value.Any(v => PokemonOrigins.GameName(v, japanese: false) == game || PokemonOrigins.GameName(v, japanese: true) == game))
        .Select(g => (EntityContext?)g.Key).FirstOrDefault();

    /// <summary>Génération affichée pour un jeu (« 7G »).</summary>
    public static string GenerationLabel(SaveFile sav) => $"{sav.Generation}G";

    /// <summary>
    /// Ce Pokémon, au format de son jeu, part vers ce jeu par un transfert pris en charge (Parc des Amis, Poké Transfer,
    /// Pokémon Bank ou HOME). Pas un Pokémon de Colosseum ou de XD (choix de l'utilisateur, 2026-12-09 : pas pour l'instant).
    /// </summary>
    public static bool IsSupportedTransfer(PKM pk, SaveFile to) => pk is not (CK3 or XK3) && Leads(pk.Context, to);

    /// <summary>
    /// Les Pokémon de <paramref name="from"/> peuvent être transférés directement vers <paramref name="to"/> : vers un autre
    /// format pris en charge, ou entre deux jeux principaux du même format.
    /// </summary>
    public static bool CanTransfer(SaveFile from, SaveFile to) =>
        !IsGameCube(from) && ((Leads(from.Context, to) && !KoreanWithoutTimeCapsule(from, to)) || SameFormat(from, to));

    /// <summary>
    /// Or / Argent coréens n'ont pas de Time Capsule : aucun Pokémon de la 1re génération n'y va, et aucun des leurs n'en
    /// part vers la 1re (choix de l'utilisateur, 2026-12-11 et 2026-12-18, comme le vrai jeu) ; aucun Pokémon de la 3G (jamais
    /// en coréen) ni des suivantes n'y va non plus.
    /// </summary>
    private static bool KoreanWithoutTimeCapsule(SaveFile from, SaveFile to) =>
        (from is not SAV2 && to is SAV2 { Korean: true }) || (from is SAV2 { Korean: true } && to is SAV1);

    /// <summary>
    /// Les Pokémon de <paramref name="from"/> arrivent illégaux pour PKHeX dans <paramref name="to"/> : aucun vrai jeu ne
    /// fait ce transfert (3G à 8G → Let's Go, 8G → 7G…). La confirmation de « Transfert » le dit.
    /// </summary>
    public static bool ArrivesIllegal(SaveFile from, SaveFile to) => Unofficial.Contains((from.Context, to.Context));

    /// <summary>
    /// Jeux vers lesquels les Pokémon de <paramref name="from"/> peuvent aller (vide si aucun) : la page « Transfert » y
    /// cherche les sauvegardes stockées proposées comme cible. Ceux de son format d'abord, s'il est d'un jeu principal.
    /// </summary>
    public static IEnumerable<GameVersion> TargetVersions(SaveFile from)
    {
        IEnumerable<EntityContext> own = IsMainGame(from) ? [from.Context] : [];
        IEnumerable<EntityContext> others = !IsGameCube(from) && Routes.TryGetValue(from.Context, out var targets) ? targets : [];
        return own.Concat(others).SelectMany(c => Games[c]);
    }

    /// <summary>
    /// Noms de ces jeux (<see cref="TargetVersions"/>) tels que les portent les sauvegardes stockées
    /// (<see cref="StoredSaveInfo.GameName"/>). PKHeX a une seule version pour Bleu occidental et Vert japonais : les deux noms
    /// y sont (<see cref="PokemonOrigins.GameName"/>).
    /// </summary>
    public static HashSet<string> TargetGameNames(SaveFile from) =>
        [.. TargetVersions(from).SelectMany(v => new[] { PokemonOrigins.GameName(v, japanese: false), PokemonOrigins.GameName(v, japanese: true) })];

    /// <summary>
    /// Le contexte <paramref name="from"/> mène à la sauvegarde <paramref name="to"/> (Légendes Z-A : contexte Gen9a, exclu ;
    /// ni Colosseum, ni XD, ni Pokémon Box à l'arrivée, choix de l'utilisateur, 2026-12-10).
    /// </summary>
    private static bool Leads(EntityContext from, SaveFile to) =>
        Routes.TryGetValue(from, out var targets) && targets.Contains(to.Context) && !IsGameCube(to);

    /// <summary>Deux jeux principaux du même format (Rouge et Bleu, Noire et Noire 2, Épée et Bouclier…).</summary>
    private static bool SameFormat(SaveFile from, SaveFile to) => from.Context == to.Context && IsMainGame(from) && IsMainGame(to);

    /// <summary>
    /// Sauvegarde de Colosseum, de XD ou de Pokémon Box (jeux GameCube de la 3e génération) : pas un jeu de départ pour
    /// l'instant (choix de l'utilisateur, 2026-12-09 ; leurs Pokémon passaient par Rubis, Saphir ou Émeraude).
    /// </summary>
    private static bool IsGameCube(SaveFile sav) => sav is SAV3Colosseum or SAV3XD or SAV3RSBox;

    /// <summary>Sauvegarde d'un jeu principal connu (pas Colosseum, XD, Pokémon Box ni Légendes Z-A).</summary>
    private static bool IsMainGame(SaveFile sav) => Games.TryGetValue(sav.Context, out var versions) && versions.Contains(sav.Version);

    /// <summary>
    /// Note un traceur HOME sur le Pokémon converti, s'il n'en a pas déjà un (passé par HOME dans la vraie vie) : un nombre
    /// au hasard, jamais 0 (0 veut dire « jamais passé par HOME »). Rien avant la 8e génération (Pokémon Bank n'en met pas).
    /// </summary>
    public static void Track(PKM converted)
    {
        if (converted is not IHomeTrack { Tracker: 0 } home)
            return;
        ulong tracker;
        do tracker = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong)));
        while (tracker == 0);
        home.Tracker = tracker;
    }

    /// <summary>
    /// Termine un transfert après la conversion de PKHeX (<paramref name="converted"/>, venu de <paramref name="original"/>) :
    /// traceur HOME, et l'objet tenu remis, la conversion le retirant parfois (toujours depuis la 5e génération ; le vrai
    /// Poké Transporter le renvoie au sac, l'utilisateur a choisi de le garder). False si cet objet n'existe pas dans le jeu :
    /// le Pokémon ne peut pas y aller avec lui (« Transfert » le rend d'abord au sac).
    /// </summary>
    public static bool Complete(PKM original, PKM converted, SaveFile to)
    {
        if (HoldsLostItem(original, to) || !KeepsHeldItemOf(original, to))
            return false;
        Finish(original, converted, to);
        return true;
    }

    /// <summary>
    /// Règles de HOME sur le Pokémon arrivé (<paramref name="converted"/>, venu de <paramref name="original"/>, dont l'objet
    /// tenu existe dans le jeu) : traceur HOME (dès la 8e génération), objet tenu remis, attaques absentes du jeu oubliées. Aussi
    /// entre jeux du même format, sans conversion, sur la page « Transfert » (choix de l'utilisateur, 2026-12-08).
    /// </summary>
    public static void Finish(PKM original, PKM converted, SaveFile to)
    {
        Track(converted);
        converted.HeldItem = HeldItemIn(original, to);
        if (converted.Species == (ushort)Species.Arceus && LosesZCrystal(original, to))
            converted.Form = 0; // il la tirait de son cristal
        KeepMoves(original, converted, to);
    }

    /// <summary>
    /// Conversion au format de <paramref name="to"/> : celle de PKHeX (<see cref="ByPkhex"/>), sauf pour un Pokémon de la 1re
    /// génération (<see cref="FromGen1"/>), de la 2e (<see cref="FromGen2"/> ; vers la 1re : <see cref="ToGen1"/>), de la 3e
    /// (<see cref="FromGen3"/>), de la 4e (<see cref="FromGen4"/>), de la 5e (<see cref="FromGen5"/>) et de la 6e vers une plus ancienne (<see cref="FromGen6"/>). <paramref name="past"/> : ce que le site
    /// sait de son passé (jeu Game Boy d'origine, souvenirs), rendu au passage ; ce que son jeu ne pouvait pas lui laisser (Ball, forme),
    /// avant tout (<see cref="TransferMemories.WithWhatWaits"/>).
    /// </summary>
    public static PKM? Convert(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past = default) =>
        ConvertWhole(TransferMemories.WithWhatWaits(pk, to.Generation, past), to, out result, past);

    private static PKM? ConvertWhole(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past) => pk switch
    {
        PK1 pk1 when Leads(pk.Context, to) => FromGen1(pk1, to, out result, past),
        PK2 pk2 when to is SAV1 => ToGen1(pk2, to, out result),
        PK2 pk2 when Leads(pk.Context, to) => FromGen2(pk2, to, out result, past),
        PK3 pk3 when Leads(pk.Context, to) => FromGen3(pk3, to, out result, past),
        PK4 pk4 when Leads(pk.Context, to) => FromGen4(pk4, to, out result, past),
        PK5 pk5 when Leads(pk.Context, to) => FromGen5(pk5, to, out result, past),
        PK6 pk6 when to.Generation < 6 && Leads(pk.Context, to) => FromGen6(pk6, to, out result, past),
        PK6 pk6 => UpFromGen6(pk6, to, out result, past),
        PK7 or PB7 when to.Generation < 7 && Leads(pk.Context, to) => DownFromGen7(pk, to, out result, past),
        PB7 when to is SAV7 => Gen8Transfer.Convert(pk, to, past, out result), // comme depuis la 8G, que Let's Go est seul à rejoindre
        PK7 or PB7 => UpFromGen7(pk, to, out result, past),
        PK8 or PB8 or PA8 or PK9 when to.Generation < 8 && Leads(pk.Context, to) => DownFromGen8(pk, to, out result, past),
        PK8 or PB8 or PA8 => UpFromGen8(pk, to, out result, past),
        PK9 pk9 when to.Generation == 8 && Leads(pk.Context, to) => Gen9Transfer.Convert(pk9, to, past, out result),
        _ => ByPkhex(pk, to, out result),
    };

    /// <summary>
    /// Conversion de PKHeX seul. Il (26.10.18) ne rend jamais la main vers le format de la 3G pour un Pokémon d'une autre
    /// génération (de la 1re comme de la 4e à la 9e : un Insolourdo de la 7G figeait « Transfert » à l'ouverture d'Émeraude,
    /// 2026-12-18) : refusé sans l'appeler. Vers Let's Go, il ne donne aucune Ball : la même, si le jeu l'a, sinon une Poké Ball.
    /// </summary>
    private static PKM? ByPkhex(PKM pk, SaveFile to, out EntityConverterResult result)
    {
        if (to.PKMType != typeof(PK3) || pk.Format == 3)
        {
            var arrived = EntityConverter.ConvertToType(pk, to.PKMType, out result);
            if (arrived is PB7)
                arrived.Ball = Gen8Transfer.BallIn(pk, arrived);
            return arrived;
        }
        result = EntityConverterResult.NoTransferRoute;
        return null;
    }

    /// <summary>
    /// Un Pokémon de la 6e génération vers la 5e : la conversion du site (<see cref="Gen6Transfer"/>) ; plus bas, de même, puis
    /// comme un Pokémon de la 5e (<see cref="FromGen5"/>).
    /// </summary>
    private static PKM? FromGen6(PK6 pk, SaveFile to, out EntityConverterResult result, PokemonPast past) => pk.IsEgg || to is SAV5
        ? Gen6Transfer.Convert(pk, to, past, out result)
        : FromGen5(Gen6Transfer.Stage(pk, past), to, out result, past);

    /// <summary>
    /// Un Pokémon de la 7e génération, Let's Go compris, vers la 6e : la conversion du site (<see cref="Gen7Transfer"/>) ; plus bas,
    /// de même, puis comme un Pokémon de la 6e (<see cref="FromGen6"/>).
    /// </summary>
    private static PKM? DownFromGen7(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to is SAV6)
            return Gen7Transfer.Convert(pk, to, past, out result);
        result = Gen7Transfer.Refusal(pk);
        return result == EntityConverterResult.Success ? FromGen6(Gen7Transfer.Stage(pk, past), to, out result, past) : null;
    }

    /// <summary>
    /// Un Pokémon de la 8e génération, ou de la 9e, vers la 7e, Let's Go compris : la conversion du site (<see cref="Gen8Transfer"/>) ; plus bas, de
    /// même, puis comme un Pokémon de la 7e (<see cref="DownFromGen7"/>).
    /// </summary>
    private static PKM? DownFromGen8(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation == 7)
            return Gen8Transfer.Convert(pk, to, past, out result);
        result = Gen8Transfer.Refusal(pk);
        return result == EntityConverterResult.Success ? DownFromGen7(Gen8Transfer.Stage(pk, past), to, out result, past) : null;
    }

    /// <summary>
    /// Un Pokémon de la 6e génération vers la 7e et après : celle de PKHeX (Pokémon Bank, HOME), sans son costume pour un Pikachu
    /// Cosplay, sauf s'il vient de la 7G (<see cref="PokemonPast.Kept"/>) : il redevient le Pokémon qu'il y était. Venu de
    /// Let's Go, il le redevient dans Let's Go, en 8G et après ; dans Soleil à Ultra-Lune, il monte comme un Pokémon de la 6G,
    /// avec son entraînement ultime (choix de l'utilisateur, 2026-12-20).
    /// </summary>
    private static PKM? UpFromGen6(PK6 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to is not SAV7b && past.KeptOf(7) is { } gen7)
        {
            var restored = TransferMemories.RestoreGen7(pk, gen7);
            if (to is SAV7 && TransferMemories.NeverIn(gen7)) // descendu de la 8G sans s'arrêter en 7G : il y arrive pour la première fois
                restored.Version = PokemonOrigins.ArrivalGame(to);
            Gen7Transfer.SetConsole(restored, to);
            return UpFromGen7(restored, to, out result, past);
        }
        var letsGo = past.KeptOf(TransferMemories.LetsGo);
        if (letsGo is not null && (to is SAV7b || to.Generation > 7))
            return UpFromGen7(TransferMemories.RestoreLetsGo(pk, letsGo), to, out result, past);
        var arrived = ByPkhex(Gen6Transfer.WithoutCostume(pk), to, out result);
        if (letsGo is not null && arrived is PK7 pk7)
        {
            if (pk7.Version == GameVersion.Any) // venu de la 5G sans s'être arrêté en 6G
                pk7.Version = PokemonOrigins.ArrivalGame(to);
            Gen7Transfer.SetConsole(pk7, to);
            Gen7Transfer.RestoreTraining(pk7, letsGo);
        }
        return arrived;
    }

    /// <summary>
    /// Un Pokémon de la 7e génération, Let's Go compris, vers la 8e et après : celle de PKHeX (HOME), sauf s'il vient de la 8G ou
    /// de la 9G (<see cref="PokemonPast.LastOnSwitch"/>) : il redevient le Pokémon qu'il y était, avec ce qu'il a gagné depuis, converti
    /// pour ce jeu s'il vient d'un autre. De Soleil à Ultra-Lune vers Let's Go, de même s'il en vient.
    /// </summary>
    private static PKM? UpFromGen7(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation >= 8 && past.LastOnSwitch is { } last)
        {
            var restored = last.Generation == 9 ? TransferMemories.RestoreGen9(pk, last) : TransferMemories.RestoreGen8(pk, last, to);
            restored.HeldItem = pk.HeldItem; // il donne sa forme à Arceus et à Giratina
            return restored is PK9 fromGen9 && to.Generation == 8
                ? Gen9Transfer.Convert(fromGen9, to, past, out result)
                : UpFromGen8(restored, to, out result, past);
        }
        if (pk is PK7 && to is SAV7b && past.KeptOf(TransferMemories.LetsGo) is { } letsGo)
            return InFormatOf(TransferMemories.RestoreLetsGo(pk, letsGo), to, out result);
        return InFormatOf(pk, to, out result);
    }

    /// <summary>
    /// Un Pokémon de la 8e génération vers un autre jeu de la 8G ou la 9e : celle de PKHeX (HOME), sauf s'il a déjà été dans
    /// ce jeu : il redevient le Pokémon qu'il y était, avec ce qu'il a gagné depuis (niveau Dynamax rendu dans Épée / Bouclier). Dialga et Palkia Originels de
    /// Légendes Arceus, qui n'y tiennent pas leur cristal, prennent leur forme normale dans les autres jeux (choix de l'utilisateur,
    /// 2026-12-21).
    /// </summary>
    private static PKM? UpFromGen8(PKM pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (pk.Format == 8 && to is SAV9SV && past.KeptOf(9) is { } gen9)
        {
            result = EntityConverterResult.Success;
            return TransferMemories.RestoreGen9(pk, gen9);
        }
        if (pk.GetType() != to.PKMType && past.KeptOf(TransferMemories.Gen8KeyOf(to)) is { } own)
        {
            result = EntityConverterResult.Success;
            return TransferMemories.RestoreGen8(pk, own, to);
        }
        if (!Gen8Transfer.IsOriginDragon(pk) || to is not (SAV8SWSH or SAV8BS or SAV9SV))
            return InFormatOf(pk, to, out result);
        var normal = pk.Clone();
        normal.Form = 0;
        return InFormatOf(normal, to, out result);
    }

    /// <summary>
    /// Un Pokémon de la 5e génération vers la 4e : la conversion du site (<see cref="Gen5Transfer"/>) ; plus bas, de même, puis
    /// comme un Pokémon de la 4e (<see cref="FromGen4"/>). Vers la 6e et après, celle de PKHeX (Poké Transporter…), sauf s'il
    /// vient de la 6G (<see cref="PokemonPast.Kept"/>) : il redevient le Pokémon de la 6G qu'il était, avec ce qu'il a gagné depuis.
    /// </summary>
    private static PKM? FromGen5(PK5 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation > 5)
        {
            if (past.KeptOf(6) is not { } kept)
                return ByPkhex(pk, to, out result);
            var restored = TransferMemories.RestoreGen6(pk, kept, to);
            if (to is not SAV6)
                return UpFromGen6(restored, to, out result, past);
            if (TransferMemories.NeverIn(kept)) // descendu de la 7G sans s'arrêter en 6G : il y arrive pour la première fois
                restored.Version = PokemonOrigins.ArrivalGame(to);
            Gen7Transfer.SetConsole(restored, to); // aussi né en 5G ou avant, revenu de Let's Go ou de la Switch, qui n'ont pas de région
            return InFormatOf(restored, to, out result);
        }
        var gen4 = Gen5Transfer.BornBefore(pk) ? past.KeptOf(4) : null; // né en 5G ou après : pas de vrai lieu de capture en 4G
        return pk.IsEgg || to is SAV4
            ? Gen5Transfer.Convert(pk, to, gen4, out result)
            : FromGen4(Gen5Transfer.Stage(pk, gen4), to, out result, past);
    }

    /// <summary>
    /// Un Pokémon de la 4e génération vers la 3e : la conversion du site (<see cref="Gen4Transfer"/>) ; vers la 2e ou la 1re,
    /// de même, puis comme un Pokémon de la 3e (<see cref="FromGen3"/> ; choix de l'utilisateur, 2026-12-19). Vers la 5e et
    /// après, celle de PKHeX (Poké Transfer…), sauf s'il vient de la 5G (<see cref="PokemonPast.Kept"/>) : il redevient le
    /// Pokémon de la 5G qu'il était, avec ce qu'il a gagné depuis, puis suit les règles de la 5G.
    /// </summary>
    private static PKM? FromGen4(PK4 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation < 4)
        {
            var gen3 = Gen4Transfer.Convert(pk, to, past.KeptOf(3), out result);
            return gen3 is null || to.Generation == 3 ? gen3 : FromGen3(gen3, to, out result, past);
        }
        if (past.KeptOf(5) is not { } kept)
            return ByPkhex(pk, to, out result);
        var restored = TransferMemories.RestoreGen5(pk, kept);
        if (to is SAV5 && TransferMemories.NeverIn(kept)) // descendu de la 6G sans s'arrêter en 5G : il y arrive pour la première fois
            restored.Version = PokemonOrigins.ArrivalGame(to);
        return to is SAV5 ? InFormatOf(restored, to, out result) : FromGen5(restored, to, out result, past);
    }

    /// <summary>Le Pokémon qu'il redevient (<paramref name="restored"/>) : tel quel si le jeu est de ce format, sinon converti par PKHeX.</summary>
    private static PKM? InFormatOf(PKM restored, SaveFile to, out EntityConverterResult result)
    {
        result = EntityConverterResult.Success;
        return restored.GetType() == to.PKMType ? restored : ByPkhex(restored, to, out result);
    }

    /// <summary>
    /// Un Pokémon de la 3e génération : vers la 2e, la conversion du site (<see cref="Gen3Transfer"/>) ; vers la 1re, de même
    /// puis le Time Capsule ; vers la 4e et après, celle de PKHeX (Parc des Amis…), sauf s'il vient de la 4G
    /// (<see cref="PokemonPast.Kept"/>) : il redevient le Pokémon de la 4G qu'il était, avec ce qu'il a gagné en 3G, puis suit
    /// les règles de la 4G (choix de l'utilisateur, 2026-12-19).
    /// </summary>
    private static PKM? FromGen3(PK3 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation < 3)
        {
            var gameBoy = Gen3Transfer.Convert(pk, to, past.GameBoy, out result);
            return gameBoy is not null && to is SAV1 ? ToGen1(gameBoy, to, out result) : gameBoy;
        }
        if (past.KeptOf(4) is not { } kept)
            return ByPkhex(pk, to, out result);
        var restored = TransferMemories.RestoreGen4(pk, kept);
        if (to is SAV4 && TransferMemories.NeverIn(kept)) // descendu de la 5G sans s'arrêter en 4G : il y arrive pour la première fois
            restored.Version = PokemonOrigins.ArrivalGame(to);
        return to is SAV4 ? InFormatOf(restored, to, out result) : FromGen4(restored, to, out result, past);
    }

    /// <summary>
    /// Un Pokémon de la 1re génération vers la 2e : la conversion de PKHeX, qui fait comme le Time Capsule (refusée comme
    /// lui entre une cartouche japonaise et une non japonaise, et vers Or / Argent coréens). Vers la 3e à la 9e
    /// (Let's Go compris), qu'aucun vrai jeu ne fait (sauf la Console virtuelle vers la 7e et après, que le site n'imite que pour le jeu d'origine noté) (choix de l'utilisateur, 2026-12-11) : le Time Capsule d'abord, puis les règles du site depuis la 2e
    /// (<see cref="Gen2Transfer"/>), sans l'objet que le Time Capsule tire du taux de capture (en 1G, il ne tenait rien).
    /// </summary>
    private static PKM? FromGen1(PK1 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        if (to.Generation > 2)
            return FromGen2(TransferMemories.InGen2(pk, past.Gen2, past.Gen3), to, out result, past);
        if (!TradeFamily.Of(pk).CanTradeWith(TradeFamily.Of(to)))
        {
            result = EntityConverterResult.IncompatibleLanguageGB;
            return null;
        }
        var converted = EntityConverter.ConvertToType(pk, to.PKMType, out result);
        if (converted is PK2 back)
        {
            Gen3Memories.RestoreInGen2(back, past.Gen3); // escale en 2G d'un Pokémon venu de la 3G (choix de l'utilisateur, 2026-12-18)
            Gen2Memories.Restore(back, past.Gen2);
        }
        return converted;
    }

    /// <summary>
    /// Un Pokémon de la 2e génération vers la 3e et après : la conversion du site (<see cref="Gen2Transfer"/>), sauf s'il
    /// vient de la 3G (<see cref="PokemonPast.Gen3"/>, <see cref="Gen3Memories"/>) : il redevient alors le Pokémon de la 3G
    /// qu'il était, avec ce qu'il a gagné en 2G, puis suit les règles de la 3G (<see cref="FromGen3"/> ; choix de
    /// l'utilisateur, 2026-12-18). Un œuf est refusé (NoTransferRoute), et un Pokémon coréen vers la 3G
    /// (IncompatibleLanguageGB), aucun jeu de la 3G n'étant en coréen.
    /// </summary>
    private static PKM? FromGen2(PK2 pk, SaveFile to, out EntityConverterResult result, PokemonPast past)
    {
        result = pk switch
        {
            { Korean: true } when to.Generation == 3 => EntityConverterResult.IncompatibleLanguageGB,
            { IsEgg: true } => EntityConverterResult.NoTransferRoute,
            _ => EntityConverterResult.Success,
        };
        if (result != EntityConverterResult.Success)
            return null;
        if (past.Gen3 is null)
            return Gen2Transfer.Convert(pk, to, out result, past.Origin);
        var restored = Gen3Memories.Restore(pk, past.Gen3, past.GameBoy);
        if (Gen3Memories.NeverInGen3(past.Gen3)) // descendu de la 4G sans s'arrêter en 3G : il y arrive pour la première fois
            restored.Version = to.Generation == 3 ? PokemonOrigins.ArrivalGame(to) : GameVersion.E;
        return to.Generation == 3 ? restored : FromGen3(restored, to, out result, past);
    }

    /// <summary>
    /// Un Pokémon de la 2e génération vers la 1re (choix de l'utilisateur, 2026-12-18) : la conversion de PKHeX, qui fait
    /// comme le Time Capsule, refusée comme lui entre une cartouche japonaise et une non japonaise, et depuis Or / Argent
    /// coréens (IncompatibleLanguageGB), pour un œuf (NoTransferRoute) et pour une espèce de la 2G (IncompatibleSpecies).
    /// L'objet tenu, s'il y en a un, a déjà été rendu au sac (ou le transfert refusé) : le taux de capture vaut 0, et le
    /// Pokémon ne tiendra rien s'il revient en 2G. Bonheur, Pokérus et données de capture sont retenus à part
    /// (<see cref="Gen2Memories"/>).
    /// </summary>
    private static PK1? ToGen1(PK2 pk, SaveFile to, out EntityConverterResult result)
    {
        if (!TradeFamily.Of(pk).CanTradeWith(TradeFamily.Of(to)))
            result = EntityConverterResult.IncompatibleLanguageGB;
        else if (pk.IsEgg)
            result = EntityConverterResult.NoTransferRoute;
        else
            return EntityConverter.ConvertToType(pk, to.PKMType, out result) as PK1;
        return null;
    }

    /// <summary>
    /// Retrait du stockage interne (et boîte de réception de la GTS) vers un jeu du même format : une copie sans les attaques
    /// que le jeu n'a pas (Lame Pangéenne d'un Groudon de Rubis Oméga vers Y), les autres gardées telles quelles, même
    /// interdites (choix de l'utilisateur, 2026-12-08). Le Pokémon lui-même s'il n'en a aucune.
    /// </summary>
    public static PKM WithoutAbsentMoves(PKM pk, SaveFile to)
    {
        if (!HasMoveAbsentFrom(to, pk))
            return pk;
        var copy = pk.Clone();
        KeepMoves(pk, copy, to);
        return copy;
    }

    /// <summary>
    /// Attaques à l'arrivée (choix de l'utilisateur, 2026-12-20) : un Pokémon garde toutes celles qui existent dans le jeu
    /// (<see cref="IsInGame"/>), même si son espèce ne les y apprend pas, dans leur ordre, avec leurs PP Plus et leurs PP au
    /// maximum ; il les connaît déjà. Même règle dans les deux sens, entre toutes les générations et entre jeux de la même. Celles
    /// oubliées ne reviennent pas au retour. S'il n'en reste aucune, celles de la conversion de PKHeX, sinon les dernières
    /// apprises par niveau (<see cref="SetLevelUpMoves"/>).
    /// </summary>
    private static void KeepMoves(PKM original, PKM converted, SaveFile to)
    {
        ushort[] moves = [original.Move1, original.Move2, original.Move3, original.Move4];
        int[] ppUps = [original.Move1_PPUps, original.Move2_PPUps, original.Move3_PPUps, original.Move4_PPUps];
        var kept = Enumerable.Range(0, moves.Length).Where(i => IsInGame(to, converted, moves[i])).ToList();
        if (kept.Count == 0)
        {
            if (converted.Move1 == 0 || HasMoveAbsentFrom(to, converted))
                SetLevelUpMoves(to, converted);
            return;
        }

        converted.SetMoves([.. kept.Select(i => moves[i])]);
        converted.Move1_PPUps = ppUps[kept[0]];
        converted.Move2_PPUps = kept.Count > 1 ? ppUps[kept[1]] : 0;
        converted.Move3_PPUps = kept.Count > 2 ? ppUps[kept[2]] : 0;
        converted.Move4_PPUps = kept.Count > 3 ? ppUps[kept[3]] : 0;
        converted.HealPP();
    }

    /// <summary>Le Pokémon connaît une attaque que le jeu n'a pas (numéro au-delà du dernier du jeu).</summary>
    private static bool HasMoveAbsentFrom(SaveFile to, PKM pk) =>
        pk.Moves.Any(move => move != 0 && !IsInGame(to, pk, move));

    /// <summary>
    /// L'attaque existe dans le jeu <paramref name="to"/>, au format de <paramref name="pk"/> : connue de lui (Lame Pangéenne
    /// n'existe pas dans Y), pas retirée du jeu (dès la 8e génération : Poursuite dans Épée, presque toutes dans Légendes Arceus),
    /// et, dans Let's Go, parmi celles qu'il a vraiment (Poing Météore n'y est pas, son numéro si).
    /// </summary>
    private static bool IsInGame(SaveFile to, PKM pk, ushort move) =>
        move != 0 && move <= to.MaxMoveID && !MoveInfo.IsDummiedMove(pk, move) && (pk is not PB7 || LetsGoMoves.Value.Contains(move));

    /// <summary>
    /// Attaques de Let's Go (226 sur 742 numéros) : celles qu'une de ses espèces apprend, par niveau, CT ou maître des
    /// capacités, et celles d'événement (Étrennes, Célébration, Mains Jointes). PKHeX a cette liste, mais ne la montre pas.
    /// </summary>
    private static readonly Lazy<HashSet<ushort>> LetsGoMoves = new(() =>
    {
        var learnt = new bool[new PB7().MaxMoveID + 1];
        var source = GameData.GetLearnSource(GameVersion.GP);
        for (ushort species = 1; species <= PersonalTable.GG.MaxSpeciesID; species++)
        for (byte form = 0; form < PersonalTable.GG[species].FormCount; form++)
        {
            if (!PersonalTable.GG.IsPresentInGame(species, form))
                continue;
            var pokemon = new PB7 { Species = species, Form = form, CurrentLevel = 100 };
            source.GetAllMoves(learnt, pokemon, new EvoCriteria { Species = species, Form = form, LevelMax = 100, LevelMin = 1 }, MoveSourceType.All);
        }
        return [(ushort)Move.HoldHands, (ushort)Move.Celebrate, (ushort)Move.HappyHour, .. learnt.Index().Where(m => m.Item).Select(m => (ushort)m.Index)];
    });

    /// <summary>
    /// Les dernières attaques apprises par niveau dans ce jeu, quand aucune attaque d'origine ne peut rester : la conversion
    /// de PKHeX vers Let's Go n'en laisse aucune, et un Pokémon du même format peut ne connaître que des attaques absentes du
    /// jeu (Groudon avec la seule Lame Pangéenne, de Rubis Oméga vers Y).
    /// </summary>
    private static void SetLevelUpMoves(SaveFile to, PKM converted)
    {
        Span<ushort> moves = stackalloc ushort[4];
        GameData.GetLearnSource(LearnVersion(to)).SetEncounterMoves(converted.Species, converted.Form, converted.CurrentLevel, moves);
        converted.SetMoves(moves);
        converted.HealPP();
    }

    /// <summary>
    /// Le jeu dont PKHeX donne les attaques apprises : celui de la sauvegarde, ou, si elle ne dit pas lequel (version de
    /// groupe comme Diamant / Perle, ou aucune : sauvegarde Noire 2 / Blanche 2 vide), le dernier jeu de son format.
    /// </summary>
    internal static GameVersion LearnVersion(SaveFile to) =>
        to.Version.IsValidSavedVersion() ? to.Version : to.Context.GetSingleGameVersion();

    /// <summary>
    /// Refus d'un Pokémon de la 3e génération qui tient une Lettre : elle n'existe plus ensuite (les Lettres de la 4e
    /// génération sont d'autres objets), et son message serait perdu. Le vrai Parc des Amis le refuse aussi.
    /// </summary>
    public const string MailRefusal = "Une Lettre ne peut pas quitter la 3e génération : retire-la d'abord dans le jeu.";

    /// <summary>Refus d'un Pokémon de la 2e génération qui tient une Lettre (elle n'existe plus ensuite, son message serait perdu).</summary>
    public const string Gen2MailRefusal = "Une Lettre ne peut pas quitter la 2e génération : retire-la d'abord dans le jeu.";

    /// <summary>Lettres d'Or / Argent / Cristal (Letr Fleur, puis Letr Surf à Letr Mirage), sans équivalent ensuite.</summary>
    private static readonly HashSet<int> Gen2Mail = [158, .. Enumerable.Range(181, 9)];

    /// <summary>
    /// Pourquoi l'objet tenu ne peut pas quitter sa génération (voir <see cref="HoldsLostItem"/>) : une Lettre de la 2e ou de
    /// la 3e génération (<see cref="MailRefusal"/>), ou un objet de la 2e génération sans équivalent ensuite (ADN Berzerk,
    /// Ruban à Pois, Morceau Brique…), qui ne peut pas non plus revenir dans le sac.
    /// </summary>
    public static string LostItemRefusal(PKM pk, SaveFile to) => pk.Format switch
    {
        3 => MailRefusal,
        _ when Gen2Mail.Contains(pk.HeldItem) => Gen2MailRefusal,
        _ when to.Generation == 1 => $"Son objet ({Gen2ItemName(pk)}) ne peut pas revenir dans ton sac : retire-le d'abord dans le jeu.",
        _ => $"Son objet ({Gen2ItemName(pk)}) n'existe plus après la 2e génération : retire-le d'abord dans le jeu.",
    };

    /// <summary>
    /// Nom français de l'objet tenu par un Pokémon de la 2e génération, sous son numéro d'Or / Argent / Cristal ; « objet
    /// n°255 » pour un numéro au-delà de la liste (sauvegarde trafiquée).
    /// </summary>
    private static string Gen2ItemName(PKM pk)
    {
        var names = GameInfo.GetStrings("fr").GetItemStrings(pk.Context);
        return pk.HeldItem < names.Length ? names[pk.HeldItem] : $"objet n°{pk.HeldItem}";
    }

    /// <summary>
    /// L'objet tenu par <paramref name="pk"/>, au numéro du jeu <paramref name="to"/> : le sien dans la même génération ;
    /// de la 1re, aucun : le vrai Time Capsule en tire un du taux de capture (Ronflex : Restes), le site n'en crée pas (choix de
    /// l'utilisateur, 2026-12-19) ;
    /// depuis la 2e génération, son équivalent dans le jeu (<see cref="SaveBag.HeldItemFromGen2"/> : une CT devient celle
    /// qui apprend la même capacité, 0 s'il n'y en a pas) ; sinon celui de la 4e génération et suivantes (<see cref="SaveBag.HeldItem"/> : 200 est les Restes en 3e
    /// génération, 234 ensuite ; 0 pour une Lettre de la 3e génération, sans équivalent). Un cristal Z que le jeu n'a pas : aucun
    /// (<see cref="LosesZCrystal"/>).
    /// </summary>
    public static int HeldItemIn(PKM pk, SaveFile to) => (pk.Format, to.Generation) switch
    {
        _ when LosesZCrystal(pk, to) => 0,
        var (from, into) when from == into => pk.HeldItem,
        (1, _) => 0,
        (_, 1) => 0,
        (>= 3 and <= 9, 2) => SaveBag.HeldItemToGen2(pk),
        (>= 4 and <= 9, 3) => SaveBag.HeldItemToGen3(pk),
        (2, _) => SaveBag.HeldItemFromGen2(pk, to),
        _ => SaveBag.HeldItem(pk),
    };

    /// <summary>
    /// Le Pokémon de la 2e ou de la 3e génération tient un objet sans équivalent dans les générations suivantes (une Lettre,
    /// voir <see cref="LostItemRefusal"/>) : il ne peut ni le garder, ni le rendre au sac. De même de la 2e vers la 1re, qui
    /// n'a pas d'objet tenu : une Lettre (son message serait perdu) ou un objet que le sac du site ne connaît pas (ADN
    /// Berzerk, Ruban à Pois…).
    /// </summary>
    public static bool HoldsLostItem(PKM pk, SaveFile to) =>
        pk.Format is 2 or 3 && to.Generation != pk.Format && pk.HeldItem != 0
        && (SaveBag.HeldItem(pk) == 0 || (pk.Format == 2 && Gen2Mail.Contains(pk.HeldItem)));

    /// <summary>
    /// L'objet tenu par <paramref name="pk"/> peut rester sur lui dans le jeu <paramref name="to"/> (aucun objet compris, et
    /// un objet sans équivalent, refusé à part : <see cref="HoldsLostItem"/>) ; sinon il retourne au sac de la sauvegarde de
    /// départ (un Abricot de la 2G, absent de la 3G ; tout objet vers la 1G, qui n'en tient pas ; une CT qui y
    /// apprend une autre capacité), sauf un cristal Z, qui disparaît.
    /// </summary>
    public static bool KeepsHeldItemOf(PKM pk, SaveFile to)
    {
        if (to.Generation == 1)
            return pk.HeldItem == 0 || HoldsLostItem(pk, to) || LosesZCrystal(pk, to);
        if (SaveBag.HoldsMachineOfAnotherMove(pk, to))
            return false;
        return HeldItemIn(pk, to) is var item and not 0 ? KeepsHeldItem(to, item) : SaveBag.HeldItem(pk) == 0 || LosesZCrystal(pk, to);
    }

    /// <summary>
    /// Le Pokémon de la 7G tient un cristal Z que ce jeu n'a pas : il disparaît, sans être rendu au sac (choix de l'utilisateur,
    /// 2026-12-20). Ce n'est qu'une copie, sous un autre numéro : le jeu garde l'original dans la poche des cristaux Z.
    /// </summary>
    public static bool LosesZCrystal(PKM pk, SaveFile to) =>
        pk is PK7 && ItemStorage7USUM.ZCrystalHeld.Contains((ushort)pk.HeldItem) && !KeepsHeldItem(to, pk.HeldItem);

    /// <summary>L'objet tenu peut rester sur le Pokémon dans ce jeu (le jeu le connaît et le laisse tenir).</summary>
    public static bool KeepsHeldItem(SaveFile to, int item) =>
        item == 0 || (item <= to.MaxItemID && to.HeldItems.Contains((ushort)item));
}

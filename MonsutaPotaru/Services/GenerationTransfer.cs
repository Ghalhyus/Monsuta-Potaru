using System.Security.Cryptography;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Transfert d'un Pokémon vers une génération plus récente, fait comme le vrai jeu (fiche <c>docs/claude/collection.md</c>,
/// « Transfert entre générations ») : conversion de PKHeX, puis, vers la 8e génération et au-delà, <b>traceur HOME</b>,
/// sans lequel PKHeX juge illégal un Pokémon venu d'un autre jeu. Le dresseur actuel (celui de la sauvegarde d'arrivée)
/// est noté par PKHeX quand le Pokémon est rangé dans la sauvegarde (<c>SetBoxSlotAtIndex</c>, réglages par défaut).
/// <para>
/// Pris en charge pour l'instant (<see cref="Routes"/>) : la 4e génération (Diamant / Perle, Platine, HeartGold /
/// SoulSilver) vers la 5e (Noire / Blanche, Noire 2 / Blanche 2), comme par Poké Transfer, mais objet tenu gardé s'il
/// existe dans le jeu (une CT tenue retourne au sac) et CS gardées (choix de l'utilisateur, 2026-12-09 : le vrai jeu
/// renvoie l'objet au sac et refuse les CS ; PKHeX juge ces Pokémon légaux), vers la 6e (X / Y, Rubis Oméga / Saphir
/// Alpha), comme par Poké Transfer puis Poké Transporter, et vers la 7e (Soleil / Lune / Ultra, puis par Pokémon Bank ; et
/// Let's Go, que le vrai jeu n'accepte pas), mêmes règles, et vers la 8e (Épée / Bouclier, Diamant Étincelant / Perle
/// Scintillante, Légendes Arceus, puis par HOME : traceur HOME) ;
/// la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) vers la 6e
/// (X / Y, Rubis Oméga / Saphir Alpha) et la 7e (Soleil / Lune / Ultra, et Let's Go, que le vrai jeu n'accepte pas), par
/// Poké Transporter et Pokémon Bank, objet tenu gardé (choix de l'utilisateur), et vers la 8e et Écarlate / Violet (par
/// Pokémon Bank puis HOME) ;
/// la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) vers la 7e
/// (Soleil / Lune / Ultra par Pokémon Bank, et Let's Go, que le vrai jeu n'accepte pas : <see cref="ArrivesIllegal"/>),
/// vers la 8e et vers Écarlate / Violet (par Pokémon Bank puis HOME) ;
/// la 7e (Soleil, Lune, Ultra-Soleil, Ultra-Lune ; Let's Go Pikachu / Évoli) vers la 8e (Épée / Bouclier, Diamant
/// Étincelant / Perle Scintillante, Légendes Arceus) et vers Écarlate / Violet ; la 8e vers Écarlate / Violet. Les autres
/// conversions restent celles de PKHeX seul, jusqu'à leur tour.
/// </para>
/// <para>
/// Même génération (choix de l'utilisateur, 2026-12-08), de la 1re à la 9e : entre jeux du même format (Rouge → Bleu,
/// Noire → Noire 2, Épée → Bouclier…), sans conversion, avec les règles de HOME sur la page « Transfert » seulement
/// (<see cref="Finish"/>) ; la 8e génération entre elle (comme HOME) ; Soleil / Lune / Ultra → Let's Go (comme depuis la 6e).
/// Let's Go → Soleil / Lune / Ultra : PKHeX ne sait pas (« NoTransferRoute »).
/// </para>
/// </summary>
public static class GenerationTransfer
{
    /// <summary>
    /// Jeux d'arrivée par HOME, depuis la 7e génération, la 6e et la 5e : la 8e (Épée / Bouclier, Légendes Arceus, Diamant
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
        [EntityContext.Gen4] = [EntityContext.Gen5, EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b],
        [EntityContext.Gen5] = [EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen6] = [EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen7] = [EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen7b] = FromGen7,
        [EntityContext.Gen8] = [EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen8a] = [EntityContext.Gen8, EntityContext.Gen8b, EntityContext.Gen9],
        [EntityContext.Gen8b] = [EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen9],
    };

    /// <summary>
    /// Transferts voulus par l'utilisateur qu'aucun vrai jeu ne fait (4G, 5G, 6G ou 7G → Let's Go, qui ne reçoit que de
    /// Pokémon GO) : le Pokémon arrive illégal pour PKHeX, et ses attaques gardées sont celles que l'espèce apprend dans le
    /// jeu d'arrivée.
    /// </summary>
    private static readonly HashSet<(EntityContext From, EntityContext To)> Unofficial =
        [(EntityContext.Gen4, EntityContext.Gen7b), (EntityContext.Gen5, EntityContext.Gen7b), (EntityContext.Gen6, EntityContext.Gen7b), (EntityContext.Gen7, EntityContext.Gen7b)];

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

    /// <summary>Génération affichée pour un jeu (« 7G »).</summary>
    public static string GenerationLabel(SaveFile sav) => $"{sav.Generation}G";

    /// <summary>Ce Pokémon, au format de son jeu, part vers ce jeu par un transfert pris en charge (Pokémon Bank ou HOME).</summary>
    public static bool IsSupportedTransfer(PKM pk, SaveFile to) => Leads(pk.Context, to);

    /// <summary>
    /// Les Pokémon de <paramref name="from"/> peuvent être transférés directement vers <paramref name="to"/> : vers un autre
    /// format pris en charge, ou entre deux jeux principaux du même format.
    /// </summary>
    public static bool CanTransfer(SaveFile from, SaveFile to) => Leads(from.Context, to) || SameFormat(from, to);

    /// <summary>
    /// Les Pokémon de <paramref name="from"/> arrivent illégaux pour PKHeX dans <paramref name="to"/> : aucun vrai jeu ne
    /// fait ce transfert (4G, 5G, 6G ou 7G → Let's Go). La confirmation de « Transfert » le dit.
    /// </summary>
    public static bool ArrivesIllegal(SaveFile from, SaveFile to) => Unofficial.Contains((from.Context, to.Context));

    /// <summary>
    /// Jeux vers lesquels les Pokémon de <paramref name="from"/> peuvent aller (vide si aucun) : la page « Transfert » y
    /// cherche les sauvegardes stockées proposées comme cible. Ceux de son format d'abord, s'il est d'un jeu principal.
    /// </summary>
    public static IEnumerable<GameVersion> TargetVersions(SaveFile from)
    {
        IEnumerable<EntityContext> own = IsMainGame(from) ? [from.Context] : [];
        IEnumerable<EntityContext> others = Routes.TryGetValue(from.Context, out var targets) ? targets : [];
        return own.Concat(others).SelectMany(c => Games[c]);
    }

    /// <summary>Le contexte <paramref name="from"/> mène à la sauvegarde <paramref name="to"/> (Légendes Z-A : contexte Gen9a, exclu).</summary>
    private static bool Leads(EntityContext from, SaveFile to) =>
        Routes.TryGetValue(from, out var targets) && targets.Contains(to.Context);

    /// <summary>Deux jeux principaux du même format (Rouge et Bleu, Noire et Noire 2, Épée et Bouclier…).</summary>
    private static bool SameFormat(SaveFile from, SaveFile to) => from.Context == to.Context && IsMainGame(from) && IsMainGame(to);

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
        if (!KeepsHeldItem(to, original.HeldItem))
            return false;
        Finish(original, converted, to);
        return true;
    }

    /// <summary>
    /// Règles de HOME sur le Pokémon arrivé (<paramref name="converted"/>, venu de <paramref name="original"/>, dont l'objet
    /// tenu existe dans le jeu) : traceur HOME (dès la 8e génération), objet tenu remis, attaques interdites retirées. Aussi
    /// entre jeux du même format, sans conversion, sur la page « Transfert » (choix de l'utilisateur, 2026-12-08).
    /// </summary>
    public static void Finish(PKM original, PKM converted, SaveFile to)
    {
        Track(converted);
        converted.HeldItem = original.HeldItem;
        KeepValidMoves(original, converted, to, Unofficial.Contains((original.Context, to.Context)) ? to : null);
    }

    /// <summary>
    /// Attaques à l'arrivée (choix de l'utilisateur) : celles d'origine, moins celles que le Pokémon ne peut pas avoir dans le
    /// jeu (absentes du jeu, ou que l'espèce n'y apprend pas), dans leur ordre, avec leurs PP Plus et leurs PP au maximum.
    /// PKHeX seul remplace parfois tout le jeu d'attaques, même valides : il n'est gardé que s'il ne reste aucune attaque
    /// (s'il est vide ou garde une attaque absente du jeu <paramref name="to"/> : dernières attaques apprises par niveau).
    /// La validité de chaque attaque est celle de l'analyse de légalité de PKHeX, sur le Pokémon converti, et sa présence
    /// dans le jeu (l'analyse ne regarde pas le jeu d'arrivée : Lame Pangéenne est valide vers Y) ; pour un transfert
    /// qu'aucun vrai jeu ne fait (<paramref name="unofficial"/> : le jeu d'arrivée), l'analyse rejette tout, et ce sont les
    /// attaques que l'espèce apprend dans ce jeu, quelle que soit son origine.
    /// </summary>
    private static void KeepValidMoves(PKM original, PKM converted, SaveFile to, SaveFile? unofficial)
    {
        ushort[] moves = [original.Move1, original.Move2, original.Move3, original.Move4];
        var valid = unofficial is null ? LegalMoves(converted, moves) : LearnableMoves(unofficial, converted, moves);
        KeepMoves(original, converted, to, valid);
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
        KeepMoves(pk, copy, to, [true, true, true, true]);
        return copy;
    }

    /// <summary>
    /// Donne à <paramref name="converted"/> les attaques d'origine jugées <paramref name="valid"/> et présentes dans le jeu,
    /// dans leur ordre, avec leurs PP Plus et leurs PP au maximum (voir <see cref="KeepValidMoves"/>).
    /// </summary>
    private static void KeepMoves(PKM original, PKM converted, SaveFile to, bool[] valid)
    {
        ushort[] moves = [original.Move1, original.Move2, original.Move3, original.Move4];
        int[] ppUps = [original.Move1_PPUps, original.Move2_PPUps, original.Move3_PPUps, original.Move4_PPUps];
        // Une attaque que le jeu n'a pas part aussi, même jugée valide par PKHeX (Lame Pangéenne d'un Groudon de Rubis
        // Oméga vers Y : X / Y n'ont pas les attaques ajoutées par Rubis Oméga / Saphir Alpha).
        var kept = Enumerable.Range(0, moves.Length).Where(i => moves[i] != 0 && moves[i] <= to.MaxMoveID && valid[i]).ToList();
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

    /// <summary>Validité de chaque attaque selon l'analyse de légalité de PKHeX, sur le Pokémon converti.</summary>
    private static bool[] LegalMoves(PKM converted, ushort[] moves)
    {
        var trial = converted.Clone();
        trial.SetMoves(moves);
        return [.. new LegalityAnalysis(trial).Info.Moves.Select(m => m.Valid)];
    }

    /// <summary>Les attaques que l'espèce apprend dans ce jeu à son niveau (par niveau, CT, donneur de capacités), sans regarder d'où elle vient.</summary>
    private static bool[] LearnableMoves(SaveFile to, PKM converted, ushort[] moves)
    {
        var learnable = new bool[converted.MaxMoveID + 1];
        var evolution = new EvoCriteria { Species = converted.Species, Form = converted.Form, LevelMax = converted.CurrentLevel, LevelMin = 1 };
        GameData.GetLearnSource(LearnVersion(to)).GetAllMoves(learnable, converted, evolution, MoveSourceType.All);
        return [.. moves.Select(m => m < learnable.Length && learnable[m])];
    }

    /// <summary>Le Pokémon connaît une attaque que le jeu n'a pas (numéro au-delà du dernier du jeu).</summary>
    private static bool HasMoveAbsentFrom(SaveFile to, PKM pk) =>
        pk.Move1 > to.MaxMoveID || pk.Move2 > to.MaxMoveID || pk.Move3 > to.MaxMoveID || pk.Move4 > to.MaxMoveID;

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
    private static GameVersion LearnVersion(SaveFile to) =>
        to.Version.IsValidSavedVersion() ? to.Version : to.Context.GetSingleGameVersion();

    /// <summary>L'objet tenu peut rester sur le Pokémon dans ce jeu (le jeu le connaît et le laisse tenir).</summary>
    public static bool KeepsHeldItem(SaveFile to, int item) =>
        item == 0 || (item <= to.MaxItemID && to.HeldItems.Contains((ushort)item));
}

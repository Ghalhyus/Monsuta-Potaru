using System.Security.Cryptography;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Transfert d'un Pokémon vers une génération plus récente, fait comme le vrai jeu (fiche <c>docs/claude/collection.md</c>,
/// « Transfert entre générations ») : conversion de PKHeX, puis, vers la 8e génération et au-delà, <b>traceur HOME</b>,
/// sans lequel PKHeX juge illégal un Pokémon venu d'un autre jeu. Le dresseur actuel (celui de la sauvegarde d'arrivée)
/// est noté par PKHeX quand le Pokémon est rangé dans la sauvegarde (<c>SetBoxSlotAtIndex</c>, réglages par défaut).
/// <para>
/// Pris en charge pour l'instant (<see cref="Routes"/>) : la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) vers la 6e
/// (X / Y, Rubis Oméga / Saphir Alpha) et la 7e (Soleil / Lune / Ultra, et Let's Go, que le vrai jeu n'accepte pas), par
/// Poké Transporter et Pokémon Bank, objet tenu gardé (choix de l'utilisateur), et vers la 8e (par Pokémon Bank puis HOME) ;
/// la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) vers la 7e
/// (Soleil / Lune / Ultra par Pokémon Bank, et Let's Go, que le vrai jeu n'accepte pas : <see cref="ArrivesIllegal"/>),
/// vers la 8e et vers Écarlate / Violet (par Pokémon Bank puis HOME) ;
/// la 7e (Soleil, Lune, Ultra-Soleil, Ultra-Lune ; Let's Go Pikachu / Évoli) vers la 8e (Épée / Bouclier, Diamant
/// Étincelant / Perle Scintillante, Légendes Arceus) et vers Écarlate / Violet ; la 8e vers Écarlate / Violet. Les autres
/// conversions restent celles de PKHeX seul, jusqu'à leur tour.
/// </para>
/// </summary>
public static class GenerationTransfer
{
    /// <summary>
    /// Jeux d'arrivée par HOME, depuis la 7e génération et la 6e : la 8e (Épée / Bouclier, Légendes Arceus, Diamant
    /// Étincelant / Perle Scintillante) et Écarlate / Violet.
    /// </summary>
    private static readonly EntityContext[] FromGen7 =
        [EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b, EntityContext.Gen9];

    /// <summary>
    /// Transferts pris en charge : contexte du jeu d'origine → contextes des jeux d'arrivée. Écarlate / Violet seulement en
    /// 9e génération (Légendes Z-A viendra à part).
    /// </summary>
    private static readonly Dictionary<EntityContext, EntityContext[]> Routes = new()
    {
        [EntityContext.Gen5] =
            [EntityContext.Gen6, EntityContext.Gen7, EntityContext.Gen7b, EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b],
        [EntityContext.Gen6] = [EntityContext.Gen7, EntityContext.Gen7b, .. FromGen7],
        [EntityContext.Gen7] = FromGen7,
        [EntityContext.Gen7b] = FromGen7,
        [EntityContext.Gen8] = [EntityContext.Gen9],
        [EntityContext.Gen8a] = [EntityContext.Gen9],
        [EntityContext.Gen8b] = [EntityContext.Gen9],
    };

    /// <summary>
    /// Transferts voulus par l'utilisateur qu'aucun vrai jeu ne fait (5G ou 6G → Let's Go, qui ne reçoit que de Pokémon GO) :
    /// le Pokémon arrive illégal pour PKHeX, et ses attaques gardées sont celles que l'espèce apprend dans le jeu d'arrivée.
    /// </summary>
    private static readonly HashSet<(EntityContext From, EntityContext To)> Unofficial =
        [(EntityContext.Gen5, EntityContext.Gen7b), (EntityContext.Gen6, EntityContext.Gen7b)];

    /// <summary>Versions de chaque jeu d'arrivée, pour reconnaître les sauvegardes stockées par leur nom de jeu.</summary>
    private static readonly Dictionary<EntityContext, GameVersion[]> TargetGames = new()
    {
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

    /// <summary>Les Pokémon de <paramref name="from"/> peuvent être transférés directement vers <paramref name="to"/>.</summary>
    public static bool CanTransfer(SaveFile from, SaveFile to) => Leads(from.Context, to);

    /// <summary>
    /// Les Pokémon de <paramref name="from"/> arrivent illégaux pour PKHeX dans <paramref name="to"/> : aucun vrai jeu ne
    /// fait ce transfert (5G ou 6G → Let's Go). La confirmation de « Transfert » le dit.
    /// </summary>
    public static bool ArrivesIllegal(SaveFile from, SaveFile to) => Unofficial.Contains((from.Context, to.Context));

    /// <summary>
    /// Jeux vers lesquels les Pokémon de <paramref name="from"/> peuvent aller (vide si aucun) : la page « Transfert » y
    /// cherche les sauvegardes stockées proposées comme cible.
    /// </summary>
    public static IEnumerable<GameVersion> TargetVersions(SaveFile from) =>
        Routes.TryGetValue(from.Context, out var targets) ? targets.SelectMany(c => TargetGames[c]) : [];

    /// <summary>Le contexte <paramref name="from"/> mène à la sauvegarde <paramref name="to"/> (Légendes Z-A : contexte Gen9a, exclu).</summary>
    private static bool Leads(EntityContext from, SaveFile to) =>
        Routes.TryGetValue(from, out var targets) && targets.Contains(to.Context);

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
        Track(converted);
        converted.HeldItem = original.HeldItem;
        KeepValidMoves(original, converted, Unofficial.Contains((original.Context, to.Context)) ? to : null);
        return true;
    }

    /// <summary>
    /// Attaques à l'arrivée (choix de l'utilisateur) : celles d'origine, moins celles que le Pokémon ne peut pas avoir dans le
    /// jeu (absentes du jeu, ou que l'espèce n'y apprend pas), dans leur ordre, avec leurs PP Plus et leurs PP au maximum.
    /// PKHeX seul remplace parfois tout le jeu d'attaques, même valides : il n'est gardé que s'il ne reste aucune attaque.
    /// La validité de chaque attaque est celle de l'analyse de légalité de PKHeX, sur le Pokémon converti ; pour un transfert
    /// qu'aucun vrai jeu ne fait (<paramref name="unofficial"/> : le jeu d'arrivée), l'analyse rejette tout, et ce sont les
    /// attaques que l'espèce apprend dans ce jeu, quelle que soit son origine.
    /// </summary>
    private static void KeepValidMoves(PKM original, PKM converted, SaveFile? unofficial)
    {
        ushort[] moves = [original.Move1, original.Move2, original.Move3, original.Move4];
        int[] ppUps = [original.Move1_PPUps, original.Move2_PPUps, original.Move3_PPUps, original.Move4_PPUps];
        var valid = unofficial is null ? LegalMoves(converted, moves) : LearnableMoves(unofficial, converted, moves);
        var kept = Enumerable.Range(0, moves.Length).Where(i => moves[i] != 0 && valid[i]).ToList();
        if (kept.Count == 0)
        {
            if (unofficial is not null && converted.Move1 == 0)
                SetLevelUpMoves(unofficial, converted);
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
        GameData.GetLearnSource(to.Version).GetAllMoves(learnable, converted, evolution, MoveSourceType.All);
        return [.. moves.Select(m => m < learnable.Length && learnable[m])];
    }

    /// <summary>Les dernières attaques apprises par niveau dans ce jeu (la conversion de PKHeX vers Let's Go n'en laisse aucune).</summary>
    private static void SetLevelUpMoves(SaveFile to, PKM converted)
    {
        Span<ushort> moves = stackalloc ushort[4];
        GameData.GetLearnSource(to.Version).SetEncounterMoves(converted.Species, converted.Form, converted.CurrentLevel, moves);
        converted.SetMoves(moves);
        converted.HealPP();
    }

    /// <summary>L'objet tenu peut rester sur le Pokémon dans ce jeu (le jeu le connaît et le laisse tenir).</summary>
    public static bool KeepsHeldItem(SaveFile to, int item) =>
        item == 0 || (item <= to.MaxItemID && to.HeldItems.Contains((ushort)item));
}

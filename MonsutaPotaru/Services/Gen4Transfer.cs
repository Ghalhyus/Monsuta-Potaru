using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 4e génération (Diamant / Perle, Platine, HeartGold / SoulSilver) au format de la 3e (Rubis /
/// Saphir, Émeraude, Rouge Feu / Vert Feuille), qu'aucun vrai jeu ne fait et où PKHeX ne rend jamais la main : règles
/// choisies par l'utilisateur (2026-12-19, fiche <c>docs/claude/collection.md</c>, « 4G → 3G ») :
/// <list type="bullet">
/// <item>gardés : espèce (de la 3G seulement), PID (donc nature, sexe, chromatique), IV, EV, expérience, dresseur et ID secret,
/// surnom, langue, bonheur, Pokérus, concours, marquages et rubans que la 3G connaît ;</item>
/// <item>Zarbi garde sa lettre, que la 3G lit dans le PID : il en reçoit un autre, de même nature et de même chromatique
/// (<see cref="LetterPid"/>) ;</item>
/// <item>un talent ajouté en 4G devient celui que l'espèce a en 3G ; une Ball inconnue de la 3G, une Poké Ball ; Deoxys
/// prend la forme du jeu d'arrivée (la 3G ne la note pas) ;</item>
/// <item>jeu d'origine : le sien s'il est né en 3G, sinon celui d'arrivée ; lieu « Échange in-game », niveau de rencontre : le
/// niveau actuel, sauf si le site a retenu ceux de la 3G à sa montée (<see cref="TransferMemories"/>) ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 4G est retenu par le site et rendu au retour (<see cref="TransferMemories"/>).
/// </summary>
public static class Gen4Transfer
{
    /// <summary>Lieu de rencontre « Échange in-game » de la 3e génération.</summary>
    private const ushort InGameTrade = 254;

    /// <summary>Dernière Ball de la 3G (Honor Ball) ; la 4G ajoute la Sombre Ball et les suivantes.</summary>
    private const byte LastGen3Ball = (byte)Ball.Premier;

    /// <summary>Lettres de Zarbi (A à Z, « ! », « ? ») : la forme, notée sur 5 bits, peut dépasser dans une sauvegarde trafiquée.</summary>
    private const byte UnownLetters = 28;

    /// <summary>
    /// Le Pokémon au format de la 3G (aussi l'étape vers la 2G ou la 1G : <paramref name="to"/> plus ancien, sans jeu d'origine, voir
    /// <see cref="Stage"/>), ou null (<paramref name="result"/>) : œuf (NoTransferRoute), Pichu Troizépi
    /// ou Zarbi d'une lettre qui n'existe pas (IncompatibleForm), Pokémon coréen, aucun jeu de la 3G ne l'étant (IncompatibleLanguageGB). L'espèce est vérifiée avant
    /// (<see cref="SaveSession"/>). <paramref name="kept"/> : son souvenir de la 3G, s'il en est monté (null : aucun).
    /// </summary>
    public static PK3? Convert(PK4 pk, SaveFile to, TransferMemory? kept, out EntityConverterResult result) =>
        Convert(pk, to.Generation == 3 ? PokemonOrigins.ArrivalGame(to) : GameVersion.Any, kept, out result);

    /// <summary>
    /// Le Pokémon de la 3G par lequel passe un Pokémon de la 4G qui descend plus bas, toujours le même pour un Pokémon
    /// (<see cref="TransferMemories"/> le retient). Né en 4G, il n'a pas de jeu d'origine (Any) : il n'est arrivé dans aucun
    /// jeu de la 3G (<see cref="Gen3Memories.NeverInGen3"/>).
    /// </summary>
    public static PK3 Stage(PK4 pk, TransferMemory? kept) => Convert(pk, GameVersion.Any, kept, out var result)
        ?? throw new InvalidOperationException($"Étape 4G → 3G impossible ({result}).");

    private static PK3? Convert(PK4 pk, GameVersion arrival, TransferMemory? kept, out EntityConverterResult result)
    {
        result = pk switch
        {
            { IsEgg: true } => EntityConverterResult.NoTransferRoute,
            { Species: (ushort)Species.Pichu, Form: not 0 } => EntityConverterResult.IncompatibleForm,
            { Species: (ushort)Species.Unown, Form: >= UnownLetters } => EntityConverterResult.IncompatibleForm,
            { Language: (int)LanguageID.Korean } => EntityConverterResult.IncompatibleLanguageGB,
            _ => EntityConverterResult.Success,
        };
        if (result != EntityConverterResult.Success)
            return null;

        var arrived = new PK3
        {
            Species = pk.Species,
            Language = pk.Language, // avant les noms : il décide de leur alphabet
            PID = LetterPid(pk),
            TID16 = pk.TID16,
            SID16 = pk.SID16,
            EXP = pk.EXP,
            OriginalTrainerGender = pk.OriginalTrainerGender,
            OriginalTrainerFriendship = pk.OriginalTrainerFriendship,
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            Version = pk.Gen3 ? pk.Version : arrival,
            Ball = pk.Ball is > 0 and <= LastGen3Ball ? pk.Ball : (byte)Ball.Poke,
            MetLocation = InGameTrade,
            MetLevel = pk.CurrentLevel,
            // Sans cette marque, Mew et Deoxys n'obéissent pas en 3G.
            FatefulEncounter = pk.FatefulEncounter || pk.Species is (ushort)Species.Mew or (ushort)Species.Deoxys,
            IV_HP = pk.IV_HP, IV_ATK = pk.IV_ATK, IV_DEF = pk.IV_DEF, IV_SPE = pk.IV_SPE, IV_SPA = pk.IV_SPA, IV_SPD = pk.IV_SPD,
            MarkingCircle = pk.MarkingCircle, MarkingTriangle = pk.MarkingTriangle, MarkingSquare = pk.MarkingSquare, MarkingHeart = pk.MarkingHeart,
        };
        CopyEvs(pk, arrived);
        pk.CopyContestStatsTo(arrived);
        CopyRibbons(pk, arrived);
        arrived.OriginalTrainerName = Gen2Transfer.TargetText(arrived, pk.OriginalTrainerName);
        arrived.Nickname = NicknameIn3G(pk, arrived);
        arrived.AbilityBit = AbilityBit(pk);
        if (kept is not null)
            RestoreCapture(arrived, kept);
        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
        return arrived;
    }

    /// <summary>Lieu, niveau et Ball de capture de la 3G, perdus à la montée, que le site a retenus.</summary>
    private static void RestoreCapture(PK3 arrived, TransferMemory kept)
    {
        var gen3 = new PK3(kept.Data.ToArray());
        arrived.MetLocation = gen3.MetLocation;
        arrived.MetLevel = gen3.MetLevel;
        arrived.Ball = gen3.Ball;
        arrived.FatefulEncounter = gen3.FatefulEncounter;
    }

    internal static void CopyEvs(PKM from, PKM to)
    {
        (to.EV_HP, to.EV_ATK, to.EV_DEF) = (Ev(from.EV_HP), Ev(from.EV_ATK), Ev(from.EV_DEF));
        (to.EV_SPE, to.EV_SPA, to.EV_SPD) = (Ev(from.EV_SPE), Ev(from.EV_SPA), Ev(from.EV_SPD));

        int Ev(int value) => Math.Min(value, to.MaxEV); // 255 jusqu'à la 5G, 252 ensuite
    }

    /// <summary>Rubans que la 3G connaît ; ceux des concours y sont des compteurs (Normal, Super, Hyper, Master).</summary>
    private static void CopyRibbons(PK4 from, PK3 to)
    {
        from.CopyRibbonSetCommon3(to);
        from.CopyRibbonSetEvent3(to);
        to.RibbonWinning = from.RibbonWinning;
        to.RibbonVictory = from.RibbonVictory;
        to.RibbonCountG3Cool = Rank(from.RibbonG3Cool, from.RibbonG3CoolSuper, from.RibbonG3CoolHyper, from.RibbonG3CoolMaster);
        to.RibbonCountG3Beauty = Rank(from.RibbonG3Beauty, from.RibbonG3BeautySuper, from.RibbonG3BeautyHyper, from.RibbonG3BeautyMaster);
        to.RibbonCountG3Cute = Rank(from.RibbonG3Cute, from.RibbonG3CuteSuper, from.RibbonG3CuteHyper, from.RibbonG3CuteMaster);
        to.RibbonCountG3Smart = Rank(from.RibbonG3Smart, from.RibbonG3SmartSuper, from.RibbonG3SmartHyper, from.RibbonG3SmartMaster);
        to.RibbonCountG3Tough = Rank(from.RibbonG3Tough, from.RibbonG3ToughSuper, from.RibbonG3ToughHyper, from.RibbonG3ToughMaster);
    }

    /// <summary>Le plus haut rang obtenu, de 0 (aucun) à 4 (Master).</summary>
    private static byte Rank(params ReadOnlySpan<bool> ribbons) => (byte)(ribbons.LastIndexOf(true) + 1);

    /// <summary>Son surnom, écrit avec les caractères de la 3G ; sans surnom (ou s'il n'en reste rien), le nom de l'espèce.</summary>
    private static string NicknameIn3G(PK4 pk, PK3 arrived)
    {
        var nickname = pk.IsNicknamed ? Gen2Transfer.TargetText(arrived, pk.Nickname) : "";
        var probe = arrived.Clone();
        probe.Nickname = nickname;
        return probe.Nickname.Length > 0 ? nickname : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk.Language, 3);
    }

    /// <summary>
    /// Le Pokémon a-t-il en 3G le second talent de son espèce ? Le même qu'en 4G si la 3G l'a ; sinon (talent ajouté en 4G,
    /// Pieds Confus de Roucool) l'espèce n'en a qu'un en 3G, le premier.
    /// </summary>
    private static bool AbilityBit(PK4 pk)
    {
        var gen3 = PersonalTable.E[pk.Species];
        return gen3.Ability1 != gen3.Ability2 && pk.Ability == gen3.Ability2;
    }

    /// <summary>
    /// Le PID en 3G : le sien, sauf pour un Zarbi dont il ne donne pas la lettre (la 4G la note à part) : un autre, de même
    /// nature, qui donne la lettre et garde le chromatique (choix de l'utilisateur : l'apparence d'abord). Tiré d'un hasard
    /// fixé par le Pokémon : annuler puis refaire le transfert redonne le même.
    /// </summary>
    private static uint LetterPid(PK4 pk)
    {
        if (pk.Species != (ushort)Species.Unown || EntityPID.GetUnownForm3(pk.PID) == pk.Form)
            return pk.PID;
        var random = new Gen2Transfer.PidRandom((ulong)pk.PID << 32 | pk.ID32);
        for (var i = 0; i < Gen2Transfer.MaxTries; i++) // une lettre sur 28, une nature sur 25 : quelques centaines d'essais
        {
            var next = random.Next();
            var pid = pk.IsShiny ? ShinyPid(next, pk) : (uint)next;
            if (EntityPID.GetUnownForm3(pid) == pk.Form && pid % 25 == pk.PID % 25 && IsShiny(pid, pk) == pk.IsShiny)
                return pid;
        }
        throw new InvalidOperationException($"Aucun PID trouvé pour la forme n°{pk.Form} de Zarbi.");
    }

    /// <summary>Un PID chromatique pour le dresseur de ce Pokémon.</summary>
    internal static uint ShinyPid(ulong next, PKM pk)
    {
        var low = (uint)next & 0xFFFF;
        var high = (uint)(pk.TID16 ^ pk.SID16) ^ low ^ (uint)(next >> 32 & 7);
        return high << 16 | low;
    }

    /// <summary>Ce PID est chromatique pour le dresseur de ce Pokémon (règle de la 3G à la 5G).</summary>
    internal static bool IsShiny(uint pid, PKM pk) => (pk.TID16 ^ pk.SID16 ^ (pid >> 16) ^ (pid & 0xFFFF)) < 8;
}

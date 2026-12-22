using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 3e génération (Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille) au format de la 2e
/// (Or, Argent, Cristal), que ni PKHeX ni aucun vrai jeu ne fait : règles choisies par l'utilisateur (2026-12-18, fiche
/// <c>docs/claude/collection.md</c>, « 3G → 2G ») :
/// <list type="bullet">
/// <item>gardés : espèce (de la 2G seulement), expérience (donc niveau), surnom et dresseur (écrits avec les caractères de la
/// 2G : <see cref="Gen2Transfer.TargetText"/>), ID du dresseur (sans l'ID secret), bonheur, Pokérus ;</item>
/// <item>DV tirés des IV (IV ÷ 2, l'Attaque Spéciale pour le Spécial), ajustés au plus près pour garder l'apparence :
/// chromatique, puis lettre de Zarbi, puis sexe, qui dépendent tous des DV en 2G (<see cref="Dvs"/>) ; un Pokémon venu de
/// la 2G (IV = DV × 2 + 1) retrouve exactement ses DV ;</item>
/// <item>expérience de stats = EV² (255 → 65 025 : les stats restent presque les mêmes), le Spécial d'après le plus grand
/// des EV d'Attaque Spéciale et de Défense Spéciale (<see cref="GameBoyTraining"/>) ;</item>
/// <item>un Pokémon monté de la Game Boy (<see cref="TransferMemories.GameBoy"/>) redevient celui qu'il y était : expérience de stats,
/// données de capture de Cristal, noms, avec ce qu'il a gagné ou perdu depuis (choix de l'utilisateur, 2026-12-22) ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/> (attaques de la 3G oubliées,
/// objet traduit ou rendu au sac de la 3G).</item>
/// </list>
/// Ce que la 2G n'a pas (PID, nature, talent, IV, EV, Ball, rubans, lieu, langue, ID secret, jeu d'origine) est retenu par
/// le site et rendu au retour (<see cref="Gen3Memories"/>).
/// </summary>
public static class Gen3Transfer
{
    private const ushort Unown = 201;

    /// <summary>Lettres de Zarbi de la 2G : A à Z (pas « ! » ni « ? », ajoutés en 3G).</summary>
    private const int Gen2UnownLetters = 26;

    /// <summary>
    /// Le Pokémon au format de la 2G (aussi l'étape vers la 1G : <paramref name="to"/> de la 1G), ou null (<paramref name="result"/>) : œuf (NoTransferRoute), lettre de Zarbi absente de
    /// la 2G (IncompatibleForm), cartouche japonaise vers un jeu non japonais ou l'inverse, ou jeu coréen, qu'aucun Pokémon
    /// de la 3G ne peut rejoindre (IncompatibleLanguageGB). L'espèce est vérifiée avant (<see cref="SaveSession"/>).
    /// <paramref name="gameBoy"/> : le Pokémon qu'il était sur Game Boy avant de monter (null : il n'en vient pas).
    /// </summary>
    public static PK2? Convert(PK3 pk, SaveFile to, TransferMemory? gameBoy, out EntityConverterResult result)
    {
        var japanese = pk.Language == (int)LanguageID.Japanese;
        result = pk switch
        {
            { IsEgg: true } => EntityConverterResult.NoTransferRoute,
            { Species: Unown, Form: >= Gen2UnownLetters } => EntityConverterResult.IncompatibleForm,
            _ when to is SAV2 { Korean: true } || japanese != IsJapanese(to) => EntityConverterResult.IncompatibleLanguageGB,
            _ => EntityConverterResult.Success,
        };
        if (result != EntityConverterResult.Success)
            return null;

        var before = gameBoy is null ? null : TransferMemories.ReadGameBoy(gameBoy);
        var pk2 = new PK2(japanese)
        {
            Species = pk.Species,
            TID16 = pk.TID16,
            EXP = pk.EXP,
            DV16 = Dvs(pk),
            CurrentFriendship = pk.OriginalTrainerFriendship,
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            CaughtData = before?.CaughtData ?? 0,
        };
        GameBoyTraining.Return(pk2, pk, before);
        pk2.OriginalTrainerName = before?.OriginalTrainerName ?? Gen2Transfer.TargetText(pk2, pk.OriginalTrainerName);
        pk2.Nickname = Nickname(pk, pk2, to, gameBoy, before);
        // Une attaque absente de la 2G laisse sa place vide : son numéro, gardé sur un octet, en désignerait une autre
        // (Surchauffe, 315, devenait Blizzard, 59)
        ushort Known(ushort move) => move <= pk2.MaxMoveID ? move : (ushort)0;
        pk2.SetMoves([Known(pk.Move1), Known(pk.Move2), Known(pk.Move3), Known(pk.Move4)]);
        pk2.Move1_PPUps = pk2.Move1 == 0 ? 0 : pk.Move1_PPUps;
        pk2.Move2_PPUps = pk2.Move2 == 0 ? 0 : pk.Move2_PPUps;
        pk2.Move3_PPUps = pk2.Move3 == 0 ? 0 : pk.Move3_PPUps;
        pk2.Move4_PPUps = pk2.Move4 == 0 ? 0 : pk.Move4_PPUps;
        pk2.HealPP();
        pk2.ResetPartyStats();
        return pk2;
    }

    /// <summary>
    /// Langue du nom de l'espèce d'un Pokémon sans surnom : la sienne (le japonais pour une cartouche japonaise), sauf une
    /// langue inconnue : celle de la sauvegarde d'arrivée, sinon l'anglais.
    /// </summary>
    private static int NameLanguage(PK3 pk, SaveFile to) => pk.Language switch
    {
        (int)LanguageID.Japanese or (int)LanguageID.English or (int)LanguageID.French or (int)LanguageID.German or (int)LanguageID.Spanish or (int)LanguageID.Italian => pk.Language,
        _ => to.Language > 0 ? to.Language : (int)LanguageID.English,
    };

    /// <summary>Sauvegarde d'une cartouche japonaise de la 1G ou de la 2G.</summary>
    private static bool IsJapanese(SaveFile sav) => sav is SAV1 { Japanese: true } or SAV2 { Japanese: true };

    /// <summary>
    /// Son nom : celui qu'il avait sur Game Boy (<paramref name="before"/>) s'il n'a pas changé depuis, aux caractères près que la 3G
    /// n'a pas (« Nezuko V× »), sinon son surnom, ou le nom de l'espèce.
    /// </summary>
    private static string Nickname(PK3 pk, PK2 arrived, SaveFile to, TransferMemory? gameBoy, PK2? before)
    {
        if (pk.IsNicknamed)
            return before is not null && pk.Nickname == Gen2Transfer.TargetText(pk, gameBoy!.Nickname) ? before.Nickname : Gen2Transfer.TargetText(arrived, pk.Nickname);
        var hadNone = before?.Species == pk.Species && !SpeciesName.IsNicknamedAnyLanguage(before.Species, before.Nickname, EntityContext.Gen2);
        return hadNone ? before!.Nickname : SpeciesName.GetSpeciesNameGeneration(pk.Species, NameLanguage(pk, to), 2);
    }

    /// <summary>
    /// Les DV (Attaque, Défense, Vitesse, Spécial ; les PV en découlent) les plus proches de IV ÷ 2 qui gardent, dans
    /// l'ordre, le chromatique, la lettre de Zarbi et le sexe du Pokémon (choix de l'utilisateur, 2026-12-18). Quand les
    /// trois ne peuvent aller ensemble (pas de femelle chromatique pour une espèce à 87,5 % de mâles en 2G, deux lettres
    /// seulement pour un Zarbi chromatique), le premier passe devant : la confirmation dit ce qui change.
    /// </summary>
    internal static ushort Dvs(PK3 pk)
    {
        int[] wanted = [pk.IV_ATK / 2, pk.IV_DEF / 2, pk.IV_SPE / 2, pk.IV_SPA / 2];
        var genders = GendersByAttack(pk.Species);
        var best = (Score: int.MaxValue, Dvs: 0);
        for (var dvs = 0; dvs <= ushort.MaxValue; dvs++)
        {
            int[] dv = [dvs >> 12, dvs >> 8 & 15, dvs >> 4 & 15, dvs & 15];
            var score = Distance(dv, wanted) + Penalty(pk, dv, genders[dv[0]]);
            if (score < best.Score)
                best = (score, dvs);
        }
        return (ushort)best.Dvs;
    }

    /// <summary>Écart total entre ces DV et ceux tirés des IV.</summary>
    private static int Distance(int[] dv, int[] wanted) => Enumerable.Range(0, 4).Sum(i => Math.Abs(dv[i] - wanted[i]));

    /// <summary>
    /// Ce que ces DV (Attaque, Défense, Vitesse, Spécial) changeraient de l'apparence, en ordre d'importance : chromatique,
    /// lettre de Zarbi, sexe (<paramref name="gender"/> : celui que donne leur Attaque) ; toujours plus que n'importe quel
    /// écart (60 au plus).
    /// </summary>
    private static int Penalty(PK3 pk, int[] dv, byte gender)
    {
        var penalty = 0;
        if (IsShiny(dv[0], dv[1], dv[2], dv[3]) != pk.IsShiny)
            penalty += 10_000;
        if (pk.Species == Unown && UnownLetter(dv[0], dv[1], dv[2], dv[3]) != pk.Form)
            penalty += 1_000;
        if (gender != pk.Gender)
            penalty += 100;
        return penalty;
    }

    /// <summary>Sexe en 2G selon le DV d'Attaque (de 0 à 15), pour cette espèce : PKHeX le calcule comme le jeu.</summary>
    private static byte[] GendersByAttack(ushort species)
    {
        var probe = new PK2 { Species = species };
        return [.. Enumerable.Range(0, 16).Select(atk =>
        {
            probe.DV16 = (ushort)(atk << 12);
            return probe.Gender;
        })];
    }

    /// <summary>Chromatique en 2G : Défense, Vitesse et Spécial à 10, Attaque 2, 3, 6, 7, 10, 11, 14 ou 15.</summary>
    private static bool IsShiny(int atk, int def, int spe, int spc) => def == 10 && spe == 10 && spc == 10 && (atk & 2) != 0;

    /// <summary>Lettre de Zarbi en 2G (0 : A) : les bits 1 et 2 de chaque DV, divisés par 10.</summary>
    internal static int UnownLetter(int atk, int def, int spe, int spc) =>
        ((atk & 6) << 5 | (def & 6) << 3 | (spe & 6) << 1 | (spc & 6) >> 1) / 10;
}

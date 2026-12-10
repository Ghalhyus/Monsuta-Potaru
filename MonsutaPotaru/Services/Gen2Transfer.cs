using System.Security.Cryptography;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 2e génération (Or, Argent, Cristal) au format de la 3e (Rubis / Saphir, Émeraude, Rouge
/// Feu / Vert Feuille), que PKHeX ne fait pas (et ne rend jamais la main : voir <see cref="GenerationTransfer.Convert"/>).
/// Aucun vrai jeu ne la fait non plus : règles choisies par l'utilisateur (2026-12-10, fiche <c>docs/claude/collection.md</c>,
/// « 2G → 3G ») :
/// <list type="bullet">
/// <item>gardés : espèce, expérience (donc niveau), surnom, dresseur (ID secret 0 : la 2G n'en a pas ; fille ou garçon
/// d'après Cristal, sinon garçon), bonheur, Pokérus, attaques et PP Plus, chromatique, sexe et lettre de Zarbi ;</item>
/// <item>IV tirés des DV : DV × 2 + 1 (15 → 31), le Spécial pour l'Attaque Spéciale et la Défense Spéciale ;</item>
/// <item>EV à 0 (comme Poké Transporter) ; nature = expérience modulo 25 (règle de Poké Transporter) ; talent au hasard
/// entre les deux de l'espèce ;</item>
/// <item>jeu d'origine : celui d'arrivée (la 3G ne connaît pas les jeux Game Boy), lieu « Échange in-game », niveau de
/// rencontre : le niveau actuel, Poké Ball.</item>
/// </list>
/// En 3G, nature, sexe, chromatique et lettre de Zarbi viennent tous du PID : il est tiré au hasard jusqu'à les donner tous
/// (<see cref="FindPid"/>). L'objet tenu est posé ensuite par <see cref="GenerationTransfer.Complete"/>.
/// </summary>
public static class Gen2Transfer
{
    /// <summary>Lieu de rencontre « Échange in-game » de la 3e génération.</summary>
    private const ushort TradeLocation = 254;

    private const ushort Unown = 201, Mew = 151;

    /// <summary>Plus qu'assez : un PID convenable sort en moyenne en moins de 6 000 essais (Zarbi, nature, sexe).</summary>
    private const int MaxTries = 5_000_000;

    /// <summary>Le Pokémon au format de la 3e génération, pour une sauvegarde de <paramref name="to"/>.</summary>
    public static PK3 Convert(PK2 pk, SaveFile to)
    {
        var pk3 = new PK3
        {
            Species = pk.Species,
            Language = LanguageOf(pk, to),
            Version = GenerationTransfer.LearnVersion(to),
            TID16 = pk.TID16,
            SID16 = 0,
            OriginalTrainerName = Gen3Text(pk.OriginalTrainerName),
            OriginalTrainerGender = pk.OriginalTrainerGender,
            EXP = pk.EXP,
            OriginalTrainerFriendship = pk.CurrentFriendship,
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            MetLocation = TradeLocation,
            MetLevel = pk.CurrentLevel,
            Ball = (byte)Ball.Poke,
            // Sans cette marque, un Mew de la 3e génération n'obéit pas (comme ceux distribués lors d'événements).
            FatefulEncounter = pk.Species == Mew,
        };
        // Un surnom est un nom qui n'est celui de l'espèce dans aucune langue (la 2G ne note pas s'il y en a un).
        var nicknamed = SpeciesName.IsNicknamedAnyLanguage(pk.Species, pk.Nickname, EntityContext.Gen2);
        pk3.IsNicknamed = nicknamed;
        pk3.Nickname = nicknamed ? Gen3Text(pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk3.Language, 3);
        pk3.SetIVs([Iv(pk.IV_HP), Iv(pk.IV_ATK), Iv(pk.IV_DEF), Iv(pk.IV_SPE), Iv(pk.IV_SPA), Iv(pk.IV_SPD)]);

        pk3.PID = FindPid(pk);
        var personal = PersonalTable.E[pk.Species];
        pk3.RefreshAbility(personal.Ability1 != personal.Ability2 ? (int)(pk3.PID & 1) : 0);

        pk3.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        pk3.Move1_PPUps = pk.Move1_PPUps;
        pk3.Move2_PPUps = pk.Move2_PPUps;
        pk3.Move3_PPUps = pk.Move3_PPUps;
        pk3.Move4_PPUps = pk.Move4_PPUps;
        pk3.HealPP();
        pk3.ResetPartyStats();
        pk3.RefreshChecksum();
        return pk3;
    }

    /// <summary>
    /// Caractères des noms de la 2G absents de la 3G (PKHeX les supprimerait : « Nezuko V× » devenait « Nezuko V »), et leur
    /// sosie en 3G.
    /// </summary>
    private static readonly Dictionary<char, char> Lookalikes = new() { ['×'] = 'x', ['['] = '(', [']'] = ')', ['’'] = '\'', ['“'] = '"', ['”'] = '"' };

    /// <summary>Un nom de la 2G écrit avec les caractères de la 3G : sosies (<see cref="Lookalikes"/>), chiffres et lettres pleine chasse en ASCII.</summary>
    private static string Gen3Text(string text) => new([.. text.Select(c => c switch
    {
        >= '０' and <= 'ｚ' => (char)(c - '０' + '0'),
        _ => Lookalikes.GetValueOrDefault(c, c),
    })]);

    /// <summary>IV de la 3e génération (0 à 31) tiré d'un DV de la 2e (0 à 15) : un DV au maximum donne un IV au maximum.</summary>
    private static int Iv(int dv) => dv * 2 + 1;

    /// <summary>
    /// Langue du Pokémon : japonaise pour une cartouche japonaise ; sinon celle du jeu d'arrivée (<see cref="TargetLanguage"/>),
    /// ni une sauvegarde de 2G ni ses Pokémon ne disant la leur, sauf pour un Pokémon qui porte le nom de son espèce dans
    /// une autre langue seulement (« CYNDAQUIL » vers un jeu français) : cette langue.
    /// </summary>
    private static int LanguageOf(PK2 pk, SaveFile to)
    {
        if (pk.Japanese)
            return (int)LanguageID.Japanese;
        var language = TargetLanguage(to);
        var named = SpeciesName.GetSpeciesNameLanguage(pk.Species, language, pk.Nickname, EntityContext.Gen2);
        return named > 0 ? named : language;
    }

    /// <summary>
    /// Langue du jeu d'arrivée, pour un Pokémon d'une cartouche non japonaise : celle de la sauvegarde si PKHeX la connaît,
    /// sinon la plus fréquente parmi ses Pokémon (une sauvegarde de 3G ne note pas sa langue, ses Pokémon si), sinon
    /// l'anglais. Jamais le japonais.
    /// </summary>
    private static int TargetLanguage(SaveFile to)
    {
        if (to.Language is > 0 and not (int)LanguageID.Japanese)
            return to.Language;
        return to.BoxData.Where(p => p.Species != 0 && p.Language is > 0 and not (int)LanguageID.Japanese)
            .GroupBy(p => p.Language)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault((int)LanguageID.English);
    }

    /// <summary>
    /// Un PID qui donne la nature (expérience modulo 25), le sexe, le chromatique (pour le dresseur de la 2G, ID secret 0) et
    /// la lettre de Zarbi du Pokémon de la 2e génération.
    /// </summary>
    private static uint FindPid(PK2 pk)
    {
        var nature = pk.EXP % 25;
        var ratio = PersonalTable.E[pk.Species].Gender;
        for (var i = 0; i < MaxTries; i++)
        {
            var pid = RandomPid(pk.IsShiny, pk.TID16);
            if (pid % 25 == nature && IsShiny(pid, pk.TID16) == pk.IsShiny && EntityGender.GetFromPIDAndRatio(pid, ratio) == pk.Gender
                && (pk.Species != Unown || EntityPID.GetUnownForm3(pid) == pk.Form))
                return pid;
        }
        throw new InvalidOperationException($"Aucun PID trouvé pour l'espèce n°{pk.Species}.");
    }

    /// <summary>Un PID au hasard ; chromatique pour le dresseur <paramref name="tid"/> (ID secret 0) si <paramref name="shiny"/>.</summary>
    private static uint RandomPid(bool shiny, ushort tid)
    {
        var pid = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(sizeof(uint)));
        if (!shiny)
            return pid;
        var low = pid & 0xFFFF;
        var high = (tid ^ low ^ (uint)RandomNumberGenerator.GetInt32(8)) & 0xFFFF;
        return high << 16 | low;
    }

    /// <summary>Le PID est chromatique pour ce dresseur (ID secret 0), au sens de la 3e génération.</summary>
    private static bool IsShiny(uint pid, ushort tid) => (tid ^ (pid >> 16) ^ (pid & 0xFFFF)) < 8;
}

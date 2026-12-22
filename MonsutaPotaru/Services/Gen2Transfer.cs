using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 2e génération (Or, Argent, Cristal) au format d'un jeu plus récent : la 3e génération
/// (Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille), la 4e (Diamant / Perle, Platine, HeartGold / SoulSilver), la 5e
/// (Noire / Blanche, Noire 2 / Blanche 2), la 6e (X / Y, Rubis Oméga / Saphir Alpha), la 7e (Soleil / Lune / Ultra,
/// Let's Go Pikachu / Évoli), la 8e (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) et la 9e
/// (Écarlate / Violet), que
/// PKHeX ne fait pas (et ne rend jamais la main vers la 3G : voir <see cref="GenerationTransfer.Convert"/>). Aucun vrai jeu
/// ne la fait non plus (sauf la Console virtuelle de la 3DS vers la 7G, la 8G et la 9G, par Poké Transporter, Pokémon Bank et
/// HOME, que l'utilisateur a choisi de ne pas imiter, 2026-12-10 : mêmes règles que vers la 3G) : règles choisies par l'utilisateur (2026-12-10, fiche <c>docs/claude/collection.md</c>, « 2G → 3G »
/// et suivantes) :
/// <list type="bullet">
/// <item>gardés : espèce, expérience (donc niveau), surnom, dresseur (ID secret 0 : la 2G n'en a pas ; fille ou garçon
/// d'après Cristal, sinon garçon), bonheur, Pokérus, attaques et PP Plus (CS comprises), chromatique, sexe et lettre de
/// Zarbi ;</item>
/// <item>IV tirés des DV : DV × 2 + 1 (15 → 31), le Spécial pour l'Attaque Spéciale et la Défense Spéciale ;</item>
/// <item>EV tirés de l'expérience de stats (<see cref="GameBoyTraining"/>, choix de l'utilisateur, 2026-12-22) ; nature = expérience modulo 25 (règle de Poké Transporter) ; talent entre les
/// deux de l'espèce dans le jeu d'arrivée, tiré des DV et de l'ID du dresseur (toujours le même pour un Pokémon :
/// <see cref="FindPid"/>) ;</item>
/// <item>jeu d'origine : celui d'arrivée de la 3e à la 6e génération (aucune ne connaît les jeux Game Boy) ; dès la 7e (sauf
/// Let's Go), le jeu Game Boy d'où vient le Pokémon s'il est connu exactement (<see cref="PokemonOrigins.ArrivalVersion"/>,
/// choix de l'utilisateur, 2026-12-11), lieu « Échange in-game »
/// (<see cref="TradeLocation"/>), niveau de rencontre : le niveau actuel, Poké Ball (de Hisui dans Légendes Arceus).</item>
/// </list>
/// Le Pokémon est d'abord bâti au format de la 3e génération, où nature, sexe, chromatique et lettre de Zarbi viennent
/// tous du PID, avec le talent : il est tiré au hasard jusqu'à les donner tous (<see cref="FindPid"/>). Vers la 4e génération et les
/// suivantes, PKHeX le convertit ensuite comme par le Parc des Amis (puis Poké Fret, Poké Transporter, Pokémon Bank, HOME), puis l'origine, le bonheur, les noms, le talent
/// et les attaques sont refaits (<see cref="Arrive"/> : ces transferts notent leur propre lieu, remettent le bonheur à la
/// valeur de base de l'espèce et retirent les CS). L'objet tenu est posé par <see cref="GenerationTransfer.Complete"/>.
/// </summary>
public static class Gen2Transfer
{
    private const ushort Unown = 201, Mew = 151;

    /// <summary>Plus qu'assez : un PID convenable sort en moyenne en moins de 6 000 essais (Zarbi, nature, sexe).</summary>
    internal const int MaxTries = 5_000_000;

    /// <summary>
    /// Le Pokémon au format du jeu de <paramref name="to"/> (3e à 7e génération) ; null si PKHeX refuse la dernière étape
    /// (<paramref name="result"/> : une espèce absente de Let's Go, IncompatibleSpecies). <paramref name="origin"/> : le jeu
    /// Game Boy d'où il vient (Any : inconnu).
    /// </summary>
    public static PKM? Convert(PK2 pk, SaveFile to, out EntityConverterResult result, GameVersion origin = GameVersion.Any)
    {
        var pk3 = new PK3
        {
            Species = pk.Species,
            TID16 = pk.TID16,
            SID16 = 0,
            EXP = pk.EXP,
            PID = FindPid(pk),
        };
        pk3.SetIVs([Iv(pk.IV_HP), Iv(pk.IV_ATK), Iv(pk.IV_DEF), Iv(pk.IV_SPE), Iv(pk.IV_SPA), Iv(pk.IV_SPD)]);
        GameBoyTraining.Set(pk3, GameBoyTraining.Evs(pk));
        Arrive(pk, pk3, to, origin);
        result = EntityConverterResult.Success;
        if (to.Generation == 3)
            return pk3;
        var arrived = EntityConverter.ConvertToType(pk3, to.PKMType, out result);
        if (arrived is not null)
            Arrive(pk, arrived, to, origin);
        return arrived;
    }

    /// <summary>
    /// Ce que le Pokémon arrivé (<paramref name="arrived"/>, au format de la 3G ou du jeu d'arrivée) garde de celui de la 2G
    /// et son origine : langue, noms, jeu, lieu et niveau de rencontre, Poké Ball, talent, attaques.
    /// </summary>
    private static void Arrive(PK2 pk, PKM arrived, SaveFile to, GameVersion origin)
    {
        arrived.Language = LanguageOf(pk, to);
        arrived.Version = PokemonOrigins.ArrivalVersion(arrived, to, origin);
        arrived.OriginalTrainerName = pk.OriginalTrainerName == GameBoyTradeTrainer ? TradeTrainerName : TargetText(arrived, pk.OriginalTrainerName);
        arrived.OriginalTrainerGender = pk.OriginalTrainerGender;
        // Le Parc des Amis, Poké Fret et Poké Transporter remettent le bonheur à la valeur de base de l'espèce : celui de la 2G reste.
        arrived.OriginalTrainerFriendship = pk.CurrentFriendship;
        arrived.PokerusStrain = pk.PokerusStrain;
        arrived.PokerusDays = pk.PokerusDays;
        // Un surnom est un nom qui n'est celui de l'espèce dans aucune langue (la 2G ne note pas s'il y en a un).
        var nicknamed = SpeciesName.IsNicknamedAnyLanguage(pk.Species, pk.Nickname, EntityContext.Gen2);
        arrived.IsNicknamed = nicknamed;
        arrived.Nickname = nicknamed ? TargetText(arrived, pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, arrived.Language, arrived.Format);
        arrived.MetLocation = TradeLocation(arrived.Format);
        arrived.MetLevel = pk.CurrentLevel;
        arrived.Ball = (byte)(arrived is PA8 ? Ball.LAPoke : Ball.Poke);
        // Sans cette marque, un Mew de la 3e génération ou des suivantes n'obéit pas (comme ceux distribués lors d'événements).
        arrived.FatefulEncounter = pk.Species == Mew;
        // Dès la 6e génération, le pays et la région de la console du jeu d'arrivée (PKHeX en met d'autres).
        if (arrived is IRegionOrigin region && to is IRegionOrigin console)
            console.CopyRegionOrigin(region);
        var abilities = (IPersonalAbility12)arrived.PersonalInfo;
        arrived.RefreshAbility(abilities.Ability1 != abilities.Ability2 ? AbilityBit(arrived) : 0);

        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        arrived.Move1_PPUps = pk.Move1_PPUps;
        arrived.Move2_PPUps = pk.Move2_PPUps;
        arrived.Move3_PPUps = pk.Move3_PPUps;
        arrived.Move4_PPUps = pk.Move4_PPUps;
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
    }

    /// <summary>
    /// Talent (premier ou second de l'espèce, jamais le caché) que donne le PID : son bit 0 jusqu'à la 4e génération, son
    /// bit 16 en 5e (gardé ensuite par Poké Transporter).
    /// </summary>
    private static int AbilityBit(PKM arrived) => (int)(arrived.Format >= 5 ? arrived.PID >> 16 : arrived.PID) & 1;

    /// <summary>
    /// Dresseur d'un Pokémon reçu par échange in-game en 1G (Canarticho « DUX » de Bleu) : le symbole « TRAINER » du jeu, en
    /// une seule case, que PKHeX note « * » et que les générations suivantes ne savent pas écrire (le nom arrivait vide).
    /// </summary>
    private const string GameBoyTradeTrainer = "*";

    /// <summary>
    /// Ce qu'il devient : le mot que ce symbole affiche dans le jeu anglais, qui tient dans les 7 lettres de la 3G (choix de
    /// l'utilisateur, 2026-12-11).
    /// </summary>
    private const string TradeTrainerName = "TRAINER";

    /// <summary>Lieu de rencontre « Échange in-game » : 254 en 3e génération, « Échange Link (PNJ) » ensuite.</summary>
    private static ushort TradeLocation(byte format) => format switch
    {
        3 => 254,
        4 => 2001,
        5 => 30002,
        _ => 30001,
    };

    /// <summary>
    /// Caractères des noms de la 2G absents d'une génération suivante (PKHeX les supprimerait : « Nezuko V× » devenait
    /// « Nezuko V » en 3G), et leur sosie.
    /// </summary>
    private static readonly Dictionary<char, char> Lookalikes = new() { ['×'] = 'x', ['['] = '(', [']'] = ')', ['’'] = '\'', ['“'] = '"', ['”'] = '"' };

    /// <summary>
    /// Un nom écrit avec les caractères du Pokémon arrivé (selon son format et sa langue) : chaque caractère qu'il ne sait
    /// pas écrire prend son sosie (<see cref="Lookalikes"/>), un chiffre ou une lettre pleine chasse son équivalent ASCII,
    /// une lettre accentuée sa lettre sans accent (de la 3G vers la 2G). « × » reste dès la 4G.
    /// </summary>
    internal static string TargetText(PKM arrived, string text)
    {
        var probe = arrived.Clone();
        return new([.. text.Select(c => Fits(probe, c) ? c : Lookalike(c))]);
    }

    /// <summary>Le Pokémon <paramref name="probe"/> sait écrire ce caractère dans son nom.</summary>
    private static bool Fits(PKM probe, char c)
    {
        probe.Nickname = c.ToString();
        return probe.Nickname == c.ToString();
    }

    private static char Lookalike(char c) => c is >= '０' and <= 'ｚ' ? (char)(c - '０' + '0') : Lookalikes.GetValueOrDefault(c, WithoutAccent(c));

    /// <summary>La lettre sans son accent (« é » → « e »), sinon le caractère lui-même.</summary>
    private static char WithoutAccent(char c) => c.ToString().Normalize(System.Text.NormalizationForm.FormD)[0];

    /// <summary>IV de la 3e génération et suivantes (0 à 31) tiré d'un DV de la 2e (0 à 15) : un DV au maximum donne un IV au maximum.</summary>
    private static int Iv(int dv) => dv * 2 + 1;

    /// <summary>
    /// Langue du Pokémon : japonaise ou coréenne pour une cartouche japonaise ou coréenne (un Pokémon coréen ne va pas en
    /// 3G : <see cref="GenerationTransfer.Convert"/>) ; sinon celle du jeu d'arrivée (<see cref="TargetLanguage"/>), ni une
    /// sauvegarde de 2G ni ses Pokémon ne disant la leur, sauf pour un Pokémon qui porte le nom de son espèce dans une autre
    /// langue seulement (« CYNDAQUIL » vers un jeu français) : cette langue.
    /// </summary>
    private static int LanguageOf(PK2 pk, SaveFile to)
    {
        if (pk.Japanese)
            return (int)LanguageID.Japanese;
        if (pk.Korean)
            return (int)LanguageID.Korean;
        var language = TargetLanguage(to);
        var named = SpeciesName.GetSpeciesNameLanguage(pk.Species, language, pk.Nickname, EntityContext.Gen2);
        return named > 0 ? named : language;
    }

    /// <summary>
    /// Langue du jeu d'arrivée, pour un Pokémon d'une cartouche non japonaise : celle de la sauvegarde si PKHeX la connaît,
    /// sinon la plus fréquente parmi ses Pokémon (une sauvegarde de 3G ne note pas sa langue, ses Pokémon si), sinon
    /// l'anglais. Jamais le japonais ni le coréen, qui n'écrivent pas les noms des cartouches occidentales.
    /// </summary>
    private static int TargetLanguage(SaveFile to)
    {
        if (IsWestern(to.Language))
            return to.Language;
        return to.BoxData.Where(p => p.Species != 0 && IsWestern(p.Language))
            .GroupBy(p => p.Language)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault((int)LanguageID.English);
    }

    /// <summary>Langue connue, ni japonaise ni coréenne.</summary>
    private static bool IsWestern(int language) => language is > 0 and not ((int)LanguageID.Japanese or (int)LanguageID.Korean);

    /// <summary>
    /// Un PID qui donne la nature (expérience modulo 25), le sexe, le chromatique (pour le dresseur de la 2G, ID secret 0) et
    /// la lettre de Zarbi du Pokémon de la 2e génération, et son talent (<see cref="HasAbility"/>). Tiré d'un hasard fixé
    /// par les DV et l'ID du dresseur, qui ne changent jamais (<see cref="PidRandom"/>) : annuler puis refaire le transfert
    /// redonne le même Pokémon, sans relancer le talent ; gagner de l'expérience dans le jeu de la 2G change la nature, pas le
    /// talent (premier ou second de l'espèce, gardé à l'évolution comme dans les jeux).
    /// </summary>
    private static uint FindPid(PK2 pk)
    {
        var random = new PidRandom((ulong)pk.TID16 << 16 | pk.DV16);
        var ability = (uint)(random.Next() >> 63);
        var nature = pk.EXP % 25;
        var ratio = PersonalTable.E[pk.Species].Gender;
        for (var i = 0; i < MaxTries; i++)
        {
            var pid = NextPid(random, pk.IsShiny, pk.TID16);
            if (pid % 25 == nature && ShinyAsIn(pid, pk) && EntityGender.GetFromPIDAndRatio(pid, ratio) == pk.Gender
                && (pk.Species == Unown ? EntityPID.GetUnownForm3(pid) == pk.Form : HasAbility(pid, ability)))
                return pid;
        }
        throw new InvalidOperationException($"Aucun PID trouvé pour l'espèce n°{pk.Species}.");
    }

    /// <summary>
    /// Le PID donne ce talent (0 : le premier, 1 : le second) dans toutes les générations : son bit 0 jusqu'à la 4e, son bit
    /// 16 dès la 5e (<see cref="AbilityBit"/>). Zarbi n'en a qu'un, et sa lettre ne laisserait que des lettres paires.
    /// </summary>
    private static bool HasAbility(uint pid, uint ability) => (pid & 1) == ability && (pid >> 16 & 1) == ability;

    /// <summary>Le PID suivant ; chromatique pour le dresseur <paramref name="tid"/> (ID secret 0) si <paramref name="shiny"/>.</summary>
    private static uint NextPid(PidRandom random, bool shiny, ushort tid)
    {
        var next = random.Next();
        var pid = (uint)next;
        if (!shiny)
            return pid;
        var low = pid & 0xFFFF;
        var high = (tid ^ low ^ (uint)(next >> 32 & 7)) & 0xFFFF;
        return high << 16 | low;
    }

    /// <summary>
    /// Suite de nombres au hasard fixée par sa graine (SplitMix64 : la même sur toutes les versions de .NET, contrairement à
    /// <see cref="Random"/>).
    /// </summary>
    internal sealed class PidRandom(ulong seed)
    {
        private ulong state = seed;

        public ulong Next()
        {
            var z = state += 0x9E3779B97F4A7C15;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }

    /// <summary>
    /// Le PID est chromatique pour le dresseur de la 2G (ID secret 0) si et seulement si le Pokémon l'est, dans toutes les
    /// générations : moins de 8 jusqu'à la 5e, moins de 16 dès la 6e (un PID entre les deux deviendrait chromatique en 6G).
    /// </summary>
    private static bool ShinyAsIn(uint pid, PK2 pk)
    {
        var xor = pk.TID16 ^ (pid >> 16) ^ (pid & 0xFFFF);
        return pk.IsShiny ? xor < 8 : xor >= 16;
    }
}

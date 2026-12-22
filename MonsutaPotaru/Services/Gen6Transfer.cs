using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) au format de la 5e (Noire / Blanche,
/// Noire 2 / Blanche 2), qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire : règles choisies par l'utilisateur
/// (2026-12-20, fiche <c>docs/claude/collection.md</c>, « 6G → 5G ») :
/// <list type="bullet">
/// <item>gardés : espèce (de la 5G seulement), nature, sexe, chromatique, IV, EV, expérience, dresseur et ID secret, langue,
/// Ball, bonheur, Pokérus, concours, marquages et rubans que la 5G connaît ;</item>
/// <item>PID : la 5G en tire le sexe, le chromatique et le talent, que la 6G note à part ; un Pokémon né en 6G en reçoit donc
/// souvent un autre (<see cref="Pid"/>), un Pokémon né avant retrouve le sien ;</item>
/// <item>Spinda garde ses taches, que la 6G tire de sa constante de chiffrement : elle devient son PID, une seule tache se
/// décalant s'il le faut pour garder son sexe (<see cref="SpindaPid"/>) ; chromatique, il le reste avec d'autres taches ;</item>
/// <item>talent que l'espèce n'a pas en 5G : celui du même emplacement (caché compris) ;</item>
/// <item>Pikachu Cosplay : un Pikachu normal ; forme que Noire / Blanche n'ont pas (<see cref="IsBlack2Form"/>) : la
/// normale ;</item>
/// <item>surnom de plus de 10 lettres, nom de dresseur de plus de 7 : coupés (<see cref="PKM.Nickname"/> le fait) ;</item>
/// <item>né en 6G : jeu d'arrivée, lieu « Échange Link (PNJ) » au niveau actuel ; né avant : son jeu et son lieu, que la 6G
/// garde, et ce que sa montée lui avait fait perdre, si le site l'a retenu (<see cref="TransferMemories"/>) ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 6G est retenu par le site et rendu au retour (<see cref="TransferMemories"/>).
/// </summary>
public static class Gen6Transfer
{
    /// <summary>Lieu de rencontre « Échange Link (PNJ) » de la 5e génération.</summary>
    private const ushort InGameTrade = 30002;

    /// <summary>
    /// Le Pokémon au format de la 5G, ou null (<paramref name="result"/>) pour un œuf (NoTransferRoute). L'espèce est vérifiée
    /// avant (<see cref="SaveSession"/>). <paramref name="past"/> : ses souvenirs des générations d'où il est monté.
    /// </summary>
    public static PK5? Convert(PK6 pk, SaveFile to, PokemonPast past, out EntityConverterResult result)
    {
        result = pk.IsEgg ? EntityConverterResult.NoTransferRoute : EntityConverterResult.Success;
        return pk.IsEgg ? null : Convert(pk, PokemonOrigins.ArrivalGame(to), FormIn(pk, to), past);
    }

    /// <summary>
    /// Le Pokémon de la 5G par lequel passe un Pokémon de la 6G (pas un œuf) qui descend plus bas, toujours le même pour un
    /// Pokémon (<see cref="TransferMemories"/> le retient). Né en 6G, il n'a pas de jeu d'origine (Any) : il n'est arrivé dans
    /// aucun jeu de la 5G (<see cref="TransferMemories.NeverIn"/>). Il garde son objet, qui donne sa forme à Arceus et à Giratina.
    /// </summary>
    public static PK5 Stage(PK6 pk, PokemonPast past)
    {
        var stage = Convert(pk, GameVersion.Any, IsCosplayPikachu(pk) ? (byte)0 : Gen5Transfer.HeldForm(pk, 5), past);
        stage.HeldItem = pk.HeldItem;
        stage.RefreshChecksum();
        return stage;
    }

    private static PK5 Convert(PK6 pk, GameVersion arrival, byte form, PokemonPast past)
    {
        var arrived = new PK5
        {
            Species = pk.Species,
            Form = form,
            Language = pk.Language, // avant les noms : il décide de leur alphabet
            PID = Pid(pk),
            Nature = pk.Nature,
            Gender = pk.Gender,
            TID16 = pk.TID16,
            SID16 = pk.SID16,
            EXP = pk.EXP,
            Ability = Ability(pk, form),
            HiddenAbility = pk.AbilityNumber == 4,
            OriginalTrainerGender = pk.OriginalTrainerGender,
            OriginalTrainerFriendship = pk.CurrentFriendship, // la 6G en a un par dresseur : celui du dresseur actuel
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            MarkingValue = pk.MarkingValue,
            Version = BornBefore(pk) ? pk.Version : arrival,
            Ball = pk.Ball,
            FatefulEncounter = pk.FatefulEncounter,
            IV_HP = pk.IV_HP, IV_ATK = pk.IV_ATK, IV_DEF = pk.IV_DEF, IV_SPE = pk.IV_SPE, IV_SPA = pk.IV_SPA, IV_SPD = pk.IV_SPD,
        };
        Gen4Transfer.CopyEvs(pk, arrived);
        pk.CopyContestStatsTo(arrived);
        TransferMemories.AddRibbons(arrived, pk);
        CopyCapture(pk, arrived);
        arrived.OriginalTrainerName = Gen2Transfer.TargetText(arrived, pk.OriginalTrainerName);
        arrived.IsNicknamed = pk.IsNicknamed;
        arrived.Nickname = pk.IsNicknamed ? Gen2Transfer.TargetText(arrived, pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk.Language, 5);
        TransferMemories.RestoreBeforeGen6(arrived, past);
        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
        return arrived;
    }

    /// <summary>
    /// Né dans un jeu d'avant la 6G : il le note, et son lieu de capture en 5G est un vrai. Ni un Pokémon né en 6G, ni l'étape
    /// d'un Pokémon né en 7G (<see cref="Gen7Transfer.Stage"/>), sans jeu d'origine.
    /// </summary>
    internal static bool BornBefore(PK6 pk) => pk is { Gen6: false, Version: not GameVersion.Any };

    /// <summary>Né en 6G ou après, il a été reçu par échange ; né avant, il garde son lieu de capture (ou de Poké Fret), que la 6G a gardé.</summary>
    private static void CopyCapture(PK6 pk, PK5 arrived)
    {
        if (!BornBefore(pk))
        {
            arrived.MetLocation = InGameTrade;
            arrived.MetLevel = pk.CurrentLevel;
            arrived.MetDate = EncounterDate.GetDateNDS();
            return;
        }
        arrived.MetLocation = pk.MetLocation;
        arrived.MetLevel = pk.MetLevel;
        arrived.MetDate = pk.MetDate;
        arrived.EggLocation = pk.EggLocation;
        arrived.EggMetDate = pk.EggMetDate;
        arrived.GroundTile = pk.GroundTile;
    }

    /// <summary>
    /// Le talent en 5G : le même si l'espèce l'y a, sinon celui du même emplacement (Battant de Rondoudou : Joli Sourire ;
    /// Infiltration, caché, de Funécire : Marque Ombre, caché aussi).
    /// </summary>
    private static int Ability(PK6 pk, byte form)
    {
        var gen5 = PersonalTable.B2W2[pk.Species, form];
        int[] abilities = [gen5.Ability1, gen5.Ability2, gen5.AbilityH];
        return abilities.Contains(pk.Ability) ? pk.Ability : abilities[pk.AbilityNumber switch { 2 => 1, 4 => 2, _ => 0 }];
    }

    /// <summary>
    /// La forme dans ce jeu : la même, sauf celle d'un Pikachu Cosplay et celle que Noire / Blanche n'ont pas (la normale ; Kyurem
    /// fusionné la garde, et le jeu le refuse), et
    /// celles qui suivent l'objet tenu (<see cref="Gen5Transfer.HeldForm"/> : Arceus Fée, sans sa Plaque Pixie, est normal).
    /// </summary>
    private static byte FormIn(PK6 pk, SaveFile to)
    {
        var form = IsCosplayPikachu(pk) ? (byte)0 : Gen5Transfer.HeldForm(pk, 5);
        return IsBlack2Form(pk.Species, form) && !IsFusedKyurem(pk.Species, form) && !to.Personal.IsPresentInGame(pk.Species, form) ? (byte)0 : form;
    }

    /// <summary>
    /// Kyurem Blanc ou Noir : refusé dans Noire / Blanche, qui n'ont pas ces formes, au lieu d'y devenir normal (choix de l'utilisateur,
    /// 2026-12-22 : le dragon absorbé reste dans la sauvegarde de départ).
    /// </summary>
    public static bool IsFusedKyurem(ushort species, byte form) => species == (ushort)Species.Kyurem && form != 0;

    /// <summary>Forme ajoutée par Noire 2 / Blanche 2 : Boréas, Fulguris et Démétéros Totémiques, Kyurem Blanc et Noir, Keldeo Décidé.</summary>
    public static bool IsBlack2Form(ushort species, byte form) => form != 0
        && (Species)species is (Species.Tornadus or Species.Thundurus or Species.Landorus or Species.Kyurem or Species.Keldeo);

    /// <summary>Pikachu Cosplay de Rubis Oméga / Saphir Alpha (formes 1 à 6 de la 6G ; ce sont les casquettes en 7G).</summary>
    public static bool IsCosplayPikachu(PKM pk) => pk is PK6 { Species: (ushort)Species.Pikachu, Form: not 0 };

    /// <summary>
    /// Ce Pokémon sans son costume s'il est un Pikachu Cosplay (une copie), lui-même sinon : hors de Rubis Oméga / Saphir Alpha,
    /// il devient un Pikachu normal, et le site garde son costume (choix de l'utilisateur, 2026-12-20 ; la vraie Pokémon Bank le
    /// refuse, et X / Y ne connaissent pas ces formes).
    /// </summary>
    public static PK6 WithoutCostume(PK6 pk)
    {
        if (!IsCosplayPikachu(pk))
            return pk;
        var normal = pk.Clone();
        normal.Form = 0;
        return normal;
    }

    /// <summary>
    /// Le PID en 5G. Né avant la 6G : celui qu'il avait, que la 6G garde dans sa constante de chiffrement (elle change parfois
    /// le PID pour qu'il ne devienne pas chromatique). Né en 6G : le sien s'il donne déjà son sexe, son chromatique et son
    /// talent ; sinon un autre, tiré d'un hasard fixé par le Pokémon : annuler puis refaire le transfert redonne le même. Un
    /// sexe impossible (données trafiquées) n'est pas cherché : aucun PID ne le donnerait. Celui d'un Spinda chromatique, dont les
    /// taches changent de toute façon, donne aussi sa nature : la 4G, où Spinda garde son PID, la gardera.
    /// </summary>
    private static uint Pid(PK6 pk)
    {
        if (BornBefore(pk) && Looks(pk.EncryptionConstant, pk))
            return pk.EncryptionConstant;
        if (pk is { Species: (ushort)Species.Spinda, IsShiny: false })
            return SpindaPid(pk);
        if (Fits(pk.PID, pk))
            return pk.PID;
        var random = new Gen2Transfer.PidRandom((ulong)pk.PID << 32 | pk.ID32);
        while (true) // un sexe sur huit au plus rare, un talent sur deux, une évolution de Chenipotte sur deux : quelques dizaines d'essais
        {
            var next = random.Next();
            var pid = pk.IsShiny ? Gen4Transfer.ShinyPid(next, pk) : (uint)next;
            if (Fits(pid, pk))
                return pid;
        }
    }

    /// <summary>
    /// Les taches d'un Spinda (une par octet : quatre bits en largeur, quatre en hauteur) : celles de la 6G, dont seule la
    /// première, celle de l'octet qui donne le sexe, se décale, du moins possible.
    /// </summary>
    private static uint SpindaPid(PK6 pk)
    {
        var (spots, first) = (pk.EncryptionConstant & 0xFFFFFF00, (int)(pk.EncryptionConstant & 0xFF));
        return Enumerable.Range(0, 256).Where(spot => Looks(spots | (uint)spot, pk))
            .OrderBy(spot => Math.Abs((spot & 15) - (first & 15)) + Math.Abs((spot >> 4) - (first >> 4)))
            .Select(spot => spots | (uint)spot)
            .FirstOrDefault(pk.EncryptionConstant);
    }

    /// <summary>Ce PID donne au Pokémon son sexe et sa couleur en 5G.</summary>
    private static bool Looks(uint pid, PK6 pk)
    {
        var gen5 = PersonalTable.B2W2[pk.Species];
        return Gen4Transfer.IsShiny(pid, pk) == pk.IsShiny
            && (!gen5.IsDualGender || pk.Gender > 1 || EntityGender.GetFromPIDAndRatio(pid, gen5.Gender) == pk.Gender);
    }

    /// <summary>De même, avec l'emplacement de son talent (bit 16, sauf caché) et l'évolution de Chenipotte, que la 6G tire de sa constante de chiffrement.</summary>
    private static bool Fits(uint pid, PK6 pk) => Looks(pid, pk)
        && (pk.Species != (ushort)Species.Spinda || pk.Nature > Nature.Quirky || pid % 25 == (uint)pk.Nature)
        && (pk.AbilityNumber == 4 || (pid >> 16 & 1) == (pk.AbilityNumber == 2 ? 1u : 0u))
        && ((pk.Species != (ushort)Species.Wurmple && !WurmpleUtil.IsWurmpleEvo(pk.Species))
            || WurmpleUtil.GetWurmpleEvoVal(pid) == WurmpleUtil.GetWurmpleEvoVal(pk.EncryptionConstant));
}

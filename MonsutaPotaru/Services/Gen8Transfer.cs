using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) au
/// format de la 7e (Soleil à Ultra-Lune, et Let's Go), qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire : règles
/// choisies par l'utilisateur (2026-12-21, fiche <c>docs/claude/collection.md</c>, « 8G → 7G »). De même d'Écarlate / Violet, droit
/// en 7G, sans passer par un jeu de la 8G, qui n'a pas toutes ses espèces (« 9G → 7G »), et de Let's Go vers Soleil à Ultra-Lune
/// (2026-12-21 ; ses bonbons, sa taille et son poids restent dans son souvenir de Let's Go) :
/// <list type="bullet">
/// <item>gardés : PID, constante de chiffrement, sexe, chromatique, IV, entraînement ultime, EV (0 dans Let's Go, qui n'en a
/// pas), expérience, noms, dresseur et ID secret, langue, bonheur, Pokérus, concours, marquages, et les rubans de la 7G ;</item>
/// <item>refusés : un œuf, une espèce ou une forme que le jeu n'a pas (Galar, Hisui, Paldea, casquette Monde) ; Dialga et Palkia
/// Originels, qui peuvent changer de forme, y prennent la normale ;</item>
/// <item>menthe, que la 7G ne connaît pas : sa nature devient la vraie ;</item>
/// <item>talent que l'espèce n'a pas en 7G : celui du même emplacement ; Ball de Hisui : celle du même nom (Poké, Super, Hyper,
/// Masse), sinon une Poké Ball ;</item>
/// <item>né en 8G ou en 9G (ou dans Pokémon GO) : jeu d'arrivée, lieu « Échange Link (PNJ) » au niveau actuel ; né avant : son jeu et son
/// lieu, que la 8G garde ;</item>
/// <item>monté de la 7G : ce qu'il y était, que le site a retenu (<see cref="TransferMemories"/> : région de la console,
/// bonbons de Let's Go…), avec ce qu'il a gagné en 8G ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 8G ou de la 9G est retenu par le site et rendu au retour (<see cref="TransferMemories.RestoreGen8"/>, <see cref="TransferMemories.RestoreGen9"/>). Vers la 6G et avant, il
/// passe par la 7G (<see cref="Stage"/>), puis suit les règles de <see cref="Gen7Transfer"/>.
/// </summary>
public static class Gen8Transfer
{
    /// <summary>Lieu de rencontre « Échange Link (PNJ) » de la 7e génération.</summary>
    private const ushort InGameTrade = 30001;

    /// <summary>Dernier objet de la 7G ; ceux d'après sont de la 8G.</summary>
    private const int LastGen7Item = 959;

    /// <summary>Dernier souvenir (« se souvient de… ») que la 7G connaît ; la 8G en ajoute.</summary>
    private const byte LastGen7Memory = 69;

    /// <summary>
    /// Le Pokémon au format de <paramref name="to"/> (Soleil à Ultra-Lune, ou Let's Go), ou null (<paramref name="result"/>) pour
    /// un œuf (NoTransferRoute), une espèce (IncompatibleSpecies) ou une forme (IncompatibleForm) que le jeu n'a pas.
    /// <paramref name="past"/> : le souvenir de la 7G ou de Let's Go, s'il en est monté.
    /// </summary>
    public static PKM? Convert(PKM pk, SaveFile to, PokemonPast past, out EntityConverterResult result)
    {
        result = Refusal(pk, to.Personal);
        if (result != EntityConverterResult.Success)
            return null;
        PKM arrived = to is SAV7b ? IntoLetsGo(pk, past.KeptOf(TransferMemories.LetsGo)) : IntoSun(pk, past);
        Complete(pk, arrived, PokemonOrigins.ArrivalGame(to));
        Gen7Transfer.SetConsole(arrived, to);
        return arrived;
    }

    /// <summary>
    /// Le Pokémon de la 7G par lequel passe un Pokémon de la 8G (que <see cref="Refusal(PKM)"/> laisse passer) qui descend plus bas,
    /// toujours le même pour un Pokémon (<see cref="TransferMemories"/> le retient). Né en 8G, il n'a pas de jeu d'origine (Any) :
    /// il n'est arrivé dans aucun jeu de la 7G (<see cref="TransferMemories.NeverIn"/>). Il garde son objet, qui donne sa forme à
    /// Arceus et à Giratina, sauf un objet de la 8G.
    /// </summary>
    public static PK7 Stage(PKM pk, PokemonPast past)
    {
        var stage = IntoSun(pk, past);
        Complete(pk, stage, GameVersion.Any);
        stage.HeldItem = pk.HeldItem <= LastGen7Item ? pk.HeldItem : 0;
        stage.CurrentFriendship = pk.CurrentFriendship; // même si le souvenir de la 7G en a un plus ancien
        stage.RefreshChecksum();
        return stage;
    }

    /// <summary>Ce que l'arrivée change pour tous, et la capture d'un Pokémon né en 8G (<paramref name="arrival"/> : son jeu d'arrivée).</summary>
    private static void Complete(PKM pk, PKM arrived, GameVersion arrival)
    {
        KeepWhatGen8Changed(pk, arrived);
        if (!KeepsItsOrigin(pk, letsGo: arrived is PB7))
            Arrive(pk, arrived, arrival);
        else if (arrived.Version == GameVersion.Any) // étape d'un Pokémon descendu plus bas sans s'arrêter en 7G : il y arrive pour la première fois
            arrived.Version = arrival;
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
    }

    /// <summary>Pourquoi ce Pokémon ne peut pas descendre sous la 8G par Soleil à Ultra-Lune ; Success s'il le peut.</summary>
    public static EntityConverterResult Refusal(PKM pk) => Refusal(pk, PersonalTable.USUM);

    private static EntityConverterResult Refusal(PKM pk, IPersonalTable game)
    {
        if (pk.IsEgg)
            return EntityConverterResult.NoTransferRoute;
        if (!game.IsPresentInGame(pk.Species, 0))
            return EntityConverterResult.IncompatibleSpecies;
        return game.IsPresentInGame(pk.Species, FormIn(pk)) || FormInfo.IsValidOutOfBoundsForm(pk.Species, pk.Form, 7)
            ? EntityConverterResult.Success
            : EntityConverterResult.IncompatibleForm;
    }

    /// <summary>Dialga ou Palkia Originel (Légendes Arceus) : une forme que le jeu sait enlever.</summary>
    public static bool IsOriginDragon(PKM pk) => pk is { Species: (ushort)Species.Dialga or (ushort)Species.Palkia, Form: not 0 };

    /// <summary>Sa forme en 7G : la sienne, celle que donne son objet tenu (Arceus, Giratina), ou la normale (<see cref="IsOriginDragon"/>).</summary>
    private static byte FormIn(PKM pk) => IsOriginDragon(pk) ? (byte)0 : Gen5Transfer.HeldForm(pk, 7);

    /// <summary>
    /// Né avant la 8G, dans un jeu que la 7G sait noter ; Soleil à Ultra-Lune ne connaissent pas ceux de Let's Go. Pokémon GO n'a
    /// pas de génération pour PKHeX : non.
    /// </summary>
    public static bool KeepsItsOrigin(PKM pk, bool letsGo) =>
        pk.Generation is >= 1 and <= 7 && (letsGo || pk.Version is not (GameVersion.GP or GameVersion.GE));

    /// <summary>
    /// Vers Soleil à Ultra-Lune : le Pokémon de la 7G qu'il était (<see cref="KeptInGen7"/>), avec ce qu'il a gagné, sinon un
    /// nouveau, avec tout ce que les deux formats ont en commun.
    /// </summary>
    private static PK7 IntoSun(PKM pk, PokemonPast past)
    {
        if (KeptInGen7(past) is { } kept)
            return TransferMemories.RestoreGen7(pk, kept, FormIn(pk));
        var arrived = new PK7();
        CopyCommon(pk, arrived);
        Gen4Transfer.CopyEvs(pk, arrived);
        if (pk is not PB7) // Let's Go n'a ni concours, ni souvenirs
        {
            ((IContestStatsReadOnly)pk).CopyContestStatsTo(arrived);
            CopyMemories((ITrainerMemories)pk, arrived);
        }
        return arrived;
    }

    /// <summary>
    /// Le Pokémon de la 7G qu'il était ; monté droit de la 6G à la 8G, celui de la 6G comme Pokémon Bank l'y aurait mené : la 7G note
    /// comme elle la région de la console, l'affection et les souvenirs des dresseurs, que la 8G oublie. Null sans souvenir.
    /// </summary>
    private static TransferMemory? KeptInGen7(PokemonPast past)
    {
        if (past.KeptOf(7) is { } gen7)
            return gen7;
        if (past.KeptOf(6) is not { } gen6)
            return null;
        var normal = Gen6Transfer.WithoutCostume((PK6)TransferMemories.Read(gen6));
        return EntityConverter.ConvertToType(normal, typeof(PK7), out _) is PK7 climbed
            ? new TransferMemory { Generation = 7, Data = BankService.StoredData(climbed), Nickname = gen6.Nickname }
            : null;
    }

    /// <summary>
    /// Vers Let's Go : celui qu'il y était (<paramref name="kept"/>), bonbons compris, avec ce qu'il a gagné, sinon un nouveau,
    /// avec ses EV (le jeu les compte sans les montrer ; choix de l'utilisateur, 2026-12-22), sa taille et son poids.
    /// </summary>
    private static PB7 IntoLetsGo(PKM pk, TransferMemory? kept)
    {
        if (kept is not null)
            return TransferMemories.RestoreLetsGo(pk, kept);
        var arrived = new PB7();
        CopyCommon(pk, arrived);
        Gen4Transfer.CopyEvs(pk, arrived);
        var size = (IScaledSizeReadOnly)pk;
        (arrived.HeightScalar, arrived.WeightScalar) = (pk is PK9 { Scale: var shown } ? shown : size.HeightScalar, size.WeightScalar); // en 9G, la taille montrée est à part
        arrived.ResetCalculatedValues();
        return arrived;
    }

    private static void CopyCommon(PKM pk, PKM arrived)
    {
        arrived.Species = pk.Species;
        arrived.Form = FormIn(pk);
        arrived.Language = pk.Language; // avant les noms : il décide de leur alphabet
        (arrived.EncryptionConstant, arrived.PID) = (pk.EncryptionConstant, pk.PID);
        (arrived.TID16, arrived.SID16) = (pk.TID16, pk.SID16);
        arrived.Gender = pk.Gender;
        arrived.EXP = pk.EXP;
        arrived.FatefulEncounter = pk.FatefulEncounter;
        arrived.OriginalTrainerName = Gen2Transfer.TargetText(arrived, pk.OriginalTrainerName);
        arrived.OriginalTrainerGender = pk.OriginalTrainerGender;
        arrived.OriginalTrainerFriendship = pk.OriginalTrainerFriendship;
        arrived.HandlingTrainerName = Gen2Transfer.TargetText(arrived, pk.HandlingTrainerName);
        arrived.HandlingTrainerGender = pk.HandlingTrainerGender;
        arrived.HandlingTrainerFriendship = pk.HandlingTrainerFriendship;
        arrived.CurrentHandler = pk.CurrentHandler;
        arrived.IsNicknamed = pk.IsNicknamed;
        arrived.Nickname = pk.IsNicknamed ? Gen2Transfer.TargetText(arrived, pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk.Language, 7);
        (arrived.PokerusStrain, arrived.PokerusDays) = (pk.PokerusStrain, pk.PokerusDays);
        (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF) = (pk.IV_HP, pk.IV_ATK, pk.IV_DEF);
        (arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD) = (pk.IV_SPE, pk.IV_SPA, pk.IV_SPD);
        arrived.Ball = BallIn(pk, arrived);
        TransferMemories.AddRibbons(arrived, pk);
        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        (arrived.RelearnMove1, arrived.RelearnMove2, arrived.RelearnMove3, arrived.RelearnMove4) = (pk.RelearnMove1, pk.RelearnMove2, pk.RelearnMove3, pk.RelearnMove4);
        (arrived.Version, arrived.MetLocation, arrived.MetLevel, arrived.MetDate) = (pk.Version, pk.MetLocation, pk.MetLevel, pk.MetDate);
        (arrived.EggLocation, arrived.EggMetDate) = (pk.EggLocation, pk.EggMetDate);
    }

    /// <summary>
    /// La Ball en 7G : la même, ou celle du même nom pour une Ball de Hisui ; une Poké Ball pour une autre (Plume Ball, Étrange
    /// Ball…), et pour celles que Let's Go n'a pas (il a la Poké Ball, la Super, l'Hyper, la Master et l'Honor Ball).
    /// </summary>
    internal static byte BallIn(PKM pk, PKM arrived)
    {
        var ball = (Ball)pk.Ball switch
        {
            Ball.LAGreat => Ball.Great,
            Ball.LAUltra => Ball.Ultra,
            Ball.LAHeavy => Ball.Heavy,
            > Ball.Beast or Ball.None => Ball.Poke,
            var same => same,
        };
        var known = arrived is not PB7 || ball is Ball.Master or Ball.Ultra or Ball.Great or Ball.Poke or Ball.Premier;
        return (byte)(known ? ball : Ball.Poke);
    }

    /// <summary>
    /// Souvenirs du dresseur d'origine et du dernier dresseur d'un Pokémon né avant la 7G, les seuls à en avoir ; un souvenir ajouté
    /// par la 8G devient celui que laisse Pokémon Bank.
    /// </summary>
    private static void CopyMemories(ITrainerMemories pk, PK7 arrived)
    {
        if (((PKM)pk).Generation is not (>= 3 and <= 6))
            return;
        if (pk.OriginalTrainerMemory <= LastGen7Memory)
        {
            (arrived.OriginalTrainerMemory, arrived.OriginalTrainerMemoryFeeling) = (pk.OriginalTrainerMemory, pk.OriginalTrainerMemoryFeeling);
            (arrived.OriginalTrainerMemoryIntensity, arrived.OriginalTrainerMemoryVariable) = (pk.OriginalTrainerMemoryIntensity, pk.OriginalTrainerMemoryVariable);
        }
        if (pk.HandlingTrainerMemory > LastGen7Memory)
        {
            arrived.SetTradeMemoryHT6(true);
            return;
        }
        (arrived.HandlingTrainerMemory, arrived.HandlingTrainerMemoryFeeling) = (pk.HandlingTrainerMemory, pk.HandlingTrainerMemoryFeeling);
        (arrived.HandlingTrainerMemoryIntensity, arrived.HandlingTrainerMemoryVariable) = (pk.HandlingTrainerMemoryIntensity, pk.HandlingTrainerMemoryVariable);
    }

    /// <summary>
    /// Ce que la 8G a pu changer, même pour un Pokémon qui redevient celui de la 7G : la menthe (sa nature devient la vraie),
    /// l'entraînement ultime, le talent (Pilule et Patch Talent) et les marquages.
    /// </summary>
    private static void KeepWhatGen8Changed(PKM pk, PKM arrived)
    {
        arrived.Nature = NatureIn(pk);
        ((IHyperTrain)arrived).HyperTrainFlags = ((IHyperTrain)pk).HyperTrainFlags;
        var abilities = (IPersonalAbility12H)arrived.PersonalInfo;
        arrived.Ability = abilities.GetIndexOfAbility(pk.Ability) >= 0 ? pk.Ability : abilities.GetAbilityAtIndex(pk.AbilityNumber >> 1); // 1, 2 ou 4 (caché)
        arrived.AbilityNumber = pk.AbilityNumber;
        ((IAppliedMarkings7)arrived).MarkingValue = ((IAppliedMarkings7)pk).MarkingValue;
    }

    /// <summary>La nature en 7G : celle de sa menthe, s'il en a mangé une.</summary>
    private static Nature NatureIn(PKM pk) => pk.StatAlignment <= Nature.Quirky ? pk.StatAlignment : pk.Nature;

    /// <summary>Né en 8G : reçu par échange dans le jeu d'arrivée, au niveau actuel.</summary>
    private static void Arrive(PKM pk, PKM arrived, GameVersion arrival)
    {
        arrived.Version = arrival;
        arrived.MetLocation = InGameTrade;
        arrived.MetLevel = pk.CurrentLevel;
        arrived.MetDate = EncounterDate.GetDate3DS();
        (arrived.EggLocation, arrived.EggMetDate) = (0, null);
        (arrived.RelearnMove1, arrived.RelearnMove2, arrived.RelearnMove3, arrived.RelearnMove4) = (0, 0, 0, 0);
    }
}

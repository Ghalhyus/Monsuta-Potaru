using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 7e génération (Soleil / Lune, Ultra-Soleil / Ultra-Lune, et Let's Go, Pikachu / Évoli) au
/// format de la 6e (X / Y, Rubis Oméga / Saphir Alpha), qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire : règles
/// choisies par l'utilisateur (2026-12-20, fiche <c>docs/claude/collection.md</c>, « 7G → 6G ») :
/// <list type="bullet">
/// <item>gardés : PID, constante de chiffrement, nature, sexe, chromatique, EV, expérience, dresseur et ID secret, langue, Ball,
/// bonheur, Pokérus, concours, marquages, rubans et souvenirs que la 6G connaît ;</item>
/// <item>refusés : un œuf, une forme ajoutée par la 7G (<see cref="HasNewForm"/> : Alola, Pikachu à casquette, Amphinobi de
/// Sacha, Dominants, Zygarde), un Pokémon chinois (aucun jeu de la 6G ne l'est) ;</item>
/// <item>entraînement ultime, que la 6G ne connaît pas : de vrais IV à 31 pour les stats entraînées ;</item>
/// <item>talent que l'espèce n'a pas en 6G : celui du même emplacement (Corps Maudit d'Ectoplasma : Lévitation) ; Ultra Ball des
/// Ultra-Chimères : une Poké Ball ;</item>
/// <item>né en 7G (ou sur la Console virtuelle) : jeu d'arrivée, lieu « Échange Link (PNJ) » au niveau actuel ; né avant : son
/// jeu et son lieu, que la 7G garde, et ce que sa montée lui avait fait perdre (<see cref="RestoreGen6"/>) ;</item>
/// <item>Let's Go : 0 EV (ses bonbons restent dans son souvenir), sauf s'il venait de la 6G (<see cref="TransferMemories"/>) ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 7G est retenu par le site et rendu au retour (<see cref="TransferMemories"/>). Vers la 5G et avant, il passe
/// par la 6G (<see cref="Stage"/>), puis suit les règles de <see cref="Gen6Transfer"/>.
/// </summary>
public static class Gen7Transfer
{
    /// <summary>Lieu de rencontre « Échange Link (PNJ) » de la 6e génération.</summary>
    private const ushort InGameTrade = 30001;

    /// <summary>Dernière Ball de la 6G (Rêve Ball) ; la 7G ajoute l'Ultra Ball des Ultra-Chimères.</summary>
    private const byte LastGen6Ball = (byte)Ball.Dream;

    /// <summary>Dernier objet de la 6G ; les cristaux Z tenus commencent juste après.</summary>
    private const int LastGen6Item = 775;

    private const int PerfectIv = 31;

    /// <summary>
    /// Le Pokémon au format de la 6G, ou null (<paramref name="result"/>) pour un œuf (NoTransferRoute), une forme de la 7G
    /// (IncompatibleForm) ou un Pokémon chinois (IncompatibleLanguageGB). L'espèce est vérifiée avant (<see cref="SaveSession"/>).
    /// <paramref name="past"/> : ses souvenirs des générations d'où il est monté.
    /// </summary>
    public static PK6? Convert(PKM pk, SaveFile to, PokemonPast past, out EntityConverterResult result)
    {
        result = Refusal(pk);
        if (result != EntityConverterResult.Success)
            return null;
        var arrived = Convert(pk, PokemonOrigins.ArrivalGame(to), past, TransferMemories.HasCostumes(to));
        SetConsole(arrived, to);
        return arrived;
    }

    /// <summary>
    /// Le Pokémon de la 6G par lequel passe un Pokémon de la 7G (que <see cref="Refusal"/> laisse passer) qui descend plus bas,
    /// toujours le même pour un Pokémon (<see cref="TransferMemories"/> le retient). Né en 7G, il n'a pas de jeu d'origine (Any) :
    /// il n'est arrivé dans aucun jeu de la 6G (<see cref="TransferMemories.NeverIn"/>). Il garde son objet, qui donne sa forme à
    /// Arceus et à Giratina, sauf un objet de la 7G.
    /// </summary>
    public static PK6 Stage(PKM pk, PokemonPast past)
    {
        var stage = Convert(pk, GameVersion.Any, past, costumes: false);
        stage.HeldItem = pk.HeldItem <= LastGen6Item ? pk.HeldItem : 0;
        stage.CurrentFriendship = pk.CurrentFriendship; // même si le souvenir de la 6G en a un plus ancien
        stage.RefreshChecksum();
        return stage;
    }

    /// <summary>Pourquoi ce Pokémon ne peut pas descendre sous la 7G ; Success s'il le peut.</summary>
    public static EntityConverterResult Refusal(PKM pk) => pk switch
    {
        { IsEgg: true } => EntityConverterResult.NoTransferRoute,
        _ when HasNewForm(pk) => EntityConverterResult.IncompatibleForm,
        _ when IsChinese(pk) => EntityConverterResult.IncompatibleLanguageGB,
        _ => EntityConverterResult.Success,
    };

    private static PK6 Convert(PKM pk, GameVersion arrival, PokemonPast past, bool costumes)
    {
        var arrived = pk is PB7 letsGo ? FromLetsGo(letsGo, past.KeptOf(6)) : FromSun((PK7)pk);
        Arrive(pk, arrived, arrival);
        RestoreGen6(arrived, past, costumes);
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
        return arrived;
    }

    /// <summary>
    /// Région de la console 3DS, que Let's Go n'a pas : celle de la sauvegarde où il arrive (<paramref name="to"/>), s'il n'en a pas déjà.
    /// </summary>
    internal static void SetConsole(PKM arrived, SaveFile to)
    {
        if (arrived is not IRegionOrigin { ConsoleRegion: 0, Country: 0 } region || to is not IRegionOrigin console)
            return;
        (region.ConsoleRegion, region.Country, region.Region) = (console.ConsoleRegion, console.Country, console.Region);
        arrived.RefreshChecksum();
    }

    /// <summary>Pokémon d'un jeu en chinois, langue ajoutée par la 7G.</summary>
    public static bool IsChinese(PKM pk) => pk.Language is (int)LanguageID.ChineseS or (int)LanguageID.ChineseT;

    /// <summary>
    /// Forme ajoutée par la 7G ; les Pikachu à casquette (et le Partenaire de Let's Go) ont les numéros des Pikachu Cosplay de la 6G.
    /// </summary>
    public static bool HasNewForm(PKM pk) => pk.Form != 0 && (pk.Species == (ushort)Species.Pikachu
        || !(PersonalTable.AO[pk.Species].IsFormWithinRange(pk.Form) || FormInfo.IsValidOutOfBoundsForm(pk.Species, pk.Form, 6)));

    /// <summary>Né dans un jeu de la 3G à la 6G, que la 6G sait noter ; ni en 7G, ni sur la Console virtuelle, ni dans Pokémon GO.</summary>
    internal static bool BornBefore(PKM pk) => pk.Gen6 || pk.Gen5 || pk.Gen4 || pk.Gen3;

    /// <summary>
    /// Soleil à Ultra-Lune : le PK7 est un PK6 à quelques octets près (rubans d'Alola, entraînement ultime, marquages en deux
    /// couleurs, Poké Loisir), que la 6G emploie pour autre chose ou pas du tout.
    /// </summary>
    private static PK6 FromSun(PK7 pk)
    {
        var old = pk.Clone();
        (old.RibbonChampionAlola, old.RibbonBattleRoyale, old.RibbonBattleTreeGreat, old.RibbonBattleTreeMaster) = (false, false, false, false);
        (old.HyperTrainFlags, old.MarkingValue, old.ResortEventStatus) = (0, 0, default);
        return new PK6(old.Data.ToArray());
    }

    /// <summary>
    /// Let's Go : un autre format, sans concours, ni souvenirs, ni région de la console (<see cref="SetConsole"/>). Un
    /// Pokémon venu de la 6G redevient celui qu'il y était (<paramref name="kept"/>), EV compris.
    /// </summary>
    private static PK6 FromLetsGo(PB7 pk, TransferMemory? kept)
    {
        if (kept is not null)
            return TransferMemories.RestoreGen6(pk, kept);
        var arrived = new PK6
        {
            Species = pk.Species,
            Form = pk.Form,
            Language = pk.Language, // avant les noms : il décide de leur alphabet
            EncryptionConstant = pk.EncryptionConstant,
            PID = pk.PID,
            Nature = pk.Nature,
            Gender = pk.Gender,
            TID16 = pk.TID16,
            SID16 = pk.SID16,
            EXP = pk.EXP,
            OriginalTrainerGender = pk.OriginalTrainerGender,
            OriginalTrainerFriendship = pk.OriginalTrainerFriendship,
            HandlingTrainerGender = pk.HandlingTrainerGender,
            HandlingTrainerFriendship = pk.HandlingTrainerFriendship,
            CurrentHandler = pk.CurrentHandler,
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            FatefulEncounter = pk.FatefulEncounter,
            Version = pk.Version, // né en 6G ou avant, il garde son jeu et son lieu ; sinon, voir Arrive
            MetLocation = pk.MetLocation,
            MetLevel = pk.MetLevel,
            MetDate = pk.MetDate,
            EggLocation = pk.EggLocation,
            EggMetDate = pk.EggMetDate,
            IV_HP = pk.IV_HP, IV_ATK = pk.IV_ATK, IV_DEF = pk.IV_DEF, IV_SPE = pk.IV_SPE, IV_SPA = pk.IV_SPA, IV_SPD = pk.IV_SPD,
        };
        Gen4Transfer.CopyEvs(pk, arrived); // 0 pour un Pokémon de Let's Go, qui a des bonbons
        arrived.HandlingTrainerName = Gen2Transfer.TargetText(arrived, pk.HandlingTrainerName);
        return arrived;
    }

    /// <summary>Ce que la 6G change pour tous : noms, talent, Ball, marquages, IV entraînés, capture d'un Pokémon né en 7G.</summary>
    private static void Arrive(PKM pk, PK6 arrived, GameVersion arrival)
    {
        arrived.OriginalTrainerName = Gen2Transfer.TargetText(arrived, pk.OriginalTrainerName);
        arrived.IsNicknamed = pk.IsNicknamed;
        arrived.Nickname = pk.IsNicknamed ? Gen2Transfer.TargetText(arrived, pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk.Language, 6);
        arrived.Ability = Ability(pk);
        arrived.AbilityNumber = pk.AbilityNumber;
        arrived.Ball = pk.Ball is > 0 and <= LastGen6Ball ? pk.Ball : (byte)Ball.Poke;
        CopyMarkings((IAppliedMarkings7)pk, arrived);
        TrainIvs((IHyperTrain)pk, arrived);
        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        if (BornBefore(pk))
            return;
        arrived.Version = arrival;
        arrived.MetLocation = InGameTrade;
        arrived.MetLevel = pk.CurrentLevel;
        arrived.MetDate = EncounterDate.GetDate3DS();
        (arrived.EggLocation, arrived.EggMetDate) = (0, null);
        (arrived.RelearnMove1, arrived.RelearnMove2, arrived.RelearnMove3, arrived.RelearnMove4) = (0, 0, 0, 0);
    }

    /// <summary>Marquages en deux couleurs de la 7G : marqué ou non en 6G (un bit chacun).</summary>
    private static void CopyMarkings(IAppliedMarkings7 from, PK6 to)
    {
        var marked = Enumerable.Range(0, from.MarkingCount).Where(i => from.GetMarking(i) != MarkingColor.None);
        to.MarkingValue = (byte)marked.Sum(i => 1 << i);
    }

    /// <summary>Les stats de l'entraînement ultime (Capsule d'Argent ou d'Or) ont de vrais IV à 31 en 6G.</summary>
    private static void TrainIvs(IHyperTrain trained, PK6 arrived)
    {
        arrived.IV_HP = Trained(trained.HT_HP, arrived.IV_HP);
        arrived.IV_ATK = Trained(trained.HT_ATK, arrived.IV_ATK);
        arrived.IV_DEF = Trained(trained.HT_DEF, arrived.IV_DEF);
        arrived.IV_SPE = Trained(trained.HT_SPE, arrived.IV_SPE);
        arrived.IV_SPA = Trained(trained.HT_SPA, arrived.IV_SPA);
        arrived.IV_SPD = Trained(trained.HT_SPD, arrived.IV_SPD);

        static int Trained(bool done, int iv) => done ? PerfectIv : iv;
    }

    /// <summary>Le talent en 6G : le même si l'espèce l'y a, sinon celui du même emplacement.</summary>
    private static int Ability(PKM pk)
    {
        var gen6 = PersonalTable.AO[pk.Species, pk.Form];
        int[] abilities = [gen6.Ability1, gen6.Ability2, gen6.AbilityH];
        return abilities.Contains(pk.Ability) ? pk.Ability : abilities[pk.AbilityNumber switch { 2 => 1, 4 => 2, _ => 0 }];
    }

    /// <summary>
    /// Ce que sa montée en 7G avait fait perdre à ce Pokémon, si le site l'a retenu : sac d'entraînement et souvenir du dernier
    /// dresseur de la 6G, terrain de la rencontre en 4G, et le costume d'un Pikachu Cosplay qui revient dans Rubis Oméga /
    /// Saphir Alpha (<paramref name="costumes"/>).
    /// </summary>
    private static void RestoreGen6(PK6 arrived, PokemonPast past, bool costumes)
    {
        var kept = (past.Kept ?? []).Select(TransferMemories.Read).ToList();
        if (kept.OfType<IGroundTile>().FirstOrDefault() is { } wild)
            arrived.GroundTile = wild.GroundTile;
        if (kept.OfType<PK6>().FirstOrDefault() is not { } gen6)
            return;
        arrived.Ball = gen6.Ball; // Let's Go n'en a que quelques-unes
        (arrived.TrainingBag, arrived.TrainingBagHits) = (gen6.TrainingBag, gen6.TrainingBagHits);
        (arrived.HandlingTrainerMemory, arrived.HandlingTrainerMemoryFeeling) = (gen6.HandlingTrainerMemory, gen6.HandlingTrainerMemoryFeeling);
        (arrived.HandlingTrainerMemoryIntensity, arrived.HandlingTrainerMemoryVariable) = (gen6.HandlingTrainerMemoryIntensity, gen6.HandlingTrainerMemoryVariable);
        if (Gen6Transfer.IsCosplayPikachu(gen6) && arrived.Species == gen6.Species && costumes)
            arrived.Form = gen6.Form;
    }

    /// <summary>
    /// Un Pokémon de Let's Go passé par la 6G arrive dans Soleil à Ultra-Lune (<paramref name="arrived"/> ; détour permis,
    /// choix de l'utilisateur) : il y retrouve ses vrais IV et son entraînement ultime ; ses bonbons attendent Let's Go.
    /// </summary>
    public static void RestoreTraining(PK7 arrived, TransferMemory memory)
    {
        var letsGo = (PB7)TransferMemories.Read(memory);
        (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF) = (letsGo.IV_HP, letsGo.IV_ATK, letsGo.IV_DEF);
        (arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD) = (letsGo.IV_SPE, letsGo.IV_SPA, letsGo.IV_SPD);
        arrived.HyperTrainFlags = letsGo.HyperTrainFlags;
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
    }
}

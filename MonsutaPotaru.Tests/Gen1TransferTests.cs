using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 1re génération (Rouge, Bleu, Vert, Jaune) vers la 2e (Or, Argent, Cristal), comme par le vrai Time
/// Capsule (choix de l'utilisateur, 2026-12-11) : conversion de PKHeX, objet tenu tiré du taux de capture (un Ronflex arrive
/// avec des Restes), toutes les attaques gardées, Pokémon légal à l'arrivée ; pas d'échange entre une cartouche japonaise et
/// une non japonaise, ni vers Or / Argent coréens ; pas de « sans retour » (2G → 1G existe depuis le 2026-12-18). Vers la 3e (Rubis /
/// Saphir, Émeraude, Rouge Feu / Vert Feuille), la 4e (Diamant / Perle, Platine, HeartGold / SoulSilver), la 5e (Noire /
/// Blanche, Noire 2 / Blanche 2), la 6e (X / Y, Rubis Oméga / Saphir Alpha), la 7e (Soleil / Lune / Ultra, et Let's Go :
/// attaques que l'espèce y apprend), la 8e (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus :
/// règles de HOME) et la 9e (Écarlate / Violet, de même), qu'aucun vrai jeu ne fait (sauf la Console virtuelle vers la 7e et après, que le site n'imite pas) (choix de l'utilisateur, 2026-12-11) : le Time Capsule, puis les règles du site depuis la 2G
/// (<see cref="Gen2Transfer"/>), sans objet tenu, avertissement d'arrivée illégale. Vraies sauvegardes de l'utilisateur :
/// <c>rouge.sav</c> et <c>bleu.sav</c> en départ, <c>argent.sav</c>, <c>rouge-feu.sav</c>, <c>vert-feuille.sav</c>,
/// <c>rubis.sav</c>, <c>perle.sav</c>, <c>heartgold.sav</c>, <c>soulsilver.sav</c>, <c>noir.sav</c>, <c>noire-2.sav</c>,
/// <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c> et <c>epee.sav</c> en arrivée ; Rouge japonais, Let's Go,
/// Diamant Étincelant, Légendes Arceus et Écarlate fabriqués.
/// </summary>
public sealed class Gen1TransferTests
{
    private const ushort Snorlax = 143, Onix = 95, Pikachu = 25;
    private const ushort Tackle = 33, Peck = 64, Thunderbolt = 85, ThunderShock = 84;

    /// <summary>Objets au numéro de la 4e génération et suivantes : la « Baie » et la « Baie Amère » d'Or / Argent / Cristal, les Restes.</summary>
    private const int OranBerry = 155, PersimBerry = 156, Leftovers = 234;

    private static int Gen2Item(int item) => ItemConverter.GetItemOld2((ushort)item);

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    /// <summary>Ronflex niveau 30 de « SACHA » (taux de capture 25, comme dans le jeu), Charge et Picpic (que Ronflex n'apprend pas).</summary>
    private static PK1 Pokemon(bool japanese = false)
    {
        var pk = new PK1(japanese)
        {
            Species = Snorlax,
            CatchRate = 25,
            OriginalTrainerName = japanese ? "サトシ" : "SACHA",
            TID16 = 4321,
            Move1 = Tackle,
            Move2 = Peck,
            Move1_PPUps = 2,
        };
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Snorlax, japanese ? (int)LanguageID.Japanese : (int)LanguageID.French, 1);
        pk.HealPP();
        return pk;
    }

    /// <summary>
    /// <paramref name="source"/> avec <paramref name="pokemon"/> dans sa première boîte, ouvert, et <paramref name="target"/>
    /// (Argent par défaut) comme cible.
    /// </summary>
    private static SaveSession OpenPair(SaveFile source, params PKM[] pokemon) => OpenPair(source, Silver(), pokemon);

    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, target.Write().ToArray(), "cible", out error), error);
        return session;
    }

    /// <summary>Rouge japonais fabriqué (vide, PKHeX ne le relirait pas : un Ronflex dans l'équipe).</summary>
    private static SAV1 JapaneseRed()
    {
        var japanese = new SAV1(LanguageID.Japanese, GameVersion.RD);
        japanese.SetPartySlotAtIndex(Pokemon(japanese: true), 0);
        return japanese;
    }

    private static PKM Arrived(SaveSession session, PendingTransfer transfer) => session.Target!.GetSlot(transfer.Box, transfer.Slot)!;

    // ---------- Paires ----------

    public static TheoryData<SaveFile> Sources() =>
        [SwitchSaves.Old("rouge.sav"), SwitchSaves.Old("bleu.sav"), new SAV1(LanguageID.French, GameVersion.YW), new SAV1(LanguageID.Japanese, GameVersion.GN)];

    [Theory]
    [MemberData(nameof(Sources), DisableDiscoveryEnumeration = true)] // SaveFile : pas sérialisable
    public void TargetVersions_FromGen1_AreItsOwnAndSecondToNinthGenerationGames(SaveFile source)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB,
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS,
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG,
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS,
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2,
            GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS,
            GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE,
            GameVersion.SW, GameVersion.SH, GameVersion.BD, GameVersion.SP, GameVersion.PLA,
            GameVersion.SL, GameVersion.VL,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(source).Order());
        foreach (var target in new SaveFile[] { Silver(), new SAV2(LanguageID.French, GameVersion.C), new SAV2(LanguageID.Japanese, GameVersion.GS) })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.False(GenerationTransfer.ArrivesIllegal(source, target)); // le vrai Time Capsule
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe (2G → 1G, 2026-12-18) : pas de « sans retour »
        }
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS))); // pas de Time Capsule
        SaveFile[] newer =
        [
            SwitchSaves.Old("rouge-feu.sav"), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E(),
            SwitchSaves.Old("perle.sav"), SwitchSaves.Old("heartgold.sav"), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt(),
            SwitchSaves.Old("noir.sav"), SwitchSaves.Old("noire-2.sav"), new SAV5B2W2(),
            SwitchSaves.Old("y.sav"), SwitchSaves.Old("rubis-omega.sav"), new SAV6XY(),
            SwitchSaves.Old("ultra-soleil.sav"), new SAV7SM(), SwitchSaves.LetsGo(),
            SwitchSaves.Old("epee.sav"), SwitchSaves.Sword(version: GameVersion.SH), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus(),
            SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL),
        ];
        foreach (var target in newer)
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            // Le retour existe depuis la 3G (2026-12-18), pas encore depuis les suivantes : « sans retour ».
            Assert.Equal(target.Generation == 3, GenerationTransfer.CanTransfer(target, source));
        }
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV3RSBox())); // ni Pokémon Box,
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni Colosseum, ni XD
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV9ZA())); // Légendes Z-A, exclu comme depuis les autres générations
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("rouge.sav")]
    [InlineData("bleu.sav")]
    public void RealSave_EveryPokemon_ArrivesAsByTheTimeCapsule(string file)
    {
        // Tous les Pokémon des boîtes passent : identité, DV, expérience et attaques gardés ; objet d'après le taux de
        // capture ; légal à l'arrivée s'il l'était au départ (le Mew de l'utilisateur ne l'est pas).
        var session = OpenPair(SwitchSaves.Old(file));
        var source = session.Save!;
        var moving = new List<PKM>();
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { } pk)
                continue;
            moving.Add(pk.Clone());
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        Assert.NotEmpty(moving);
        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        Assert.Equal(moving.Count, arrived.Count);
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = ((PK1)moving[i], arrived[i]);
            Assert.IsType<PK2>(to);
            Assert.Equal((from.Species, from.EXP, from.Nickname, from.OriginalTrainerName, from.TID16),
                (to.Species, to.EXP, to.Nickname, to.OriginalTrainerName, to.TID16));
            Assert.Equal((from.IV_ATK, from.IV_DEF, from.IV_SPE, from.IV_SPA), (to.IV_ATK, to.IV_DEF, to.IV_SPE, to.IV_SPA));
            Assert.Equal(from.Moves, to.Moves);
            Assert.NotEqual(0, to.HeldItem); // un objet pour chaque taux de capture de ces sauvegardes
            Assert.Equal(new LegalityAnalysis(from).Valid, new LegalityAnalysis(to).Valid);
        }
        var onix = arrived.First(p => p.Species == Onix);
        Assert.Equal(Gen2Item(PersimBerry), onix.HeldItem); // taux de capture 45 : « Baie Amère »
        Assert.Contains(arrived, p => p.HeldItem == Gen2Item(OranBerry)); // 255 et 190 : « Baie »
        Assert.All(session.Target.Transfers, t => Assert.Equal(0, t.ReturnedItem));
    }

    [Fact]
    public void Snorlax_ArrivesHoldingLeftovers_KeepsEveryMove()
    {
        // Taux de capture 25 → Restes, comme dans le vrai jeu ; Picpic reste, bien que Ronflex ne l'apprenne pas.
        var session = OpenPair(SwitchSaves.Old("rouge.sav"), Pokemon());
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = Arrived(session, transfer);

        Assert.Equal(Gen2Item(Leftovers), arrived.HeldItem);
        Assert.Equal([Tackle, Peck], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal(0, transfer.ReturnedItem);
        Assert.Equal(70, arrived.CurrentFriendship); // bonheur de base de l'espèce, comme le Time Capsule
    }

    [Fact]
    public void ThunderboltPikachu_FromInternalStorage_IntoSilver_AsByTheTimeCapsule()
    {
        // Retrait du stockage interne : même conversion (objet tiré du taux de capture).
        var pk = new PK1 { Species = Pikachu, CatchRate = 190, OriginalTrainerName = "SACHA", TID16 = 1, Move1 = ThunderShock, Move2 = Thunderbolt };
        pk.CurrentLevel = 30;

        var arrived = SaveSession.PrepareFor(Silver(), pk, out var error);

        Assert.True(arrived is not null, error);
        Assert.Equal(Gen2Item(OranBerry), arrived.HeldItem);
        Assert.Equal([ThunderShock, Thunderbolt], arrived.Moves.Where(m => m != 0));
    }

    // ---------- Langues ----------

    [Fact]
    public void JapanesePokemon_IntoInternationalSilver_IsGreyed()
    {
        // Rouge japonais → Argent français : le vrai Time Capsule refuse ; le Pokémon est grisé avec la raison.
        var session = OpenPair(JapaneseRed(), Pokemon(japanese: true));

        Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, error);
        Assert.Empty(session.Target!.Transfers);
    }

    [Fact]
    public void InternationalPokemon_IntoJapaneseOrKoreanGame_IsRefused()
    {
        foreach (var target in new SaveFile[] { new SAV2(LanguageID.Japanese, GameVersion.C), new SAV2(LanguageID.Korean, GameVersion.GS) })
        {
            Assert.Null(GenerationTransfer.Convert(Pokemon(), target, out var result));
            Assert.Equal(EntityConverterResult.IncompatibleLanguageGB, result);
            Assert.Null(SaveSession.PrepareFor(target, Pokemon(), out var error));
            Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, error);
        }
        Assert.NotNull(SaveSession.PrepareFor(new SAV2(LanguageID.Japanese, GameVersion.C), Pokemon(japanese: true), out _));
    }

    // ---------- Vers la 3e génération et suivantes ----------

    /// <summary>Jeu des sauvegardes d'arrivée jusqu'à la 6G, tel que le site le reconnaît.</summary>
    private static readonly Dictionary<string, GameVersion> ArrivalGames = new()
    {
        ["rouge-feu.sav"] = GameVersion.FR, ["vert-feuille.sav"] = GameVersion.LG, ["rubis.sav"] = GameVersion.R,
        ["perle.sav"] = GameVersion.P, ["heartgold.sav"] = GameVersion.HG, ["soulsilver.sav"] = GameVersion.SS,
        ["noir.sav"] = GameVersion.B, ["noire-2.sav"] = GameVersion.B2, ["y.sav"] = GameVersion.Y, ["rubis-omega.sav"] = GameVersion.OR,
    };

    [Theory]
    [InlineData("rouge.sav", "rouge-feu.sav", 254)]
    [InlineData("bleu.sav", "vert-feuille.sav", 254)]
    [InlineData("rouge.sav", "rubis.sav", 254)]
    [InlineData("rouge.sav", "perle.sav", 2001)]
    [InlineData("bleu.sav", "heartgold.sav", 2001)]
    [InlineData("rouge.sav", "soulsilver.sav", 2001)]
    [InlineData("bleu.sav", "noir.sav", 30002)]
    [InlineData("rouge.sav", "noire-2.sav", 30002)]
    [InlineData("bleu.sav", "y.sav", 30001)]
    [InlineData("rouge.sav", "rubis-omega.sav", 30001)]
    [InlineData("bleu.sav", "ultra-soleil.sav", 30001)]
    public void RealSave_EveryPokemon_IntoNewerGame_AsByTheTimeCapsuleThenFromGen2(string file, string targetFile, int location)
    {
        // Tous les Pokémon des boîtes passent : identité gardée, IV = DV × 2 + 1, EV à 0, nature d'après l'expérience,
        // sexe et chromatique d'après les DV (comme en 2G), toutes les attaques, aucun objet. Le Canarticho « DUX » de Bleu
        // (échange in-game, dresseur « * » : le symbole « TRAINER ») arrive avec le dresseur « TRAINER ».
        var target = SwitchSaves.Old(targetFile);
        var session = OpenPair(SwitchSaves.Old(file), target);
        var source = session.Save!;
        var game = SaveVersion.GameBoyGame(source); // avant les départs : il dépend des espèces du dresseur
        var moving = new List<PK1>();
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK1 pk)
                continue;
            moving.Add((PK1)pk.Clone());
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        Assert.NotEmpty(moving);
        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = (moving[i], arrived[i]);
            Assert.Equal(target.Generation, to.Format);
            var timeCapsule = from.ConvertToPK2();
            var trainer = from.OriginalTrainerName == "*" ? "TRAINER" : from.OriginalTrainerName;
            // Sans surnom, le nom de l'espèce tel que l'écrit le jeu d'arrivée (« Diglett » dès la 5G).
            var name = SpeciesName.IsNicknamedAnyLanguage(from.Species, from.Nickname, EntityContext.Gen1)
                ? from.Nickname
                : SpeciesName.GetSpeciesNameGeneration(from.Species, to.Language, to.Format);
            Assert.Equal((from.Species, from.EXP, name, trainer, from.TID16),
                (to.Species, to.EXP, to.Nickname, to.OriginalTrainerName, to.TID16));
            Assert.Equal([from.IV_HP * 2 + 1, from.IV_ATK * 2 + 1, from.IV_DEF * 2 + 1, from.IV_SPE * 2 + 1, from.IV_SPA * 2 + 1, from.IV_SPA * 2 + 1],
                [to.IV_HP, to.IV_ATK, to.IV_DEF, to.IV_SPE, to.IV_SPA, to.IV_SPD]);
            Assert.Equal(0, to.EV_HP + to.EV_ATK + to.EV_DEF + to.EV_SPE + to.EV_SPA + to.EV_SPD);
            Assert.Equal((int)(from.EXP % 25), (int)to.Nature);
            Assert.Equal((timeCapsule.Gender, timeCapsule.IsShiny), (to.Gender, to.IsShiny));
            Assert.Equal(from.Moves, to.Moves);
            Assert.Equal((0, location), (to.HeldItem, (int)to.MetLocation)); // aucun objet ; « Échange in-game » (3G), « Échange Link (PNJ) » (4G à 7G)
            Assert.NotEqual(4, to.AbilityNumber); // jamais le talent caché (dès la 5G)
            if (to is IRegionOrigin origin && target is IRegionOrigin console) // dès la 6G : pays et région de la console d'arrivée
                Assert.Equal((console.Country, console.Region, console.ConsoleRegion), (origin.Country, origin.Region, origin.ConsoleRegion));
            // Jusqu'à la 6G, le jeu d'arrivée, celui que le site reconnaît (Rubis, Perle, Vert Feuille : PKHeX ne lit que le
            // groupe) ; dès la 7G, celui d'où part le Pokémon, comme Poké Transporter (PokemonOrigins).
            Assert.Equal(to.Format >= 7 ? game : ArrivalGames[targetFile], to.Version);
        }
        Assert.All(session.Target.Transfers, t => Assert.Equal(0, t.ReturnedItem));
        if (file == "bleu.sav")
            Assert.Contains(arrived, p => p.Nickname == "DUX" && p.OriginalTrainerName == "TRAINER");
    }

    [Fact]
    public void Snorlax_IntoFireRed_HoldsNothing()
    {
        // En 2G, le Time Capsule lui donnerait des Restes : choix de l'utilisateur, aucun objet vers la 3G.
        var session = OpenPair(SwitchSaves.Old("rouge.sav"), SwitchSaves.Old("rouge-feu.sav"), Pokemon());

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = Arrived(session, transfer);

        Assert.Equal((0, 0), (arrived.HeldItem, transfer.ReturnedItem));
        Assert.Equal([Tackle, Peck], arrived.Moves.Where(m => m != 0)); // Picpic reste, comme depuis la 2G
        Assert.Equal(2, arrived.Move1_PPUps);
    }

    [Fact]
    public void JapanesePokemon_IntoFireRed_KeepsItsLanguage()
    {
        var session = OpenPair(JapaneseRed(), SwitchSaves.Old("rouge-feu.sav"), Pokemon(japanese: true));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var arrived = Arrived(session, Assert.Single(session.Target!.Transfers));

        Assert.Equal((int)LanguageID.Japanese, arrived.Language);
        Assert.Equal("サトシ", arrived.OriginalTrainerName);
    }

    [Fact]
    public void RealSave_EveryPokemon_IntoLetsGo_KeepsTheMovesLearnedThere()
    {
        // Comme depuis la 2G : toutes les espèces de la 1G existent dans Let's Go ; elles gardent les attaques que l'espèce y
        // apprend, sans objet, IV d'après les DV.
        var session = OpenPair(SwitchSaves.Old("rouge.sav"), SwitchSaves.LetsGo());
        var source = session.Save!;
        var moving = new List<PK1>();
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK1 pk)
                continue;
            moving.Add((PK1)pk.Clone());
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        Assert.Equal(moving.Count, arrived.Count);
        var forgotten = 0;
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = (moving[i], Assert.IsType<PB7>(arrived[i]));
            Assert.Equal((from.Species, from.EXP, (int)(from.EXP % 25)), (to.Species, to.EXP, (int)to.Nature));
            Assert.Equal(from.IV_ATK * 2 + 1, to.IV_ATK);
            Assert.Equal(0, to.HeldItem);
            Assert.NotEqual(0, to.Move1);
            if (to.Moves.Any(m => m != 0 && !from.Moves.Contains(m)))
                continue; // aucune attaque d'origine apprise dans Let's Go : les dernières apprises par niveau
            forgotten += from.Moves.Count(m => m != 0) - to.Moves.Count(m => m != 0);
        }
        Assert.True(forgotten > 0); // des attaques que l'espèce n'apprend pas dans Let's Go sont oubliées
    }

    // ---------- 8e et 9e générations ----------

    public static TheoryData<string> HomeTargets() => ["epee.sav", "Diamant Étincelant", "Légendes Arceus", "Écarlate"];

    private static SaveFile HomeTarget(string target) => target switch
    {
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => SwitchSaves.Old(target),
    };

    [Theory]
    [MemberData(nameof(HomeTargets))]
    public void RealSave_IntoHomeGame_AsByHome_AbsentSpeciesGreyed(string file)
    {
        // Comme depuis la 2G, règles de HOME : traceur HOME, espèce absente du jeu grisée, attaques que le jeu n'a plus
        // oubliées, Poké Ball de Hisui dans Légendes Arceus ; aucun objet. Dans Écarlate, le type Téracristal est l'un de ceux de
        // l'espèce (PKHeX) et le Pokémon obéit jusqu'à son niveau.
        var target = HomeTarget(file);
        var session = OpenPair(SwitchSaves.Old("rouge.sav"), target);
        var source = session.Save!;
        var (moving, absent) = (new List<PK1>(), 0);
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK1 pk)
                continue;
            if (session.TransferProblem(box, slot) is { } problem)
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, problem);
                Assert.False(target.Personal.IsPresentInGame(pk.Species, pk.Form)); // Arcanin de Kanto : seul celui de Hisui à Hisui
                absent++;
                continue;
            }
            moving.Add((PK1)pk.Clone());
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        Assert.NotEmpty(moving);
        if (target is SAV8BS)
            Assert.Equal(0, absent); // Diamant Étincelant a toutes les espèces de la 1G
        else
            Assert.NotEqual(0, absent);
        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = (moving[i], arrived[i]);
            Assert.Equal((target.PKMType, from.Species, from.EXP), (to.GetType(), to.Species, to.EXP));
            Assert.NotEqual(0ul, ((IHomeTrack)to).Tracker);
            Assert.Equal((0, 30001), (to.HeldItem, (int)to.MetLocation));
            Assert.Equal(target is SAV8LA ? (byte)Ball.LAPoke : (byte)Ball.Poke, to.Ball);
            ushort[] kept = [.. from.Moves.Where(m => m != 0 && !MoveInfo.IsDummiedMove(to, m))];
            if (kept.Length > 0) // sinon les dernières attaques apprises par niveau
                Assert.Equal(kept, to.Moves.Where(m => m != 0));
            if (to is PK9 scarlet)
            {
                Assert.Contains(scarlet.TeraTypeOriginal, new[] { (MoveType)scarlet.PersonalInfo.Type1, (MoveType)scarlet.PersonalInfo.Type2 });
                Assert.Equal(scarlet.MetLevel, scarlet.ObedienceLevel);
            }
        }
    }
}

using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 2e génération (Or, Argent, Cristal) vers la 3e (Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille ;
/// ni Colosseum, ni XD, ni Pokémon Box), vers la 4e (Diamant / Perle, Platine, HeartGold / SoulSilver), vers la 5e (Noire /
/// Blanche, Noire 2 / Blanche 2), vers la 6e (X / Y, Rubis Oméga / Saphir Alpha), vers la 7e (Soleil / Lune / Ultra, Let's
/// Go), vers la 8e (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) et vers la 9e (Écarlate /
/// Violet). Aucun vrai jeu ne le fait (sauf la Console virtuelle vers la 7G et après, que le site n'imite pas : choix de
/// l'utilisateur) (choix de l'utilisateur, 2026-12-10) : conversion du
/// site (<see cref="Gen2Transfer"/>), avertissement « Transfert impossible dans le vrai jeu ». Gardés : espèce,
/// expérience, surnom, dresseur (ID secret 0), bonheur, Pokérus, attaques, chromatique, sexe, lettre de Zarbi ; IV = DV × 2
/// + 1 ; EV à 0 ; nature = expérience modulo 25 ; talent au hasard, fixé par les DV et le dresseur ; objet traduit, sinon rendu au sac (Lettre et objets
/// sans équivalent refusés) ; œufs refusés, Pokémon coréens refusés en 3G. Vraie sauvegarde de l'utilisateur :
/// <c>argent.sav</c> en départ (avec des Pokémon fabriqués) ; <c>rouge-feu.sav</c>, <c>vert-feuille.sav</c>,
/// <c>rubis.sav</c>, <c>perle.sav</c>, <c>heartgold.sav</c>, <c>soulsilver.sav</c>, <c>noir.sav</c>, <c>noire-2.sav</c>,
/// <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c>, <c>epee.sav</c>, et Let's Go, Diamant Étincelant,
/// Légendes Arceus et Écarlate fabriqués à l'arrivée.
/// </summary>
public sealed class Gen2TransferTests
{
    private const ushort Pikachu = 25, Cyndaquil = 155, Magnemite = 81, Unown = 201, Mew = 151;
    private const ushort ThunderShock = 84, Thunderbolt = 85, Surf = 57, DynamicPunch = 223, Return = 216, Hoothoot = 163;

    /// <summary>Objets au numéro de la 4e génération et suivantes (le sac du site), convertis pour la 2G et la 3G par PKHeX.</summary>
    private const int Leftovers = 234, OranBerry = 155, RedApricorn = 485, Tm01 = 328, Tm26 = 353;

    /// <summary>Objets d'Or / Argent / Cristal sans équivalent ensuite : ADN Berzerk et Letr Fleur.</summary>
    private const int BerserkGene2 = 152, FlowerMail2 = 158;

    private static int Gen2Item(int item) => ItemConverter.GetItemOld2((ushort)item);

    private static int Gen3Item(int item) => ItemConverter.GetItemOld3((ushort)item);

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static SaveFile HeartGold() => SwitchSaves.Old("heartgold.sav");

    private static SaveFile Black2() => SwitchSaves.Old("noire-2.sav");

    private static SaveFile Y() => SwitchSaves.Old("y.sav");

    private static SaveFile UltraSun() => SwitchSaves.Old("ultra-soleil.sav");

    /// <summary>Le Pokémon arrivé dans <paramref name="to"/>, par la conversion du site.</summary>
    private static PKM Arrived(PK2 pk, SaveFile to)
    {
        var arrived = Gen2Transfer.Convert(pk, to, out var result);
        Assert.True(arrived is not null, result.ToString());
        return arrived;
    }

    /// <summary>La vraie sauvegarde d'Argent (une sauvegarde de Cristal vide n'est pas relue par PKHeX).</summary>
    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    /// <summary>
    /// Jeu d'argent.sav pour le site (<see cref="SaveVersion.GameBoyGame"/>) : PKHeX ne distingue pas Or et Argent, et sa
    /// Sabelette et son Ursaring, attrapés par David, ne vivent que dans Or. Noté dès la 7G (<see cref="PokemonOrigins"/>).
    /// </summary>
    private static readonly GameVersion SilverGame = SaveVersion.GameBoyGame(Silver());

    /// <summary>
    /// Pikachu niveau 37 attrapé dans Cristal (qui note le sexe du dresseur : une dresseuse, « KRIS »), Éclair et Tonnerre,
    /// tenant <paramref name="item"/> (numéro de la 2G).
    /// </summary>
    private static PK2 Pokemon(ushort species = Pikachu, int item = 0)
    {
        var pk = new PK2
        {
            Species = species,
            OriginalTrainerName = "KRIS",
            TID16 = 12345,
            OriginalTrainerGender = 1,
            CurrentFriendship = 200,
            HeldItem = item,
            Move1 = ThunderShock,
            Move2 = Thunderbolt,
            Move1_PPUps = 3,
        };
        pk.CurrentLevel = 37;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, (int)LanguageID.French, 2); // pas de surnom
        pk.HealPP();
        return pk;
    }

    /// <summary>Ouvre <paramref name="source"/> (avec <paramref name="pokemon"/> dans ses premières cases) et choisit la cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, target.Write().ToArray(), "cible", out error), error);
        return session;
    }

    /// <summary>Transfère la case 1 de la boîte 1 et renvoie le Pokémon arrivé dans la cible.</summary>
    private static PKM TransferFirst(SaveSession session)
    {
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        return session.Target.GetSlot(transfer.Box, transfer.Slot)!;
    }

    // ---------- Blocage de PKHeX ----------

    [Fact]
    public async Task GameBoyPokemon_TowardGen3_AnswerWithoutHanging()
    {
        // PKHeX (26.10.18) ne rend jamais la main pour un Pokémon de 1re ou 2e génération vers le format de la 3e : un tel
        // Pokémon du stockage interne figeait le site dès l'ouverture d'une sauvegarde de 3G dans « Transfert ».
        var target = FireRed();
        PKM[] pokemon =
        [
            new PK1 { Species = Pikachu, CurrentLevel = 30, Move1 = ThunderShock, OriginalTrainerName = "Ludo", TID16 = 1 },
            new PK2 { Species = Pikachu, CurrentLevel = 30, Move1 = ThunderShock, OriginalTrainerName = "Ludo", TID16 = 1 },
        ];

        foreach (var pk in pokemon)
        {
            var withdrawal = Task.Run(() => SaveSession.PrepareFor(target, pk, out _));
            var trade = Task.Run(() => TradeService.ConvertFor(pk, target));
            var all = Task.WhenAll(withdrawal, trade);
            Assert.Same(all, await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10))));
        }
    }

    [Fact]
    public async Task NewerPokemon_TowardGen3_NeverHang_AndGen9IsRefused()
    {
        // PKHeX (26.10.18) ne rend jamais la main non plus pour un Pokémon de la 4e à la 9e génération vers le format de la
        // 3e (ceux de la 4e à la 8e sont convertis par le site seul, sans lui : Gen4ToGen3TransferTests à Gen8ToGen3TransferTests ; bug signalé le 2026-12-18 : un Insolourdo de la 7G du stockage interne figeait « Transfert » dès l'ouverture
        // d'une sauvegarde d'Émeraude) : la 9e est refusée sans passer par PKHeX,
        // aucun transfert vers une génération plus ancienne n'existant depuis elle.
        var target = FireRed();
        PKM[] pokemon = [new PK8(), new PA8(), new PB8(), new PK9()];
        foreach (var pk in pokemon)
        {
            pk.Species = Pikachu;
            pk.CurrentLevel = 30;
            pk.Move1 = ThunderShock;
            var withdrawal = Task.Run(() => (Arrived: SaveSession.PrepareFor(target, pk, out var error), Refusal: error));
            var trade = Task.Run(() => TradeService.ConvertFor(pk, target));
            var all = Task.WhenAll(withdrawal, trade);
            Assert.Same(all, await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10))));
            var (arrived, refusal) = await withdrawal;
            if (pk is PK9)
            {
                Assert.Equal("Conversion PK9 → PK3 impossible (NoTransferRoute).", refusal);
                Assert.Null(await trade);
                continue;
            }
            Assert.Equal(("", Pikachu), (refusal, Assert.IsType<PK3>(arrived).Species));
            Assert.IsType<PK3>(await trade);
        }
    }

    [Fact]
    public void Gen1Pokemon_TowardPokemonBox_IsRefused()
    {
        // Pokémon Box n'est pas une cible (choix de l'utilisateur) : refus clair, sans passer par PKHeX.
        var pk = new PK1 { Species = Pikachu, CurrentLevel = 30, Move1 = ThunderShock, OriginalTrainerName = "Ludo", TID16 = 1 };

        Assert.Null(SaveSession.PrepareFor(new SAV3RSBox(), pk, out var error));
        Assert.Equal("Conversion PK1 → PK3 impossible (NoTransferRoute).", error);
        Assert.Null(TradeService.ConvertFor(pk, new SAV3RSBox()));
    }

    // ---------- Paires ----------

    public static TheoryData<SaveFile> Sources() =>
        [SwitchSaves.Old("argent.sav"), new SAV2(LanguageID.French, GameVersion.C), new SAV2(LanguageID.English, GameVersion.GS)];

    [Theory]
    [MemberData(nameof(Sources), DisableDiscoveryEnumeration = true)] // SaveFile : pas sérialisable
    public void TargetVersions_FromGen2_AreFirstAndThirdToNinthGenerationGames(SaveFile source)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB, // Time Capsule (2026-12-18)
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
        SaveFile[] targets =
        [
            FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E(),
            SwitchSaves.Old("perle.sav"), HeartGold(), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt(),
            SwitchSaves.Old("noir.sav"), Black2(), new SAV5B2W2(),
            Y(), SwitchSaves.Old("rubis-omega.sav"), new SAV6XY(),
            UltraSun(), new SAV7SM(), SwitchSaves.LetsGo(),
            SwitchSaves.Old("epee.sav"), SwitchSaves.Sword(version: GameVersion.SH), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus(),
            SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL),
        ];
        foreach (var target in targets)
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            // Le retour existe depuis la 3G (2026-12-18), la 4G et la 5G (2026-12-19), la 6G et la 7G (2026-12-20), la 8G (2026-12-21), pas encore depuis la 9G : « sans retour ».
            Assert.Equal(target.Generation is >= 3 and <= 8, GenerationTransfer.CanTransfer(target, source));
        }
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV9ZA())); // Légendes Z-A, exclu comme depuis les autres générations
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV3RSBox())); // choix de l'utilisateur : ni Pokémon Box,
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni Colosseum, ni XD
    }

    [Fact]
    public void PokemonBox_IsNotATarget_RefusedWithoutHanging()
    {
        Assert.False(GenerationTransfer.IsSupportedTransfer(Pokemon(), new SAV3RSBox()));
        Assert.Null(SaveSession.PrepareFor(new SAV3RSBox(), Pokemon(), out var error));
        Assert.Equal("Conversion PK2 → PK3 impossible (NoTransferRoute).", error);
    }

    // ---------- Règles de la conversion ----------

    [Fact]
    public void Transfer_KeepsIdentity_IvsFromDvs_EvsReset_NatureFromExperience()
    {
        // Pikachu chromatique et femelle en 2G (DV : Attaque 7, Défense, Vitesse et Spécial 10 ; PV 8).
        var pk = Pokemon();
        (pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA) = (7, 10, 10, 10);
        (pk.EV_HP, pk.EV_ATK, pk.EV_SPA) = (30_000, 65_535, 12_000);
        pk.Nickname = "ZAPPY";
        pk.PokerusStrain = 1;
        pk.PokerusDays = 2;
        Assert.True(pk.IsShiny);
        Assert.Equal(1, pk.Gender);
        var target = FireRed();

        var arrived = Assert.IsType<PK3>(TransferFirst(OpenPair(Silver(), target, pk)));

        Assert.Equal((Pikachu, pk.EXP, 37), (arrived.Species, arrived.EXP, (int)arrived.CurrentLevel));
        Assert.Equal(("ZAPPY", true), (arrived.Nickname, arrived.IsNicknamed));
        Assert.Equal(("KRIS", 12345, 0, 1), (arrived.OriginalTrainerName, (int)arrived.TID16, (int)arrived.SID16, (int)arrived.OriginalTrainerGender));
        Assert.Equal(200, arrived.OriginalTrainerFriendship);
        Assert.Equal((1, 2), (arrived.PokerusStrain, arrived.PokerusDays));
        Assert.Equal([17, 15, 21, 21, 21, 21], [arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD]);
        Assert.Equal(0, arrived.EV_HP + arrived.EV_ATK + arrived.EV_DEF + arrived.EV_SPE + arrived.EV_SPA + arrived.EV_SPD);
        Assert.Equal((int)(pk.EXP % 25), (int)arrived.Nature);
        Assert.True(arrived.IsShiny);
        Assert.Equal(1, arrived.Gender);
        Assert.Equal((ushort)Ability.Static, (ushort)arrived.Ability);
        Assert.Equal(target.Version, arrived.Version); // la 3G ne connaît pas Cristal : le jeu d'arrivée
        Assert.Equal((254, 37, (byte)Ball.Poke), ((int)arrived.MetLocation, (int)arrived.MetLevel, arrived.Ball)); // « Échange in-game »
        Assert.Equal([ThunderShock, Thunderbolt], [arrived.Move1, arrived.Move2]);
        Assert.Equal((3, 0), (arrived.Move1_PPUps, arrived.Move2_PPUps));
        Assert.Equal(arrived.GetMovePP(ThunderShock, 3), arrived.Move1_PP);
    }

    [Fact]
    public void Transfer_KeepsGender_AndUnownLetter()
    {
        var target = FireRed();
        // Héricendre (7 mâles pour 1 femelle) : femelle si l'Attaque vaut 0 ou 1 en 2G. Magnéti : asexué.
        foreach (var (species, attack, gender) in new[] { (Cyndaquil, 1, 1), (Cyndaquil, 2, 0), (Magnemite, 5, 2) })
        {
            var pk = Pokemon(species);
            pk.IV_ATK = attack;
            Assert.Equal(gender, pk.Gender);
            Assert.Equal(gender, Arrived(pk, target).Gender);
        }

        // Toutes les lettres de Zarbi de la 2G (A à Z), données par ses DV.
        var unown = Pokemon(Unown);
        var letters = new HashSet<byte>();
        for (var dvs = 0; dvs < 1 << 16 && letters.Count < 26; dvs++)
        {
            (unown.IV_ATK, unown.IV_DEF, unown.IV_SPE, unown.IV_SPA) = (dvs >> 12, (dvs >> 8) & 15, (dvs >> 4) & 15, dvs & 15);
            if (!letters.Add(unown.Form))
                continue;
            var arrived = Arrived(unown, target);
            Assert.Equal(unown.Form, arrived.Form);
            Assert.Equal(unown.IsShiny, arrived.IsShiny);
        }
        Assert.Equal(26, letters.Count);
    }

    [Fact]
    public void Transfer_Language_JapaneseKept_OtherwiseTargetLanguage()
    {
        var japanese = new PK2(true) { Species = Pikachu, OriginalTrainerName = "サトシ", TID16 = 1, Move1 = ThunderShock };
        japanese.CurrentLevel = 10;

        Assert.Equal((int)LanguageID.Japanese, Arrived(japanese, FireRed()).Language);
        // Ni la 2G, ni une sauvegarde de 3G ne disent leur langue : celle des Pokémon de Rouge Feu (français), sinon l'anglais.
        // PKHeX devine l'anglais pour « PIKACHU » (même nom en français) ; un « CYNDAQUIL » reste anglais.
        Assert.Equal(0, FireRed().Language);
        Assert.Equal((int)LanguageID.French, Arrived(Pokemon(), FireRed()).Language);
        var english = Pokemon(Cyndaquil);
        english.Nickname = "CYNDAQUIL";
        Assert.Equal((int)LanguageID.English, Arrived(english, FireRed()).Language);
        Assert.Equal((int)LanguageID.French, Arrived(Pokemon(Cyndaquil), FireRed()).Language); // HÉRICENDRE
        Assert.Equal((int)LanguageID.English, Arrived(Pokemon(), SwitchSaves.Old("rubis.sav")).Language); // boîtes vides
        var unnamed = Arrived(Pokemon(), FireRed());
        Assert.False(unnamed.IsNicknamed);
        Assert.Equal("PIKACHU", unnamed.Nickname);
    }

    [Fact]
    public void Mew_ObeysInGen3()
    {
        // Sans la marque « rencontre fatidique », un Mew de la 3e génération n'obéit pas.
        Assert.True(Arrived(Pokemon(Mew), FireRed()).FatefulEncounter);
        Assert.False(Arrived(Pokemon(), FireRed()).FatefulEncounter);
    }

    [Fact]
    public void IntoRubyOrPearl_TheArrivalGameIsTheRecognisedOne()
    {
        // PKHeX ne lit que « Rubis / Saphir » ou « Diamant / Perle » : le jeu reconnu d'après les Pokémon de la sauvegarde
        // (SaveVersion), comme dans tout le site ; sans indice, le dernier jeu du format, comme avant (Émeraude).
        Assert.Equal(GameVersion.R, Arrived(Pokemon(), SwitchSaves.Old("rubis.sav")).Version);
        Assert.Equal(GameVersion.P, Arrived(Pokemon(), SwitchSaves.Old("perle.sav")).Version);
        Assert.Equal(GameVersion.E, Arrived(Pokemon(), new SAV3RS()).Version);
        Assert.Equal(GameVersion.SS, Arrived(Pokemon(), new SAV4DP()).Version);
    }

    [Theory]
    [InlineData("heartgold.sav", 2001)]
    [InlineData("noire-2.sav", 30002)]
    [InlineData("y.sav", 30001)]
    [InlineData("ultra-soleil.sav", 30001)]
    [InlineData("epee.sav", 30001)]
    public void TowardGen4AndLater_SameRules_HmKept_OriginTheTargetGame(string file, int location)
    {
        // Pikachu chromatique et femelle (comme plus haut), surnommé avec « × », qui existe en 4G, et connaissant Surf (CS),
        // que le Parc des Amis, Poké Fret et Poké Transporter refuseraient : choix de l'utilisateur, toutes les attaques restent.
        var pk = Pokemon();
        (pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA) = (7, 10, 10, 10);
        pk.EV_ATK = 65_535;
        pk.Nickname = "ZAP×";
        (pk.PokerusStrain, pk.PokerusDays) = (1, 2);
        pk.Move3 = Surf;
        pk.Move3_PPUps = 2;
        var target = SwitchSaves.Old(file);

        var arrived = TransferFirst(OpenPair(Silver(), target, pk));
        Assert.Equal(target.Generation, arrived.Format);

        Assert.Equal((Pikachu, pk.EXP, 37), (arrived.Species, arrived.EXP, (int)arrived.CurrentLevel));
        // La langue la plus fréquente du jeu d'arrivée : tous les Pokémon d'epee.sav sont anglais.
        var language = file == "epee.sav" ? LanguageID.English : LanguageID.French;
        Assert.Equal(("ZAP×", true, (int)language), (arrived.Nickname, arrived.IsNicknamed, arrived.Language));
        Assert.Equal(("KRIS", 12345, 0, 1), (arrived.OriginalTrainerName, (int)arrived.TID16, (int)arrived.SID16, (int)arrived.OriginalTrainerGender));
        Assert.Equal(200, arrived.OriginalTrainerFriendship); // le Parc des Amis, Poké Fret et Poké Transporter l'auraient remis à 70
        Assert.Equal((1, 2), (arrived.PokerusStrain, arrived.PokerusDays));
        Assert.Equal([17, 15, 21, 21, 21, 21], [arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD]);
        Assert.Equal(0, arrived.EV_ATK);
        Assert.Equal((int)(pk.EXP % 25), (int)arrived.Nature);
        Assert.True(arrived.IsShiny);
        Assert.Equal(1, arrived.Gender);
        Assert.Equal((ushort)Ability.Static, (ushort)arrived.Ability);
        Assert.NotEqual(4, arrived.AbilityNumber); // jamais le talent caché
        // Jusqu'à la 6G, le jeu d'arrivée (ces formats ne connaissent pas les jeux Game Boy) ; dès la 7G, celui d'où part le
        // Pokémon, comme Poké Transporter (PokemonOrigins).
        Assert.Equal(arrived.Format >= 7 ? SilverGame : target.Version, arrived.Version);
        Assert.Equal((location, 37, (byte)Ball.Poke), ((int)arrived.MetLocation, (int)arrived.MetLevel, arrived.Ball)); // « Échange Link (PNJ) »
        Assert.Equal([ThunderShock, Thunderbolt, Surf], Moves(arrived));
        Assert.Equal((3, 0, 2), (arrived.Move1_PPUps, arrived.Move2_PPUps, arrived.Move3_PPUps));
        Assert.Equal(arrived.GetMovePP(Surf, 2), arrived.Move3_PP);
        Assert.True(Arrived(Pokemon(Mew), target).FatefulEncounter); // sinon il n'obéit pas
    }

    [Theory]
    [InlineData("heartgold.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("ultra-soleil.sav")]
    [InlineData("epee.sav")]
    public void TowardGen4AndLater_AbilityAmongTheTargetGameOnes_GenderAndUnownKept(string file)
    {
        // Tygnon a deux talents dès la 4G (Regard Vif, Poing de Fer), un seul en 3G ; dès la 5G, un talent caché (Attention),
        // jamais donné.
        const ushort hitmonchan = 107;
        var target = SwitchSaves.Old(file);
        var abilities = new HashSet<int>();
        for (var dv = 0; dv < 16; dv++)
        {
            var pk = Pokemon(hitmonchan);
            pk.IV_DEF = dv;
            var arrived = Arrived(pk, target);
            abilities.Add(arrived.Ability);
            Assert.Equal(arrived.Ability == (int)Ability.KeenEye ? 1 : 2, arrived.AbilityNumber); // d'après le PID, comme le jeu
        }
        Assert.Equal([(int)Ability.KeenEye, (int)Ability.IronFist], abilities.Order());

        var unown = Pokemon(Unown);
        (unown.IV_ATK, unown.IV_DEF, unown.IV_SPE, unown.IV_SPA) = (1, 2, 3, 4);
        Assert.Equal(unown.Form, Arrived(unown, target).Form);
        var female = Pokemon(Cyndaquil);
        female.IV_ATK = 1;
        Assert.Equal(1, Arrived(female, target).Gender);
        var natured = Arrived(Pokemon(), target);
        Assert.Equal((int)(natured.EXP % 25), (int)natured.Nature);
    }

    [Theory]
    [InlineData("heartgold.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("epee.sav")]
    public void TransferUndoneThenRedone_KeepsTheSameAbility(string file)
    {
        // Le talent ne se relance pas : annuler le transfert puis le refaire (ou valider plus tard) donne le même Pokémon.
        const ushort hitmonchan = 107;
        var session = OpenPair(Silver(), SwitchSaves.Old(file), Pokemon(hitmonchan));
        var first = TransferFirst(session);
        for (var i = 0; i < 20; i++)
        {
            Assert.True(session.UndoTransfer(Assert.Single(session.Target!.Transfers)));
            var again = TransferFirst(session);
            Assert.Equal((first.Ability, first.PID), (again.Ability, again.PID));
        }
    }

    [Fact]
    public void AbilityFromDvsAndTrainer_KeptWhenTheGen2PokemonGainsExperience()
    {
        // Gagner de l'expérience dans le jeu de la 2G change la nature (expérience modulo 25), pas le talent.
        const ushort hitmonchan = 107;
        var target = HeartGold();
        for (var dv = 0; dv < 16; dv++)
        {
            var pk = Pokemon(hitmonchan);
            pk.IV_DEF = dv;
            var before = Arrived(pk, target);
            pk.EXP += 7;
            var after = Arrived(pk, target);
            Assert.Equal((int)(pk.EXP % 25), (int)after.Nature);
            Assert.Equal(before.Ability, after.Ability);
        }
    }

    // ---------- Objet tenu ----------

    [Fact]
    public void HeldItem_TranslatedToGen3_OrBackToBag()
    {
        var target = FireRed();
        var session = OpenPair(Silver(), target,
            Pokemon(item: Gen2Item(Leftovers)), Pokemon(item: Gen2Item(OranBerry)), Pokemon(item: Gen2Item(Tm26)),
            Pokemon(item: Gen2Item(RedApricorn)), Pokemon(item: Gen2Item(Tm01)));
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag);

        for (var slot = 0; slot < 5; slot++)
            Assert.True(session.TryTransfer(0, slot, -1, -1, out var error), error);

        var arrived = session.Target!.Transfers.Select(t => (Item: session.Target.GetSlot(t.Box, t.Slot)!.HeldItem, t.ReturnedItem)).ToList();
        Assert.Equal((Gen3Item(Leftovers), 0), arrived[0]);
        Assert.Equal((Gen3Item(OranBerry), 0), arrived[1]); // la « Baie » de la 2G
        Assert.Equal((Gen3Item(Tm26), 0), arrived[2]); // Séisme : CT26 dans les deux générations
        Assert.Equal((0, RedApricorn), arrived[3]); // les Noigrumes n'existent pas en 3G
        Assert.Equal((0, Tm01), arrived[4]); // CT01 : Dynamopoing en 2G, aucune CT ne l'apprend en 3G
        var bag = SaveBag.ReadItems(session.Save!, BagPlace.Bag);
        Assert.Equal(before.GetValueOrDefault(RedApricorn) + 1, bag.GetValueOrDefault(RedApricorn));
        Assert.Equal(before.GetValueOrDefault(SaveBag.MachineKey(DynamicPunch)) + 1, bag.GetValueOrDefault(SaveBag.MachineKey(DynamicPunch)));
    }

    [Fact]
    public void HeldItem_TranslatedToGen4_OrBackToBag()
    {
        var session = OpenPair(Silver(), HeartGold(),
            Pokemon(item: Gen2Item(Leftovers)), Pokemon(item: Gen2Item(Tm26)), Pokemon(item: Gen2Item(RedApricorn)),
            Pokemon(item: Gen2Item(Tm01)));

        for (var slot = 0; slot < 4; slot++)
            Assert.True(session.TryTransfer(0, slot, -1, -1, out var error), error);

        var arrived = session.Target!.Transfers.Select(t => (Item: session.Target.GetSlot(t.Box, t.Slot)!.HeldItem, t.ReturnedItem)).ToList();
        Assert.Equal((Leftovers, 0), arrived[0]);
        Assert.Equal((Tm26, 0), arrived[1]); // Séisme : CT26 en 2G comme en 4G
        Assert.Equal((0, RedApricorn), arrived[2]); // un Noigrume ne se tient pas dans HeartGold
        Assert.Equal((0, Tm01), arrived[3]); // aucune CT n'apprend Dynamopoing en 4G
    }

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("rubis-omega.sav")]
    [InlineData("ultra-soleil.sav")]
    public void HeldItem_TowardGen5AndLater_MachinesBackToBag_HeavyBallKept(string file)
    {
        const int heavyBall = 495;
        var session = OpenPair(Silver(), SwitchSaves.Old(file),
            Pokemon(item: Gen2Item(Leftovers)), Pokemon(item: Gen2Item(Tm26)), Pokemon(item: Gen2Item(heavyBall)),
            Pokemon(item: Gen2Item(RedApricorn)));

        for (var slot = 0; slot < 4; slot++)
            Assert.True(session.TryTransfer(0, slot, -1, -1, out var error), error);

        var arrived = session.Target!.Transfers.Select(t => (Item: session.Target.GetSlot(t.Box, t.Slot)!.HeldItem, t.ReturnedItem)).ToList();
        Assert.Equal((Leftovers, 0), arrived[0]);
        Assert.Equal((0, Tm26), arrived[1]); // une CT ne se tient plus dès la 5G
        Assert.Equal((heavyBall, 0), arrived[2]); // la Masse Ball se tient dans Noire 2, Rubis Oméga et Ultra-Soleil
        Assert.Equal((0, RedApricorn), arrived[3]);
    }

    [Fact]
    public void HeldItem_TowardGen6_ExpShareBackToBag()
    {
        const int expShare = 216; // objet rare en 6G, qui ne se tient plus
        var session = OpenPair(Silver(), Y(), Pokemon(item: Gen2Item(expShare)));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((0, expShare), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    [Theory]
    [InlineData(FlowerMail2, GenerationTransfer.Gen2MailRefusal)]
    [InlineData(BerserkGene2, "Son objet (ADN Berzerk) n'existe plus après la 2e génération : retire-le d'abord dans le jeu.")]
    public void ItemWithoutEquivalent_IsRefusedEverywhere(int item, string refusal)
    {
        var pk = Pokemon(item: item);
        foreach (var target in new[] { FireRed(), HeartGold(), Black2(), Y(), UltraSun() })
        {
            var session = OpenPair(Silver(), target, pk);

            Assert.Equal(refusal, session.TransferProblem(0, 0));
            Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
            Assert.Equal(refusal, error);
            Assert.Null(SaveSession.PrepareFor(target, pk, out error)); // retrait du stockage interne
            Assert.Equal(refusal, error);
            Assert.Null(TradeService.ConvertFor(pk, target));
        }
    }

    // ---------- Let's Go ----------

    [Fact]
    public void TowardLetsGo_KantoOnly_MovesLearnedThere_ItemBackToBag()
    {
        // Choix de l'utilisateur : comme depuis la 3G, espèces de Kanto seulement, attaques que l'espèce apprend dans Let's
        // Go, objet rendu au sac (Let's Go n'a pas d'objet tenu).
        const ushort attract = 213; // CT de la 2G, absente des attaques de Pikachu dans Let's Go
        var pikachu = Pokemon(item: Gen2Item(Leftovers));
        pikachu.Move3 = attract;
        var session = OpenPair(Silver(), SwitchSaves.LetsGo(), pikachu, Pokemon(Cyndaquil));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 1)); // Héricendre : n° 155
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = Assert.IsType<PB7>(session.Target.GetSlot(transfer.Box, transfer.Slot));
        Assert.Equal((Pikachu, pikachu.EXP, (int)(pikachu.EXP % 25)), (arrived.Species, arrived.EXP, (int)arrived.Nature));
        Assert.Equal([ThunderShock, Thunderbolt], Moves(arrived));
        Assert.Equal((0, Leftovers), (arrived.HeldItem, transfer.ReturnedItem));
        int[] dvs = [pikachu.IV_HP, pikachu.IV_ATK, pikachu.IV_DEF, pikachu.IV_SPE, pikachu.IV_SPA, pikachu.IV_SPD];
        Assert.Equal(dvs.Select(dv => dv * 2 + 1), [arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD]);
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
    public void TowardGen8AndLater_HomeTracker_MovesTheGameNoLongerHasForgotten(string file)
    {
        // Comme par HOME : traceur HOME, attaques que le jeu n'a plus oubliées (Retour, retiré d'Épée, de Diamant
        // Étincelant, de Légendes Arceus et d'Écarlate) ; les autres restent avec leurs PP Plus, même celles que l'espèce
        // n'apprend pas (choix de l'utilisateur).
        var target = HomeTarget(file);
        var pk = Pokemon();
        pk.Move3 = Return;
        pk.Move4 = Surf;
        pk.Move4_PPUps = 2;
        var session = OpenPair(Silver(), target, pk, Pokemon(Hoothoot));
        if (target is SAV8LA)
            Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 1)); // Hoothoot n'est pas à Hisui
        else
            Assert.Null(session.TransferProblem(0, 1));

        var arrived = TransferFirst(session);
        Assert.Equal((target.PKMType, Pikachu, SilverGame), (arrived.GetType(), arrived.Species, arrived.Version)); // le jeu d'où il part
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Equal(30001, (int)arrived.MetLocation); // « Échange en réseau (PNJ) »
        Assert.Equal(target is SAV8LA ? (byte)Ball.LAPoke : (byte)Ball.Poke, arrived.Ball); // la Poké Ball de Hisui
        ushort[] kept = [.. new[] { ThunderShock, Thunderbolt, Surf }.Where(m => !MoveInfo.IsDummiedMove(arrived, m))];
        Assert.Equal(kept, Moves(arrived));
        Assert.DoesNotContain(Return, Moves(arrived));
        if (arrived is PK9 scarlet) // type Téracristal : l'un de ceux de l'espèce (Pikachu n'en a qu'un) ; obéit jusqu'à son niveau
            Assert.Equal((MoveType.Electric, (byte)37), (scarlet.TeraTypeOriginal, scarlet.ObedienceLevel));
    }

    [Fact]
    public void TowardLegendsArceus_NoMoveLeft_LevelUpMoves()
    {
        // Légendes Arceus n'a ni Retour, ni Surf, ni Coupe : les dernières attaques que l'espèce apprend par niveau.
        const ushort cut = 15;
        var pk = Pokemon(Cyndaquil);
        pk.SetMoves([Return, Surf, cut]);

        var arrived = TransferFirst(OpenPair(Silver(), SwitchSaves.Arceus(), pk));

        Assert.NotEmpty(Moves(arrived));
        Assert.All(Moves(arrived), m => Assert.False(MoveInfo.IsDummiedMove(arrived, m)));
    }

    // ---------- Refus ----------

    [Fact]
    public void Egg_IsGreyed_AndRefusedFromInternalStorage()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        foreach (var target in new[] { FireRed(), HeartGold(), Black2(), Y(), UltraSun(), SwitchSaves.LetsGo(), SwitchSaves.Sword(), SwitchSaves.Scarlet() })
        {
            var session = OpenPair(Silver(), target, egg);

            Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(0, 0));
            Assert.Null(SaveSession.PrepareFor(target, egg, out var error));
            Assert.Equal(SaveSession.EggTransferRefusal, error);
        }
    }

    [Fact]
    public void KoreanPokemon_RefusedInGen3_KoreanLater()
    {
        // PKHeX reconnaît une cartouche coréenne à l'alphabet du nom du dresseur (premier octet de 1 à 11).
        var korean = Pokemon();
        korean.OriginalTrainerTrash[0] = 0x01;
        Assert.True(korean.Korean);

        Assert.Null(SaveSession.PrepareFor(FireRed(), korean, out var error));
        Assert.Equal(SaveSession.KoreanRefusal, error);
        Assert.Null(TradeService.ConvertFor(korean, FireRed()));
        // La 4G et les suivantes ont des jeux en coréen.
        foreach (var target in new[] { HeartGold(), Black2(), Y(), UltraSun(), SwitchSaves.Sword(), SwitchSaves.Scarlet() })
        {
            var arrived = SaveSession.PrepareFor(target, korean, out error);
            Assert.Equal("", error);
            Assert.Equal((int)LanguageID.Korean, arrived!.Language);
        }
    }

    // ---------- Retrait du stockage interne, échanges ----------

    [Fact]
    public void InternalStorageAndTrades_ConvertLikeTheTransferPage()
    {
        var pk = Pokemon(item: Gen2Item(Leftovers));

        var withdrawn = Assert.IsType<PK3>(SaveSession.PrepareFor(FireRed(), pk, out var error));
        Assert.Equal("", error);
        Assert.Equal((Pikachu, pk.EXP, Gen3Item(Leftovers)), (withdrawn.Species, withdrawn.EXP, withdrawn.HeldItem));
        var traded = Assert.IsType<PK3>(TradeService.ConvertFor(pk, FireRed()));
        Assert.Equal([ThunderShock, Thunderbolt], [traded.Move1, traded.Move2]);
        // Un objet absent de la 3G n'est pas rendu au sac depuis le stockage interne : refusé.
        Assert.Null(SaveSession.PrepareFor(FireRed(), Pokemon(item: Gen2Item(RedApricorn)), out error));
        Assert.Equal("Objet tenu absent de ce jeu : Noigrume Rouge.", error);
    }

    // ---------- Tous les vrais Pokémon ----------

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("vert-feuille.sav")]
    [InlineData("rubis.sav")]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    [InlineData("soulsilver.sav")]
    [InlineData("noir.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    [InlineData("ultra-soleil.sav")]
    [InlineData("epee.sav")]
    [InlineData("Écarlate")]
    public void AllRealSilverPokemon_ArriveAndSurviveWriting(string targetFile)
    {
        var silver = SwitchSaves.Old("argent.sav");
        var target = HomeTarget(targetFile);
        var session = new SaveSession();
        Assert.True(session.TryLoad(silver.Write().ToArray(), "argent.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, target.Write().ToArray(), targetFile, out error), error);
        var slots = Enumerable.Range(0, silver.SlotCount).Where(i => silver.GetBoxSlotAtIndex(i).Species != 0).ToList();
        Assert.Equal(9, slots.Count); // les 6 de l'équipe ne passent pas par « Transfert »
        // Dès la 8G, une espèce absente du jeu est grisée (Gravalanch, Snubbull, Doduo et Ursaring dans Épée).
        var absent = slots.Where(i => session.TransferProblem(i / silver.BoxSlotCount, i % silver.BoxSlotCount) is not null).ToList();
        Assert.All(absent, i => Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(i / silver.BoxSlotCount, i % silver.BoxSlotCount)));
        Assert.True(target.Generation == 8 ? absent.Count is > 0 and < 9 : absent.Count == 0);
        slots = [.. slots.Except(absent)];

        foreach (var index in slots)
            Assert.True(session.TryTransfer(index / silver.BoxSlotCount, index % silver.BoxSlotCount, -1, -1, out error), error);

        var written = SaveUtil.GetSaveFile(session.Target!.Write())!;
        foreach (var transfer in session.Target.Transfers)
        {
            var original = transfer.Original;
            var arrived = written.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal(target.Generation, arrived.Format);
            Assert.True(arrived.ChecksumValid);
            // « × » n'existe pas en 3G : « Nezuko V× » devient « Nezuko Vx » ; il reste en 4G.
            var nickname = target.Generation == 3 ? original.Nickname.Replace('×', 'x') : original.Nickname;
            Assert.Equal((original.Species, original.EXP, nickname), (arrived.Species, arrived.EXP, arrived.Nickname));
            Assert.Equal(Moves(original).Where(m => !MoveInfo.IsDummiedMove(arrived, m)), Moves(arrived)); // 8G : comme HOME
            Assert.Equal(original.IsShiny, arrived.IsShiny); // dès la 6G, le seuil du chromatique passe de 8 à 16
            var item = SaveBag.HeldItem(original);
            Assert.Equal(target.Generation == 3 && item != 0 ? Gen3Item(item) : item, arrived.HeldItem);
            Assert.Equal(0, transfer.ReturnedItem);
        }
        Assert.Contains(session.Target.Transfers, t => t.Original.Nickname == "Nezuko V×");
        Assert.Single(session.Target.Transfers, t => t.Original.HeldItem != 0); // les trois autres objets sont dans l'équipe
    }

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];
}

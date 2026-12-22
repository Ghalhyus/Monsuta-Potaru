using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 3e génération (Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille) vers la 4e (Diamant / Perle, Platine,
/// HeartGold / SoulSilver), comme par le Parc des Amis, vers la 5e (Noire / Blanche, Noire 2 / Blanche 2), puis par Poké
/// Transfer, vers la 6e (X / Y, Rubis Oméga / Saphir Alpha), puis par Poké Transporter, vers la 7e (Soleil / Lune /
/// Ultra), puis par Pokémon Bank, et vers la 8e (Épée, Diamant Étincelant, Légendes Arceus) et Écarlate / Violet, puis par
/// HOME (traceur HOME, espèces absentes grisées, attaques absentes du jeu retirées) : objet tenu gardé (traduit :
/// les objets n'ont pas les mêmes numéros en 3G et ensuite ; une CT tenue, qui ne se tient plus en 5G, et un Multi Exp,
/// objet rare en 6G, retournent au sac ; la conversion de PKHeX vers la 6G et la 7G retire l'objet, le site le remet),
/// lieu de rencontre « Parc des Amis » ou « Poké Transfer » noté par PKHeX. Vers Let's Go (choix de l'utilisateur, comme
/// depuis la 4G ; aucun vrai jeu ne le fait) : seules ses espèces, illégales à l'arrivée, objet rendu au sac. Choix
/// de l'utilisateur (2026-12-09) : <b>CS
/// gardées</b> (le vrai Parc des Amis refuse un Pokémon qui en connaît ; la conversion de PKHeX les retire, le site les
/// remet) ; ni Pokédex National, ni limite de six par jour, ni mini-jeu de capture ; ni Colosseum, ni XD, ni Pokémon Box
/// comme jeu de départ. Œufs, Œufs ratés et Lettres refusés, comme dans le vrai jeu (une Lettre de la 3G n'existe plus
/// ensuite). Vraies sauvegardes de l'utilisateur : <c>rouge-feu.sav</c>, <c>vert-feuille.sav</c>, <c>rubis.sav</c> (boîtes
/// vides : Pokémon de Rubis et d'Émeraude ajoutés) en départ, <c>perle.sav</c>, <c>heartgold.sav</c>,
/// <c>soulsilver.sav</c>, <c>noir.sav</c>, <c>noire-2.sav</c>, <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c>, Let's Go, Épée, Diamant Étincelant, Légendes Arceus et Écarlate fabriquées à l'arrivée, Platine fabriquée
/// (<see cref="SaveSessionTests.CreatePlatinumSave"/>).
/// </summary>
public sealed class Gen3TransferTests
{
    private const ushort Pikachu = 25, Sandslash = 28, Zigzagoon = 263, Wailmer = 320, Mudkip = 258, Treecko = 252;
    private const ushort ThunderShock = 84, WaterGun = 55, Flash = 148, Dive = 291;

    /// <summary>Objets tenus, au numéro de la 3G et au numéro de la 4G et suivantes.</summary>
    private const int Leftovers3 = 200, Leftovers = 234, OranBerry3 = 139, OranBerry = 155, OrangeMail3 = 121, Tm01_3 = 289, Tm01 = 328,
        ExpShare3 = 182, ExpShare = 216;

    /// <summary>Les CS de la 3e génération : Coupe, Vol, Surf, Force, Flash, Éclate-Roc, Cascade, Plongée.</summary>
    private static readonly ushort[] HiddenMoves = [15, 19, 57, 70, 148, 249, 127, 291];

    /// <summary>
    /// Une sauvegarde de ce jeu : vraie, sauf Platine (fabriquée). Rubis : ses boîtes vides reçoivent un Pokémon légal de
    /// Rubis et un d'Émeraude (PKHeX ne sait pas écrire une sauvegarde d'Émeraude créée vide).
    /// </summary>
    private static SaveFile Game(string game) => game switch
    {
        "Rouge Feu" => SwitchSaves.Old("rouge-feu.sav"),
        "Vert Feuille" => SwitchSaves.Old("vert-feuille.sav"),
        "Rubis" => RubyWithPokemon(),
        "Perle" => SwitchSaves.Old("perle.sav"),
        "HeartGold" => SwitchSaves.Old("heartgold.sav"),
        "SoulSilver" => SwitchSaves.Old("soulsilver.sav"),
        "Platine" => SaveUtil.GetSaveFile(SaveSessionTests.CreatePlatinumSave())!,
        "Noire" => SwitchSaves.Black(),
        "Noire 2" => SwitchSaves.Black2(),
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Let's Go" => SwitchSaves.LetsGo(),
        "Épée" => SwitchSaves.Sword(),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => throw new ArgumentException(game),
    };

    private static SaveFile RubyWithPokemon()
    {
        var ruby = SwitchSaves.Old("rubis.sav");
        ruby.SetBoxSlotAtIndex(Legal(ruby, Zigzagoon), 0, 0);
        ruby.SetBoxSlotAtIndex(Legal(ruby, Mudkip, GameVersion.E), 0, 1);
        ruby.SetBoxSlotAtIndex(Legal(ruby, Treecko, GameVersion.E), 0, 2);
        return ruby;
    }

    /// <summary>
    /// Pokémon légal pour PKHeX, rencontré dans <paramref name="version"/> (par défaut : Rubis, ou Rouge Feu pour une
    /// sauvegarde de Rouge Feu / Vert Feuille), dresseur de <paramref name="sav"/>. Ni œuf (la version de groupe « RS » de
    /// <c>rubis.sav</c> fait planter PKHeX), ni cadeau d'événement, ni rencontre de Colosseum / XD (format CK3 / XK3).
    /// </summary>
    private static PK3 Legal(SaveFile sav, ushort species, GameVersion version = GameVersion.Any)
    {
        if (version == GameVersion.Any)
            version = sav is SAV3FRLG ? GameVersion.FR : GameVersion.R;
        var pk = EncounterMovesetGenerator.GenerateEncounters(new PK3 { Species = species }, sav, ReadOnlyMemory<ushort>.Empty, version)
            .Where(e => e.Species == species && !e.IsEgg && e is not MysteryGift)
            .Select(e => e.ConvertToPKM(sav))
            .OfType<PK3>()
            .First();
        pk.RefreshChecksum();
        Assert.True(new LegalityAnalysis(pk).Valid, $"Pokémon de départ illégal : {species}.");
        return pk;
    }

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];

    /// <summary>Pikachu légal de Rouge Feu, avec Éclair, tenant <paramref name="item"/> (numéro de la 3G).</summary>
    private static PK3 Holding(SaveFile sav, int item)
    {
        var pk = Legal(sav, Pikachu);
        pk.SetMoves([ThunderShock]);
        pk.HealPP();
        pk.HeldItem = item;
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Ouvre <paramref name="source"/> (avec <paramref name="pokemon"/> dans ses premières cases) et choisit la cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
        return session;
    }

    // ---------- Paires ----------

    public static TheoryData<SaveFile> Sources() =>
        [SwitchSaves.Old("rubis.sav"), SwitchSaves.Old("rouge-feu.sav"), SwitchSaves.Old("vert-feuille.sav"), new SAV3E()];

    [Theory]
    [MemberData(nameof(Sources), DisableDiscoveryEnumeration = true)] // SaveFile : pas sérialisable
    public void TargetVersions_FromGen3_AreFirstToEighthGenerationGamesAndScarletViolet(SaveFile source)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB, // 3G → 1G (2026-12-18)
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS, // 3G → 2G (2026-12-18)
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG,
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS,
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2,
            GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS,
            GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE,
            GameVersion.SW, GameVersion.SH, GameVersion.BD, GameVersion.SP, GameVersion.PLA,
            GameVersion.SL, GameVersion.VL,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(source).Order());
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Perle")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("HeartGold")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Platine")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Perle"), source)); // le retour existe (4G → 3G, 2026-12-19)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Perle")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Noire")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Noire 2")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Noire"), source)); // 5G → 3G existe (2026-12-19)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Noire")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Y")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Rubis Oméga")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Y"), source)); // 6G → 3G existe (2026-12-20)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Y")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Ultra-Soleil")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Ultra-Soleil"), source)); // 7G → 3G existe (2026-12-20)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Ultra-Soleil")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Let's Go")));
        Assert.True(GenerationTransfer.ArrivesIllegal(source, Game("Let's Go"))); // aucun vrai jeu ne le fait
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Épée")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Diamant Étincelant")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Légendes Arceus")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Épée"), source)); // 8G → 3G existe (2026-12-21)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Épée")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Écarlate")));
        Assert.True(GenerationTransfer.CanTransfer(Game("Écarlate"), source)); // 9G → 3G existe (2026-12-21)
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Écarlate")));
    }

    public static TheoryData<SaveFile> GameCubeSaves() => [new SAV3XD(), new SAV3RSBox()];

    [Theory]
    [MemberData(nameof(GameCubeSaves), DisableDiscoveryEnumeration = true)] // SaveFile : pas sérialisable
    public void XdAndPokemonBox_AreNotSources(SaveFile source)
    {
        // Choix de l'utilisateur : pas pour l'instant (Pokémon Obscurs, aucune sauvegarde pour essayer). PKHeX ne sait pas
        // créer une sauvegarde de Colosseum vide ; ses Pokémon : test suivant.
        Assert.Empty(GenerationTransfer.TargetVersions(source));
        Assert.False(GenerationTransfer.CanTransfer(source, Game("Perle")));
    }

    [Fact]
    public void ColosseumAndXdPokemon_KeepPKHeXConversionAlone()
    {
        Assert.False(GenerationTransfer.IsSupportedTransfer(new CK3 { Species = Pikachu }, Game("Perle")));
        Assert.False(GenerationTransfer.IsSupportedTransfer(new XK3 { Species = Pikachu }, Game("Perle")));
        Assert.True(GenerationTransfer.IsSupportedTransfer(new PK3 { Species = Pikachu }, Game("Perle")));
    }

    // ---------- Tous les vrais Pokémon ----------

    [Theory]
    [InlineData("Rouge Feu", "Perle")]
    [InlineData("Vert Feuille", "Perle")]
    [InlineData("Vert Feuille", "HeartGold")]
    [InlineData("Vert Feuille", "SoulSilver")]
    [InlineData("Vert Feuille", "Platine")]
    [InlineData("Rubis", "Perle")]
    [InlineData("Rubis", "HeartGold")]
    [InlineData("Rouge Feu", "Noire")]
    [InlineData("Vert Feuille", "Noire")]
    [InlineData("Vert Feuille", "Noire 2")]
    [InlineData("Rubis", "Noire 2")]
    [InlineData("Rouge Feu", "Y")]
    [InlineData("Vert Feuille", "Y")]
    [InlineData("Vert Feuille", "Rubis Oméga")]
    [InlineData("Rubis", "Rubis Oméga")]
    [InlineData("Rouge Feu", "Ultra-Soleil")]
    [InlineData("Vert Feuille", "Ultra-Soleil")]
    [InlineData("Rubis", "Ultra-Soleil")]
    public void Transfer_AllPokemon_ArriveLegal_WithItemsAndMoves(string from, string to)
    {
        var session = OpenPair(Game(from), Game(to));
        var save = session.Save!;
        for (int box = 0; box < save.BoxCount; box++)
        for (int slot = 0; slot < save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 })
                continue;
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        var target = session.Target!;
        Assert.NotEmpty(target.Transfers);
        Assert.True(SaveUtil.TryGetSaveFile(target.Write(), out var reread));
        foreach (var transfer in target.Transfers)
        {
            var original = transfer.Original;
            var arrived = reread!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal(target.Save.PKMType, arrived.GetType());
            Assert.Equal((original.Species, original.PID), (arrived.Species, arrived.PID));
            // Parc des Amis en 4G ; en 5G et après, Poké Transfer (le lieu de rencontre de la 4G est remplacé)
            Assert.Equal(target.Save.Generation == 4 ? Locations.Transfer3 : Locations.Transfer4, arrived.MetLocation);
            Assert.Equal(SaveBag.HeldItem(original), arrived.HeldItem); // numéro de la 4G
            Assert.Equal(0, transfer.ReturnedItem);
            Assert.Equal(Moves(original), Moves(arrived)); // CS comprises (choix de l'utilisateur)
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Theory]
    [InlineData("Perle")]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Rubis Oméga")]
    [InlineData("Ultra-Soleil")]
    [InlineData("Épée")] // par HOME, Coupe reste : Épée et Diamant Étincelant la connaissent
    [InlineData("Diamant Étincelant")]
    public void Transfer_RealSandslashKnowingCut_KeepsIt(string to)
    {
        // La conversion de PKHeX retire Coupe ; le vrai Parc des Amis refuserait le Pokémon. L'utilisateur a choisi de le
        // laisser passer avec ses CS (PKHeX le juge légal en 4G).
        // Le Sablaireau de Vert Feuille est dans l'équipe : posé dans la première case de la boîte 1.
        var leafGreen = Game("Vert Feuille");
        var session = OpenPair(leafGreen, Game(to), RealSandslash(leafGreen));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(Moves(transfer.Original), Moves(arrived));
        Assert.Contains((ushort)15, Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    /// <summary>Le vrai Sablaireau de l'équipe de Vert Feuille, qui connaît Coupe.</summary>
    private static PKM RealSandslash(SaveFile leafGreen) =>
        leafGreen.PartyData.First(p => p.Species == Sandslash && p.Moves.Contains((ushort)15));

    [Theory]
    [InlineData("Rouge Feu", Pikachu, ThunderShock, Flash, "Perle")]
    [InlineData("Rubis", Wailmer, WaterGun, Dive, "Perle")]
    [InlineData("Rouge Feu", Pikachu, ThunderShock, Flash, "Noire")]
    [InlineData("Rubis", Wailmer, WaterGun, Dive, "Noire 2")]
    [InlineData("Rouge Feu", Pikachu, ThunderShock, Flash, "Y")]
    [InlineData("Rubis", Wailmer, WaterGun, Dive, "Rubis Oméga")]
    [InlineData("Rouge Feu", Pikachu, ThunderShock, Flash, "Ultra-Soleil")]
    [InlineData("Rubis", Wailmer, WaterGun, Dive, "Ultra-Soleil")]
    public void Transfer_HiddenMoveBecomingTmInGen4_Kept(string from, ushort species, ushort first, ushort move, string to)
    {
        // Flash et Plongée, CS en 3G, deviennent des CT en 4G (Plongée redevient une CS en 5G).
        var source = Game(from);
        var pk = Legal(source, species);
        pk.SetMoves([first, move]);
        pk.HealPP();
        pk.RefreshChecksum();
        Assert.Contains(move, HiddenMoves);
        Assert.Empty(SwitchSaves.Illegalities(pk));
        var session = OpenPair(source, Game(to), pk);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal([first, move], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    // ---------- Objet tenu ----------

    [Theory]
    [InlineData(Leftovers3, Leftovers, "HeartGold")]
    [InlineData(OranBerry3, OranBerry, "HeartGold")]
    [InlineData(Tm01_3, Tm01, "Perle")] // une CT se tient encore en 4G
    [InlineData(Leftovers3, Leftovers, "Noire")]
    [InlineData(OranBerry3, OranBerry, "Noire 2")]
    [InlineData(ExpShare3, ExpShare, "Noire")] // le Multi Exp se tient encore en 5G
    [InlineData(Leftovers3, Leftovers, "Y")]
    [InlineData(OranBerry3, OranBerry, "Rubis Oméga")]
    [InlineData(Leftovers3, Leftovers, "Ultra-Soleil")]
    [InlineData(Leftovers3, Leftovers, "Épée")]
    [InlineData(OranBerry3, OranBerry, "Diamant Étincelant")]
    [InlineData(Leftovers3, Leftovers, "Écarlate")]
    [InlineData(OranBerry3, OranBerry, "Écarlate")]
    public void Transfer_HeldItem_KeptUnderItsGen4Number(int item3, int item, string to)
    {
        var fireRed = Game("Rouge Feu");
        var session = OpenPair(fireRed, Game(to), Holding(fireRed, item3));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(0, transfer.ReturnedItem);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(item, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(item3, session.GetSlot(0, 0)!.HeldItem);
    }

    [Theory]
    [InlineData(Tm01_3, Tm01, "Noire")]
    [InlineData(Tm01_3, Tm01, "Noire 2")]
    [InlineData(Tm01_3, Tm01, "Y")]
    [InlineData(ExpShare3, ExpShare, "Y")]
    [InlineData(ExpShare3, ExpShare, "Rubis Oméga")]
    [InlineData(Tm01_3, Tm01, "Ultra-Soleil")]
    [InlineData(ExpShare3, ExpShare, "Ultra-Soleil")]
    public void Transfer_HeldItemUnknownToTarget_GoesBackToSourceBag(int item3, int item, string to)
    {
        // Une CT se tient en 3G et en 4G, plus en 5G ; le Multi Exp devient un objet rare en 6G : l'objet retourne dans le
        // sac de Rouge Feu (une CT rangée par capacité), le Pokémon passe sans lui ; l'annulation le lui rend.
        var fireRed = Game("Rouge Feu");
        var key = SaveBag.BagKey(fireRed, item);
        if (item == Tm01)
            Assert.NotEqual(Tm01, key);
        var before = SaveBag.ReadItems(fireRed).GetValueOrDefault(key);
        var session = OpenPair(fireRed, Game(to), Holding(fireRed, item3));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(item, transfer.ReturnedItem);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(0, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(item3, session.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(before, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));
    }

    [Theory]
    [InlineData("Perle")]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    public void Withdrawal_FromBank_Gen3_KeepsItemAndHiddenMoves(string to)
    {
        var target = Game(to);
        var sandslash = RealSandslash(Game("Vert Feuille"));

        var converted = SaveSession.PrepareFor(target, Holding(Game("Rouge Feu"), Leftovers3), out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        var withCut = SaveSession.PrepareFor(target, sandslash, out error);
        Assert.True(withCut is not null, error);
        Assert.Equal(Moves(sandslash), Moves(withCut));
    }

    [Theory]
    [InlineData(Tm01_3, "Noire", "CT01")]
    [InlineData(ExpShare3, "Y", "Multi Exp")]
    [InlineData(ExpShare3, "Ultra-Soleil", "Multi Exp")]
    public void Withdrawal_FromBank_HeldItemUnknownToTarget_Refused(int item3, string to, string name)
    {
        // Depuis le stockage interne, pas de sac de départ où rendre l'objet.
        Assert.Null(SaveSession.PrepareFor(Game(to), Holding(Game("Rouge Feu"), item3), out var error));
        Assert.Equal($"Objet tenu absent de ce jeu : {name}.", error);
    }

    [Theory]
    [InlineData("Perle")]
    [InlineData("Noire 2")]
    [InlineData("Rubis Oméga")]
    [InlineData("Ultra-Soleil")]
    public void InternalTrade_FromFireRed_KeepsItem(string to)
    {
        var target = Game(to);
        var converted = TradeService.ConvertFor(Holding(Game("Rouge Feu"), Leftovers3), target);

        Assert.NotNull(converted);
        Assert.Equal(target.PKMType, converted.GetType());
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Refus ----------

    [Theory]
    [InlineData("Perle")]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    [InlineData("Épée")]
    [InlineData("Écarlate")]
    public void Mail_RefusedInFrench_LikePalPark(string to)
    {
        // Les Lettres de la 3G n'existent plus ensuite : le vrai Parc des Amis refuse le Pokémon, son message serait perdu.
        var fireRed = Game("Rouge Feu");
        var withMail = Holding(fireRed, OrangeMail3);
        var session = OpenPair(fireRed, Game(to), withMail);

        Assert.Equal(GenerationTransfer.MailRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);
        Assert.Null(SaveSession.PrepareFor(Game(to), withMail, out error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);
        Assert.Null(TradeService.ConvertFor(withMail, Game(to)));
    }

    // ---------- Vers la 8e génération et Écarlate / Violet (puis par HOME) ----------

    [Theory]
    [InlineData("Rouge Feu", "Épée")]
    [InlineData("Vert Feuille", "Épée")]
    [InlineData("Rubis", "Épée")]
    [InlineData("Rouge Feu", "Diamant Étincelant")]
    [InlineData("Vert Feuille", "Diamant Étincelant")]
    [InlineData("Rubis", "Diamant Étincelant")]
    [InlineData("Vert Feuille", "Légendes Arceus")]
    [InlineData("Rouge Feu", "Écarlate")]
    [InlineData("Vert Feuille", "Écarlate")]
    [InlineData("Rubis", "Écarlate")]
    public void Transfer_EveryPokemon_IntoHomeGame_ArrivesLegal_WithHomeTracker_AbsentSpeciesGreyed(string from, string to)
    {
        // Comme depuis la 4G : traceur HOME, espèces absentes du jeu grisées, attaques interdites retirées ; l'objet suit le
        // Pokémon (sous son numéro de la 4G et après) si le jeu le connaît, sinon il retourne au sac (Légendes Arceus n'en
        // a pas). La Baie Oran tenue par un Pikachu posé en case 1 s'assure qu'un objet voyage.
        var source = Game(from);
        var target = Game(to);
        var session = OpenPair(source, target, Holding(source, OranBerry3));
        int present = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0, IsEgg: false } pk)
                continue;
            if (!target.Personal.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(box, slot));
                continue;
            }
            present++;
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        var transfers = session.Target!.Transfers;
        Assert.NotEqual(0, present);
        Assert.Equal(present, transfers.Count);
        Assert.True(SaveUtil.TryGetSaveFile(session.Target.Write(), out var reread));
        foreach (var transfer in transfers)
        {
            var arrived = reread!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal(transfer.Original.Species, arrived.Species);
            Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
            Assert.Equal(GenerationTransfer.HeldItemIn(transfer.Original, target), arrived.HeldItem + transfer.ReturnedItem);
            Assert.Contains(arrived.Moves.ToArray(), m => m != 0);
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Écarlate")]
    public void Withdrawal_FromBank_Gen3IntoHomeGame_KeepsItem_GetsHomeTracker(string to)
    {
        var target = Game(to);
        var pk = Holding(Game("Rouge Feu"), Leftovers3);

        var converted = SaveSession.PrepareFor(target, pk, out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        var trade = TradeService.ConvertFor(pk, Game(to));
        Assert.NotNull(trade);
        Assert.Equal(Leftovers, trade.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)trade).Tracker);
    }

    [Fact]
    public void Transfer_RealSandslashKnowingCut_IntoScarlet_KeepsCut()
    {
        // Coupe existe encore dans Écarlate, même si Sablaireau ne l'y apprend plus : il la garde (choix de l'utilisateur,
        // 2026-12-20).
        const ushort cut = 15;
        var leafGreen = Game("Vert Feuille");
        var sandslash = RealSandslash(leafGreen);
        var session = OpenPair(leafGreen, Game("Écarlate"), sandslash);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Contains(cut, Moves(arrived));
        Assert.Equal(Moves(sandslash), Moves(arrived));
        Assert.Contains(new LegalityAnalysis(arrived).Info.Moves, m => !m.Valid); // la seule chose que PKHeX lui reproche
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    // ---------- Vers Let's Go (aucun vrai jeu ne le fait) ----------

    [Theory]
    [InlineData("Rouge Feu")]
    [InlineData("Vert Feuille")]
    public void Transfer_IntoLetsGo_OnlyLetsGoSpecies_ItemBackToBag(string from)
    {
        // Comme depuis la 4G : seules les espèces de Let's Go passent, illégales à l'arrivée ; pas d'objet tenu dans ce
        // jeu (rendu au sac de la 3G) ; il garde les attaques qui y existent. La Baie Oran tenue par un
        // Pikachu posé en case 1 s'assure qu'au moins un objet revient.
        var source = Game(from);
        var session = OpenPair(source, Game("Let's Go"), Holding(source, OranBerry3));
        var expected = source.BoxData.Count(p => p.Species != 0 && !p.IsEgg && PersonalTable.GG.IsPresentInGame(p.Species, p.Form));
        int passed = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            if (!PersonalTable.GG.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(box, slot));
                continue;
            }
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
            passed++;
        }

        var target = session.Target!;
        Assert.Equal(expected, passed);
        Assert.Contains(target.Transfers, t => t.ReturnedItem == OranBerry);
        foreach (var transfer in target.Transfers)
        {
            var arrived = target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.IsType<PB7>(arrived);
            Assert.Equal(0, arrived.HeldItem);
            Assert.Equal(GenerationTransfer.HeldItemIn(transfer.Original, target.Save), transfer.ReturnedItem);
            Assert.Contains(arrived.Moves.ToArray(), m => m != 0); // PKHeX n'en laisse aucune
            Assert.True((Ball)arrived.Ball is Ball.Poke or Ball.Great or Ball.Ultra or Ball.Master or Ball.Premier, $"Ball {arrived.Ball}"); // PKHeX n'en met aucune
        }
    }

    [Fact]
    public void Withdrawal_FromBank_Gen3IntoLetsGo_RefusesHeldItem()
    {
        // Let's Go n'a pas d'objet tenu : depuis le stockage interne, pas de sac de départ où le rendre.
        Assert.Null(SaveSession.PrepareFor(Game("Let's Go"), Holding(Game("Rouge Feu"), OranBerry3), out var error));
        Assert.Equal("Objet tenu absent de ce jeu : Baie Oran.", error);
    }

    [Fact]
    public void Egg_GreyedInFrench()
    {
        var fireRed = Game("Rouge Feu");
        var egg = Legal(fireRed, Pikachu);
        egg.IsEgg = true;
        egg.RefreshChecksum();
        var session = OpenPair(fireRed, Game("Perle"), egg);

        Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    [Fact]
    public void BadEgg_GreyedInFrench()
    {
        // Le jeu marque ainsi des données abîmées ; PKHeX efface la marque quand il range un Pokémon : posée dans la case même.
        var fireRed = (SAV3)Game("Rouge Feu");
        fireRed.SetBoxSlotAtIndex(Legal(fireRed, Pikachu), 0, 0);
        fireRed.Storage[fireRed.GetBoxSlotOffset(0, 0) + 0x13] |= 1; // FlagIsBadEgg
        Assert.True(((PK3)fireRed.GetBoxSlotAtIndex(0, 0)).FlagIsBadEgg);
        var session = OpenPair(fireRed, Game("Perle"));

        Assert.Equal(SaveSession.BadEggTransferRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.BadEggTransferRefusal, error);
    }
}

using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 3e génération (Rubis / Saphir, Émeraude, Rouge Feu / Vert Feuille) vers la 4e (Diamant / Perle, Platine,
/// HeartGold / SoulSilver), comme par le Parc des Amis : objet tenu gardé (traduit : les objets n'ont pas les mêmes numéros
/// en 3G et ensuite), lieu de rencontre « Parc des Amis » noté par PKHeX. Choix de l'utilisateur (2026-12-09) : <b>CS
/// gardées</b> (le vrai Parc des Amis refuse un Pokémon qui en connaît ; la conversion de PKHeX les retire, le site les
/// remet) ; ni Pokédex National, ni limite de six par jour, ni mini-jeu de capture ; ni Colosseum, ni XD, ni Pokémon Box
/// comme jeu de départ. Œufs, Œufs ratés et Lettres refusés, comme dans le vrai jeu (une Lettre de la 3G n'existe plus
/// ensuite). Vraies sauvegardes de l'utilisateur : <c>rouge-feu.sav</c>, <c>vert-feuille.sav</c>, <c>rubis.sav</c> (boîtes
/// vides : Pokémon de Rubis et d'Émeraude ajoutés) en départ, <c>perle.sav</c>, <c>heartgold.sav</c>,
/// <c>soulsilver.sav</c> à l'arrivée, Platine fabriquée (<see cref="SaveSessionTests.CreatePlatinumSave"/>).
/// </summary>
public sealed class Gen3TransferTests
{
    private const ushort Pikachu = 25, Sandslash = 28, Zigzagoon = 263, Wailmer = 320, Mudkip = 258, Treecko = 252;
    private const ushort ThunderShock = 84, WaterGun = 55, Flash = 148, Dive = 291;

    /// <summary>Objets tenus, au numéro de la 3G et au numéro de la 4G et suivantes.</summary>
    private const int Leftovers3 = 200, Leftovers = 234, OranBerry3 = 139, OranBerry = 155, OrangeMail3 = 121;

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
    private static PKM Holding(SaveFile sav, int item)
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
    [MemberData(nameof(Sources))]
    public void TargetVersions_FromGen3_AreThirdAndFourthGenerationGames(SaveFile source)
    {
        GameVersion[] expected =
        [
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG,
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(source).Order());
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Perle")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("HeartGold")));
        Assert.True(GenerationTransfer.CanTransfer(source, Game("Platine")));
        Assert.False(GenerationTransfer.CanTransfer(Game("Perle"), source)); // pas encore de retour : « sans retour »
        Assert.False(GenerationTransfer.ArrivesIllegal(source, Game("Perle")));
        Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Black())); // la 5G viendra ensuite
    }

    public static TheoryData<SaveFile> GameCubeSaves() => [new SAV3XD(), new SAV3RSBox()];

    [Theory]
    [MemberData(nameof(GameCubeSaves))]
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
    public void Transfer_AllPokemon_ArriveLegalInPalPark_WithItemsAndMoves(string from, string to)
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
            Assert.IsType<PK4>(arrived);
            Assert.Equal((original.Species, original.PID), (arrived.Species, arrived.PID));
            Assert.Equal(Locations.Transfer3, arrived.MetLocation); // Parc des Amis
            Assert.Equal(SaveBag.HeldItem(original), arrived.HeldItem); // numéro de la 4G
            Assert.Equal(0, transfer.ReturnedItem);
            Assert.Equal(Moves(original), Moves(arrived)); // CS comprises (choix de l'utilisateur)
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Fact]
    public void Transfer_RealSandslashKnowingCut_KeepsIt()
    {
        // La conversion de PKHeX retire Coupe ; le vrai Parc des Amis refuserait le Pokémon. L'utilisateur a choisi de le
        // laisser passer avec ses CS (PKHeX le juge légal en 4G).
        // Le Sablaireau de Vert Feuille est dans l'équipe : posé dans la première case de la boîte 1.
        var leafGreen = Game("Vert Feuille");
        var session = OpenPair(leafGreen, Game("Perle"), RealSandslash(leafGreen));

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
    [InlineData("Rouge Feu", Pikachu, ThunderShock, Flash)]
    [InlineData("Rubis", Wailmer, WaterGun, Dive)]
    public void Transfer_HiddenMoveBecomingTmInGen4_Kept(string from, ushort species, ushort first, ushort move)
    {
        // Flash et Plongée, CS en 3G, deviennent des CT en 4G.
        var source = Game(from);
        var pk = Legal(source, species);
        pk.SetMoves([first, move]);
        pk.HealPP();
        pk.RefreshChecksum();
        Assert.Contains(move, HiddenMoves);
        Assert.Empty(SwitchSaves.Illegalities(pk));
        var session = OpenPair(source, Game("Perle"), pk);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal([first, move], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    // ---------- Objet tenu ----------

    [Theory]
    [InlineData(Leftovers3, Leftovers)]
    [InlineData(OranBerry3, OranBerry)]
    public void Transfer_HeldItem_KeptUnderItsGen4Number(int item3, int item)
    {
        var fireRed = Game("Rouge Feu");
        var session = OpenPair(fireRed, Game("HeartGold"), Holding(fireRed, item3));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(0, transfer.ReturnedItem);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(item, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(item3, session.GetSlot(0, 0)!.HeldItem);
    }

    [Fact]
    public void Withdrawal_FromBank_Gen3_KeepsItemAndHiddenMoves()
    {
        var target = Game("Perle");
        var sandslash = RealSandslash(Game("Vert Feuille"));

        var converted = SaveSession.PrepareFor(target, Holding(Game("Rouge Feu"), Leftovers3), out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK4>(arrived);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        var withCut = SaveSession.PrepareFor(target, sandslash, out error);
        Assert.True(withCut is not null, error);
        Assert.Equal(Moves(sandslash), Moves(withCut));
    }

    [Fact]
    public void InternalTrade_FromFireRed_KeepsItem()
    {
        var converted = TradeService.ConvertFor(Holding(Game("Rouge Feu"), Leftovers3), Game("Perle"));

        Assert.NotNull(converted);
        Assert.IsType<PK4>(converted);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Refus ----------

    [Fact]
    public void Mail_RefusedInFrench_LikePalPark()
    {
        // Les Lettres de la 3G n'existent plus ensuite : le vrai Parc des Amis refuse le Pokémon, son message serait perdu.
        var fireRed = Game("Rouge Feu");
        var withMail = Holding(fireRed, OrangeMail3);
        var session = OpenPair(fireRed, Game("Perle"), withMail);

        Assert.Equal(GenerationTransfer.MailRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);
        Assert.Null(SaveSession.PrepareFor(Game("Perle"), withMail, out error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);
        Assert.Null(TradeService.ConvertFor(withMail, Game("Perle")));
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

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts fait comme Pokémon HOME : de la 8e génération (Épée, Diamant Étincelant, Légendes Arceus) vers Écarlate /
/// Violet, et de la 7e (Ultra-Soleil, Let's Go) vers la 8e et vers Écarlate / Violet. Le Pokémon arrive légal pour PKHeX (traceur HOME, dresseur
/// actuel). Retrait du stockage interne, sauvegarde cible de « Transfert » (objet tenu gardé ou rendu au sac), validation
/// qui réécrit les deux sauvegardes. Sauvegardes fabriquées : <see cref="SwitchSaves"/>.
/// </summary>
public sealed class GenerationTransferTests : IDisposable
{
    private const int SuperRepel = 76, Leftovers = 234, BlackFlute = 68;
    private const ushort Chimchar = 390, Skwovet = 819, Pikachu = 25, Ponyta = 77, Rowlet = 722, Rattata = 19, Wishiwashi = 746;

    private readonly TestDatabase _db = new("sacha", "ondine");

    public void Dispose() => _db.Dispose();

    /// <summary>Une sauvegarde de chaque jeu de 8e génération, et une espèce qu'on y attrape et qui existe dans Écarlate.</summary>
    private static (SaveFile Save, ushort Species) Source(string game) => game switch
    {
        "Épée" => (SwitchSaves.Sword(), Skwovet),
        "Légendes Arceus" => (SwitchSaves.Arceus(), Pikachu),
        _ => (SwitchSaves.BrilliantDiamond(), Chimchar),
    };

    /// <summary>Une sauvegarde de ce jeu : sources de la 7e génération, cibles de la 8e et de la 9e.</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Let's Go" => SwitchSaves.LetsGo(),
        "Épée" => SwitchSaves.Sword(),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => SwitchSaves.Arceus(),
    };

    // ---------- Sauvegardes d'exemple ----------

    /// <summary>
    /// Écrit les sauvegardes Switch d'exemple dans le dossier donné, pour essayer « Transfert » sans vraie partie :
    /// <c>MONSUTA_POTARU_SWITCH_OUT=dossier dotnet test</c>. Épée, Diamant Étincelant et Légendes Arceus ont chacune des
    /// Pokémon légaux (le premier tient une Super Repousse, absente d'Écarlate, le deuxième des Restes) ; ceux d'Écarlate
    /// couvrent les cas de la 9G → 8G (<see cref="Gen9ToGen8TransferTests.ScarletSample"/>).
    /// Pour la 7e génération : Ultra-Soleil (la vraie sauvegarde, des Pokémon légaux en tête de la boîte 1, le premier tient
    /// une Flûte Noire, absente de la 8e génération), Let's Go Pikachu (pas d'objet tenu dans ce jeu) et Soleil (fabriquée,
    /// l'île de Mele-Mele commencée : <see cref="MeleMeleStarted"/>, pour essayer les cartes d'Alola de la complétion).
    /// </summary>
    [Fact]
    public void WriteSwitchSamples_WhenRequested()
    {
        var folder = Environment.GetEnvironmentVariable("MONSUTA_POTARU_SWITCH_OUT");
        if (string.IsNullOrEmpty(folder))
            return;
        Directory.CreateDirectory(folder);
        var samples = new (string File, SaveFile Save, ushort[] Species)[]
        {
            ("exemple-epee.sav", SwitchSaves.Sword(), [819, 831, 821, 843, 133, 25]),
            ("exemple-diamant-etincelant.sav", SwitchSaves.BrilliantDiamond(), [390, 393, 387, 77, 396, 399]),
            ("exemple-legendes-arceus.sav", SwitchSaves.Arceus(), [25, 399, 403, 722, 155, 501]),
            ("exemple-ultra-soleil.sav", SwitchSaves.UltraSun(), [25, 446, 722, 731, 133, 746]),
            ("exemple-lets-go.sav", SwitchSaves.LetsGo(), [25, 133, 1, 4, 7, 19]),
            ("exemple-soleil.sav", MeleMeleStarted(SwitchSaves.Sun()), [722, 725, 728, 731, 734, 25]),
        };
        foreach (var (file, save, species) in samples)
        {
            var slot = 0;
            foreach (var pk in species.Select(s => TryLegal(save, s)).OfType<PKM>())
            {
                if (slot < 2 && save is not SAV7b)
                    Holding(pk, (slot, save) switch { (0, SAV7USUM) => BlackFlute, (0, _) => SuperRepel, _ => Leftovers });
                save.SetBoxSlotAtIndex(pk, 0, slot++);
            }
            File.WriteAllBytes(Path.Combine(folder, file), SwitchSaves.File(save));
        }
        File.WriteAllBytes(Path.Combine(folder, "exemple-ecarlate.sav"), SwitchSaves.File(Gen9ToGen8TransferTests.ScarletSample()));
        Assert.All(samples.Select(s => s.File).Append("exemple-ecarlate.sav"), f => Assert.True(File.Exists(Path.Combine(folder, f))));
    }

    /// <summary>
    /// Une partie de Soleil commencée, pour la complétion et ses cartes : les drapeaux des étapes de Lili'i, de la Route 1 et
    /// des Abords d'Ekaeka (leur première condition « E:n »), les douze premières Cellules Zygarde, le cristal de l'épreuve
    /// d'Althéo (Normazélite) et le tampon de Mele-Mele. Sur la carte de Mele-Mele : Lili'i et la Route 1 en jaune, le reste
    /// en rouge (6,1 % au total ; les Abords d'Ekaeka restent à 0 / 2 : leurs étapes sont des objets, pas des drapeaux).
    /// </summary>
    internal static SaveFile MeleMeleStarted(SaveFile save)
    {
        var sun = (SAV7SM)save;
        var started = Gen7CompletionData.Sun.Where(r => r.Zone is "Lili'i" or "Route 1" or "Abords d'Ekaeka")
            .Select(r => r.Done.Split('|')[0]).Where(d => d.StartsWith("E:", StringComparison.Ordinal));
        foreach (var flag in started)
            sun.EventWork.SetEventFlag(int.Parse(flag[2..], CultureInfo.InvariantCulture), true);
        for (var cell = 0; cell < 12; cell++)
            sun.EventWork.SetZygardeCell(cell, 2);
        SaveSessionTests.GiveItems(sun, (807, 1)); // Normazélite
        sun.Misc.Stamps = 1 << 1; // tampon de Mele-Mele
        return sun;
    }

    /// <summary>Un Pokémon légal de cette espèce attrapé dans ce jeu, ou null si PKHeX n'y trouve aucune rencontre.</summary>
    private static PKM? TryLegal(SaveFile save, ushort species)
    {
        try
        {
            return SwitchSaves.Legal(save, species);
        }
        catch (InvalidOperationException)
        {
            return null; // aucune rencontre de cette espèce dans ce jeu
        }
    }

    // ---------- Conversion (retrait, GTS) ----------

    [Theory]
    [InlineData("Diamant Étincelant")]
    [InlineData("Épée")]
    [InlineData("Légendes Arceus")]
    public void Withdrawal_IntoScarlet_StaysLegal(string game)
    {
        var (source, species) = Source(game);
        var pk = SwitchSaves.Legal(source, species);
        var scarlet = SwitchSaves.Scarlet();

        var converted = SaveSession.PrepareFor(scarlet, pk, out var error);
        Assert.True(converted is not null, error);
        scarlet.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = scarlet.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK9>(arrived);
        Assert.Equal(species, arrived.Species);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Withdrawal_KeepsTrackerOfPokemonAlreadyThroughHome()
    {
        var pk = SwitchSaves.Legal(SwitchSaves.BrilliantDiamond(), Chimchar);
        ((IHomeTrack)pk).Tracker = 0x1234;

        var converted = SaveSession.PrepareFor(SwitchSaves.Scarlet(), pk, out var error);

        Assert.True(converted is not null, error);
        Assert.Equal(0x1234ul, ((IHomeTrack)converted).Tracker);
    }

    [Fact]
    public void Withdrawal_KeepsItemKnownByScarlet_RefusesUnknownOne()
    {
        // La conversion de PKHeX retire toujours l'objet : il est remis s'il existe dans Écarlate, sinon le retrait est
        // refusé (le Pokémon du stockage interne n'a pas de sac où le rendre).
        var bd = SwitchSaves.BrilliantDiamond();

        var kept = SaveSession.PrepareFor(SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(bd, Chimchar), Leftovers), out var error);
        Assert.True(kept is not null, error);
        Assert.Equal(Leftovers, kept.HeldItem);

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(bd, Chimchar), SuperRepel), out error));
        Assert.Equal("Objet tenu absent de ce jeu : Super Repousse.", error);
    }

    /// <summary>Pikachu légal d'Épée, avec ces attaques à la place des siennes.</summary>
    private static PKM SwordPikachu(params ushort[] moves)
    {
        var pk = SwitchSaves.Legal(SwitchSaves.Sword(), Pikachu);
        pk.SetMoves(moves);
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Le Pokémon converti, rangé dans une Écarlate puis relu (dresseur actuel noté, comme au retrait).</summary>
    private static PKM IntoScarlet(PKM pk)
    {
        var scarlet = SwitchSaves.Scarlet();
        var converted = SaveSession.PrepareFor(scarlet, pk, out var error);
        Assert.True(converted is not null, error);
        scarlet.SetBoxSlotAtIndex(converted, 0, 0);
        return scarlet.GetBoxSlotAtIndex(0, 0);
    }

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];

    private const ushort Growl = 45, QuickAttack = 98, ThunderWave = 86, DoubleTeam = 104, VitalThrow = 233, Peck = 64;

    [Fact]
    public void Moves_AllValidInScarlet_AreAllKept()
    {
        // PKHeX seul remplaçait Vive-Attaque, pourtant valide dans Écarlate.
        var arrived = IntoScarlet(SwordPikachu(Growl, QuickAttack, ThunderWave, DoubleTeam));

        Assert.Equal([Growl, QuickAttack, ThunderWave, DoubleTeam], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Moves_OnlyThoseAbsentFromTheGameAreForgotten()
    {
        // Corps Perdu n'existe plus dans Écarlate : elle part. Picpic y existe, même si Pikachu ne l'y apprend pas : elle reste
        // (choix de l'utilisateur, 2026-12-20).
        var arrived = IntoScarlet(SwordPikachu(VitalThrow, Growl, Peck, QuickAttack));

        Assert.Equal([Growl, Peck, QuickAttack], Moves(arrived));
        Assert.Equal(arrived.GetMovePP(Growl, arrived.Move1_PPUps), arrived.Move1_PP);
    }

    [Fact]
    public void Moves_NoneLeft_TakesTheLevelUpMoves()
    {
        var arrived = IntoScarlet(SwordPikachu(VitalThrow));

        Assert.NotEmpty(Moves(arrived));
        Assert.DoesNotContain(VitalThrow, Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Withdrawal_SpeciesAbsentFromScarlet_RefusedInFrench()
    {
        var ponyta = SwitchSaves.Legal(SwitchSaves.BrilliantDiamond(), Ponyta);

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Scarlet(), ponyta, out var error));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, error);
    }

    [Theory]
    [InlineData("Ultra-Soleil", "Épée")]
    [InlineData("Ultra-Soleil", "Diamant Étincelant")]
    [InlineData("Ultra-Soleil", "Légendes Arceus")]
    [InlineData("Let's Go", "Épée")]
    [InlineData("Let's Go", "Diamant Étincelant")]
    [InlineData("Let's Go", "Légendes Arceus")]
    [InlineData("Ultra-Soleil", "Écarlate")]
    [InlineData("Let's Go", "Écarlate")]
    public void Withdrawal_FromGen7IntoNewerGame_StaysLegal(string from, string to)
    {
        var pk = SwitchSaves.Legal(Game(from), Pikachu);
        var target = Game(to);

        var converted = SaveSession.PrepareFor(target, pk, out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Pikachu, arrived.Species);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Withdrawal_FromUltraSun_KeepsItemKnownByGen8Game()
    {
        // Avant le 7G → 8G, la conversion de PKHeX faisait perdre l'objet sans rien dire. Légendes Arceus n'a pas d'objet tenu.
        var kept = SaveSession.PrepareFor(SwitchSaves.Sword(), Holding(SwitchSaves.Legal(SwitchSaves.UltraSun(), Pikachu), Leftovers), out var error);
        Assert.True(kept is not null, error);
        Assert.Equal(Leftovers, kept.HeldItem);

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Arceus(), Holding(SwitchSaves.Legal(SwitchSaves.UltraSun(), Pikachu), Leftovers), out error));
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", error);
    }

    [Fact]
    public void Withdrawal_FromUltraSun_SpeciesOrFormAbsentFromGen8Game_RefusedInFrench()
    {
        // Brindibou (7G) n'est pas dans Diamant Étincelant (numéro au-delà du jeu), ni Rattata d'Alola dans Épée.
        var us = SwitchSaves.UltraSun();

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.BrilliantDiamond(), SwitchSaves.Legal(us, Rowlet), out var error));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, error);
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Sword(), SwitchSaves.Legal(us, Rattata, 1), out error));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, error);
    }

    [Fact]
    public void Withdrawal_FromUltraSunIntoScarlet_ItemAndSpeciesRules()
    {
        var us = SwitchSaves.UltraSun();
        var kept = SaveSession.PrepareFor(SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(us, Pikachu), Leftovers), out var error);
        Assert.True(kept is not null, error);
        Assert.Equal(Leftovers, kept.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)kept).Tracker);

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(us, Pikachu), BlackFlute), out error));
        Assert.Equal("Objet tenu absent de ce jeu : Flûte Noire.", error);
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Scarlet(), SwitchSaves.Legal(us, Wishiwashi), out error));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, error);
    }

    [Fact]
    public void InternalTrade_FromUltraSunIntoSword_GetsTrackerAndItem()
    {
        var converted = TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.UltraSun(), Pikachu), Leftovers), SwitchSaves.Sword());

        Assert.NotNull(converted);
        Assert.NotEqual(0ul, ((IHomeTrack)converted).Tracker);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    [Fact]
    public void InternalTrade_IntoScarlet_GetsTracker()
    {
        var pk = SwitchSaves.Legal(SwitchSaves.Sword(), Skwovet);

        var converted = TradeService.ConvertFor(pk, SwitchSaves.Scarlet());

        Assert.NotNull(converted);
        Assert.NotEqual(0ul, ((IHomeTrack)converted).Tracker);
        Assert.Null(TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.Sword(), Skwovet), SuperRepel), SwitchSaves.Scarlet()));
    }

    // ---------- Sauvegarde cible ----------

    /// <summary>Ouvre <paramref name="source"/> (avec <paramref name="pokemon"/> dans ses premières cases) et choisit la cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
        return session;
    }

    private static PKM Holding(PKM pk, int item)
    {
        pk.HeldItem = item;
        pk.RefreshChecksum();
        return pk;
    }

    [Theory]
    [InlineData("Diamant Étincelant")]
    [InlineData("Épée")]
    [InlineData("Légendes Arceus")]
    public void Transfer_MovesPokemonIntoScarletBox_Legal(string game)
    {
        var (source, species) = Source(game);
        var session = OpenPair(source, SwitchSaves.Scarlet(), SwitchSaves.Legal(source, species));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Null(session.GetSlot(0, 0));
        var target = session.Target!;
        var arrived = target.GetSlot(0, 0)!;
        Assert.Equal(species, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        var pending = Assert.Single(target.Transfers);
        Assert.Equal((0, 0, 0, 0), (pending.FromBox, pending.FromSlot, pending.Box, pending.Slot));
        Assert.True(session.HasChanges);

        // Le fichier écrit garde le Pokémon, toujours légal une fois relu.
        Assert.True(SaveUtil.TryGetSaveFile(target.Write(), out var reread));
        Assert.Empty(SwitchSaves.Illegalities(reread!.GetBoxSlotAtIndex(0, 0)));
    }

    [Theory]
    [InlineData("Ultra-Soleil", "Épée")]
    [InlineData("Ultra-Soleil", "Diamant Étincelant")]
    [InlineData("Ultra-Soleil", "Légendes Arceus")]
    [InlineData("Let's Go", "Épée")]
    [InlineData("Let's Go", "Diamant Étincelant")]
    [InlineData("Let's Go", "Légendes Arceus")]
    [InlineData("Ultra-Soleil", "Écarlate")]
    [InlineData("Let's Go", "Écarlate")]
    public void Transfer_FromGen7IntoNewerGameBox_Legal(string from, string to)
    {
        var source = Game(from);
        var session = OpenPair(source, Game(to), SwitchSaves.Legal(source, Pikachu));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Null(session.GetSlot(0, 0));
        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.Equal(Pikachu, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(session.Target.Write(), out var reread));
        Assert.Empty(SwitchSaves.Illegalities(reread!.GetBoxSlotAtIndex(0, 0)));
    }

    [Fact]
    public void Transfer_FromUltraSun_ItemUnknownToSword_GoesBackToUltraSunBag()
    {
        var us = SwitchSaves.UltraSun();
        var before = SaveBag.ReadItems(us, BagPlace.Bag).GetValueOrDefault(BlackFlute);
        var session = OpenPair(us, SwitchSaves.Sword(),
            Holding(SwitchSaves.Legal(us, Pikachu), BlackFlute), Holding(SwitchSaves.Legal(us, Pikachu), Leftovers));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        Assert.True(session.TryTransfer(0, 1, -1, -1, out error), error);

        var target = session.Target!;
        Assert.Equal([0, Leftovers], [target.GetSlot(0, 0)!.HeldItem, target.GetSlot(0, 1)!.HeldItem]);
        Assert.Equal([BlackFlute, 0], target.Transfers.Select(t => t.ReturnedItem));
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag)[BlackFlute]);
    }

    [Fact]
    public void TransferProblem_FromUltraSun_GreysSpeciesAbsentFromTarget()
    {
        var us = SwitchSaves.UltraSun();
        var session = OpenPair(us, SwitchSaves.BrilliantDiamond(), SwitchSaves.Legal(us, Rowlet), SwitchSaves.Legal(us, Pikachu));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 0));
        Assert.Null(session.TransferProblem(0, 1));
    }

    [Fact]
    public void Transfer_ToChosenSlot_RefusedWhenOccupied()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var scarlet = SwitchSaves.Scarlet();
        scarlet.SetBoxSlotAtIndex(new PK9 { Species = Pikachu, CurrentLevel = 5 }, 1, 3);
        var session = OpenPair(bd, scarlet, SwitchSaves.Legal(bd, Chimchar), SwitchSaves.Legal(bd, Chimchar));

        Assert.False(session.TryTransfer(0, 0, 1, 3, out var error));
        Assert.Equal("Cet emplacement est déjà occupé.", error);
        Assert.NotNull(session.GetSlot(0, 0));

        Assert.True(session.TryTransfer(0, 0, 1, 4, out error), error);
        Assert.Equal(Chimchar, session.Target!.GetSlot(1, 4)!.Species);
    }

    [Fact]
    public void Transfer_KeepsItemKnownByScarlet()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var session = OpenPair(bd, SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(bd, Chimchar), Leftovers));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Equal(Leftovers, session.Target!.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(0, Assert.Single(session.Target.Transfers).ReturnedItem);
        Assert.False(SaveBag.ReadItems(session.Save!, BagPlace.Bag).ContainsKey(Leftovers));
    }

    [Fact]
    public void Transfer_ItemUnknownToScarlet_GoesBackToBag_AndUndoTakesItBack()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var session = OpenPair(bd, SwitchSaves.Scarlet(), Holding(SwitchSaves.Legal(bd, Chimchar), SuperRepel));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Equal(0, session.Target!.GetSlot(0, 0)!.HeldItem);
        var transfer = Assert.Single(session.Target.Transfers);
        Assert.Equal(SuperRepel, transfer.ReturnedItem);
        Assert.Equal(1, SaveBag.ReadItems(session.Save!, BagPlace.Bag)[SuperRepel]);

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(SuperRepel, session.GetSlot(0, 0)!.HeldItem);
        Assert.Null(session.Target.GetSlot(0, 0));
        Assert.Empty(session.Target.Transfers);
        Assert.False(SaveBag.ReadItems(session.Save!, BagPlace.Bag).ContainsKey(SuperRepel));
        Assert.False(session.HasChanges);
    }

    [Fact]
    public void TransferProblem_RefusesEggAndSpeciesAbsentFromScarlet()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var egg = SwitchSaves.Legal(bd, Chimchar);
        egg.IsEgg = true;
        var session = OpenPair(bd, SwitchSaves.Scarlet(), egg, SwitchSaves.Legal(bd, Ponyta), SwitchSaves.Legal(bd, Chimchar));

        Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(0, 0));
        Assert.Equal("Cette espèce n'existe pas dans ce jeu.", session.TransferProblem(0, 1));
        Assert.Null(session.TransferProblem(0, 2));
        Assert.False(session.TryTransfer(0, 1, -1, -1, out var error));
        Assert.Equal("Cette espèce n'existe pas dans ce jeu.", error);
        Assert.NotNull(session.GetSlot(0, 1));
    }

    [Fact]
    public void Reset_PutsBothSavesBack_AndCloseTargetWaitsForPendingTransfers()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var session = OpenPair(bd, SwitchSaves.Scarlet(), SwitchSaves.Legal(bd, Chimchar));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        Assert.False(session.CloseTarget());

        session.Reset();

        Assert.Equal(Chimchar, session.GetSlot(0, 0)!.Species);
        Assert.Null(session.Target!.GetSlot(0, 0));
        Assert.False(session.HasChanges);
        Assert.True(session.CloseTarget());
        Assert.Null(session.Target);
    }

    // ---------- Validation ----------

    /// <summary>Diamant Étincelant (Ouisticram tenant une Super Repousse) et Écarlate stockées par sacha, ouvertes en paire.</summary>
    private async Task<(SaveSession Session, int SourceId, int TargetId)> StoredPair()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        bd.SetBoxSlotAtIndex(Holding(SwitchSaves.Legal(bd, Chimchar), SuperRepel), 0, 0);
        var session = await _db.OpenStoredAsync("sacha", "de.sav", SwitchSaves.File(bd));
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()))).Ok);
        int sourceId = _db.StoredSaveId("sacha", "de.sav"), targetId = _db.StoredSaveId("sacha", "ecarlate.sav");
        Assert.Null(await _db.Bank().OpenTargetAsync("sacha", targetId, session));
        return (session, sourceId, targetId);
    }

    [Fact]
    public async Task Commit_RewritesBothSaves_MarkedModifiedOnServer()
    {
        var (session, sourceId, targetId) = await StoredPair();
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        await _db.Bank().CommitAsync("sacha", session);

        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(sourceId), out var source));
        Assert.Equal(0, source!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(1, SaveBag.ReadItems(source, BagPlace.Bag)[SuperRepel]);
        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(targetId), out var target));
        var arrived = target!.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(Chimchar, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        await using var db = _db.NewContext();
        var saves = await db.StoredSaves.Where(s => s.Id == sourceId || s.Id == targetId).ToListAsync();
        Assert.All(saves, s => Assert.False(s.DownloadedSinceModification));
        Assert.Equal(2, await db.SaveModifications.CountAsync(m => m.PokemonMoved));
        Assert.False(session.HasChanges);
        Assert.Equal(saves.Single(s => s.Id == targetId).Version, session.Target!.StoredVersion);
    }

    [Fact]
    public async Task Commit_FromUltraSunIntoSword_RewritesBothSaves()
    {
        var us = SwitchSaves.UltraSun();
        us.SetBoxSlotAtIndex(Holding(SwitchSaves.Legal(us, Pikachu), BlackFlute), 0, 0);
        var flutes = SaveBag.ReadItems(us, BagPlace.Bag).GetValueOrDefault(BlackFlute);
        var session = await _db.OpenStoredAsync("sacha", "us.sav", us.Write().ToArray());
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        int sourceId = _db.StoredSaveId("sacha", "us.sav"), targetId = _db.StoredSaveId("sacha", "epee.sav");
        Assert.Null(await _db.Bank().OpenTargetAsync("sacha", targetId, session));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        await _db.Bank().CommitAsync("sacha", session);

        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(sourceId), out var source));
        Assert.Equal(0, source!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(flutes + 1, SaveBag.ReadItems(source, BagPlace.Bag)[BlackFlute]);
        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(targetId), out var target));
        var arrived = target!.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK8>(arrived);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    /// <summary>Annuler un transfert déjà validé (clic arrivé trop tard) ne le remet pas : le Pokémon serait dans les deux sauvegardes.</summary>
    [Fact]
    public async Task UndoTransfer_AlreadyCommitted_DoesNothing()
    {
        var (session, _, _) = await StoredPair();
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        await _db.Bank().CommitAsync("sacha", session);

        Assert.False(session.UndoTransfer(transfer));
        Assert.True(session.IsEmpty(0, 0));
        Assert.NotNull(session.Target.GetSlot(transfer.Box, transfer.Slot));
    }

    /// <summary>Pendant la validation, aucune action ne change la session ; ensuite, tout redevient possible.</summary>
    [Fact]
    public async Task WhileCommitting_NothingChanges()
    {
        var (session, _, targetId) = await StoredPair();
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = (transfer.Box, transfer.Slot);
        session.Save!.SetBoxSlotAtIndex(transfer.Original, 0, 1); // de quoi déposer et transférer
        byte[] source = session.WriteStored(), target = session.Target.Write();
        var file = _db.StoredData(targetId);

        using (session.BeginCommit())
        {
            Assert.False(session.TryDeposit(0, 1, out error));
            Assert.Equal(SaveSession.CommittingMessage, error);
            Assert.False(session.TryTransfer(0, 1, -1, -1, out error));
            Assert.Equal(SaveSession.CommittingMessage, error);
            Assert.False(session.TryWithdraw(1, transfer.Original, out error));
            Assert.Equal(SaveSession.CommittingMessage, error);
            Assert.False(session.UndoTransfer(transfer));
            Assert.False(session.TryMove(new BankPokemon { Id = 1 }, 5));
            Assert.False(session.Open(targetId, 1, file, "ecarlate.sav", out error));
            Assert.Equal(SaveSession.CommittingMessage, error);
            Assert.False(session.OpenTarget(targetId, 1, file, "ecarlate.sav", out error));
            Assert.Equal(SaveSession.CommittingMessage, error);
            Assert.False(session.TryLoad(file, "ecarlate.sav", out _));
            Assert.False(session.CloseTarget());
            session.Reset();
            session.Close();
            var second = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));
            Assert.Equal(SaveSession.CommittingMessage, second.Message);
            Assert.True(session.IsCommitting); // le refus de la seconde ne libère pas la première
        }

        Assert.Same(transfer, Assert.Single(session.Target!.Transfers));
        Assert.Equal(source, session.WriteStored());
        Assert.Equal(target, session.Target.Write());
        Assert.NotNull(session.Target.GetSlot(arrived.Box, arrived.Slot));
        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(Chimchar, session.GetSlot(0, 0)!.Species);
    }

    /// <summary>Dépôt, retrait et déplacement en attente : pas d'annulation pendant la validation.</summary>
    [Fact]
    public void WhileCommitting_NothingIsUndone()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SaveSessionTests.CreateBw2Save(), "noir2.sav", out _));
        Assert.True(session.TryDeposit(0, 0, out _));
        Assert.True(session.TryWithdraw(1, SaveSessionTests.CreatePk5(147, 20), 0, 5, out _));
        Assert.True(session.TryMove(new BankPokemon { Id = 2 }, 5));

        using (session.BeginCommit())
        {
            Assert.False(session.UndoDeposit(session.Deposits[0]));
            session.UndoWithdrawal(session.Withdrawals[0]);
            session.UndoMove(session.Moves[0]);
        }

        Assert.Equal((1, 1, 1), (session.Deposits.Count, session.Withdrawals.Count, session.Moves.Count));
        Assert.True(session.IsEmpty(0, 0));
        Assert.Equal(147, session.GetSlot(0, 5)!.Species);
        session.UndoMove(session.Moves[0]);
        Assert.Empty(session.Moves);
    }

    [Fact]
    public async Task Commit_RefusedWhenTargetChangedMeanwhile()
    {
        var (session, sourceId, targetId) = await StoredPair();
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        await using (var db = _db.NewContext())
        {
            await db.StoredSaves.Where(s => s.Id == targetId).ExecuteUpdateAsync(u => u.SetProperty(s => s.Version, s => s.Version + 1));
        }
        var before = _db.StoredData(sourceId);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));

        Assert.Equal(BankService.ChangedSaveMessage, refused.Message);
        Assert.Equal(before, _db.StoredData(sourceId));
        Assert.True(session.HasChanges);
        Assert.False(session.IsCommitting); // refusée, elle ne fige pas la session
    }

    [Fact]
    public async Task OpenTarget_RefusesSaveOfAnotherAccount()
    {
        var session = await _db.OpenStoredAsync("sacha", "de.sav", SwitchSaves.File(SwitchSaves.BrilliantDiamond()));
        Assert.True((await _db.StoredSaves().AddAsync("ondine", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet("Ondine", 4242)))).Ok);

        var refused = await _db.Bank().OpenTargetAsync("sacha", _db.StoredSaveId("ondine", "ecarlate.sav"), session);

        Assert.Equal(BankService.MissingSaveMessage, refused);
        Assert.Null(session.Target);
    }
}

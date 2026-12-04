using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Cris des Pokémon (<see cref="PokemonCries"/>) : celui de la forme montrée, sinon de l'espèce, rien pour un œuf ou sans
/// fichier ; lecture du dossier ; cri de chaque étape d'un combat (<see cref="Battles.CryOf"/>). Liste fixe de
/// <see cref="TestDatabase.Cries"/> (Pikachu muet, Méga-Dracaufeu X et Raichu d'Alola ont leur cri).
/// </summary>
public sealed class PokemonCriesTests
{
    private static readonly PokemonCries Cries = TestDatabase.Cries;

    [Fact]
    public void Species_HasItsCry_UnlessThereIsNoFile()
    {
        Assert.Equal("images/cris/1.ogg", Cries.Url(1, 0, EntityContext.Gen9, 0));
        Assert.Null(Cries.Url((ushort)Species.Pikachu, 0, EntityContext.Gen9, 0));
    }

    [Fact]
    public void Egg_DoesNotCry()
    {
        Assert.Null(Cries.Url((ushort)Species.Raichu, 0, EntityContext.Gen9, 0, egg: true));
    }

    [Fact]
    public void Form_HasItsOwnCry_OrTheSpeciesOne()
    {
        Assert.Equal("images/cris/26-alola.ogg", Cries.Url((ushort)Species.Raichu, 1, EntityContext.Gen7, 0));
        Assert.Equal("images/cris/479.ogg", Cries.Url((ushort)Species.Rotom, 1, EntityContext.Gen4, 0)); // Motisma Chaleur
    }

    [Fact]
    public void MegaStone_GivesTheMegaCry_LikeTheImage()
    {
        Assert.Equal("images/cris/6-mega-x.ogg", Cries.Url((ushort)Species.Charizard, 0, EntityContext.Gen6, 660)); // Dracaufite X
        Assert.Equal("images/cris/6.ogg", Cries.Url((ushort)Species.Charizard, 0, EntityContext.Gen6, 1)); // Master Ball
    }

    [Fact]
    public void FromWebRoot_ReadsTheCryFolder()
    {
        var root = Directory.CreateTempSubdirectory("cris-").FullName;
        try
        {
            Assert.Null(PokemonCries.FromWebRoot(root).Url(1, 0, EntityContext.Gen9, 0)); // pas de dossier : muets
            var folder = Path.Combine(root, "images", "cris");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "25.ogg"), [0]);
            File.WriteAllBytes(Path.Combine(folder, "1.txt"), [0]);
            var cries = PokemonCries.FromWebRoot(root);
            Assert.Equal("images/cris/25.ogg", cries.Url((ushort)Species.Pikachu, 0, EntityContext.Gen9, 0));
            Assert.Null(cries.Url(1, 0, EntityContext.Gen9, 0));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static BattleFighter Fighter(ushort species) => new("Nom", species, "", "Nom", 50, "", false, 10, 100, null);

    private static BattleStep Step(BattleCue cue, bool mine, ushort me = 10, ushort foe = 56) =>
        new("…", cue, mine, new BattleScene(Fighter(me), Fighter(foe), 1, 1, 1, 1, null));

    [Fact]
    public void Battle_SwitchIn_AndFaint_CryOnTheirSide()
    {
        Assert.Equal("images/cris/10.ogg", Battles.CryOf(Step(BattleCue.SwitchIn, mine: true), Cries));
        Assert.Equal("images/cris/56.ogg", Battles.CryOf(Step(BattleCue.SwitchIn, mine: false), Cries));
        Assert.Equal("images/cris/56.ogg", Battles.CryOf(Step(BattleCue.Faint, mine: false), Cries)); // le même cri, même vitesse
        Assert.Equal("images/cris/10.ogg", Battles.CryOf(Step(BattleCue.Faint, mine: true), Cries));
    }

    [Fact]
    public void Battle_OtherSteps_OrNoCry_StaySilent()
    {
        Assert.Null(Battles.CryOf(Step(BattleCue.Attack, mine: true), Cries));
        Assert.Null(Battles.CryOf(Step(BattleCue.Damage, mine: false), Cries));
        Assert.Null(Battles.CryOf(Step(BattleCue.SwitchIn, mine: true, me: (ushort)Species.Pikachu), Cries));
        Assert.Null(Battles.CryOf(new BattleStep("…", BattleCue.SwitchIn, false, new BattleScene(Fighter(10), null, 1, 1, 0, 1, null)), Cries));
    }
}

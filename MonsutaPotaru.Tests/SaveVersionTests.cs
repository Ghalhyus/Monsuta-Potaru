using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Jeu exact d'une sauvegarde quand PKHeX ne le connaît pas (<see cref="SaveVersion"/>) : Rouge Feu / Vert Feuille (PKHeX
/// répond toujours « Rouge Feu »), Rubis / Saphir et Diamant / Perle (PKHeX répond par le groupe) d'après le jeu
/// d'origine des Pokémon du dresseur, puis le nom du fichier ; Rouge / Bleu et Or / Argent d'après le nom du fichier,
/// puis les exclusivités (<see cref="SaveVersion.GameBoyGame"/>, détaillé dans <see cref="PokemonOriginTests"/>). Vraies
/// sauvegardes de <c>Sauvegardes/</c> et sauvegardes fabriquées.
/// </summary>
public sealed class SaveVersionTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha");
    private readonly PokemonInfo _info = new();

    private static byte[] RealSave(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    private static SaveFile Read(string file)
    {
        Assert.True(SaveUtil.TryGetSaveFile(RealSave(file), out var sav, file));
        SaveVersion.Refine(sav!);
        return sav!;
    }

    [Fact]
    public void LeafGreen_IsRecognised_FromTrainersPokemon()
    {
        Assert.True(SaveUtil.TryGetSaveFile(RealSave("vert-feuille.sav"), out var raw));
        Assert.Equal(GameVersion.FR, raw!.Version); // ce que dit PKHeX

        var sav = Read("vert-feuille.sav");
        Assert.Equal(GameVersion.LG, sav.Version);
        Assert.Equal("Vert Feuille", _info.GameName(sav, ""));
        Assert.Equal("Defense", BattleTeam.DeoxysForme(sav.Version));
        Assert.Equal("-defense", BattleSprites.For(sav).DeoxysSuffix);
        Assert.Equal([LivingDexGame.FireRed, LivingDexGame.LeafGreen], LivingDexGames.For(sav)); // toujours les deux

        // Clé d'identité inchangée : celle des sauvegardes stockées avant, et stable au fil de la partie.
        Assert.Equal(SaveIdentity.Of(raw).Key, SaveIdentity.Of(sav).Key);
        // Rien n'est écrit dans le fichier.
        Assert.Equal(raw.Write().ToArray(), sav.Write().ToArray());
    }

    [Fact]
    public void FireRed_StaysFireRed()
    {
        var sav = Read("rouge-feu.sav");
        Assert.Equal(GameVersion.FR, sav.Version);
        Assert.Equal("Rouge Feu", _info.GameName(sav, ""));
    }

    [Fact]
    public void WithoutTrainersPokemon_KeepsPkhexAnswer()
    {
        var sav = new SAV3FRLG { OT = "Sacha", TID16 = 1, SID16 = 2 };
        var traded = new PK3 { Species = 25, TID16 = 9, SID16 = 9, OriginalTrainerName = "Autre", Version = GameVersion.LG };
        sav.SetBoxSlotAtIndex(traded, 0, 0); // reçu par échange : ne compte pas
        SaveVersion.Refine(sav);
        Assert.Equal(GameVersion.FR, sav.Version);
    }

    [Theory]
    [InlineData("Pokemon - Version Vert Feuille (France).sav", GameVersion.LG)]
    [InlineData("Pokemon - LeafGreen Version (USA).sav", GameVersion.LG)]
    [InlineData("Pokemon - Edicion Verde Hoja (Spain).sav", GameVersion.LG)]
    [InlineData("vert.sav", GameVersion.FR)] // « Vert » seul n'est pas Vert Feuille
    [InlineData("rouge-feu-ou-vert-feuille.sav", GameVersion.FR)] // les deux : aucun indice
    public void LeafGreen_FromTheFileName_WithoutTrainersPokemon(string fileName, GameVersion expected)
    {
        var sav = new SAV3FRLG { OT = "Sacha", TID16 = 1, SID16 = 2 };
        SaveVersion.Refine(sav, fileName);
        Assert.Equal(expected, sav.Version);
    }

    [Fact]
    public void LeafGreen_TrainersPokemonBeatTheFileName()
    {
        var sav = Own(new SAV3FRLG(), GameVersion.FR);
        SaveVersion.Refine(sav, "vert-feuille.sav");
        Assert.Equal(GameVersion.FR, sav.Version);
    }

    [Theory]
    [InlineData(new[] { GameVersion.S, GameVersion.S, GameVersion.R }, "", GameVersion.S, "Saphir")]
    [InlineData(new[] { GameVersion.R }, "saphir.sav", GameVersion.R, "Rubis")] // ses Pokémon d'abord
    [InlineData(new GameVersion[0], "Pokemon - Version Saphir (France).sav", GameVersion.S, "Saphir")]
    [InlineData(new GameVersion[0], "Pokemon - Rubin-Edition (Germany).sav", GameVersion.R, "Rubis")]
    [InlineData(new[] { GameVersion.R, GameVersion.S }, "rubis.sav", GameVersion.R, "Rubis")] // égalité : le nom
    [InlineData(new GameVersion[0], "partie.sav", GameVersion.RS, "Rubis / Saphir")] // aucun indice : le groupe
    [InlineData(new[] { GameVersion.E }, "", GameVersion.RS, "Rubis / Saphir")] // venu d'Émeraude : pas un indice
    public void RubyOrSapphire_FromTrainersPokemonThenFileName(GameVersion[] origins, string fileName, GameVersion expected, string name)
    {
        var sav = Own(new SAV3RS(), origins);
        Assert.Equal(expected, SaveVersion.Exact(sav, fileName));
        Assert.Equal(name, _info.GameName(sav, fileName));
        Assert.Equal(GameVersion.RS, sav.Version); // la version de PKHeX ne change pas
    }

    [Theory]
    [InlineData(new[] { GameVersion.P, GameVersion.P }, "diamant.sav", GameVersion.P, "Perle")]
    [InlineData(new GameVersion[0], "Pokemon - Version Diamant (France).nds.sav", GameVersion.D, "Diamant")]
    [InlineData(new GameVersion[0], "ポケットモンスター パール.sav", GameVersion.P, "Perle")]
    [InlineData(new GameVersion[0], "diamant-perle.sav", GameVersion.DP, "Diamant / Perle")]
    public void DiamondOrPearl_FromTrainersPokemonThenFileName(GameVersion[] origins, string fileName, GameVersion expected, string name)
    {
        var sav = Own(new SAV4DP(), origins);
        Assert.Equal(expected, SaveVersion.Exact(sav, fileName));
        Assert.Equal(name, _info.GameName(sav, fileName));
    }

    [Fact]
    public void ReceivedPokemonAndEggs_AreNotClues()
    {
        var sav = new SAV3RS { OT = "Sacha", TID16 = 1, SID16 = 2 };
        sav.SetBoxSlotAtIndex(new PK3 { Species = 25, TID16 = 9, SID16 = 9, OriginalTrainerName = "Autre", Version = GameVersion.S }, 0, 0);
        sav.SetBoxSlotAtIndex(new PK3 { Species = 25, TID16 = 1, SID16 = 2, OriginalTrainerName = "Sacha", Version = GameVersion.S, IsEgg = true }, 0, 1);
        Assert.Equal(GameVersion.RS, SaveVersion.Exact(sav, ""));
    }

    [Fact]
    public void RealSaves_ExactGame_PkhexVersionAndIdentityUnchanged()
    {
        // PKHeX ne lit que le groupe ; le site devine le jeu sans rien changer à la sauvegarde ni à son empreinte
        foreach (var (file, group, exact, name) in new[]
        {
            ("rubis.sav", GameVersion.RS, GameVersion.R, "Rubis"),
            ("perle.sav", GameVersion.DP, GameVersion.P, "Perle"),
            ("argent.sav", GameVersion.GS, GameVersion.SI, "Argent"),
            ("rouge.sav", GameVersion.RB, GameVersion.RD, "Rouge"),
            ("bleu.sav", GameVersion.RB, GameVersion.GN, "Bleu"),
        })
        {
            var sav = Read(file);
            var key = SaveIdentity.Of(sav).Key;
            Assert.Equal(group, sav.Version);
            Assert.Equal(exact, SaveVersion.Exact(sav, file));
            Assert.Equal(name, _info.GameName(sav, file));
            Assert.Equal(group, sav.Version);
            Assert.Equal(key, SaveIdentity.Of(sav).Key);
        }
        // Sans le nom du fichier, ses Pokémon : Perle (jeu d'origine), Rubis (son Pokémon de départ)
        Assert.Equal(GameVersion.P, SaveVersion.Exact(Read("perle.sav"), ""));
        Assert.Equal(GameVersion.R, SaveVersion.Exact(Read("rubis.sav"), ""));
    }

    [Fact]
    public void SaveSession_NamesTheExactGame()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(RealSave("perle.sav"), "perle.sav", out var error), error);
        Assert.Equal("Perle", session.GameName);
        Assert.Equal(GameVersion.DP, session.Save!.Version);
    }

    /// <summary>Une sauvegarde à Sacha (1 / 2) avec un Pokémon à lui venu de chacun de ces jeux.</summary>
    private static T Own<T>(T sav, params GameVersion[] origins) where T : SaveFile
    {
        sav.OT = "Sacha";
        sav.TID16 = 1;
        sav.SID16 = 2;
        for (int i = 0; i < origins.Length; i++)
        {
            var pk = sav.BlankPKM;
            pk.Species = 25;
            pk.TID16 = 1;
            pk.SID16 = 2;
            pk.OriginalTrainerName = "Sacha";
            pk.Version = origins[i];
            sav.SetBoxSlotAtIndex(pk, 0, i);
        }
        return sav;
    }

    [Fact]
    public void SaveSession_RecognisesLeafGreen()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(RealSave("vert-feuille.sav"), "vert-feuille.sav", out var error), error);
        Assert.Equal(GameVersion.LG, session.Save!.Version);
    }

    [Fact]
    public async Task StoredSaves_AreNamedLeafGreen_AndOldOnesRenamedAtStartup()
    {
        var saves = _db.StoredSaves();
        var result = await saves.AddAsync("sacha", "vert-feuille.sav", RealSave("vert-feuille.sav"));
        Assert.True(result.Ok, result.Message);
        Assert.Equal("Vert Feuille", Assert.Single(await saves.ListAsync("sacha")).GameName);

        // Sauvegarde enregistrée avant la correction : notée « Rouge Feu », renommée au démarrage.
        await using (var db = _db.NewContext())
            await db.StoredSaves.ExecuteUpdateAsync(s => s.SetProperty(x => x.GameName, "Rouge Feu"));
        await using (var db = _db.NewContext())
            await StoredSaveService.FillGameNamesAsync(db, _info);
        Assert.Equal("Vert Feuille", Assert.Single(await saves.ListAsync("sacha")).GameName);

        // La mise à jour du même fichier est acceptée (même clé d'identité).
        var id = Assert.Single(await saves.ListAsync("sacha")).Id;
        Assert.NotEqual(StoreStatus.WrongTrainer, (await saves.UpdateAsync("sacha", id, "vert-feuille.sav", RealSave("vert-feuille.sav"))).Status);
    }

    [Fact]
    public async Task StoredSaves_GroupNames_BecomeExact_AndOldOnesRenamedAtStartup()
    {
        var saves = _db.StoredSaves();
        foreach (var file in new[] { "rubis.sav", "perle.sav", "argent.sav" })
            Assert.True((await saves.AddAsync("sacha", file, RealSave(file))).Ok);
        Assert.Equal(["Argent", "Perle", "Rubis"], (await saves.ListAsync("sacha")).Select(s => s.GameName).Order());

        // Enregistrées avant : notées sous le nom du groupe, renommées au démarrage ; la mise à jour reste acceptée
        await using (var db = _db.NewContext())
        {
            await db.StoredSaves.Where(s => s.FileName == "rubis.sav").ExecuteUpdateAsync(s => s.SetProperty(x => x.GameName, "Rubis / Saphir"));
            await db.StoredSaves.Where(s => s.FileName == "perle.sav").ExecuteUpdateAsync(s => s.SetProperty(x => x.GameName, "Diamant / Perle"));
            await db.StoredSaves.Where(s => s.FileName == "argent.sav").ExecuteUpdateAsync(s => s.SetProperty(x => x.GameName, "Or / Argent"));
        }
        await using (var db = _db.NewContext())
            await StoredSaveService.FillGameNamesAsync(db, _info);
        var list = await saves.ListAsync("sacha");
        Assert.Equal(["Argent", "Perle", "Rubis"], list.Select(s => s.GameName).Order());
        var pearl = list.Single(s => s.GameName == "Perle").Id;
        Assert.NotEqual(StoreStatus.WrongTrainer, (await saves.UpdateAsync("sacha", pearl, "perle.sav", RealSave("perle.sav"))).Status);
    }

    public void Dispose() => _db.Dispose();
}

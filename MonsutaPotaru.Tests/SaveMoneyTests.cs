using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Argent et Points Combat (PCo) d'une sauvegarde (<see cref="SaveMoney"/>) : PCo lus dans le bloc de chaque jeu qui en a,
/// colonnes recopiées à l'envoi et remplies au démarrage pour les sauvegardes stockées avant leur arrivée.
/// </summary>
public sealed class SaveMoneyTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha");

    public void Dispose() => _db.Dispose();

    [Fact]
    public void BattlePoints_AreReadInTheBlockOfEachGame()
    {
        // Une valeur différente par jeu : un bloc mal choisi (celui d'un autre jeu, ou rien) se voit.
        var emerald = new SAV3E();
        emerald.SmallBlock.BP = 31;
        var platinum = new SAV4Pt { BP = 42 };
        var heartGold = new SAV4HGSS { BP = 43 };
        var black2 = new SAV5B2W2();
        black2.BattleSubway.BP = 53;
        var y = new SAV6XY { BP = 61 };
        var omegaRuby = new SAV6AO { BP = 62 };
        var ultraSun = new SAV7USUM();
        ultraSun.Misc.BP = 71;
        var sword = new SAV8SWSH();
        sword.Misc.BP = 81;
        var diamond = new SAV8BS();
        diamond.BattleTower.BP = 82;

        Assert.Equal([31, 42, 43, 53, 61, 62, 71, 81, 82],
            new SaveFile[] { emerald, platinum, heartGold, black2, y, omegaRuby, ultraSun, sword, diamond }.Select(SaveMoney.BattlePoints));
    }

    [Fact]
    public void BattlePoints_AreNull_InTheGamesWithout()
    {
        // Rouge, Or, Rubis, Rouge Feu (sans tour de combat), Let's Go, Écarlate
        foreach (var sav in new SaveFile[] { new SAV1(), new SAV2(), new SAV3RS(), new SAV3FRLG(), new SAV7b(), new SAV9SV() })
            Assert.Null(SaveMoney.BattlePoints(sav));
    }

    [Fact]
    public void Fill_CopiesTheMoneyAndBattlePoints_NullWithoutAFile()
    {
        var sav = new SAV5B2W2 { Money = 12_345 };
        sav.BattleSubway.BP = 9;
        var save = new Data.StoredSave();
        SaveMoney.Fill(save, sav);
        Assert.Equal((12_345L, 9), (save.Money, save.BattlePoints));

        SaveMoney.Fill(save, null); // monde Minecraft, fichier illisible
        Assert.Equal((null, null), (save.Money, save.BattlePoints));

        SaveMoney.Fill(save, new SAV1 { Money = 500 }); // un jeu sans PCo
        Assert.Equal((500L, null), (save.Money, save.BattlePoints));
    }

    [Fact]
    public async Task FillMoneyAsync_FillsTheSavesStoredBeforeTheColumns_ButNotTheWorlds()
    {
        _db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var b2 = new SAV5B2W2 { OT = "Ludo", TID16 = 1, SID16 = 2, PlayedHours = 3, Money = 4_200 };
        b2.BattleSubway.BP = 17;
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "b2.sav", b2.Write().ToArray())).Ok);
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "Kantalia.zip", CobblemonTests.World())).Ok);
        await using (var db = _db.NewContext())
        {
            // Envoyée : colonnes déjà remplies ; le monde n'en a pas
            Assert.Equal([(4_200L, (int?)17), (null, null)],
                await db.StoredSaves.OrderBy(s => s.Id).Select(s => new ValueTuple<long?, int?>(s.Money, s.BattlePoints)).ToListAsync());
            // Comme avant la migration : rien dans les colonnes
            await db.StoredSaves.ExecuteUpdateAsync(s => s.SetProperty(x => x.Money, (long?)null).SetProperty(x => x.BattlePoints, (int?)null));
        }

        await using (var db = _db.NewContext())
            await StoredSaveService.FillMoneyAsync(db);

        await using (var db = _db.NewContext())
            Assert.Equal([(4_200L, (int?)17), (null, null)],
                await db.StoredSaves.OrderBy(s => s.Id).Select(s => new ValueTuple<long?, int?>(s.Money, s.BattlePoints)).ToListAsync());
        Assert.Equal(4_200, await _db.Inventory().TotalMoneyAsync("sacha"));
    }
}

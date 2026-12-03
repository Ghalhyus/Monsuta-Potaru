using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Argent et Points Combat (PCo) d'une sauvegarde, lus et écrits avec PKHeX. Les PCo n'existent que dans Émeraude, la 4e à
/// la 7e génération, Épée / Bouclier et Diamant Étincelant / Perle Scintillante (la tour de combat ou ses équivalents) ;
/// ailleurs, <see cref="BattlePoints"/> est null.
/// </summary>
public static class SaveMoney
{
    /// <summary>PCo de la sauvegarde ; null si son jeu n'en a pas.</summary>
    public static int? BattlePoints(SaveFile sav) => sav switch
    {
        SAV3E e => e.SmallBlock.BP,
        SAV4 s => s.BP,
        SAV5 s => s.BattleSubway.BP,
        SAV6 s => s.BP,
        SAV7 s => (int)s.Misc.BP,
        SAV8SWSH s => s.Misc.BP,
        SAV8BS s => (int)s.BattleTower.BP,
        _ => null,
    };

    /// <summary>
    /// Recopie l'argent et les PCo de <paramref name="sav"/> dans les colonnes de la sauvegarde stockée (totaux de
    /// l'inventaire, choix de la sauvegarde qui paie) ; null pour un monde Minecraft ou un fichier illisible.
    /// </summary>
    public static void Fill(Data.StoredSave save, SaveFile? sav)
    {
        save.Money = sav?.Money;
        save.BattlePoints = sav is null ? null : BattlePoints(sav);
    }
}

using System.Security.Cryptography;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Transfert d'un Pokémon vers une génération plus récente, fait comme Pokémon HOME (fiche <c>docs/claude/collection.md</c>,
/// « Transfert entre générations ») : conversion de PKHeX, puis <b>traceur HOME</b>, sans lequel PKHeX juge illégal un
/// Pokémon venu d'un autre jeu. Le dresseur actuel (celui de la sauvegarde d'arrivée) est noté par PKHeX quand le Pokémon
/// est rangé dans la sauvegarde (<c>SetBoxSlotAtIndex</c>, réglages par défaut).
/// <para>
/// Pris en charge pour l'instant : la 8e génération (Épée, Bouclier, Diamant Étincelant, Perle Scintillante, Légendes
/// Arceus) vers Écarlate / Violet. Les autres conversions restent celles de PKHeX seul, jusqu'à leur tour.
/// </para>
/// </summary>
public static class GenerationTransfer
{
    /// <summary>Jeux d'origine pris en charge : Épée / Bouclier, Légendes Arceus, Diamant Étincelant / Perle Scintillante.</summary>
    private static readonly IReadOnlySet<EntityContext> Sources = new HashSet<EntityContext>
        { EntityContext.Gen8, EntityContext.Gen8a, EntityContext.Gen8b };

    /// <summary>Génération affichée pour un jeu d'origine (« 8G »), le nombre de PKHeX sinon.</summary>
    public static string GenerationLabel(SaveFile sav) => $"{sav.Generation}G";

    /// <summary>Ce Pokémon, au format de son jeu, part vers ce jeu par un transfert HOME pris en charge.</summary>
    public static bool IsHomeTransfer(PKM pk, SaveFile to) => Sources.Contains(pk.Context) && IsTarget(to);

    /// <summary>Les Pokémon de <paramref name="from"/> peuvent être transférés directement vers <paramref name="to"/>.</summary>
    public static bool CanTransfer(SaveFile from, SaveFile to) => Sources.Contains(from.Context) && IsTarget(to);

    /// <summary>Une sauvegarde de ce contexte peut être la source d'un transfert (« Transfert », choix de la cible).</summary>
    public static bool IsSource(SaveFile sav) => Sources.Contains(sav.Context);

    /// <summary>Jeu d'arrivée pris en charge : Écarlate / Violet (pas Légendes Z-A, qui viendra à part).</summary>
    public static bool IsTarget(SaveFile sav) => sav is SAV9SV;

    /// <summary>
    /// Note un traceur HOME sur le Pokémon converti, s'il n'en a pas déjà un (passé par HOME dans la vraie vie) : un nombre
    /// au hasard, jamais 0 (0 veut dire « jamais passé par HOME »).
    /// </summary>
    public static void Track(PKM converted)
    {
        if (converted is not IHomeTrack { Tracker: 0 } home)
            return;
        ulong tracker;
        do tracker = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong)));
        while (tracker == 0);
        home.Tracker = tracker;
    }

    /// <summary>
    /// Termine un transfert HOME après la conversion de PKHeX (<paramref name="converted"/>, venu de
    /// <paramref name="original"/>) : traceur, et l'objet tenu remis, la conversion le retirant toujours. False si cet objet
    /// n'existe pas dans le jeu : le Pokémon ne peut pas y aller avec lui (« Transfert » le rend d'abord au sac).
    /// </summary>
    public static bool Complete(PKM original, PKM converted, SaveFile to)
    {
        if (!KeepsHeldItem(to, original.HeldItem))
            return false;
        Track(converted);
        converted.HeldItem = original.HeldItem;
        KeepValidMoves(original, converted);
        return true;
    }

    /// <summary>
    /// Attaques à l'arrivée (choix de l'utilisateur) : celles d'origine, moins celles que le Pokémon ne peut pas avoir dans le
    /// jeu (absentes du jeu, ou que l'espèce n'y apprend pas), dans leur ordre, avec leurs PP Plus et leurs PP au maximum.
    /// PKHeX seul remplace parfois tout le jeu d'attaques, même valides : il n'est gardé que s'il ne reste aucune attaque.
    /// La validité de chaque attaque est celle de l'analyse de légalité de PKHeX, sur le Pokémon converti.
    /// </summary>
    private static void KeepValidMoves(PKM original, PKM converted)
    {
        ushort[] moves = [original.Move1, original.Move2, original.Move3, original.Move4];
        int[] ppUps = [original.Move1_PPUps, original.Move2_PPUps, original.Move3_PPUps, original.Move4_PPUps];
        var trial = converted.Clone();
        trial.SetMoves(moves);
        var results = new LegalityAnalysis(trial).Info.Moves;
        var kept = Enumerable.Range(0, moves.Length).Where(i => moves[i] != 0 && results[i].Valid).ToList();
        if (kept.Count == 0)
            return;

        converted.SetMoves([.. kept.Select(i => moves[i])]);
        converted.Move1_PPUps = ppUps[kept[0]];
        converted.Move2_PPUps = kept.Count > 1 ? ppUps[kept[1]] : 0;
        converted.Move3_PPUps = kept.Count > 2 ? ppUps[kept[2]] : 0;
        converted.Move4_PPUps = kept.Count > 3 ? ppUps[kept[3]] : 0;
        converted.HealPP();
    }

    /// <summary>L'objet tenu peut rester sur le Pokémon dans ce jeu (le jeu le connaît et le laisse tenir).</summary>
    public static bool KeepsHeldItem(SaveFile to, int item) =>
        item == 0 || (item <= to.MaxItemID && to.HeldItems.Contains((ushort)item));
}

using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon d'Écarlate / Violet vers un jeu de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle
/// Scintillante, Légendes Arceus), que Pokémon HOME fait en vrai : celle de PKHeX, qui le rend légal, avec les règles choisies par
/// l'utilisateur (2026-12-21, fiche <c>docs/claude/collection.md</c>, « 9G → 8G ») :
/// <list type="bullet">
/// <item>refusés : un œuf, une espèce ou une forme que le jeu n'a pas (Paldea, Hisui hors de Légendes Arceus) ;</item>
/// <item>Dialga et Palkia Originels, qui peuvent changer de forme, prennent la normale hors de Légendes Arceus, et les formes
/// qu'un objet tenu donne suivent l'objet (<see cref="FormIn"/>) ;</item>
/// <item>talent que l'espèce n'a pas en 8G : celui du même emplacement ; Ball de Hisui : une Poké Ball dans Épée / Bouclier ;</item>
/// <item>monté de la 8G : ce qu'il y était, que le site a retenu (<see cref="TransferMemories"/> : facteur Gigamax, niveau
/// Dynamax, statut de Baron, niveaux d'effort…), avec ce qu'il a gagné en 9G. Dans un autre jeu de la 8G, il part de celui de la 9G,
/// qui en sait plus (Ball de Hisui, qu'Épée perd), et ce que seul l'ancien jeu connaît l'y attend (choix de l'utilisateur) ;</item>
/// <item>attaques, objet tenu et traceur HOME posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 9G est retenu par le site (type Téracristal, talent, Ball, lieu de capture) et rendu au retour
/// (<see cref="TransferMemories.RestoreGen9"/>).
/// </summary>
public static class Gen9Transfer
{
    /// <summary>
    /// Le Pokémon au format de <paramref name="to"/> (un jeu de la 8G), ou null (<paramref name="result"/>) pour un œuf
    /// (NoTransferRoute), une espèce (IncompatibleSpecies) ou une forme (IncompatibleForm) que le jeu n'a pas.
    /// <paramref name="past"/> : le souvenir de la 8G, s'il en est monté.
    /// </summary>
    public static PKM? Convert(PK9 pk, SaveFile to, PokemonPast past, out EntityConverterResult result)
    {
        result = Refusal(pk, to);
        if (result != EntityConverterResult.Success)
            return null;
        var arrived = past.KeptOf(TransferMemories.Gen8KeyOf(to)) is { } kept
            ? TransferMemories.RestoreGen8(pk, kept, to)
            : ByHome(pk, to, out result);
        if (arrived is null)
            return null;
        KeepAbilitySlot(arrived);
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
        return arrived;
    }

    /// <summary>La conversion de PKHeX, sous la forme que le Pokémon a dans ce jeu (il retire l'objet tenu, et la forme qu'il donne à Arceus).</summary>
    private static PKM? ByHome(PK9 pk, SaveFile to, out EntityConverterResult result)
    {
        var leaving = pk.Clone();
        leaving.Form = FormIn(pk, to);
        var arrived = EntityConverter.ConvertToType(leaving, to.PKMType, out result);
        if (arrived is not null)
            arrived.Form = leaving.Form;
        return arrived;
    }

    private static EntityConverterResult Refusal(PK9 pk, SaveFile to)
    {
        if (pk.IsEgg)
            return EntityConverterResult.NoTransferRoute;
        if (!SaveSession.HasSpecies(to, pk.Species))
            return EntityConverterResult.IncompatibleSpecies;
        return to.Personal.IsPresentInGame(pk.Species, FormIn(pk, to)) ? EntityConverterResult.Success : EntityConverterResult.IncompatibleForm;
    }

    /// <summary>
    /// Sa forme dans ce jeu : celle que donne son objet tenu, qui a déjà été retiré si le jeu ne le connaît pas (Arceus et sa
    /// plaque, Giratina et son orbe ; Dialga et Palkia Originels, dont le cristal n'existe pas en 8G : la normale), la sienne pour les
    /// autres. Légendes Arceus, sans objet tenu, garde les formes Originelles.
    /// </summary>
    internal static byte FormIn(PKM pk, SaveFile to) =>
        to is SAV8LA && pk.Species != (ushort)Species.Arceus ? pk.Form : HeldForm(pk, (byte)to.Generation);

    /// <summary>
    /// Sa forme en 8G ou en 9G : pour Arceus, Giratina, Dialga et Palkia, celle que donne l'objet qu'il tient, la normale sans lui ;
    /// la sienne pour les autres.
    /// </summary>
    internal static byte HeldForm(PKM pk, byte format)
    {
        if (!TakesItsFormFromItem(pk))
            return pk.Form;
        return FormItem.TryGetForm(pk.Species, pk.HeldItem, format, out var form) ? form : (byte)0;
    }

    /// <summary>En 9G, c'est l'objet qu'il tient qui donne sa forme à ce Pokémon : rendu au sac, il la lui redonnera.</summary>
    public static bool TakesItsFormFromItem(PKM pk) =>
        (Species)pk.Species is Species.Arceus or Species.Giratina or Species.Dialga or Species.Palkia;

    /// <summary>Un talent que l'espèce n'a pas dans ce jeu, ou sous cette forme, devient celui du même emplacement.</summary>
    internal static void KeepAbilitySlot(PKM arrived)
    {
        if (((IPersonalAbility12H)arrived.PersonalInfo).GetIndexOfAbility(arrived.Ability) < 0)
            arrived.RefreshAbility(arrived.AbilityNumber >> 1); // 1, 2 ou 4 (caché) : premier, second ou troisième talent
    }
}

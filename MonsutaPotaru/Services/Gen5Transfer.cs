using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Conversion d'un Pokémon de la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) au format de la 4e (Diamant / Perle,
/// Platine, HeartGold / SoulSilver), qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire : règles choisies par
/// l'utilisateur (2026-12-19, fiche <c>docs/claude/collection.md</c>, « 5G → 4G ») :
/// <list type="bullet">
/// <item>gardés : espèce (de la 4G seulement), sexe, chromatique, IV, EV, expérience, dresseur et ID secret, surnom, langue,
/// bonheur, Pokérus, concours, marquages et rubans ;</item>
/// <item>nature gardée : la 4G la lit dans le PID (la 5G la note à part), presque tous les Pokémon nés en 5G en reçoivent donc
/// un autre (<see cref="NaturePid"/>), sauf Spinda, dont les taches viennent du PID : il garde le sien et change de
/// nature ;</item>
/// <item>talent caché : le premier de l'espèce ; Rêve Ball : une Poké Ball ; forme que Diamant / Perle n'ont pas (Motisma,
/// Giratina, Shaymin) : la normale ;</item>
/// <item>jeu d'origine : le sien s'il est né avant la 5G, sinon celui d'arrivée ; lieu « Échange Link (PNJ) » au niveau actuel
/// (« Parc des Amis » s'il est né en 3G), sauf si le site a retenu ceux de la 4G à sa montée
/// (<see cref="TransferMemories"/>) ;</item>
/// <item>attaques et objet tenu posés ensuite par <see cref="GenerationTransfer.Complete"/>.</item>
/// </list>
/// Le Pokémon de la 5G est retenu par le site et rendu au retour (<see cref="TransferMemories"/>).
/// </summary>
public static class Gen5Transfer
{
    /// <summary>Lieu de rencontre « Échange Link (PNJ) » de la 4e génération.</summary>
    private const ushort InGameTrade = 2001;

    /// <summary>Dernière Ball de la 4G (Compét'Ball d'HeartGold / SoulSilver) ; la 5G ajoute la Rêve Ball.</summary>
    private const byte LastGen4Ball = (byte)Ball.Sport;

    /// <summary>Orbe Platiné : Giratina est sous sa Forme Originelle tant qu'il le tient.</summary>
    private const int GriseousOrb = 112;

    /// <summary>
    /// Le Pokémon au format de la 4G, ou null (<paramref name="result"/>) pour un œuf (NoTransferRoute). L'espèce est vérifiée
    /// avant (<see cref="SaveSession"/>). <paramref name="kept"/> : son souvenir de la 4G, s'il en est monté (null : aucun).
    /// </summary>
    public static PK4? Convert(PK5 pk, SaveFile to, TransferMemory? kept, out EntityConverterResult result)
    {
        result = pk.IsEgg ? EntityConverterResult.NoTransferRoute : EntityConverterResult.Success;
        return pk.IsEgg ? null : Convert(pk, PokemonOrigins.ArrivalGame(to), FormIn(pk, to), kept);
    }

    /// <summary>
    /// Le Pokémon de la 4G par lequel passe un Pokémon de la 5G (pas un œuf) qui descend plus bas, toujours le même pour un
    /// Pokémon (<see cref="TransferMemories"/> le retient). Né en 5G, il n'a pas de jeu d'origine (Any) : il n'est arrivé dans
    /// aucun jeu de la 4G (<see cref="TransferMemories.NeverIn"/>).
    /// </summary>
    public static PK4 Stage(PK5 pk, TransferMemory? kept) => Convert(pk, GameVersion.Any, HeldForm(pk, 4), kept);

    /// <summary>
    /// Né dans un jeu d'avant la 5G : il le note, et son lieu de capture en 4G est un vrai. Ni un Pokémon né en 5G, ni l'étape
    /// d'un Pokémon né après (<see cref="Gen6Transfer.Stage"/>), sans jeu d'origine.
    /// </summary>
    internal static bool BornBefore(PK5 pk) => pk is { Gen5: false, Version: not GameVersion.Any };

    private static PK4 Convert(PK5 pk, GameVersion arrival, byte form, TransferMemory? kept)
    {
        var ability = Ability(pk, form);
        var arrived = new PK4
        {
            Species = pk.Species,
            Form = form,
            Language = pk.Language, // avant les noms : il décide de leur alphabet
            PID = NaturePid(pk, ability),
            Gender = pk.Gender,
            TID16 = pk.TID16,
            SID16 = pk.SID16,
            EXP = pk.EXP,
            Ability = ability,
            OriginalTrainerGender = pk.OriginalTrainerGender,
            OriginalTrainerFriendship = pk.OriginalTrainerFriendship,
            PokerusStrain = pk.PokerusStrain,
            PokerusDays = pk.PokerusDays,
            MarkingValue = pk.MarkingValue,
            Version = BornBefore(pk) ? pk.Version : arrival, // avant la Ball : la 4G ne note celles d'HG / SS que pour elles
            Ball = pk.Ball is > 0 and <= LastGen4Ball ? pk.Ball : (byte)Ball.Poke,
            MetLocation = pk.Gen3 ? Locations.Transfer3 : InGameTrade,
            MetLevel = pk.CurrentLevel,
            MetDate = EncounterDate.GetDateNDS(),
            // Sans cette marque, Mew et Deoxys n'obéissent pas.
            FatefulEncounter = pk.FatefulEncounter || pk.Species is (ushort)Species.Mew or (ushort)Species.Deoxys,
            IV_HP = pk.IV_HP, IV_ATK = pk.IV_ATK, IV_DEF = pk.IV_DEF, IV_SPE = pk.IV_SPE, IV_SPA = pk.IV_SPA, IV_SPD = pk.IV_SPD,
        };
        Gen4Transfer.CopyEvs(pk, arrived);
        pk.CopyContestStatsTo(arrived);
        TransferMemories.AddRibbons(arrived, pk);
        arrived.OriginalTrainerName = Gen2Transfer.TargetText(arrived, pk.OriginalTrainerName);
        arrived.IsNicknamed = pk.IsNicknamed;
        arrived.Nickname = pk.IsNicknamed ? Gen2Transfer.TargetText(arrived, pk.Nickname) : SpeciesName.GetSpeciesNameGeneration(pk.Species, pk.Language, 4);
        if (kept is not null)
            RestoreCapture(arrived, kept);
        arrived.SetMoves([pk.Move1, pk.Move2, pk.Move3, pk.Move4]);
        arrived.HealPP();
        arrived.ResetPartyStats();
        arrived.RefreshChecksum();
        return arrived;
    }

    /// <summary>Lieux, dates, niveau et Ball de capture de la 4G, perdus à la montée, que le site a retenus.</summary>
    private static void RestoreCapture(PK4 arrived, TransferMemory kept)
    {
        var gen4 = new PK4(kept.Data.ToArray());
        arrived.MetLocation = gen4.MetLocation;
        arrived.MetDate = gen4.MetDate;
        arrived.MetLevel = gen4.MetLevel;
        arrived.EggLocation = gen4.EggLocation;
        arrived.EggMetDate = gen4.EggMetDate;
        arrived.GroundTile = gen4.GroundTile;
        arrived.Ball = gen4.Ball;
        arrived.FatefulEncounter = gen4.FatefulEncounter;
        arrived.ShinyLeaf = gen4.ShinyLeaf;
    }

    /// <summary>Le talent en 4G, sous cette forme : le même, sauf un talent caché, que la 4G n'a pas : le premier de l'espèce.</summary>
    private static int Ability(PK5 pk, byte form)
    {
        var gen4 = PersonalTable.HGSS[pk.Species, form];
        return pk.Ability == gen4.Ability1 || pk.Ability == gen4.Ability2 ? pk.Ability : gen4.Ability1;
    }

    /// <summary>
    /// La forme dans ce jeu : la même, sauf celle de Platine que Diamant / Perle n'ont pas (la normale) et celle d'Arceus,
    /// qui n'a pas le même numéro en 4G et en 5G (<see cref="HeldForm"/>).
    /// </summary>
    private static byte FormIn(PK5 pk, SaveFile to)
    {
        var form = HeldForm(pk, 4);
        return IsPlatinumForm(pk.Species, form) && !to.Personal.IsPresentInGame(pk.Species, form) ? (byte)0 : form;
    }

    /// <summary>Forme ajoutée par Platine : Motisma (appareils), Giratina Originel, Shaymin Céleste.</summary>
    public static bool IsPlatinumForm(ushort species, byte form) =>
        form != 0 && (Species)species is (Species.Rotom or Species.Giratina or Species.Shaymin);

    /// <summary>
    /// La forme du Pokémon au format <paramref name="format"/> : celle que donne son objet tenu pour Arceus (Plaques ; la 4G
    /// compte un type « ??? » de plus) et Giratina (Orbe Platiné), la sienne pour les autres.
    /// </summary>
    internal static byte HeldForm(PKM pk, byte format) => (Species)pk.Species switch
    {
        Species.Arceus => FormItem.GetFormArceus(pk.HeldItem, format),
        Species.Giratina => pk.HeldItem == GriseousOrb ? (byte)1 : (byte)0,
        _ => pk.Form,
    };

    /// <summary>
    /// Le PID en 4G : le sien s'il donne déjà sa nature, et toujours pour Spinda (ses taches : l'apparence d'abord, choix de
    /// l'utilisateur) ; sinon un autre, de même nature, même sexe et même chromatique, qui donne aussi son talent (bit 0) et
    /// l'évolution de Chenipotte. Tiré d'un hasard fixé par le Pokémon : annuler puis refaire le transfert redonne le même.
    /// Une nature ou un sexe impossibles (données trafiquées) ne sont pas cherchés : aucun PID ne les donnerait.
    /// </summary>
    private static uint NaturePid(PK5 pk, int ability)
    {
        if (pk.PID % 25 == (uint)pk.Nature || pk.Nature > Nature.Quirky || pk.Species == (ushort)Species.Spinda)
            return pk.PID;
        var gen4 = PersonalTable.HGSS[pk.Species];
        var anyGender = !gen4.IsDualGender || pk.Gender > 1;
        var second = gen4.Ability1 != gen4.Ability2 && ability == gen4.Ability2 ? 1u : 0u;
        var random = new Gen2Transfer.PidRandom((ulong)pk.PID << 32 | pk.ID32);
        while (true) // une nature sur 25, un talent sur deux, un sexe sur huit au plus rare : quelques centaines d'essais
        {
            var next = random.Next();
            var pid = pk.IsShiny ? Gen4Transfer.ShinyPid(next, pk) : (uint)next;
            if (pid % 25 == (uint)pk.Nature && (pid & 1) == second && Gen4Transfer.IsShiny(pid, pk) == pk.IsShiny
                && (anyGender || EntityGender.GetFromPIDAndRatio(pid, gen4.Gender) == pk.Gender) && EvolvesAlike(pid, pk))
                return pid;
        }
    }

    /// <summary>Chenipotte (et sa lignée) : le PID dit s'il devient Armulys ou Blindalys.</summary>
    private static bool EvolvesAlike(uint pid, PK5 pk) =>
        (pk.Species != (ushort)Species.Wurmple && !WurmpleUtil.IsWurmpleEvo(pk.Species))
        || WurmpleUtil.GetWurmpleEvoVal(pid) == WurmpleUtil.GetWurmpleEvoVal(pk.PID);
}

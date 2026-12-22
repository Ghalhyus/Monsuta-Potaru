using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Souvenirs des Pokémon qui passent entre la 3G, la 4G, la 5G, la 6G, la 7G, la 8G et la 9G (<see cref="TransferMemory"/>, choix de
/// l'utilisateur, 2026-12-19) :
/// <list type="bullet">
/// <item><b>descendu</b> de la 4G, de la 5G, de la 6G, de la 7G, de la 8G ou de la 9G : le Pokémon entier (lieu et date de capture, rubans, Ball, talent, forme, PID,
/// nature), qu'il redevient en y remontant ou en allant plus loin (<see cref="RestoreGen4"/>, <see cref="RestoreGen5"/>,
/// <see cref="RestoreGen6"/>, <see cref="RestoreGen7"/> ; un Pokémon de Let's Go, à part : <see cref="LetsGo"/> ; <see cref="RestoreGen8"/>, <see cref="RestoreGen9"/>),
/// même après un passage en 2G ou en 1G ;</item>
/// <item><b>monté</b> de la 3G ou de la 4G : son lieu et son niveau de capture, rendus en y redescendant
/// (<see cref="Gen4Transfer"/>, <see cref="Gen5Transfer"/>) ; de la 5G : son éclat de N et ses rubans de concours, que la 6G ne note
/// plus (<see cref="Gen6Transfer"/>) ; de la 6G : son costume de Pikachu Cosplay et le peu que la 7G ne note plus
/// (<see cref="Gen7Transfer"/>) ; de la 7G ou de Let's Go : le Pokémon qu'il y était, bonbons compris (<see cref="Gen8Transfer"/>) ; de la 8G : de même, facteur
/// Gigamax et niveaux d'effort compris (<see cref="Gen9Transfer"/>).</item>
/// </list>
/// Écrits à l'arrivée (transfert, retrait, GTS), supprimés une fois rendus. Ils s'enchaînent : un Pokémon de la 5G descendu
/// en 4G puis en 3G a deux souvenirs, chacun sous l'empreinte qu'il avait à l'étape suivante (<see cref="ChainFor"/>). Ils
/// disent aussi quelle empreinte avait un Pokémon dont le PID a changé (<see cref="CurrentOfAsync"/>, doublons).
/// </summary>
public static class TransferMemories
{
    /// <summary>Dernière génération dont le souvenir se cherche sous son seul numéro ; la 8G en a trois (<see cref="Gen8Keys"/>).</summary>
    private const int Latest = 7;

    /// <summary>
    /// Génération notée pour le souvenir d'un Pokémon de Let's Go, à part de celui de Soleil à Ultra-Lune : un Pokémon peut
    /// avoir les deux (Let's Go → 6G → Ultra-Soleil → 6G). Il attend le retour dans Let's Go, ou le passage en 8G et après.
    /// </summary>
    public const int LetsGo = 70;

    /// <summary>
    /// Souvenir d'un Pokémon de la 1G ou de la 2G, au format de la 2G, retenu dès sa montée en 3G ou plus loin (choix de l'utilisateur,
    /// 2026-12-22) : son entraînement et ses données de capture, qu'il retrouve en revenant sur Game Boy (<see cref="Gen3Transfer"/>). Il
    /// l'y suit, sous sa nouvelle empreinte : ce qu'il gagne ensuite se compte à partir de là (<see cref="Gen3Memories.Restore"/>).
    /// </summary>
    public const int GameBoy = 2;

    /// <summary>Souvenir d'un Pokémon de Légendes Arceus (8a pour PKHeX) ; Épée / Bouclier : 8.</summary>
    public const int LegendsArceus = 81;

    /// <summary>Souvenir d'un Pokémon de Diamant Étincelant / Perle Scintillante (8b pour PKHeX).</summary>
    public const int BrilliantDiamond = 82;

    /// <summary>
    /// Les trois formats de la 8G, qui n'ont pas les mêmes octets : un souvenir par jeu que le Pokémon a quitté, pour lui rendre ce que
    /// ce jeu est seul à connaître (niveau Dynamax dans Épée / Bouclier, niveaux d'effort dans Légendes Arceus) quand il y revient,
    /// quels que soient les jeux traversés (choix de l'utilisateur, 2026-12-21).
    /// </summary>
    private static readonly int[] Gen8Keys = [8, LegendsArceus, BrilliantDiamond];

    /// <summary>De même avec Écarlate / Violet : le plus récent dit ce que le Pokémon était en partant pour la 7G ou plus bas (<see cref="LastOf"/>).</summary>
    private static readonly int[] SwitchKeys = [.. Gen8Keys, 9];

    /// <summary>
    /// La génération d'un Pokémon dans la table : son format, sauf pour Let's Go (<see cref="LetsGo"/>), Légendes Arceus
    /// (<see cref="LegendsArceus"/>) et Diamant Étincelant / Perle Scintillante (<see cref="BrilliantDiamond"/>).
    /// </summary>
    public static int GenerationOf(PKM pk) => pk switch
    {
        PB7 => LetsGo,
        PA8 => LegendsArceus,
        PB8 => BrilliantDiamond,
        _ => pk.Format,
    };

    /// <summary>De même pour les Pokémon d'une sauvegarde de la 8G ; 0 pour un autre jeu.</summary>
    public static int Gen8KeyOf(SaveFile sav) => sav switch
    {
        SAV8SWSH => 8,
        SAV8LA => LegendsArceus,
        SAV8BS => BrilliantDiamond,
        _ => 0,
    };

    /// <summary>La vraie génération du Pokémon de ce souvenir : 7 pour Let's Go, 8 pour les trois formats de la 8G.</summary>
    public static int FormatOf(TransferMemory memory) => FormatOf(memory.Generation);

    /// <summary>De même, d'après le numéro noté dans la table (<see cref="GenerationOf"/>).</summary>
    public static int FormatOf(int noted) => noted switch
    {
        LetsGo => 7,
        LegendsArceus or BrilliantDiamond => 8,
        var generation => generation,
    };

    /// <summary>
    /// Les souvenirs qui servent à ce Pokémon pour aller dans ce jeu, dans l'ordre (vide : aucun). En descendant : ceux des
    /// générations traversées (4G puis 3G), d'où il est monté (aucun pour un Pokémon né en 5G, dont le lieu de capture en 4G
    /// n'était pas un vrai ; un Pokémon monté de la 3G à la 5G d'un coup n'a que celui de la 3G). En montant : celui de la 4G, puis celui de la 5G, chacun sous l'empreinte du Pokémon de l'étape d'avant ; un
    /// Pokémon de la 1G ou de la 2G part de celui de la 3G qu'il redevient (<paramref name="gen3"/>). De la 6G vers la 5G : tous
    /// ceux d'avant la 6G, dont les rubans ; de même de la 7G vers la 6G. De la 8G : celui de la 7G (ou de Let's Go, vers lui) et ceux d'avant. Dans la 6G : celui d'un Pikachu Cosplay qui revient dans Rubis Oméga / Saphir Alpha.
    /// </summary>
    public static List<TransferMemory> ChainFor(PKM pk, Gen3Memory? gen3, SaveFile to, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        if (to.Generation < pk.Format)
            return HasOlderMemories(pk) ? DescendingChain(pk, to, memories) : [];
        if (pk is PB7 && to is SAV7) // celui de la 7G qu'il était, sinon celui de la 6G, qu'il redevient comme par Pokémon Bank
            return [.. new[] { 7, 6 }.Select(g => memories.GetValueOrDefault((PokemonFingerprint.Of(pk), g))).OfType<TransferMemory>().Take(1)];
        if (LeftItsCostume(pk) && HasCostumes(to))
            return memories.TryGetValue((PokemonFingerprint.Of(pk), 6), out var costume) ? [costume] : [];
        return ClimbingChain(pk, gen3, to, memories);
    }

    /// <summary>
    /// Tout ce que le site sait du passé de ce Pokémon, pour aller dans ce jeu : les souvenirs de la chaîne (<see cref="ChainFor"/>), et ceux
    /// qui servent à part (<see cref="PokemonPast.GameBoy"/>, <see cref="PokemonPast.Form"/>, <see cref="PokemonPast.Ball"/>).
    /// </summary>
    public static PokemonPast PastFor(PKM pk, SaveFile to, PokemonPast known, IReadOnlyDictionary<(string, int), TransferMemory> memories) => known with
    {
        Kept = ChainFor(pk, known.Gen3, to, memories),
        GameBoy = memories.GetValueOrDefault((PokemonFingerprint.Of(pk), GameBoy)),
        Form = FormLeftBy(pk, memories),
        Ball = pk is PB7 ? RealBall(PokemonFingerprint.Of(pk), memories.Values) : null,
    };

    /// <summary>
    /// La vraie Ball d'un Pokémon de Let's Go, qui n'en a que quelques-unes : celle d'un de ses souvenirs (<paramref name="memories"/>, le
    /// plus récent), une Poké Ball n'y étant souvent qu'un remplacement ; null sans autre Ball.
    /// </summary>
    private static byte? RealBall(string fingerprint, IEnumerable<TransferMemory> memories) => memories
        .Where(m => m.Fingerprint == fingerprint && m.Generation is not (GameBoy or LetsGo))
        .OrderByDescending(m => m.RecordedAt)
        .Select(m => Read(m).Ball)
        .Where(ball => ball is not ((byte)Ball.None or (byte)Ball.Poke))
        .Select(ball => (byte?)ball)
        .FirstOrDefault();

    /// <summary>
    /// La forme que ce Pokémon de la 4G ou de la 5G, sous sa forme normale, a laissée au site dans un jeu qui ne l'a pas : celle du souvenir
    /// d'un jeu de la même génération, sinon de la suivante, d'où il est descendu ; null sans elle.
    /// </summary>
    private static byte? FormLeftBy(PKM pk, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        if (pk is not (PK4 or PK5) || pk.Form != 0)
            return null;
        var fingerprint = PokemonFingerprint.Of(pk);
        foreach (var generation in new[] { pk.Format, pk.Format + 1 })
        {
            if (memories.TryGetValue((fingerprint, generation), out var memory) && Read(memory) is var kept && kept.Species == pk.Species && IsFormToKeep(kept))
                return kept.Form;
        }
        return null;
    }

    /// <summary>
    /// Forme que tous les jeux de la 4G, ou de la 5G, n'ont pas, et que le site garde (<see cref="Gen5Transfer.IsPlatinumForm"/>,
    /// <see cref="Gen6Transfer.IsBlack2Form"/>). Pas celle de Giratina, qui suit son orbe.
    /// </summary>
    public static bool IsFormToKeep(PKM pk) => pk.Species != (ushort)Species.Giratina
        && (Gen5Transfer.IsPlatinumForm(pk.Species, pk.Form) || Gen6Transfer.IsBlack2Form(pk.Species, pk.Form));

    /// <summary>Donne cette forme au Pokémon, et le talent du même emplacement si elle n'a pas le sien (Shaymin Céleste : Sérénité).</summary>
    private static void SetForm(PKM pk, byte form)
    {
        var slot = pk.AbilityNumber >> 1; // 1, 2 ou 4 (caché) : premier, second ou troisième talent
        pk.Form = form;
        if (pk.PersonalInfo.GetIndexOfAbility(pk.Ability) < 0)
            pk.RefreshAbility(slot);
        pk.RefreshChecksum();
    }

    /// <summary>
    /// Le Pokémon qui part vers un autre format, avec ce que son jeu ne pouvait pas lui laisser et que le site a gardé : sa vraie Ball s'il
    /// quitte Let's Go, sa forme s'il monte de Diamant / Perle ou de Noire / Blanche. Une copie ; lui-même si rien n'attend.
    /// </summary>
    internal static PKM WithWhatWaits(PKM pk, int generation, PokemonPast past)
    {
        var ball = pk is PB7 && pk.Ball is (byte)Ball.None or (byte)Ball.Poke ? past.Ball : null;
        var form = generation > pk.Format ? past.Form : null;
        if (ball is null && form is null)
            return pk;
        var whole = pk.Clone();
        whole.Ball = ball ?? pk.Ball;
        if (form is { } kept)
            SetForm(whole, kept);
        return whole;
    }

    /// <summary>Un Pokémon qui redescend reprend quelque chose de ses souvenirs plus anciens (pas s'il est né en 5G ou en 6G et n'en est jamais parti).</summary>
    private static bool HasOlderMemories(PKM pk) => pk is PK4 or PK5 { Gen5: false } or PK6 { Gen6: false } or PK7 or PB7 or PK8 or PB8 or PA8 or PK9;

    /// <summary>Les souvenirs d'un Pokémon qui monte, de la génération la plus ancienne à la plus récente.</summary>
    private static List<TransferMemory> ClimbingChain(PKM pk, Gen3Memory? gen3, SaveFile to, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        List<TransferMemory> chain = [];
        var step = pk is GBPKM && gen3 is not null ? new PK3(gen3.Data.ToArray()) : pk;
        var last = to is SAV7b ? 6 : Math.Min((int)to.Generation, Latest); // Let's Go a son propre souvenir
        for (var generation = step.Format + 1; step.Format >= 3 && generation <= last; generation++)
        {
            if (!memories.TryGetValue((PokemonFingerprint.Of(step), generation), out var memory))
                break;
            chain.Add(memory);
            step = Read(memory);
        }
        if (WaitsForLetsGo(step, to) && memories.TryGetValue((PokemonFingerprint.Of(step), LetsGo), out var letsGo))
        {
            chain.Add(letsGo);
            step = Read(letsGo);
        }
        chain.AddRange(LatestSteps(step, to, memories));
        return chain;
    }

    /// <summary>
    /// Les dernières étapes d'un Pokémon qui monte, ou qui change de jeu en 8G : le dernier souvenir de la 8G ou de la 9G, puis celui
    /// du jeu d'arrivée, s'il est autre.
    /// </summary>
    private static IEnumerable<TransferMemory> LatestSteps(PKM step, SaveFile to, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        if (to.Generation >= 8 && step.Format == 7 && LastOf(SwitchKeys, PokemonFingerprint.Of(step), memories) is { } last)
        {
            yield return last;
            step = Read(last);
        }
        var arrival = to is SAV9SV ? 9 : Gen8KeyOf(to);
        if (step.Format >= 8 && GenerationOf(step) != arrival && memories.TryGetValue((PokemonFingerprint.Of(step), arrival), out var own))
            yield return own;
    }

    /// <summary>Le plus récent des souvenirs de ces jeux (<paramref name="keys"/>) rangés sous cette empreinte.</summary>
    private static TransferMemory? LastOf(int[] keys, string fingerprint, IReadOnlyDictionary<(string, int), TransferMemory> memories) =>
        keys.Select(key => memories.GetValueOrDefault((fingerprint, key))).OfType<TransferMemory>().MaxBy(m => m.RecordedAt);

    /// <summary>
    /// Le souvenir de Let's Go de ce Pokémon (<paramref name="step"/>) sert pour aller dans ce jeu : dans Let's Go, il le redevient ;
    /// de la 6G vers Soleil à Ultra-Lune, il y reprend son entraînement ultime ; en 8G et après, il le redevient aussi.
    /// </summary>
    private static bool WaitsForLetsGo(PKM step, SaveFile to) => step is PK6 or PK7 && (to is SAV7b || (step is PK6 && to.Generation >= 7));

    /// <summary>
    /// Les souvenirs d'un Pokémon qui redescend, de la génération la plus récente à la plus ancienne. De la 7G à la 9G, ceux d'avant la 6G
    /// seulement s'il est né avant elle (<see cref="UsesOlder"/>).
    /// </summary>
    private static List<TransferMemory> DescendingChain(PKM pk, SaveFile to, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        var fingerprint = PokemonFingerprint.Of(pk);
        if (pk.Format >= 8 && to is SAV7b)
            return memories.TryGetValue((fingerprint, LetsGo), out var letsGo) ? [letsGo] : [];
        if (pk is PK9 && to.Generation == 8) // le souvenir du jeu où il va, sinon le dernier, qui l'attend (la confirmation le dit)
            return (memories.GetValueOrDefault((fingerprint, Gen8KeyOf(to))) ?? LastOf(Gen8Keys, fingerprint, memories)) is { } gen8 ? [gen8] : [];
        return [.. Enumerable.Range(3, Math.Min((int)pk.Format, Latest + 1) - 3).Reverse().Where(g => pk.Format >= 7 ? g >= 6 || UsesOlder(pk) : g >= to.Generation || pk is PK6)
            .Select(g => memories.GetValueOrDefault((fingerprint, g))).OfType<TransferMemory>()];
    }

    /// <summary>
    /// Pokémon de la 7G à la 9G né avant la 6G : ses souvenirs de la 3G à la 5G sont de vrais débuts. Né en 6G ou en 7G, il n'y a fait que
    /// passer en redescendant : il n'y a pas de lieu de capture.
    /// </summary>
    private static bool UsesOlder(PKM pk) => Gen7Transfer.BornBefore(pk) && !pk.Gen6;

    /// <summary>
    /// Étape d'un Pokémon descendu plus bas sans s'arrêter dans cette génération (4G : <see cref="Gen5Transfer.Stage"/> ; 5G :
    /// <see cref="Gen6Transfer.Stage"/> ; 6G : <see cref="Gen7Transfer.Stage"/> ; 7G : <see cref="Gen8Transfer.Stage"/>) : il n'a jamais été dans un de ses jeux, il n'a pas de jeu d'origine.
    /// </summary>
    public static bool NeverIn(TransferMemory memory) => Read(memory).Version == GameVersion.Any;

    /// <summary>
    /// La première génération où le Pokémon de ce souvenir a vraiment été, en remontant : celle du souvenir, ou celle du suivant
    /// s'il n'a fait qu'y passer (<see cref="NeverIn"/> : un Pokémon de la 6G descendu droit en 3G n'a été ni en 4G, ni en 5G).
    /// </summary>
    public static int HomeOf(TransferMemory memory, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        while (NeverIn(memory) && Next(memory, memories) is { } next)
            memory = next;
        return memory.Generation;
    }

    /// <summary>Le souvenir de l'étape d'après, en remontant ; de la 6G, celui de Soleil à Ultra-Lune, sinon celui de Let's Go ; de la 7G, le dernier de la 8G ou de la 9G.</summary>
    private static TransferMemory? Next(TransferMemory memory, IReadOnlyDictionary<(string, int), TransferMemory> memories)
    {
        var fingerprint = PokemonFingerprint.Of(Read(memory));
        if (FormatOf(memory) == 7)
            return LastOf(SwitchKeys, fingerprint, memories);
        if (memories.TryGetValue((fingerprint, memory.Generation + 1), out var next))
            return next;
        return memory.Generation == 6 ? memories.GetValueOrDefault((fingerprint, LetsGo)) : null;
    }

    /// <summary>Le Pokémon gardé dans ce souvenir.</summary>
    internal static PKM Read(TransferMemory memory) => memory.Generation switch
    {
        GameBoy => ReadGameBoy(memory),
        3 => new PK3(memory.Data.ToArray()),
        4 => new PK4(memory.Data.ToArray()),
        5 => new PK5(memory.Data.ToArray()),
        6 => new PK6(memory.Data.ToArray()),
        LetsGo => new PB7(memory.Data.ToArray()),
        8 => new PK8(memory.Data.ToArray()),
        LegendsArceus => new PA8(memory.Data.ToArray()),
        BrilliantDiamond => new PB8(memory.Data.ToArray()),
        9 => new PK9(memory.Data.ToArray()),
        _ => new PK7(memory.Data.ToArray()),
    };

    /// <summary>Le Pokémon de la 2G gardé dans ce souvenir (<see cref="GameBoy"/>) ; sa taille dit s'il vient d'une cartouche japonaise.</summary>
    internal static PK2 ReadGameBoy(TransferMemory memory) => (PK2)EntityFormat.GetFromBytes(memory.Data.ToArray(), EntityContext.Gen2)!;

    /// <summary>Empreinte du Pokémon de la 3G gardé dans ce souvenir.</summary>
    internal static string Gen3Fingerprint(Gen3Memory gen3) => PokemonFingerprint.Of(new PK3(gen3.Data.ToArray()));

    /// <summary>
    /// Le Pokémon de la 4G que redevient ce Pokémon de la 3G (<paramref name="current"/>) : celui du souvenir, avec ce qu'il a
    /// gagné en 3G (espèce s'il a évolué, expérience, EV, attaques et PP Plus, bonheur, Pokérus, concours, rubans, surnom s'il
    /// a été renommé). L'objet tenu est posé ensuite (<see cref="GenerationTransfer.Complete"/>).
    /// </summary>
    public static PK4 RestoreGen4(PK3 current, TransferMemory memory)
    {
        var pk = new PK4(memory.Data.ToArray());
        var evolved = pk.Species != current.Species;
        if (evolved)
        {
            pk.Species = current.Species;
            pk.Form = 0;
            var abilities = pk.PersonalInfo;
            pk.RefreshAbility(abilities.Ability1 != abilities.Ability2 ? (int)(pk.PID & 1) : 0);
        }
        current.CopyContestStatsTo(pk);
        Regain(pk, current, evolved, memory);
        return pk;
    }

    /// <summary>
    /// Le Pokémon de la 5G que redevient ce Pokémon de la 4G (<paramref name="current"/>), comme <see cref="RestoreGen4"/> : il
    /// retrouve son PID, sa nature, son talent (caché compris, celui de son évolution s'il a évolué) et sa forme de Platine
    /// perdue dans Diamant / Perle ; une autre forme changée en 4G (Deoxys, Cheniti) reste.
    /// </summary>
    public static PK5 RestoreGen5(PK4 current, TransferMemory memory)
    {
        var pk = new PK5(memory.Data.ToArray());
        var evolved = pk.Species != current.Species;
        if (evolved)
        {
            var slot = pk.AbilityNumber >> 1; // 1, 2 ou 4 (caché) : premier, second ou troisième talent
            pk.Species = current.Species;
            pk.RefreshAbility(slot);
        }
        var form = Gen5Transfer.HeldForm(current, 5);
        if (form != 0 || pk.Species is not ((ushort)Species.Rotom or (ushort)Species.Shaymin))
            SetForm(pk, form);
        current.CopyContestStatsTo(pk);
        Regain(pk, current, evolved, memory);
        return pk;
    }

    /// <summary>
    /// Le Pokémon de la 6G que redevient ce Pokémon de la 5G (<paramref name="current"/>), comme <see cref="RestoreGen5"/> : il
    /// retrouve son PID, son talent, son nom entier, et la forme que Noire / Blanche n'ont pas. Un Pikachu Cosplay ne retrouve
    /// son costume que dans Rubis Oméga / Saphir Alpha (<paramref name="to"/>) ; ailleurs, il est normal et le site le garde
    /// (choix de l'utilisateur, 2026-12-20).
    /// </summary>
    public static PK6 RestoreGen6(PK5 current, TransferMemory memory, SaveFile to)
    {
        var pk = new PK6(memory.Data.ToArray());
        var evolved = pk.Species != current.Species;
        var lost = !evolved && (Gen6Transfer.IsBlack2Form(pk.Species, pk.Form) || (Gen6Transfer.IsCosplayPikachu(pk) && HasCostumes(to)));
        var form = Gen5Transfer.HeldForm(current, 6);
        if (evolved)
        {
            var slot = pk.AbilityNumber >> 1; // 1, 2 ou 4 (caché) : premier, second ou troisième talent
            pk.Species = current.Species;
            pk.Form = form;
            pk.RefreshAbility(slot);
        }
        else if (form != 0 || !lost)
        {
            SetForm(pk, form);
        }
        current.CopyContestStatsTo(pk);
        Regain(pk, current, evolved, memory);
        return pk;
    }

    /// <summary>
    /// Le Pokémon de Soleil à Ultra-Lune que redevient ce Pokémon de la 6G (<paramref name="current"/>), comme
    /// <see cref="RestoreGen6"/> : il retrouve ses vrais IV, son entraînement ultime, son talent, sa Ball et ses rubans d'Alola.
    /// </summary>
    public static PK7 RestoreGen7(PK6 current, TransferMemory memory) =>
        RestoreGen7(current, memory, Gen6Transfer.IsCosplayPikachu(current) ? (byte)0 : Gen5Transfer.HeldForm(current, 7));

    /// <summary>
    /// De même pour un Pokémon qui redescend de la 8G, ou qui revient de Let's Go (sans concours : il garde les siens) ;
    /// <paramref name="form"/> : sa forme en 7G.
    /// </summary>
    public static PK7 RestoreGen7(PKM current, TransferMemory memory, byte form)
    {
        var pk = new PK7(memory.Data.ToArray());
        var before = pk.Clone();
        var evolved = Evolve(pk, current);
        pk.Form = form;
        if (current is not PB7)
            ((IContestStatsReadOnly)current).CopyContestStatsTo(pk);
        RegainWithFriendships(pk, current, evolved, memory);
        KeepOldEvs(pk, before, current);
        return pk;
    }

    /// <summary>
    /// Jusqu'au 2026-12-22, un Pokémon perdait ses EV en arrivant dans Let's Go : s'il n'y en a aucun, ceux de son souvenir
    /// (<paramref name="before"/>). Depuis, il les y garde (choix de l'utilisateur), et ce sont eux qui comptent.
    /// </summary>
    private static void KeepOldEvs(PKM pk, PKM before, PKM current)
    {
        if (current is not PB7 { EVTotal: 0 })
            return;
        Gen4Transfer.CopyEvs(before, pk);
        pk.ResetPartyStats();
        pk.RefreshChecksum();
    }

    /// <summary>
    /// Le Pokémon de la 6G que redevient ce Pokémon de Let's Go (<paramref name="current"/>) : il retrouve
    /// ses concours et ses souvenirs, que Let's Go ne connaît pas ; ses IV sont ceux de Let's Go (l'entraînement ultime s'y ajoute ensuite).
    /// </summary>
    public static PK6 RestoreGen6(PB7 current, TransferMemory memory)
    {
        var pk = new PK6(memory.Data.ToArray());
        var gen6 = pk.Clone();
        var evolved = Evolve(pk, current);
        pk.Form = current.Form;
        RegainWithFriendships(pk, current, evolved, memory);
        KeepOldEvs(pk, gen6, current);
        (pk.IV_HP, pk.IV_ATK, pk.IV_DEF) = (current.IV_HP, current.IV_ATK, current.IV_DEF);
        (pk.IV_SPE, pk.IV_SPA, pk.IV_SPD) = (current.IV_SPE, current.IV_SPA, current.IV_SPD);
        return pk;
    }

    /// <summary>
    /// <see cref="Regain"/> d'un Pokémon qui n'est pas descendu plus bas que la 6G, où chaque dresseur a son bonheur : celui du
    /// dresseur d'origine, et celui du dernier dresseur s'il n'a pas changé (sinon, celui du souvenir).
    /// </summary>
    private static void RegainWithFriendships(PKM pk, PKM current, bool evolved, TransferMemory memory)
    {
        var handler = current.HandlingTrainerName == pk.HandlingTrainerName ? current.HandlingTrainerFriendship : pk.HandlingTrainerFriendship;
        Regain(pk, current, evolved, memory);
        (pk.OriginalTrainerFriendship, pk.HandlingTrainerFriendship) = (current.OriginalTrainerFriendship, handler);
        pk.RefreshChecksum();
    }

    /// <summary>
    /// Le Pokémon de Let's Go que redevient ce Pokémon de la 6G ou de la 7G (<paramref name="current"/>) : il retrouve ses
    /// bonbons, sa taille et son poids, et garde ses EV (choix de l'utilisateur, 2026-12-22). Jusqu'à cette date, un Pokémon y arrivait
    /// parfois sans Ball.
    /// </summary>
    public static PB7 RestoreLetsGo(PKM current, TransferMemory memory)
    {
        var pk = new PB7(memory.Data.ToArray());
        var evolved = Evolve(pk, current);
        RegainWithFriendships(pk, current, evolved, memory);
        if (pk.Ball == (byte)Ball.None)
            pk.Ball = (byte)Ball.Poke;
        pk.ResetCalculatedValues();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>
    /// Le Pokémon de la 8G que redevient ce Pokémon de la 7G, de Let's Go, de la 9G ou d'un autre jeu de la 8G (<paramref name="current"/>), comme
    /// <see cref="RestoreGen7(PK6, TransferMemory)"/> : il retrouve sa nature et sa menthe, son facteur Gigamax, son niveau
    /// Dynamax, sa Ball, ses rubans et ses marques, ses niveaux d'effort et son traceur HOME ; son entraînement ultime de la 7G
    /// s'ajoute au sien. Venu de Let's Go, qui n'a pas de concours, il garde les siens. Un Dialga ou un Palkia Originel ne
    /// reprend cette forme que dans Légendes Arceus (<paramref name="to"/>), comme les formes qu'on y change sans objet tenu.
    /// </summary>
    public static PKM RestoreGen8(PKM current, TransferMemory memory, SaveFile to)
    {
        var pk = Read(memory);
        var before = pk.Clone();
        var evolved = Evolve(pk, current);
        var form = current.Format >= 8 ? Gen9Transfer.FormIn(current, to) : Gen5Transfer.HeldForm(current, 8);
        if (!evolved && (form != 0 || !(pk is PA8 && to is SAV8LA && ChangesFormWithoutItem(pk))))
            pk.Form = form;
        RegainOnSwitch(pk, before, current, evolved, memory);
        if (evolved && pk is PA8 legends)
        {
            legends.ResetHeight();
            legends.ResetWeight();
        }
        pk.ResetPartyStats();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>
    /// Le Pokémon d'Écarlate / Violet que redevient ce Pokémon de la 7G, de Let's Go ou de la 8G (<paramref name="current"/>), comme <see cref="RestoreGen8"/> :
    /// il retrouve son type Téracristal, son talent, sa Ball et son lieu de capture, avec ce qu'il a gagné ou changé en 8G. Une forme
    /// que son objet tenu donnait (Dialga Originel) attend cet objet, rendu au sac à l'aller. Monté de niveau, il obéit jusqu'à son
    /// nouveau niveau, comme à chaque arrivée par HOME.
    /// </summary>
    public static PK9 RestoreGen9(PKM current, TransferMemory memory)
    {
        var pk = new PK9(memory.Data.ToArray());
        var before = pk.Clone();
        var evolved = Evolve(pk, current);
        pk.Form = Gen9Transfer.HeldForm(current, 9);
        RegainOnSwitch(pk, before, current, evolved, memory);
        if (pk.CurrentLevel > before.CurrentLevel)
            pk.ObedienceLevel = pk.CurrentLevel;
        pk.HeightScalar = pk.Scale; // comme HOME : sans cela, PKHeX juge illégal un Pokémon d'Écarlate qui en revient
        pk.ResetPartyStats();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>
    /// <see cref="RegainWithFriendships"/> d'un Pokémon qui redevient celui de la 8G ou de la 9G qu'il était (<paramref name="before"/>) :
    /// de Let's Go, qui n'a pas de concours, il garde les siens ; l'entraînement ultime de la 7G s'ajoute au sien ; de la 8G ou de la
    /// 9G, ce que HOME garde (<see cref="KeepWhatChanged"/>). Un talent d'une autre forme (Giratina) devient celui du même emplacement.
    /// </summary>
    private static void RegainOnSwitch(PKM pk, PKM before, PKM current, bool evolved, TransferMemory memory)
    {
        if (current is IContestStatsReadOnly contests)
            contests.CopyContestStatsTo((IContestStats)pk);
        RegainWithFriendships(pk, current, evolved, memory);
        KeepOldEvs(pk, before, current);
        ((IHyperTrain)pk).HyperTrainFlags |= ((IHyperTrain)current).HyperTrainFlags;
        if (current.Format >= 8)
            KeepWhatChanged(pk, current);
        Gen9Transfer.KeepAbilitySlot(pk);
    }

    /// <summary>
    /// Ce que tous les jeux de la 8G et de la 9G changent, et que HOME garde de l'un à l'autre : la menthe, l'entraînement ultime, les
    /// marquages, et l'emplacement du talent (Pilule et Patch Talent ; le même emplacement garde le talent du souvenir).
    /// </summary>
    private static void KeepWhatChanged(PKM pk, PKM current)
    {
        pk.StatAlignment = current.StatAlignment;
        ((IHyperTrain)pk).HyperTrainFlags = ((IHyperTrain)current).HyperTrainFlags;
        ((IAppliedMarkings7)pk).MarkingValue = ((IAppliedMarkings7)current).MarkingValue;
        if (pk.AbilityNumber != current.AbilityNumber)
            pk.RefreshAbility(current.AbilityNumber >> 1); // 1, 2 ou 4 (caché) : premier, second ou troisième talent
    }

    /// <summary>Formes que Légendes Arceus change sans objet tenu, alors qu'en 7G il en faut un (ou qu'elles n'y existent pas).</summary>
    private static bool ChangesFormWithoutItem(PKM pk) =>
        (Species)pk.Species is Species.Dialga or Species.Palkia or Species.Giratina or Species.Arceus;

    /// <summary>Donne au Pokémon d'un souvenir l'espèce et la forme qu'il a prises depuis, et le talent du même emplacement ; false s'il n'a pas évolué.</summary>
    private static bool Evolve(PKM pk, PKM current)
    {
        if (pk.Species == current.Species)
            return false;
        var slot = pk.AbilityNumber >> 1; // 1, 2 ou 4 (caché) : premier, second ou troisième talent
        pk.Species = current.Species;
        pk.Form = current.Form; // avant le talent, qui en dépend (Raichu d'Alola)
        pk.RefreshAbility(slot);
        return true;
    }

    /// <summary>Pikachu normal de la 6G : il a peut-être laissé un costume en quittant Rubis Oméga / Saphir Alpha.</summary>
    private static bool LeftItsCostume(PKM pk) => pk is PK6 { Species: (ushort)Species.Pikachu, Form: 0 };

    /// <summary>Le jeu connaît les Pikachu Cosplay.</summary>
    internal static bool HasCostumes(SaveFile to) => to is SAV6AO;

    /// <summary>
    /// D'un jeu de la 6G à l'autre : un Pikachu Cosplay qui va dans X / Y quitte son costume, et un Pikachu normal qui revient dans
    /// Rubis Oméga / Saphir Alpha remet celui que le site a gardé. De même en 4G et en 5G pour les formes de Platine et de Noire 2 /
    /// Blanche 2 (<see cref="InFormOf"/>). Une copie ; le Pokémon lui-même si rien ne change.
    /// </summary>
    public static PKM Dress(PKM pk, SaveFile to, PokemonPast past)
    {
        if (pk is PK4 or PK5)
            return InFormOf(pk, to, past);
        if (pk is PK6 pk6 && !HasCostumes(to))
            return Gen6Transfer.WithoutCostume(pk6);
        if (!LeftItsCostume(pk) || !HasCostumes(to) || past.KeptOf(6) is not { } kept)
            return pk;
        var dressed = pk.Clone();
        dressed.Form = Read(kept).Form;
        return dressed;
    }

    /// <summary>
    /// Entre jeux de la 4G, ou de la 5G : la forme normale si le jeu n'a pas celle du Pokémon (Motisma d'une machine de Platine dans
    /// Diamant, Boréas Totémique de Noire 2 dans Noire), que le site garde et lui rend dans un jeu qui l'a (choix de l'utilisateur, 2026-12-22).
    /// </summary>
    private static PKM InFormOf(PKM pk, SaveFile to, PokemonPast past)
    {
        IPersonalTable latest = pk is PK4 ? PersonalTable.Pt : PersonalTable.B2W2; // une forme d'aucun jeu reste refusée
        var special = (Gen5Transfer.IsPlatinumForm(pk.Species, pk.Form) || Gen6Transfer.IsBlack2Form(pk.Species, pk.Form))
            && !Gen6Transfer.IsFusedKyurem(pk.Species, pk.Form) && latest.IsPresentInGame(pk.Species, pk.Form);
        var form = special && !to.Personal.IsPresentInGame(pk.Species, pk.Form) ? (byte)0 : pk.Form;
        if (past.Form is { } kept && to.Personal.IsPresentInGame(pk.Species, kept))
            form = kept;
        if (form == pk.Form)
            return pk;
        var changed = pk.Clone();
        SetForm(changed, form);
        return changed;
    }

    /// <summary>
    /// Ce que la montée en 6G avait fait perdre à ce Pokémon né avant elle, qui redescend en 5G (<paramref name="arrived"/>) :
    /// éclat de N, vedette du Pokéwood, talent que l'espèce n'a pas (Téméraire des Bargantua à motif bleu de Noire et Blanche, que
    /// la 6G corrige), et les rubans de concours et de combat, dont la 6G ne garde que le nombre.
    /// </summary>
    public static void RestoreBeforeGen6(PK5 arrived, PokemonPast past)
    {
        foreach (var kept in (past.Kept ?? []).Where(m => m.Generation < 6).Select(Read))
        {
            AddRibbons(arrived, kept);
            if (kept is not PK5 gen5)
                continue;
            (arrived.NSparkle, arrived.PokeStarFame) = (gen5.NSparkle, gen5.PokeStarFame);
            if (gen5.Species == arrived.Species && gen5.Form == arrived.Form && gen5.PersonalInfo.GetIndexOfAbility(gen5.Ability) < 0)
                arrived.Ability = gen5.Ability;
        }
    }

    /// <summary>
    /// Rend à <paramref name="pk"/>, tiré de son souvenir, ce que le Pokémon a gagné depuis dans une génération plus ancienne
    /// (<paramref name="current"/>) : expérience, EV, attaques et PP Plus, bonheur, Pokérus, rubans, et son nom s'il a changé.
    /// </summary>
    private static void Regain(PKM pk, PKM current, bool evolved, TransferMemory memory)
    {
        pk.EXP = current.EXP;
        pk.HeldItem = 0;
        pk.CurrentFriendship = current.CurrentFriendship;
        pk.PokerusStrain = current.PokerusStrain;
        pk.PokerusDays = current.PokerusDays;
        if (current.Nickname != memory.Nickname || (evolved && !pk.IsNicknamed))
            Rename(pk, current);
        Gen4Transfer.CopyEvs(current, pk);
        AddRibbons(pk, current);
        pk.SetMoves([current.Move1, current.Move2, current.Move3, current.Move4]);
        (pk.Move1_PPUps, pk.Move2_PPUps, pk.Move3_PPUps, pk.Move4_PPUps) = (current.Move1_PPUps, current.Move2_PPUps, current.Move3_PPUps, current.Move4_PPUps);
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
    }

    /// <summary>Le nom qu'il porte maintenant : son surnom, ou le nom de l'espèce dans sa langue s'il n'en a plus.</summary>
    private static void Rename(PKM pk, PKM current)
    {
        pk.IsNicknamed = current.IsNicknamed;
        pk.Nickname = current.IsNicknamed ? Gen2Transfer.TargetText(pk, current.Nickname) : SpeciesName.GetSpeciesNameGeneration(current.Species, pk.Language, pk.Format);
    }

    /// <summary>
    /// Ajoute à <paramref name="pk"/> (4G, 5G ou 6G) les rubans de <paramref name="from"/> que sa génération connaît ; depuis la
    /// 3G, la conversion de PKHeX vers la 4G sait changer ses compteurs de concours en rubans, et vers la 6G, ces rubans en
    /// nombres (le plus grand des deux reste).
    /// </summary>
    internal static void AddRibbons(PKM pk, PKM from)
    {
        var owner = from switch
        {
            PK3 => EntityConverter.ConvertToType(from, typeof(PK4), out _),
            PK5 when pk is PK6 => EntityConverter.ConvertToType(from, typeof(PK6), out _),
            _ => from,
        };
        if (owner is null)
            return;
        foreach (var name in PKHeX.Core.RibbonInfo.GetRibbonInfo(owner).Where(r => r.HasRibbon || r.RibbonCount > 0).Select(r => r.Name))
        {
            var ribbon = pk.GetType().GetProperty(name);
            if (ribbon?.PropertyType == typeof(bool))
                ribbon.SetValue(pk, true);
            else if (ribbon?.GetValue(pk) is byte count)
                ribbon.SetValue(pk, Math.Max(count, (byte)owner.GetType().GetProperty(name)!.GetValue(owner)!));
        }
    }

    /// <summary>Ce Pokémon a un ruban que la 3G ne connaît pas (Sinnoh, Super Concours…), pour la confirmation.</summary>
    public static bool HasGen4Ribbons(PKM pk) => PKHeX.Core.RibbonInfo.GetRibbonInfo(pk)
        .Exists(r => r.HasRibbon && !r.Name.StartsWith("RibbonG3", StringComparison.Ordinal) && typeof(PK3).GetProperty(r.Name) is null);

    /// <summary>
    /// Ce Pokémon a un ruban ou une marque que le format de <paramref name="arrived"/> ne connaît pas (Maître de Galar, Hisui, marque
    /// du Soir ; en 6G, Champion d'Alola aussi), pour la confirmation.
    /// </summary>
    public static bool LosesRibbons(PKM pk, PKM arrived) => PKHeX.Core.RibbonInfo.GetRibbonInfo(pk)
        .Exists(r => (r.HasRibbon || r.RibbonCount > 0) && arrived.GetType().GetProperty(r.Name) is null);

    /// <summary>
    /// Écrit et consomme les souvenirs des Pokémon qui viennent de changer de format, dans la transaction de l'appelant, avant
    /// <see cref="Gen3Memories.RecordAsync"/> (qui supprime le souvenir de la 3G d'un Pokémon de la Game Boy).
    /// <paramref name="ownerId"/> : le compte à qui sont ces Pokémon.
    /// </summary>
    public static async Task RecordAsync(ApplicationDbContext db, string ownerId, IEnumerable<(PKM Source, PKM Arrived)> moves, DateTime now)
    {
        var mine = new OwnerMemories(db, ownerId);
        foreach (var (source, arrived) in moves)
        {
            var gameBoy = await TakeGameBoyAsync(mine, source, arrived);
            await ((source, arrived) switch
            {
                (PK4 pk4, { Format: <= 3 }) => DescendAsync(mine, pk4, arrived, now),
                (PK5 pk5, { Format: <= 4 }) => DescendAsync(mine, pk5, arrived, now),
                (PK6 pk6, { Format: <= 5 }) => DescendAsync(mine, pk6, arrived, now),
                (PK7 or PB7, { Format: <= 6 }) => DescendFromGen7Async(mine, source, arrived, now),
                (PK7 pk7, PB7 letsGo) => EnterLetsGoAsync(mine, pk7, letsGo, now),
                (PB7 letsGo, PK7 pk7) => EnterSunAsync(mine, letsGo, pk7, now),
                (PK8 or PB8 or PA8 or PK9, { Format: <= 7 }) => DescendFromGen8Async(mine, source, arrived, now),
                (PK8 or PB8 or PA8 or PK9, PK8 or PB8 or PA8 or PK9) when source.GetType() != arrived.GetType() => EnterSwitchGameAsync(mine, source, arrived, now),
                (PK4 or PK5, PK4 or PK5) when source.Format == arrived.Format => KeepFormAsync(mine, source, arrived, now),
                (PK6, PK6) when Gen6Transfer.IsCosplayPikachu(arrived) => DeleteAsync(mine, PokemonFingerprint.Of(source), 6), // il a remis son costume
                (PK6 pk6, PK6) when Gen6Transfer.IsCosplayPikachu(pk6) => WriteAsync(mine, pk6, arrived, now), // il a quitté son costume
                _ when arrived.Format >= 4 && arrived.Format > source.Format => ClimbAsync(mine, source, arrived, now),
                _ => Task.CompletedTask,
            });
            if (gameBoy is not null)
                await PutGameBoyAsync(mine, gameBoy, source, arrived, now);
        }
    }

    /// <summary>
    /// Le Pokémon de la 2G que le site doit garder (<see cref="GameBoy"/>) : lui-même s'il monte en 3G ou plus loin (de la 1G, avec ce que la 2G
    /// et la 3G lui rendraient), ou celui de son souvenir, repris (supprimé), s'il redescend sur Game Boy ; null sinon.
    /// </summary>
    private static async Task<PK2?> TakeGameBoyAsync(OwnerMemories mine, PKM source, PKM arrived)
    {
        if ((source is GBPKM) == (arrived is GBPKM))
            return null;
        var fingerprint = PokemonFingerprint.Of(source);
        var kept = await FindAsync(mine, (fingerprint, GameBoy));
        await DeleteAsync(mine, fingerprint, GameBoy);
        return source switch
        {
            PK1 pk1 => InGen2(pk1, await Gen2Memories.OfAsync(mine.Db, mine.OwnerId, source), await Gen3Memories.OfAsync(mine.Db, mine.OwnerId, source)),
            PK2 pk2 => pk2,
            _ => kept is null ? null : ReadGameBoy(kept),
        };
    }

    /// <summary>
    /// Le Pokémon de la 1G passé par le Time Capsule, avec le bonheur, le Pokérus et les données de capture que le site lui a gardés. L'objet
    /// que le Time Capsule tire du taux de capture n'y est pas (en 1G, il ne tenait rien).
    /// </summary>
    internal static PK2 InGen2(PK1 pk, Gen2Memory? gen2, Gen3Memory? gen3)
    {
        var timeCapsule = pk.ConvertToPK2();
        timeCapsule.HeldItem = 0;
        Gen3Memories.RestoreInGen2(timeCapsule, gen3); // venu de la 3G : son bonheur et son Pokérus de la 3G
        Gen2Memories.Restore(timeCapsule, gen2); // puis ceux de la 2G, plus récents
        return timeCapsule;
    }

    /// <summary>
    /// Range ce Pokémon de la Game Boy sous l'empreinte qu'il a maintenant ; arrivé en 1G, ses données de capture l'attendent aussi pour son
    /// retour en 2G (<see cref="Gen2Memories"/>).
    /// </summary>
    private static async Task PutGameBoyAsync(OwnerMemories mine, PK2 gameBoy, PKM source, PKM arrived, DateTime now)
    {
        await WriteAsync(mine, gameBoy, arrived, now);
        if (arrived is not PK1 || gameBoy.CaughtData == 0)
            return;
        gameBoy.CurrentFriendship = source.CurrentFriendship;
        (gameBoy.PokerusStrain, gameBoy.PokerusDays) = (source.PokerusStrain, source.PokerusDays);
        await Gen2Memories.WriteAsync(mine.Db, mine.OwnerId, gameBoy, arrived, now);
    }

    /// <summary>
    /// D'un jeu de la 4G, ou de la 5G, à l'autre : il laisse sa forme (<see cref="InFormOf"/>), ou il l'a retrouvée. Celle du souvenir de la
    /// génération suivante, s'il en est descendu, a servi aussi : il y remontera sous la forme qu'il aura alors.
    /// </summary>
    private static async Task KeepFormAsync(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        if (IsFormToKeep(source) && arrived.Form == 0)
        {
            await WriteAsync(mine, source, arrived, now);
            return;
        }
        if (source.Form != 0 || !IsFormToKeep(arrived))
            return;
        var fingerprint = PokemonFingerprint.Of(source);
        await DeleteAsync(mine, fingerprint, source.Format);
        if (await FindAsync(mine, (fingerprint, source.Format + 1)) is not { } next || Read(next) is not { Form: not 0 } newer)
            return;
        SetForm(newer, 0);
        await mine.Rows.Where(m => m.Fingerprint == fingerprint && m.Generation == next.Generation)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Data, BankService.StoredData(newer)));
    }

    /// <summary>Un Pokémon monté en 4G ou plus loin : chaque étape, de celle d'où il part, ou qu'il redevient, jusqu'à l'arrivée.</summary>
    private static async Task ClimbAsync(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        var gen3 = await Gen3Of(mine, source);
        var gen4 = source as PK4 ?? (gen3 is null ? null : await Gen4Of(mine, gen3));
        var gen5 = source as PK5 ?? (gen4 is null ? null : await Gen5Of(mine, gen4));
        var gen6 = source as PK6 ?? (gen5 is null ? null : await Gen6Of(mine, gen5)); // lus avant d'être consommés
        var gen7 = arrived.Format >= 8 ? await Gen7Of(mine, source, gen6) : null;
        if (gen3 is not null)
            await ClimbFromGen3Async(mine, gen3, arrived, now);
        if (gen4 is not null && arrived.Format >= 5)
            await ClimbFromGen4Async(mine, gen4, arrived, now);
        if (gen5 is not null && arrived.Format >= 6)
            await ClimbFromGen5Async(mine, gen5, arrived, now);
        if (gen6 is not null && arrived.Format >= 7)
            await ClimbFromGen6Async(mine, gen6, arrived, now);
        if (gen7 is not null)
            await ClimbFromGen7Async(mine, gen7, arrived, now);
    }

    /// <summary>
    /// D'un jeu de la 8G ou de la 9G à un autre : il laisse son souvenir, et celui de ce jeu-là a servi. Le PID ne change pas : ceux
    /// des autres jeux l'attendent sous la même empreinte.
    /// </summary>
    private static async Task EnterSwitchGameAsync(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        await DeleteAsync(mine, PokemonFingerprint.Of(source), GenerationOf(arrived));
        await WriteAsync(mine, source, arrived, now);
    }

    /// <summary>
    /// D'Ultra-Soleil vers Let's Go : il est redevenu celui de Let's Go, s'il en venait (souvenir supprimé), et laisse celui de la
    /// 7G, qu'il retrouvera en y revenant.
    /// </summary>
    private static async Task EnterLetsGoAsync(OwnerMemories mine, PK7 source, PB7 arrived, DateTime now)
    {
        await DeleteAsync(mine, PokemonFingerprint.Of(source), LetsGo);
        await WriteAsync(mine, source, arrived, now);
    }

    /// <summary>
    /// De Let's Go vers Soleil à Ultra-Lune : il est redevenu celui de la 7G, s'il en venait (souvenir supprimé ; celui de la 6G,
    /// qu'il a pu redevenir comme par Pokémon Bank, reste : il le retrouvera en 6G), et laisse celui de Let's Go (bonbons, taille,
    /// poids), qu'il retrouvera en y revenant. Le PID ne change pas.
    /// </summary>
    private static async Task EnterSunAsync(OwnerMemories mine, PB7 source, PK7 arrived, DateTime now)
    {
        await DeleteAsync(mine, PokemonFingerprint.Of(source), 7);
        await WriteAsync(mine, source, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 8G ou de la 9G descendu en 7G ou dans Let's Go : il laisse son souvenir (ceux des autres jeux restent), et celui de la 7G,
    /// ou de Let's Go, a servi. L'autre attend. Le PID ne change pas. Plus bas, le Pokémon de la 7G par lequel il est passé
    /// (<see cref="Gen8Transfer.Stage"/>) descend à son tour, comme s'il s'y était arrêté.
    /// </summary>
    private static async Task DescendFromGen8Async(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        var gen7 = arrived.Format == 7 ? arrived : Gen8Transfer.Stage(source, new PokemonPast(Kept: await mine.Rows
            .Where(m => m.Fingerprint == fingerprint && (m.Generation == 6 || m.Generation == 7)).ToListAsync()));
        await DeleteAsync(mine, fingerprint, GenerationOf(gen7));
        await WriteAsync(mine, source, gen7, now);
        if (arrived.Format <= 6)
            await DescendFromGen7Async(mine, gen7, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 7G (<paramref name="gen7"/>), ou de Let's Go, monté en 8G ou plus loin : il y a retrouvé son souvenir de ce
    /// jeu, s'il en avait un (supprimé ; ceux des autres jeux de la 8G et de la 9G attendent), et laisse celui de la 7G, qu'il redeviendra en y redescendant.
    /// </summary>
    private static async Task ClimbFromGen7Async(OwnerMemories mine, PKM gen7, PKM arrived, DateTime now)
    {
        if (arrived is PK8 or PB8 or PA8 or PK9)
            await DeleteAsync(mine, PokemonFingerprint.Of(gen7), GenerationOf(arrived));
        if (gen7.Version != GameVersion.Any) // pas une étape : né en 8G, il n'a jamais été en 7G
            await WriteAsync(mine, gen7, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 7G descendu en 6G : il laisse son souvenir sous l'empreinte qu'il y a, et celui de la 6G a servi, sauf le
    /// costume d'un Pikachu qui attend encore (arrivé dans X / Y, ou plus bas). Celui de Let's Go attend aussi. Plus bas, le
    /// Pokémon de la 6G par lequel il est passé (<see cref="Gen7Transfer.Stage"/>) descend à son tour, comme s'il s'y était arrêté.
    /// </summary>
    private static async Task DescendFromGen7Async(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        if (source is PB7)
            source = WithWhatWaits(source, arrived.Format, new PokemonPast(Ball: RealBall(fingerprint, await mine.Rows.Where(m => m.Fingerprint == fingerprint).ToListAsync())));
        var oldest = UsesOlder(source) ? 3 : 6;
        var older = await mine.Rows.Where(m => m.Fingerprint == fingerprint && m.Generation >= oldest && m.Generation <= 6)
            .OrderByDescending(m => m.Generation).ToListAsync();
        var gen6 = arrived as PK6 ?? Gen7Transfer.Stage(source, new PokemonPast(Kept: older));
        var waiting = LeftItsCostume(gen6) && await FindAsync(mine, (fingerprint, 6)) is { } memory && Gen6Transfer.IsCosplayPikachu(Read(memory));
        if (!waiting)
            await DeleteAsync(mine, fingerprint, 6);
        await WriteAsync(mine, source, gen6, now);
        if (arrived.Format <= 5)
            await DescendAsync(mine, gen6, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 6G descendu : il laisse son souvenir sous l'empreinte qu'il a en 5G, et celui de la 5G a servi. Ceux de la
    /// 3G et de la 4G, s'il en est monté, suivent son empreinte. Un Pikachu dont le costume attend encore le garde. Plus bas, le
    /// Pokémon de la 5G par lequel il est passé (<see cref="Gen6Transfer.Stage"/>) descend à son tour, comme s'il s'y était arrêté.
    /// </summary>
    private static async Task DescendAsync(OwnerMemories mine, PK6 source, PKM arrived, DateTime now)
    {
        var before = PokemonFingerprint.Of(source);
        List<TransferMemory> older = !Gen6Transfer.BornBefore(source) ? [] : await mine.Rows.Where(m => m.Fingerprint == before && m.Generation >= 3 && m.Generation < 6).ToListAsync();
        var gen5 = arrived as PK5 ?? Gen6Transfer.Stage(source, new PokemonPast(Kept: older));
        var after = PokemonFingerprint.Of(gen5);
        source = await WithItsCostumeAsync(mine, source);
        await DeleteAsync(mine, before, 5);
        await DeleteAsync(mine, before, 6);
        await FollowAsync(mine, before, after, 6); // celui de la 7G reste sous l'empreinte de la 6G
        await WriteAsync(mine, source, gen5, now);
        if (arrived.Format <= 4)
            await DescendAsync(mine, gen5, arrived, now);
    }

    /// <summary>Le Pokémon de la 6G à retenir : un Pikachu dont le costume attend encore (<see cref="LeftItsCostume"/>) le garde dans son souvenir.</summary>
    private static async Task<PK6> WithItsCostumeAsync(OwnerMemories mine, PK6 pk)
    {
        if (!LeftItsCostume(pk) || await FindAsync(mine, (PokemonFingerprint.Of(pk), 6)) is not { } costume)
            return pk;
        var dressed = pk.Clone();
        dressed.Form = Read(costume).Form;
        return dressed;
    }

    /// <summary>
    /// Un Pokémon de la 5G descendu : il laisse son souvenir sous l'empreinte qu'il a en 4G, et celui de la 4G a servi. Plus
    /// bas, le Pokémon de la 4G par lequel il est passé (<see cref="Gen5Transfer.Stage"/>) descend à son tour, comme s'il s'y
    /// était arrêté.
    /// </summary>
    private static async Task DescendAsync(OwnerMemories mine, PK5 source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        var gen4 = arrived as PK4 ?? Gen5Transfer.Stage(source, Gen5Transfer.BornBefore(source) ? await FindAsync(mine, (fingerprint, 4)) : null);
        await DeleteAsync(mine, fingerprint, 4);
        await FollowAsync(mine, fingerprint, PokemonFingerprint.Of(gen4), 4); // une menthe de la 8G change son PID en 4G
        await WriteAsync(mine, source, gen4, now);
        if (arrived.Format <= 3)
            await DescendAsync(mine, gen4, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 4G descendu : il laisse son souvenir sous l'empreinte qu'il a en 3G, et celui de la 3G a servi. Plus
    /// bas que la 3G, le Pokémon de la 3G par lequel il est passé (<see cref="Gen4Transfer.Stage"/>) est retenu aussi, comme
    /// s'il s'y était arrêté : les deux souvenirs s'enchaînent au retour.
    /// </summary>
    private static async Task DescendAsync(OwnerMemories mine, PK4 source, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(source);
        var gen3 = arrived as PK3 ?? Gen4Transfer.Stage(source, await FindAsync(mine, (fingerprint, 3)));
        await DeleteAsync(mine, fingerprint, 3);
        await FollowAsync(mine, fingerprint, PokemonFingerprint.Of(gen3), 3); // la lettre d'un Zarbi change son PID en 3G
        await WriteAsync(mine, source, gen3, now);
        if (arrived is GBPKM)
            await Gen3Memories.WriteAsync(mine.Db, mine.OwnerId, gen3, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 3G (<paramref name="gen3"/>) monté en 4G ou plus loin : il y a retrouvé son souvenir de la 4G, s'il en
    /// avait un (supprimé) ; s'il est né en 3G, il y laisse son lieu et son niveau de capture.
    /// </summary>
    private static async Task ClimbFromGen3Async(OwnerMemories mine, PK3 gen3, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(gen3);
        var restored = await FindAsync(mine, (fingerprint, 4));
        if (restored is not null)
            await DeleteAsync(mine, fingerprint, 4);
        if (restored is null || new PK4(restored.Data.ToArray()).Gen3)
            await WriteAsync(mine, gen3, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 4G (<paramref name="gen4"/>) monté en 5G ou plus loin : il y a retrouvé son souvenir de la 5G, s'il en
    /// avait un (supprimé). Il laisse dans tous les cas celui de la 4G : son lieu de capture s'il y est né, et l'empreinte
    /// qu'il y avait, pour reconnaître une vieille copie (<see cref="CurrentOfAsync"/>).
    /// </summary>
    private static async Task ClimbFromGen4Async(OwnerMemories mine, PK4 gen4, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(gen4);
        await DeleteAsync(mine, fingerprint, 4); // sa forme laissée dans Diamant / Perle
        await DeleteAsync(mine, fingerprint, 5);
        await WriteAsync(mine, gen4, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 5G (<paramref name="gen5"/>) monté en 6G ou plus loin : il y a retrouvé son souvenir de la 6G, s'il en
    /// avait un (supprimé, sauf celui d'un Pikachu Cosplay arrivé ailleurs que dans Rubis Oméga / Saphir Alpha, qui attend son
    /// costume). Il laisse celui de la 5G : ce que la 6G perd (<see cref="RestoreBeforeGen6"/>), et l'empreinte qu'il y avait.
    /// </summary>
    private static async Task ClimbFromGen5Async(OwnerMemories mine, PK5 gen5, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(gen5);
        var gen6 = await FindAsync(mine, (fingerprint, 6)) is { } memory ? Read(memory) : null;
        await DeleteAsync(mine, fingerprint, 5); // sa forme laissée dans Noire / Blanche
        await DeleteAsync(mine, fingerprint, 6);
        if (gen6 is not null && Gen6Transfer.IsCosplayPikachu(gen6) && arrived.Species == gen6.Species && !Gen6Transfer.IsCosplayPikachu(arrived))
            await WriteAsync(mine, gen6, arrived, now);
        await WriteAsync(mine, gen5, arrived, now);
    }

    /// <summary>
    /// Un Pokémon de la 6G (<paramref name="gen6"/>) monté en 7G ou plus loin : il y a retrouvé son souvenir de la 7G, ou de
    /// Let's Go, s'il en avait un (supprimé). De Let's Go dans Soleil à Ultra-Lune, ou l'inverse, l'autre souvenir attend. Il laisse
    /// celui de la 6G (costume, ce que la 7G ne note plus).
    /// </summary>
    private static async Task ClimbFromGen6Async(OwnerMemories mine, PK6 gen6, PKM arrived, DateTime now)
    {
        var fingerprint = PokemonFingerprint.Of(gen6);
        var fromSun = await FindAsync(mine, (fingerprint, 7)) is not null;
        if (arrived is not PB7)
            await DeleteAsync(mine, fingerprint, 7);
        if (arrived is PB7 || (arrived.Format >= 8 && !fromSun))
            await DeleteAsync(mine, fingerprint, LetsGo);
        if (gen6.Version != GameVersion.Any) // pas une étape : né en 7G, il n'a jamais été en 6G
            await WriteAsync(mine, await WithItsCostumeAsync(mine, gen6), arrived, now);
    }

    /// <summary>
    /// Le Pokémon de la 7G qui monte plus loin : lui-même (<paramref name="source"/>), ou celui que redevient en montant ce
    /// Pokémon de la 6G (<paramref name="gen6"/>), de Soleil à Ultra-Lune, sinon de Let's Go ; null s'il n'y est jamais allé.
    /// </summary>
    private static async Task<PKM?> Gen7Of(OwnerMemories mine, PKM source, PK6? gen6)
    {
        if (source is PK7 or PB7)
            return source;
        if (gen6 is null)
            return null;
        var fingerprint = PokemonFingerprint.Of(gen6);
        return (await FindAsync(mine, (fingerprint, 7)) ?? await FindAsync(mine, (fingerprint, LetsGo))) is { } memory ? Read(memory) : null;
    }

    /// <summary>Le Pokémon de la 6G que redevient ce Pokémon de la 5G en montant ; null s'il n'y est jamais allé.</summary>
    private static async Task<PK6?> Gen6Of(OwnerMemories mine, PK5 gen5) =>
        await FindAsync(mine, (PokemonFingerprint.Of(gen5), 6)) is { } memory ? new PK6(memory.Data.ToArray()) : null;

    /// <summary>Le Pokémon de la 5G que redevient ce Pokémon de la 4G en montant ; null s'il n'y est jamais allé.</summary>
    private static async Task<PK5?> Gen5Of(OwnerMemories mine, PK4 gen4) =>
        await FindAsync(mine, (PokemonFingerprint.Of(gen4), 5)) is { } memory ? new PK5(memory.Data.ToArray()) : null;

    /// <summary>Le Pokémon de la 4G que redevient ce Pokémon de la 3G en montant ; null s'il n'y est jamais allé.</summary>
    private static async Task<PK4?> Gen4Of(OwnerMemories mine, PK3 gen3) =>
        await FindAsync(mine, (PokemonFingerprint.Of(gen3), 4)) is { } memory ? new PK4(memory.Data.ToArray()) : null;

    /// <summary>Le Pokémon de la 3G qui monte : lui-même, ou celui que redevient un Pokémon de la Game Boy ; null sinon.</summary>
    private static async Task<PK3?> Gen3Of(OwnerMemories mine, PKM source) => source switch
    {
        PK3 pk3 => pk3,
        GBPKM => await Gen3Memories.OfAsync(mine.Db, mine.OwnerId, source) is { } memory ? new PK3(memory.Data.ToArray()) : null,
        _ => null,
    };

    private static async Task WriteAsync(OwnerMemories mine, PKM source, PKM arrived, DateTime now)
    {
        var (fingerprint, generation, data) = (PokemonFingerprint.Of(arrived), GenerationOf(source), BankService.StoredData(source));
        await mine.Db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO TransferMemories (OwnerId, Fingerprint, Generation, Data, Nickname, RecordedAt)
            VALUES ({mine.OwnerId}, {fingerprint}, {generation}, {data}, {arrived.Nickname}, {now})
            ON CONFLICT (OwnerId, Fingerprint, Generation) DO UPDATE SET Data = excluded.Data, Nickname = excluded.Nickname, RecordedAt = excluded.RecordedAt
            """);
    }

    /// <summary>Les souvenirs d'avant cette génération suivent le Pokémon dont le PID vient de changer.</summary>
    private static async Task FollowAsync(OwnerMemories mine, string before, string after, int generation)
    {
        if (before != after)
            await mine.Db.Database.ExecuteSqlInterpolatedAsync($"UPDATE OR REPLACE TransferMemories SET Fingerprint = {after} WHERE OwnerId = {mine.OwnerId} AND Fingerprint = {before} AND Generation < {generation}");
    }

    private static Task<int> DeleteAsync(OwnerMemories mine, string fingerprint, int generation) =>
        mine.Rows.Where(m => m.Fingerprint == fingerprint && m.Generation == generation).ExecuteDeleteAsync();

    private static Task<TransferMemory?> FindAsync(OwnerMemories mine, (string Fingerprint, int Generation) key) =>
        mine.Rows.FirstOrDefaultAsync(m => m.Fingerprint == key.Fingerprint && m.Generation == key.Generation);

    /// <summary>
    /// Souvenirs des Pokémon de ce compte (stockage interne et sauvegardes stockées), par empreinte et génération, avec ceux
    /// du Pokémon de la 3G que redeviendra un Pokémon de la Game Boy (<paramref name="gen3"/>), et ceux des étapes suivantes.
    /// </summary>
    public static async Task<Dictionary<(string, int), TransferMemory>> OfOwnerAsync(ApplicationDbContext db, string ownerId, IEnumerable<Gen3Memory> gen3)
    {
        var mine = new OwnerMemories(db, ownerId);
        var rows = await mine.Rows
            .Where(m => db.BankPokemon.Any(p => p.OwnerId == ownerId && p.Fingerprint == m.Fingerprint)
                || db.GtsPokemon.Any(g => g.OwnerId == ownerId && g.Fingerprint == m.Fingerprint))
            .ToListAsync();
        return await WithNextStepsAsync(mine, rows, gen3.Select(Gen3Fingerprint));
    }

    /// <summary>
    /// Ces souvenirs, ceux de ces empreintes, et ceux des Pokémon qu'ils gardent, de proche en proche (5G → 4G → 3G : celui de
    /// la 5G est sous l'empreinte de la 4G).
    /// </summary>
    internal static async Task<Dictionary<(string, int), TransferMemory>> WithNextStepsAsync(OwnerMemories mine, List<TransferMemory> rows, IEnumerable<string> fingerprints)
    {
        Dictionary<(string, int), TransferMemory> found = [];
        HashSet<string> seen = [.. rows.Select(m => m.Fingerprint)];
        var next = fingerprints.ToList();
        while (true)
        {
            foreach (var row in rows)
                found[(row.Fingerprint, row.Generation)] = row;
            next.AddRange(rows.Select(m => PokemonFingerprint.Of(Read(m))));
            var wanted = next.Where(seen.Add).ToList();
            if (wanted.Count == 0)
                return found;
            next = [];
            rows = await mine.Rows.Where(m => wanted.Contains(m.Fingerprint)).ToListAsync();
        }
    }

    /// <summary>Tout ce que le site sait du passé de ce Pokémon de ce compte pour aller dans ce jeu (<see cref="PastFor"/>), pour la GTS.</summary>
    public static async Task<PokemonPast> PastOfAsync(ApplicationDbContext db, string ownerId, PKM pk, SaveFile to)
    {
        var known = new PokemonPast(await PokemonOrigins.OfAsync(db, pk), await Gen2Memories.OfAsync(db, ownerId, pk), await Gen3Memories.OfAsync(db, ownerId, pk));
        List<string> starts = [PokemonFingerprint.Of(pk)];
        if (known.Gen3 is { } gen3)
            starts.Add(Gen3Fingerprint(gen3));
        return PastFor(pk, to, known, await WithNextStepsAsync(new(db, ownerId), [], starts));
    }

    /// <summary>
    /// Empreintes actuelles des Pokémon du compte qui avaient l'une de ces empreintes (<paramref name="former"/>) avant un
    /// transfert qui a changé leur PID (6G → 5G, pour garder le sexe ; 5G → 4G, la nature ; de même un Zarbi vers la 3G, ou un Pokémon parti en 2G
    /// ou en 1G), à l'aller comme au retour : une vieille copie de leur sauvegarde d'avant ne doit pas les faire revenir
    /// (<see cref="PokemonFingerprint.FindAsync"/>).
    /// </summary>
    public static async Task<List<string>> CurrentOfAsync(ApplicationDbContext db, string ownerId, IEnumerable<string> former)
    {
        var gen3 = await Gen3Memories.OfOwnerAsync(db, ownerId);
        var kept = await OfOwnerAsync(db, ownerId, gen3.Values);
        var steps = gen3.Select(m => (Before: Gen3Fingerprint(m.Value), After: m.Key))
            .Concat(kept.Values.Select(m => (Before: PokemonFingerprint.Of(Read(m)), After: m.Fingerprint)))
            .Where(s => s.Before != s.After).ToLookup(s => s.Before, s => s.After);
        HashSet<string> seen = [.. former];
        Queue<string> todo = new(seen);
        List<string> current = [];
        while (todo.TryDequeue(out var fingerprint))
        {
            foreach (var after in steps[fingerprint].Where(seen.Add))
            {
                current.Add(after);
                todo.Enqueue(after);
            }
        }
        return current;
    }

    /// <summary>
    /// Empreintes que ce Pokémon a eues dans ce compte : la sienne, et celles d'avant les transferts dont le site garde le souvenir
    /// (l'inverse de <see cref="CurrentOfAsync"/>).
    /// </summary>
    public static async Task<List<string>> PrintsOfAsync(ApplicationDbContext db, string ownerId, PKM pk)
    {
        var current = PokemonFingerprint.Of(pk);
        List<string> prints = await Gen3Memories.OfAsync(db, ownerId, pk) is { } gen3 ? [current, Gen3Fingerprint(gen3)] : [current];
        var kept = await WithNextStepsAsync(new(db, ownerId), [], prints);
        return [.. prints.Concat(kept.Values.Select(m => PokemonFingerprint.Of(Read(m)))).Distinct()];
    }
}

/// <summary>Les souvenirs de <see cref="TransferMemories"/> d'un seul compte : une lecture ou un effacement passe par <see cref="Rows"/>, jamais par la table entière.</summary>
internal sealed record OwnerMemories(ApplicationDbContext Db, string OwnerId)
{
    public IQueryable<TransferMemory> Rows => Db.TransferMemories.AsNoTracking().Where(m => m.OwnerId == OwnerId);
}

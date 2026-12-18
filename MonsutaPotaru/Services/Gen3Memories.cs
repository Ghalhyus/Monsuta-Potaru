using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Souvenir de la 3e génération (<see cref="Gen3Memory"/>, choix de l'utilisateur, 2026-12-18 : « tout rendu ») : un
/// Pokémon de la 3G parti en 2G (ou en 1G) y perd son PID, sa nature, son talent, ses IV, ses EV, sa Ball, ses rubans, son lieu de
/// capture, sa langue, son ID secret et son jeu d'origine (la 2G n'a aucune case pour eux). Le site garde le Pokémon de la
/// 3G entier à son arrivée en 2G (transfert, retrait, GTS), sous son empreinte de la 2G, et le lui rend quand il quitte
/// la 2G (ou la 1G, où l'empreinte est la même) vers la 3G ou plus loin (<see cref="Restore"/>) : la ligne est alors
/// supprimée. Un nouvel envoi en 2G la remplace.
/// </summary>
public static class Gen3Memories
{
    /// <summary>Le souvenir de ce Pokémon de la 3G (<paramref name="source"/>), arrivé en 2G (<paramref name="arrived"/>).</summary>
    public static Gen3Memory Of(PK3 source, PKM arrived) => new()
    {
        Fingerprint = PokemonFingerprint.Of(arrived),
        Data = BankService.StoredData(source),
        Nickname = arrived.Nickname,
    };

    /// <summary>
    /// Le Pokémon de la 3G que redevient ce Pokémon de la 2G (<paramref name="current"/>) : celui du souvenir, avec ce qu'il a
    /// gagné en 2G (espèce s'il a évolué, expérience, attaques et PP Plus, bonheur, Pokérus, et son surnom s'il a été
    /// renommé). L'objet tenu est posé ensuite (<see cref="GenerationTransfer.Complete"/>).
    /// </summary>
    public static PK3 Restore(PK2 current, Gen3Memory memory)
    {
        var pk = new PK3(memory.Data.ToArray())
        {
            Species = current.Species,
            EXP = current.EXP,
            HeldItem = 0,
            OriginalTrainerFriendship = current.CurrentFriendship,
            PokerusStrain = current.PokerusStrain,
            PokerusDays = current.PokerusDays,
        };
        if (current.Nickname != memory.Nickname)
        {
            // En 3G, « surnommé » se lit sur le nom lui-même : le décider avant de l'écrire.
            var nicknamed = SpeciesName.IsNicknamedAnyLanguage(current.Species, current.Nickname, EntityContext.Gen2);
            pk.IsNicknamed = nicknamed;
            pk.Nickname = nicknamed ? Gen2Transfer.TargetText(pk, current.Nickname) : SpeciesName.GetSpeciesNameGeneration(current.Species, pk.Language, 3);
        }
        else if (!pk.IsNicknamed)
        {
            pk.Nickname = SpeciesName.GetSpeciesNameGeneration(current.Species, pk.Language, 3); // a évolué en 2G
        }
        pk.SetMoves([current.Move1, current.Move2, current.Move3, current.Move4]);
        pk.Move1_PPUps = current.Move1_PPUps;
        pk.Move2_PPUps = current.Move2_PPUps;
        pk.Move3_PPUps = current.Move3_PPUps;
        pk.Move4_PPUps = current.Move4_PPUps;
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>
    /// Escale en 2G d'un Pokémon venu de la 3G par la 1G (choix de l'utilisateur, 2026-12-18) : il y retrouve le bonheur et
    /// le Pokérus de son souvenir, que la 1G a perdus ; le reste attend son retour en 3G. Rien sans souvenir.
    /// </summary>
    public static void RestoreInGen2(PK2 pk, Gen3Memory? memory)
    {
        if (memory is null)
            return;
        var gen3 = new PK3(memory.Data.ToArray());
        pk.CurrentFriendship = gen3.OriginalTrainerFriendship;
        pk.PokerusStrain = gen3.PokerusStrain;
        pk.PokerusDays = gen3.PokerusDays;
    }

    /// <summary>Nature et talent (index PKHeX) du Pokémon de la 3G gardé dans ce souvenir : ceux qu'il retrouvera.</summary>
    public static (byte Nature, int Ability) Traits(Gen3Memory memory)
    {
        var gen3 = new PK3(memory.Data.ToArray());
        return ((byte)gen3.Nature, gen3.Ability);
    }

    /// <summary>
    /// Nature et talent des filtres de « Ma collection » (<see cref="PokemonTraits.Fill"/>) pour les Pokémon de la 1G ou de
    /// la 2G qui ont un souvenir de la 3G : ceux qu'ils retrouveront, pas la nature qu'un transfert sans souvenir tirerait
    /// de leur expérience (bug signalé le 2026-12-18). Sur des lignes pas encore enregistrées, avant <c>SaveChanges</c>.
    /// </summary>
    public static async Task ApplyTraitsAsync(ApplicationDbContext db, IReadOnlyCollection<BankPokemon> entries)
    {
        var fingerprints = entries.Select(e => e.Fingerprint).OfType<string>()
            .Where(f => f.StartsWith(PokemonFingerprint.GameBoyPrefix, StringComparison.Ordinal)).Distinct().ToList();
        if (fingerprints.Count == 0)
            return;
        var memories = await db.Gen3Memories.AsNoTracking().Where(m => fingerprints.Contains(m.Fingerprint)).ToDictionaryAsync(m => m.Fingerprint);
        foreach (var entry in entries)
        {
            if (entry.Fingerprint is { } fingerprint && memories.TryGetValue(fingerprint, out var memory))
                (entry.Nature, entry.Ability) = Traits(memory);
        }
    }

    /// <summary>
    /// Corrige au démarrage la nature et le talent des Pokémon enregistrés avant <see cref="ApplyTraitsAsync"/> qui ont un
    /// souvenir de la 3G (rien à faire ensuite).
    /// </summary>
    public static async Task FillTraitsAsync(ApplicationDbContext db)
    {
        foreach (var memory in await db.Gen3Memories.AsNoTracking().ToListAsync())
        {
            var (nature, ability) = Traits(memory);
            await db.BankPokemon.Where(p => p.Fingerprint == memory.Fingerprint && (p.Nature != nature || p.Ability != ability))
                .ExecuteUpdateAsync(u => u.SetProperty(p => p.Nature, nature).SetProperty(p => p.Ability, ability));
        }
    }

    /// <summary>Ce qu'un Pokémon reprend de son souvenir en 2G, pour la confirmation : « bonheur (180), Pokérus ».</summary>
    public static string DescribeInGen2(Gen3Memory memory)
    {
        var gen3 = new PK3(memory.Data.ToArray());
        return gen3.PokerusState != 0 ? $"bonheur ({gen3.OriginalTrainerFriendship}), Pokérus" : $"bonheur ({gen3.OriginalTrainerFriendship})";
    }

    /// <summary>
    /// Retient ou consomme les souvenirs des Pokémon qui viennent de changer de format, dans la transaction de l'appelant :
    /// un Pokémon de la 3G arrivé en 2G ou en 1G laisse le sien (remplace l'ancien) ; un Pokémon de la 1G ou de la 2G arrivé dans un
    /// format plus récent a retrouvé le sien (<see cref="Restore"/>), supprimé.
    /// </summary>
    public static async Task RecordAsync(ApplicationDbContext db, IEnumerable<(PKM Source, PKM Arrived)> moves, DateTime now)
    {
        foreach (var (source, arrived) in moves)
        {
            if (source is PK3 pk3 && arrived is GBPKM)
            {
                var m = Of(pk3, arrived);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO Gen3Memories (Fingerprint, Data, Nickname, RecordedAt) VALUES ({m.Fingerprint}, {m.Data}, {m.Nickname}, {now})
                    ON CONFLICT (Fingerprint) DO UPDATE SET Data = excluded.Data, Nickname = excluded.Nickname, RecordedAt = excluded.RecordedAt
                    """);
            }
            else if (source is GBPKM && arrived.Format >= 3)
            {
                var fingerprint = PokemonFingerprint.Of(source);
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM Gen3Memories WHERE Fingerprint = {fingerprint}");
            }
        }
    }

    /// <summary>
    /// Souvenirs des Pokémon de la 1re et de la 2e génération de ce compte (stockage interne et sauvegardes stockées), par
    /// empreinte : pour les transferts et retraits de « Transfert ».
    /// </summary>
    public static async Task<Dictionary<string, Gen3Memory>> OfOwnerAsync(ApplicationDbContext db, string ownerId)
    {
        var rows = await (
                from p in db.BankPokemon.AsNoTracking()
                where p.OwnerId == ownerId && p.Fingerprint!.StartsWith(PokemonFingerprint.GameBoyPrefix)
                join m in db.Gen3Memories.AsNoTracking() on p.Fingerprint equals m.Fingerprint
                select m)
            .ToListAsync();
        return rows.DistinctBy(m => m.Fingerprint).ToDictionary(m => m.Fingerprint);
    }

    /// <summary>Souvenir de ce Pokémon de la 1G ou de la 2G (null : aucun), pour la GTS.</summary>
    public static async Task<Gen3Memory?> OfAsync(ApplicationDbContext db, PKM pk)
    {
        if (pk is not GBPKM)
            return null;
        var fingerprint = PokemonFingerprint.Of(pk);
        return await db.Gen3Memories.AsNoTracking().FirstOrDefaultAsync(m => m.Fingerprint == fingerprint);
    }
}

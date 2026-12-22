using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Les souvenirs des Pokémon qui changent de génération (<see cref="Gen2Memories"/>, <see cref="Gen3Memories"/>,
/// <see cref="TransferMemories"/>) sont ceux du compte : un Pokémon fabriqué avec la même empreinte chez un autre joueur ne les lit,
/// ne les remplace et ne les efface pas. Un échange ou la GTS les transmet avec le Pokémon.
/// </summary>
public sealed class TransferMemoryOwnerTests : IDisposable
{
    private const ushort Snorlax = 143;
    private const uint SachasPid = 0x12345678, OndinesPid = 0x12345691; // une autre nature, mêmes IV : même empreinte en 2G

    private readonly TestDatabase _db = new("sacha", "ondine");

    public void Dispose() => _db.Dispose();

    private static PK3 Gen3Snorlax(uint pid)
    {
        var pk = new PK3
        {
            Species = Snorlax, PID = pid, Language = (int)LanguageID.French, TID16 = 4321, SID16 = 1234, OriginalTrainerName = "SACHA",
            Version = GameVersion.FR, Ball = (byte)Ball.Great, MetLocation = 101, MetLevel = 20, Move1 = 33, OriginalTrainerFriendship = 180,
        };
        pk.SetIVs([20, 31, 9, 17, 25, 3]);
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Snorlax, (int)LanguageID.French, 3);
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Une sauvegarde de ce joueur (son numéro de dresseur la distingue de celle d'un autre), avec ce Pokémon dans la boîte 1.</summary>
    private static byte[] Save(string file, ushort trainerId, PKM? pk = null)
    {
        var sav = SwitchSaves.Old(file);
        sav.TID16 = trainerId;
        if (pk is not null)
            sav.SetBoxSlotAtIndex(pk, 0, 0);
        return SwitchSaves.File(sav);
    }

    private async Task StoreAsync(string owner, string file, byte[] data)
    {
        var result = await _db.StoredSaves().AddAsync(owner, file, data);
        Assert.True(result.Ok, result.Message);
    }

    /// <summary>Transfère le Ronflex de cette sauvegarde dans l'autre, enregistre, et le rend tel qu'il y est arrivé.</summary>
    private async Task<PKM> TransferAsync(string owner, string from, string to)
    {
        var session = new SaveSession();
        Assert.Null(await _db.Bank().OpenAsync(owner, _db.StoredSaveId(owner, from), session));
        Assert.Null(await _db.Bank().OpenTargetAsync(owner, _db.StoredSaveId(owner, to), session));
        var (box, slot) = (from b in Enumerable.Range(0, session.Save!.BoxCount)
                           from s in Enumerable.Range(0, session.Save.BoxSlotCount)
                           where session.GetSlot(b, s) is { Species: Snorlax, TID16: 4321 }
                           select (b, s)).Single();
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!.Clone();
        await _db.Bank().CommitAsync(owner, session);
        return arrived;
    }

    private Task<PKM> DownAsync(string owner) => TransferAsync(owner, "rouge-feu.sav", "argent.sav");

    private Task<PKM> UpAsync(string owner) => TransferAsync(owner, "argent.sav", "rouge-feu.sav");

    [Fact]
    public async Task APokemonWithTheSameFingerprint_InAnotherAccount_DoesNotReplaceTheMemory()
    {
        await StoreAsync("sacha", "rouge-feu.sav", Save("rouge-feu.sav", 1, Gen3Snorlax(SachasPid)));
        await StoreAsync("sacha", "argent.sav", Save("argent.sav", 1));
        await StoreAsync("ondine", "rouge-feu.sav", Save("rouge-feu.sav", 2, Gen3Snorlax(OndinesPid)));
        await StoreAsync("ondine", "argent.sav", Save("argent.sav", 2));

        var hers = await DownAsync("sacha");
        var copy = await DownAsync("ondine");
        Assert.Equal(PokemonFingerprint.Of(hers), PokemonFingerprint.Of(copy));

        Assert.Equal(SachasPid, (await UpAsync("sacha")).PID);
        Assert.Equal(OndinesPid, (await UpAsync("ondine")).PID); // et le retour de Sacha n'a pas effacé le sien
    }

    [Fact]
    public async Task APokemonMadeWithTheSameFingerprint_DoesNotReadTheMemory_NorConsumeIt()
    {
        await StoreAsync("sacha", "rouge-feu.sav", Save("rouge-feu.sav", 1, Gen3Snorlax(SachasPid)));
        await StoreAsync("sacha", "argent.sav", Save("argent.sav", 1));
        var inSilver = await DownAsync("sacha");
        await StoreAsync("ondine", "argent.sav", Save("argent.sav", 2, inSilver));
        await StoreAsync("ondine", "rouge-feu.sav", Save("rouge-feu.sav", 2));

        Assert.NotEqual(SachasPid, (await UpAsync("ondine")).PID);
        Assert.Equal(SachasPid, (await UpAsync("sacha")).PID);
    }

    /// <summary>Un ami échange le Pokémon descendu en 2G : chez l'autre joueur, il redevient lui-même en remontant.</summary>
    [Fact]
    public async Task ATrade_GivesTheMemoryWithThePokemon()
    {
        await StoreAsync("sacha", "rouge-feu.sav", Save("rouge-feu.sav", 1, Gen3Snorlax(SachasPid)));
        await StoreAsync("sacha", "argent.sav", Save("argent.sav", 1));
        await StoreAsync("ondine", "argent.sav", Save("argent.sav", 2, new PK2 { Species = 25, CurrentLevel = 10, Move1 = 33, OriginalTrainerName = "ONDINE", TID16 = 77 }));
        await StoreAsync("ondine", "rouge-feu.sav", Save("rouge-feu.sav", 2));
        await DownAsync("sacha");
        await using (var db = _db.NewContext())
        {
            db.Friendships.AddRange(new Friendship { UserId = "sacha", FriendId = "ondine", Since = DateTime.UtcNow },
                new Friendship { UserId = "ondine", FriendId = "sacha", Since = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var trades = _db.Trades();
        var (sachas, ondines) = (_db.StoredSaveId("sacha", "argent.sav"), _db.StoredSaveId("ondine", "argent.sav"));
        var snorlax = (await trades.CandidatesAsync("sacha", sachas, "ondine", ondines)).Single(c => c.Species == Snorlax && c.Location.StartsWith("Boîte", StringComparison.Ordinal));
        var pikachu = (await trades.CandidatesAsync("ondine", ondines, "sacha", sachas)).First(c => c.Species == 25);
        var outcome = await trades.ExecuteAsync(new TradeSide("sacha", sachas, snorlax), new TradeSide("ondine", ondines, pikachu));
        Assert.True(outcome.Ok, outcome.FirstMessage);

        Assert.Equal(SachasPid, (await UpAsync("ondine")).PID);
    }

    private static Gen2Memory Gen2(string owner, string print, int friendship = 1) => new() { OwnerId = owner, Fingerprint = print, Friendship = friendship };

    private async Task AddToBankAsync(string owner, PKM pk)
    {
        await using var db = _db.NewContext();
        db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), pk, owner, DateTime.UtcNow));
        await db.SaveChangesAsync();
    }

    /// <summary>Un receveur qui a déjà un Pokémon de la même empreinte garde ses souvenirs ; sinon, ceux du donneur remplacent ses restes.</summary>
    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 100)]
    public async Task AGift_DoesNotReplaceTheMemoryOfAPokemonTheReceiverHas(bool hasTwin, int expected)
    {
        var pk = new PK1 { Species = Snorlax, CurrentLevel = 30, TID16 = 7, OriginalTrainerName = "LUDO", DV16 = 0x1234 };
        var print = PokemonFingerprint.Of(pk);
        if (hasTwin)
            await AddToBankAsync("ondine", pk);
        await using var db = _db.NewContext();
        db.Gen2Memories.AddRange(Gen2("sacha", print, 100), Gen2("ondine", print, 200));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await PokemonGifts.GiveAsync(db, pk, "sacha", "ondine", DateTime.UtcNow);

        var memory = Assert.Single(await db.Gen2Memories.AsNoTracking().ToListAsync());
        Assert.Equal(("ondine", expected), (memory.OwnerId, memory.Friendship));
    }

    /// <summary>
    /// Les souvenirs d'avant, sans compte : chaque compte qui a le Pokémon reçoit les siens, avec ceux des étapes suivantes (2G → 3G →
    /// 4G) ; ceux que personne n'a plus ne reviennent à personne, même à un Pokémon fabriqué ensuite.
    /// </summary>
    [Fact]
    public async Task AtStartup_TheOldMemories_GoToTheAccountsThatHaveThePokemon()
    {
        var gen3 = Gen3Snorlax(SachasPid);
        var inSilver = new PK2 { Species = Snorlax, CurrentLevel = 30, TID16 = 4321, OriginalTrainerName = "SACHA", DV16 = 0x4321 };
        var lost = new PK1 { Species = 25, CurrentLevel = 5, TID16 = 9, OriginalTrainerName = "PERDU", DV16 = 0x1111 };
        var gen4 = new PK4 { Species = Snorlax, PID = SachasPid, TID16 = 4321, SID16 = 1234 };
        await AddToBankAsync("sacha", inSilver);
        await using (var db = _db.NewContext())
        {
            db.AddRange(Gen2("", PokemonFingerprint.Of(inSilver)), Gen2("", PokemonFingerprint.Of(lost)), Gen3Memories.Of(gen3, inSilver),
                new TransferMemory { Fingerprint = PokemonFingerprint.Of(gen3), Generation = 4, Data = BankService.StoredData(gen4) });
            await db.SaveChangesAsync();
        }

        await using (var db = _db.NewContext())
            await MemoryOwners.FillAsync(db);
        await AddToBankAsync("ondine", lost);
        await using (var db = _db.NewContext())
        {
            await MemoryOwners.FillAsync(db); // au démarrage suivant
            Assert.Equal([("?", PokemonFingerprint.Of(lost)), ("sacha", PokemonFingerprint.Of(inSilver))],
                (await db.Gen2Memories.ToListAsync()).Select(m => (m.OwnerId, m.Fingerprint)).Order());
            Assert.Equal("sacha", Assert.Single(await db.Gen3Memories.ToListAsync()).OwnerId);
            Assert.Equal("sacha", Assert.Single(await db.TransferMemories.ToListAsync()).OwnerId);
            Assert.Null(await Gen2Memories.OfAsync(db, "ondine", lost));

            await MemoryOwners.ForgetAsync(db, "sacha"); // compte supprimé
            Assert.Equal("?", Assert.Single(await db.Gen2Memories.AsNoTracking().ToListAsync()).OwnerId);
            Assert.False(await db.Gen3Memories.AnyAsync() || await db.TransferMemories.AnyAsync());
        }
    }
}

using System.Buffers.Binary;
using System.Reflection;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Sauvegardes Switch fabriquées pour les tests (pas de vraie sauvegarde Écarlate / Violet, Épée / Bouclier ni Légendes
/// Arceus : une Switch non modifiée ne les donne pas). Les sauvegardes vides de PKHeX (<c>new SAV9SV()</c>...) ne sont pas
/// reconnues une fois écrites : leurs blocs n'ont pas de type, et PKHeX ne reconnaît que les tailles exactes des vraies
/// versions du jeu. On type donc chaque bloc d'après sa taille, et un bloc de bourrage (clé inconnue du jeu) amène le
/// fichier à une de ces tailles. Diamant Étincelant / Perle Scintillante, de taille fixe, n'en a pas besoin.
/// <para>
/// Pour les transferts depuis la 6e et la 7e génération : Let's Go et Soleil (vides, avec les repères que SaveUtil cherche)
/// et les vraies sauvegardes Y, Rubis Oméga et Ultra-Soleil de l'utilisateur (une sauvegarde 3DS vide de PKHeX n'est
/// reconnue qu'avec son pied « BEEF »).
/// </para>
/// Fiche : <c>docs/claude/tests.md</c>, « Sauvegardes Switch fabriquées ».
/// </summary>
internal static class SwitchSaves
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    // Constructeurs internes de PKHeX (26.10.18) : un bloc avec ses données, ou un booléen sans données.
    private static readonly ConstructorInfo WithData =
        typeof(SCBlock).GetConstructor(Any, [typeof(uint), typeof(SCTypeCode), typeof(Memory<byte>)])!; // NOSONAR : PKHeX ne publie pas ce constructeur
    private static readonly ConstructorInfo WithoutData =
        typeof(SCBlock).GetConstructor(Any, [typeof(uint), typeof(SCTypeCode)])!; // NOSONAR : PKHeX ne publie pas ce constructeur

    /// <summary>Clé du bloc de bourrage (« MONS »), inconnue des jeux.</summary>
    private const uint PaddingKey = 0x4D4F4E53;

    /// <summary>Langue du jeu d'Écarlate / Violet : le seul bloc de 4 octets signé (KGameLanguage).</summary>
    private const uint ScarletLanguageKey = 0x25839373;

    /// <summary>Tailles de fichier de vraies versions (<c>SaveUtil.SIZE_G9_…</c>, <c>SIZE_G8SWSH_3</c>, <c>SIZE_G8LA_1</c>).</summary>
    private const int ScarletSize = 4_435_300, SwordSize = 1_603_249, ArceusSize = 1_289_478;

    /// <summary>Sauvegarde Écarlate (ou Violet) vide, reconnue par PKHeX, au dresseur donné.</summary>
    internal static SaveFile Scarlet(string ot = "Ghal", ushort tid = 12345, GameVersion version = GameVersion.SL) =>
        Trainer(Make(new SAV9SV(), ScarletSize, b => b.Key == ScarletLanguageKey ? SCTypeCode.Int32 : null), version, ot, tid);

    /// <summary>Sauvegarde Épée (ou Bouclier) vide, reconnue par PKHeX.</summary>
    internal static SaveFile Sword(string ot = "Ghal", ushort tid = 12345, GameVersion version = GameVersion.SW) =>
        Trainer(Make(new SAV8SWSH(), SwordSize), version, ot, tid);

    /// <summary>Sauvegarde Légendes Arceus vide, reconnue par PKHeX.</summary>
    internal static SaveFile Arceus(string ot = "Ghal", ushort tid = 12345) =>
        Trainer(Make(new SAV8LA(), ArceusSize), GameVersion.PLA, ot, tid);

    /// <summary>Sauvegarde Diamant Étincelant (ou Perle Scintillante) vide : PKHeX la reconnaît telle quelle.</summary>
    internal static SaveFile BrilliantDiamond(string ot = "Ghal", ushort tid = 12345, GameVersion version = GameVersion.BD) =>
        Trainer(new SAV8BS(), version, ot, tid);

    /// <summary>
    /// Let's Go Pikachu (ou Évoli) vide, reconnue par PKHeX : une sauvegarde vide n'a pas les repères que SaveUtil cherche
    /// (pied « BEEF », numéro de bloc 0x13), on les écrit (comme <c>LivingDexServiceTests.LetsGoWith</c>). Les pointeurs de
    /// l'équipe (7 nombres de 16 bits : 6 membres et le partenaire) sont lus à zéro : la 1re case de la boîte 1 serait
    /// protégée comme membre de l'équipe ; ils sont mis à « case vide » (1001).
    /// </summary>
    internal static SaveFile LetsGo(string ot = "Ghal", ushort tid = 12345, GameVersion version = GameVersion.GP)
    {
        var data = Trainer(new SAV7b(), version, ot, tid).Write().ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xB8800 - 0x1F0), 0x42454546);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0xB8800 - 0x200 + 0xB0), 0x13);
        Assert.True(SaveUtil.TryGetSaveFile(data, out var first, "lets-go.sav"), "Sauvegarde Let's Go non reconnue.");
        var party = ((SAV7b)first!).Blocks.Storage.Data;
        for (var i = 0; i < 7; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(party[(i * 2)..], EmptyPartySlot);
        Assert.True(SaveUtil.TryGetSaveFile(first.Write().ToArray(), out var sav, "lets-go.sav"), "Sauvegarde Let's Go non reconnue.");
        Assert.False(sav!.IsBoxSlotOverwriteProtected(0, 0), "Équipe Let's Go mal vidée.");
        return sav;
    }

    /// <summary>Pointeur d'équipe de Let's Go vers aucune case (<c>PokeListHeader</c>, PKHeX 26.10.18).</summary>
    private const ushort EmptyPartySlot = 1001;

    /// <summary>
    /// Soleil (ou Lune) vide, reconnue par PKHeX : une sauvegarde 3DS vide n'a pas le pied « BEEF » de son bloc d'en-têtes,
    /// que SaveUtil cherche 0x1F0 octets avant la fin ; on l'écrit (comme <see cref="LetsGo"/>).
    /// </summary>
    internal static SaveFile Sun(string ot = "Ghal", ushort tid = 12345, GameVersion version = GameVersion.SN)
    {
        // Console d'Europe, pays France (comme la vraie Ultra-Soleil) : sinon ses Pokémon sont GeoHardwareInvalid
        var sun = new SAV7SM { ConsoleRegion = 2, Country = 77 };
        var data = Trainer(sun, version, ot, tid).Write().ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(data.Length - 0x1F0), 0x42454546);
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav, "soleil.sav"), "Sauvegarde Soleil non reconnue.");
        Assert.False(sav!.IsBoxSlotOverwriteProtected(0, 0), "Équipe de Soleil mal vidée.");
        return sav;
    }

    /// <summary>
    /// La vraie sauvegarde Ultra-Soleil de l'utilisateur (<c>Sauvegardes/ultra-soleil.sav</c>, dresseur Ghal), relue à
    /// chaque appel. Ses propres Pokémon sont jugés illégaux par PKHeX (région de la console : Amériques, pays : France) ;
    /// <see cref="Legal"/> en fabrique de légaux.
    /// </summary>
    internal static SaveFile UltraSun() => Real("ultra-soleil.sav");

    /// <summary>La vraie sauvegarde Y de l'utilisateur (<c>Sauvegardes/y.sav</c>) : ses Pokémon sont légaux.</summary>
    internal static SaveFile Y() => Real("y.sav");

    /// <summary>
    /// La vraie sauvegarde Rubis Oméga de l'utilisateur (<c>Sauvegardes/rubis-omega.sav</c>) : ses Pokémon sont jugés
    /// illégaux par PKHeX (région de la console : Amériques, pays : France), et la case 21 de la boîte 1 a un Pikachu Cosplay.
    /// </summary>
    internal static SaveFile OmegaRuby() => Real("rubis-omega.sav");

    /// <summary>La vraie sauvegarde Noire de l'utilisateur (<c>Sauvegardes/noir.sav</c>) : ses 81 Pokémon sont légaux.</summary>
    internal static SaveFile Black() => Real("noir.sav");

    /// <summary>La vraie sauvegarde Noire 2 de l'utilisateur (<c>Sauvegardes/noire-2.sav</c>) : ses 66 Pokémon sont légaux.</summary>
    internal static SaveFile Black2() => Real("noire-2.sav");

    /// <summary>
    /// Une vraie sauvegarde de la 1re à la 4e génération (<c>Sauvegardes/rouge.sav</c>, <c>bleu.sav</c> : Rouge / Bleu ;
    /// <c>argent.sav</c> : Or / Argent ; <c>rubis.sav</c> : Rubis / Saphir, boîtes vides ; <c>rouge-feu.sav</c>,
    /// <c>vert-feuille.sav</c> : Rouge Feu ; <c>perle.sav</c> : Diamant / Perle ; <c>heartgold.sav</c>, <c>soulsilver.sav</c>).
    /// </summary>
    internal static SaveFile Old(string file) => Real(file);

    /// <summary>Une vraie sauvegarde 3DS de <c>Sauvegardes</c>, relue à chaque appel.</summary>
    private static SaveFile Real(string file)
    {
        var data = System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav, file));
        return sav!;
    }

    /// <summary>Le fichier de la sauvegarde, relu par PKHeX pour vérifier qu'il est reconnu.</summary>
    internal static byte[] File(SaveFile sav)
    {
        var data = sav.Write().ToArray();
        Assert.True(SaveUtil.TryGetSaveFile(data.ToArray(), out _), "Sauvegarde fabriquée non reconnue par PKHeX.");
        return data;
    }

    /// <summary>
    /// Pokémon légal pour PKHeX, attrapé dans le jeu de <paramref name="sav"/> par son dresseur (première rencontre
    /// trouvée, hors cadeaux d'événement).
    /// </summary>
    internal static PKM Legal(SaveFile sav, ushort species, byte form = 0)
    {
        var blank = sav.BlankPKM;
        blank.Species = species;
        blank.Form = form;
        var encounter = EncounterMovesetGenerator.GenerateEncounters(blank, sav, ReadOnlyMemory<ushort>.Empty, sav.Version)
            .First(e => e.Species == species && e.Form == form && e is not MysteryGift);
        var pk = encounter.ConvertToPKM(sav);
        if (pk is PK6 or PK7)
            ((IGeoTrack)pk).ConsoleRegion = 2; // Europe, avec le pays de la sauvegarde (France) : sinon GeoHardwareInvalid
        pk.RefreshChecksum();
        Assert.True(new LegalityAnalysis(pk).Valid, $"Pokémon de départ illégal : {species} ({string.Join(", ", Illegalities(pk))}).");
        return pk;
    }

    /// <summary>Ce que PKHeX reproche au Pokémon (vide s'il est légal).</summary>
    internal static List<string> Illegalities(PKM pk) =>
        [.. new LegalityAnalysis(pk).Results.Where(r => !r.Valid).Select(r => $"{r.Identifier}:{r.Result}")];

    private static SaveFile Trainer(SaveFile sav, GameVersion version, string ot, ushort tid)
    {
        sav.Version = version;
        sav.OT = ot;
        sav.TID16 = tid;
        sav.SID16 = 54321;
        sav.Language = (int)LanguageID.French;
        sav.Gender = 0;
        // Équipes de combat lues à zéro : la 1re case de la boîte 1 serait protégée comme membre d'une équipe.
        var teams = sav switch { SAV8SWSH sword => sword.Blocks.TeamIndexes, SAV9SV scarlet => scarlet.Blocks.TeamIndexes, _ => null };
        teams?.ClearBattleTeams();
        teams?.SaveBattleTeams();
        return sav;
    }

    /// <summary>Blocs de la sauvegarde vide typés d'après leur taille, plus le bourrage jusqu'à <paramref name="size"/>.</summary>
    private static SaveFile Make(SaveFile blank, int size, Func<SCBlock, SCTypeCode?>? special = null)
    {
        var blocks = ((ISCBlockArray)blank).AllBlocks
            .Select(b => Block(b.Key, special?.Invoke(b) ?? TypeOf(b), b.Data.ToArray())).ToList();
        var bare = SwishCrypto.Encrypt(blocks).Length;
        // Ce qu'un bloc ajoute en plus de ses données (clé, type, longueur), mesuré sur un bloc de 16 octets.
        var overhead = SwishCrypto.Encrypt(WithPadding(blocks, 16)).Length - bare - 16;
        var data = SwishCrypto.Encrypt(WithPadding(blocks, size - bare - overhead));
        return SaveUtil.TryGetSaveFile(data, out var sav) ? sav : throw new InvalidOperationException("Sauvegarde fabriquée non reconnue.");
    }

    private static List<SCBlock> WithPadding(List<SCBlock> blocks, int length) =>
        [.. blocks.Append(Block(PaddingKey, SCTypeCode.Object, new byte[length])).OrderBy(b => b.Key)];

    private static SCTypeCode TypeOf(SCBlock b) => b.Data.Length switch
    {
        0 => SCTypeCode.Bool1,
        1 => SCTypeCode.Byte,
        2 => SCTypeCode.UInt16,
        4 => SCTypeCode.UInt32,
        8 => SCTypeCode.UInt64,
        _ => SCTypeCode.Object,
    };

    private static SCBlock Block(uint key, SCTypeCode type, byte[] data) => type is SCTypeCode.Bool1 or SCTypeCode.Bool2
        ? (SCBlock)WithoutData.Invoke([key, type])
        : (SCBlock)WithData.Invoke([key, type, new Memory<byte>(data)]);
}

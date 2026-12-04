using Microsoft.Extensions.Logging.Abstractions;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Living dex global : compté sur le stockage interne, modes National (1 025), Complet (les cases Complet de tous les
/// jeux réunies) et Ultime (toutes les formes, femelles, Méga, Gigamax, Charmilly avec ses décorations).
/// </summary>
public sealed class GlobalLivingDexTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly LivingDexService _dex;

    public GlobalLivingDexTests() => _dex = new LivingDexService(_db.Factory, NullLogger<LivingDexService>.Instance);

    public void Dispose() => _db.Dispose();

    private static IReadOnlyList<GlobalSlot> Slots(LivingDexMode mode) => GlobalLivingDex.Slots(mode);

    private static List<string> Names(LivingDexMode mode, ushort species) => Slots(mode).Where(s => s.Species == species).Select(s => s.Name).ToList();

    [Fact]
    public void Modes_AndTheirSlots()
    {
        var game = LivingDexGames.Get(LivingDexGame.Global);
        Assert.Equal([LivingDexMode.National, LivingDexMode.Complete, LivingDexMode.Ultimate], LivingDexGames.Modes(game));
        Assert.DoesNotContain(LivingDexGames.All, g => g.Game == LivingDexGame.Global); // pas parmi les jeux
        Assert.Equal(1025, Slots(LivingDexMode.National).Count);
        Assert.Equal(1284, Slots(LivingDexMode.Complete).Count);
        Assert.Equal(1579, Slots(LivingDexMode.Ultimate).Count);
        foreach (var mode in GlobalLivingDex.Modes)
            Assert.Equal(Slots(mode).Count, Slots(mode).Select(s => s.Name).Distinct().Count()); // chaque case a son nom
        Assert.Equal(("ultime", LivingDexMode.Ultimate, "Ultime"),
            (LivingDexGames.ModeSlug(LivingDexMode.Ultimate), LivingDexGames.ModeFromSlug("ultime"), LivingDexGames.ModeName(LivingDexMode.Ultimate)));
    }

    [Fact]
    public void Complete_GathersTheSlotsOfEveryGame()
    {
        var complete = Slots(LivingDexMode.Complete);
        Assert.Equal(["Prismillon"], Names(LivingDexMode.Complete, 666)); // un seul, n'importe quel motif
        Assert.True(complete.Single(s => s.Species == 666).AnyForm);
        Assert.Equal(["Shaymin", "Shaymin (forme Céleste)"], Names(LivingDexMode.Complete, 492)); // forme exacte (7e), sans Gracidée
        Assert.Equal(4, Names(LivingDexMode.Complete, 386).Count); // Deoxys
        Assert.Equal(["Dracaufeu", "Méga-Dracaufeu X", "Méga-Dracaufeu Y", "Dracaufeu Gigamax"], Names(LivingDexMode.Complete, 6));
        Assert.Equal(["Pikachu", "Pikachu Cosplayeur", "Pikachu Gigamax"], Names(LivingDexMode.Complete, 25));
        Assert.Equal(6, complete.Single(s => s.Name == "Pikachu Cosplayeur").AnyOfKeys!.Count); // n'importe quel costume
        Assert.Equal(9, Names(LivingDexMode.Complete, 869).Count(n => !n.EndsWith("Gigamax"))); // 9 crèmes
        // Sans Légendes Z-A : pas de Méga-Dracolosse (ni de Méga ajoutée par ce jeu).
        Assert.DoesNotContain(complete, s => s.Species == 149 && s.HeldItem != 0);
    }

    [Fact]
    public void Ultimate_HasEveryForm()
    {
        var ultimate = Slots(LivingDexMode.Ultimate);
        var pikachu = Names(LivingDexMode.Ultimate, 25);
        Assert.Contains("Pikachu ♀", pikachu); // femelle différente
        Assert.Contains("Pikachu Rockeur", pikachu); // costumes de Rubis Oméga / Saphir Alpha
        Assert.Contains("Pikachu (casquette Originale)", pikachu); // même numéro (1), autre forme en 7e
        Assert.Contains("Pikachu (casquette Monde)", pikachu);
        Assert.Contains("Pikachu Partenaire", pikachu); // Let's Go
        Assert.Equal(20, Names(LivingDexMode.Ultimate, 666).Count); // chaque motif de Prismillon
        Assert.Equal(64, Names(LivingDexMode.Ultimate, 869).Count); // 9 crèmes × 7 décorations, et le Gigamax
        Assert.Contains("Charmilly (Lait Ruby, Étoile)", Names(LivingDexMode.Ultimate, 869));
        Assert.Equal(["Mistigrix ♂", "Mistigrix ♀"], Names(LivingDexMode.Ultimate, 678));
        Assert.Equal(["Rattatac ♂", "Rattatac ♀", "Rattatac d'Alola", "Rattatac Dominant"], Names(LivingDexMode.Ultimate, 20));
        Assert.Equal(4, Names(LivingDexMode.Ultimate, 718).Count); // Zygarde 50 % et 10 %, avec ou sans Rassemblement ; pas Parfait
        Assert.Equal(19, Names(LivingDexMode.Ultimate, 493).Count); // Arceus : chaque Plaque, Légende ; pas « ??? »

        // Une seule case : Spinda (motifs infinis), Couafarel (coupes en équipe seulement), Koraidon (formes de monture).
        Assert.Equal((1, 1, 1), (Names(LivingDexMode.Ultimate, 327).Count, Names(LivingDexMode.Ultimate, 676).Count, Names(LivingDexMode.Ultimate, 1007).Count));
        Assert.Equal(5, Names(LivingDexMode.Ultimate, 670).Count); // Floette : pas l'Éternelle, jamais distribuée
        Assert.Equal(["Arcanin", "Arcanin de Hisui"], Names(LivingDexMode.Ultimate, 59)); // pas le Roi
        Assert.Equal(["Darumacho", "Darumacho de Galar"], Names(LivingDexMode.Ultimate, 555)); // pas la Transe

        // Formes de combat dues à un objet tenu : un exemplaire de plus qui le tient.
        Assert.Equal((ushort)1103, ultimate.Single(s => s.Name == "Zacian Suprême").HeldItem);
        Assert.Equal((ushort)923, ultimate.Single(s => s.Name == "Ultra-Necrozma").HeldItem);
        Assert.Equal((ushort)620, ultimate.Single(s => s.Name == "Méga-Rayquaza").Move);
        Assert.Equal(2, ultimate.Count(s => s.Species == 849 && s.Gigamax)); // Salarsen : un Gigamax par forme
    }

    [Fact]
    public void Shiny_WithoutWhatWasNeverShiny()
    {
        var national = GlobalLivingDex.Slots(LivingDexMode.National, shiny: true);
        Assert.Equal(1000, national.Count); // 1 025 moins 25 espèces jamais chromatiques
        Assert.DoesNotContain(national, s => s.Species is 494 or 720 or 892 or 1017 or 1025); // Victini, Hoopa, Shifours, Ogerpon, Pêchaminus
        var ultimate = GlobalLivingDex.Slots(LivingDexMode.Ultimate, shiny: true);
        Assert.Equal((1244, 1508), (GlobalLivingDex.Slots(LivingDexMode.Complete, shiny: true).Count, ultimate.Count));
        List<string> Names(ushort species) => ultimate.Where(s => s.Species == species).Select(s => s.Name).ToList();
        var pikachu = Names(25);
        Assert.Equal(["Pikachu ♂", "Pikachu ♀", "Pikachu (casquette Partenaire)", "Pikachu Gigamax"], pikachu); // ni costumes, ni casquettes, ni Partenaire
        Assert.Equal(["Évoli ♂", "Évoli ♀", "Évoli Gigamax"], Names(133));
        Assert.Equal(["Pichu"], Names(172)); // pas Troizépi
        Assert.Equal(["Amphinobi"], Names(658)); // pas Lien Naturel
        Assert.Equal(19, Names(666).Count); // pas le motif Poké Ball
        Assert.Equal(["Ursaking"], Names(901));
        Assert.Equal(["Melmetal"], Names(809)); // pas de Gigamax
        Assert.Equal(["Rattatac ♂", "Rattatac ♀", "Rattatac d'Alola"], Names(20)); // pas le Dominant
        Assert.Contains("Zacian Suprême", Names(888)); // distribué en chromatique
        Assert.DoesNotContain(GlobalLivingDex.Slots(LivingDexMode.Complete, shiny: true), s => s.Name == "Pikachu Cosplayeur");
        Assert.Equal(LivingDexGames.Modes(LivingDexGames.Get(LivingDexGame.GlobalShiny)), GlobalLivingDex.Modes);
        Assert.Equal((1, 632), (GlobalLivingDex.CoverItem(LivingDexGame.Global), GlobalLivingDex.CoverItem(LivingDexGame.GlobalShiny))); // Master Ball, Charme Chroma
    }

    private static GlobalLivingDex.Copy Copy(int id, ushort species, byte form = 0, EntityContext context = EntityContext.Gen9,
        byte gender = 0, int held = 0, byte? sweet = null, bool gigamax = false) =>
        new(id, species, form, context, gender, held, sweet, gigamax, false);

    private static string? Owner(LivingDexMode mode, IReadOnlyList<GlobalLivingDex.Copy> copies, string name)
    {
        var slots = Slots(mode);
        var assigned = GlobalLivingDex.Assign(slots, copies, mode);
        var index = slots.ToList().FindIndex(s => s.Name == name);
        return assigned[index] is { } c ? $"{c.Id}" : null;
    }

    [Fact]
    public void Assign_EachCopyFillsOneSlot_ByTheNameOfItsForm()
    {
        // Méga : l'exemplaire qui tient la gemme ; la case Dracaufeu prend l'autre.
        var charizards = new[] { Copy(1, 6, held: 660), Copy(2, 6) };
        Assert.Equal(("1", "2"), (Owner(LivingDexMode.Complete, charizards, "Méga-Dracaufeu X"), Owner(LivingDexMode.Complete, charizards, "Dracaufeu")));
        Assert.Null(Owner(LivingDexMode.Complete, [Copy(1, 6, held: 660)], "Dracaufeu")); // un seul : il va à la Méga

        // Pikachu 1 : Rockeur en 6e génération, casquette Originale ensuite.
        var rockStar = new[] { Copy(3, 25, 1, EntityContext.Gen6, gender: 1) };
        Assert.Equal("3", Owner(LivingDexMode.Ultimate, rockStar, "Pikachu Rockeur"));
        Assert.Null(Owner(LivingDexMode.Ultimate, rockStar, "Pikachu (casquette Originale)"));
        Assert.Equal("3", Owner(LivingDexMode.Complete, rockStar, "Pikachu Cosplayeur")); // en Complet, n'importe quel costume
        Assert.Equal("4", Owner(LivingDexMode.Ultimate, [Copy(4, 25, 1, EntityContext.Gen7)], "Pikachu (casquette Originale)"));

        // Femelle : sa propre case en Ultime ; en Complet, n'importe quel sexe.
        var female = new[] { Copy(5, 25, gender: 1) };
        Assert.Equal(("5", (string?)null), (Owner(LivingDexMode.Ultimate, female, "Pikachu ♀"), Owner(LivingDexMode.Ultimate, female, "Pikachu ♂")));
        Assert.Equal("5", Owner(LivingDexMode.Complete, female, "Pikachu"));

        // Dominant : sa case en Ultime, celle de sa forme ordinaire en Complet.
        var totem = new[] { Copy(6, 20, 2, EntityContext.Gen7) };
        Assert.Equal(("6", "6"), (Owner(LivingDexMode.Ultimate, totem, "Rattatac Dominant"), Owner(LivingDexMode.Complete, totem, "Rattatac d'Alola")));

        // Charmilly : crème et décoration.
        Assert.Equal("7", Owner(LivingDexMode.Ultimate, [Copy(7, 869, 1, EntityContext.Gen8, gender: 1, sweet: 3)], "Charmilly (Lait Ruby, Étoile)"));
        // Gigamax : un exemplaire de plus avec le facteur.
        var gmax = new[] { Copy(8, 6, gigamax: true) };
        Assert.Equal(("8", (string?)null), (Owner(LivingDexMode.Complete, gmax, "Dracaufeu Gigamax"), Owner(LivingDexMode.Complete, gmax, "Dracaufeu")));
    }

    private static GlobalSlot Slot(LivingDexMode mode, string name) => Slots(mode).Single(s => s.Name == name);

    [Fact]
    public void Slots_FollowTheNationalOrder_AndTheUltimateNamesEachForm()
    {
        foreach (var mode in GlobalLivingDex.Modes)
            Assert.Equal(("Bulbizarre", "Pêchaminus"), (Slots(mode)[0].Name, Slots(mode)[^1].Name));

        // Hoopa : n'importe lequel en 6e génération, la forme exacte en 7e : la forme exacte l'emporte.
        Assert.Equal([("Hoopa", false), ("Hoopa Déchaîné", false)],
            Slots(LivingDexMode.Complete).Where(s => s.Species == 720).Select(s => (s.Name, s.AnyForm)));

        var ultimate = Slots(LivingDexMode.Ultimate);
        Assert.DoesNotContain(ultimate, s => s.AnyOfKeys is not null); // plus de « n'importe quel costume » : chacun a sa case
        Assert.DoesNotContain(ultimate, s => s.AnyForm && !s.ExtraCopy); // plus de « n'importe quelle forme »
        Assert.Equal(["Florizarre ♂", "Florizarre ♀", "Méga-Florizarre", "Florizarre Gigamax"], Names(LivingDexMode.Ultimate, 3));
        Assert.Equal(["Salarsen (forme Aigüe)", "Salarsen (forme Grave)", "Salarsen Gigamax (forme Aigüe)", "Salarsen Gigamax (forme Grave)"],
            Names(LivingDexMode.Ultimate, 849));
        Assert.Equal(["Amphinobi", "Amphinobi (Lien Naturel)"], Names(LivingDexMode.Ultimate, 658)); // pas Amphinobi Sacha
        Assert.Equal(["Zygarde (forme 50 %)", "Zygarde (forme 10 %)", "Zygarde (forme 10 %, Rassemblement)", "Zygarde (forme 50 %, Rassemblement)"],
            Names(LivingDexMode.Ultimate, 718));
        Assert.Equal(["Rocabot", "Rocabot (forme Crépusculaire)"], Names(LivingDexMode.Ultimate, 744));
        Assert.Equal(["Papilord (cape Plante)", "Papilord (cape Sable)", "Papilord (cape Déchet)"], Names(LivingDexMode.Ultimate, 414));
        Assert.Equal(["Necrozma", "Necrozma Crinière du Couchant", "Necrozma Ailes de l’Aurore", "Ultra-Necrozma"], Names(LivingDexMode.Ultimate, 800));
        Assert.Equal(["Arceus", "Arceus (type Feu)", "Arceus (Plaque Légende)"],
            Names(LivingDexMode.Ultimate, 493).Where(n => !n.Contains("type") || n.Contains("Feu")));
        Assert.Contains("Silvallié (type Feu)", Names(LivingDexMode.Ultimate, 773));
        Assert.Contains("Genesect (module Eau)", Names(LivingDexMode.Ultimate, 649));
        Assert.Contains("Prismillon (motif Banquise)", Names(LivingDexMode.Ultimate, 666));
        Assert.Equal((ushort)1104, Slot(LivingDexMode.Ultimate, "Zamazenta Suprême").HeldItem);
    }

    [Theory]
    [InlineData("Victini", true)]
    [InlineData("Pikachu ♂", false)]
    [InlineData("Pikachu Rockeur", true)]
    [InlineData("Pikachu (casquette Originale)", true)]
    [InlineData("Pikachu Partenaire", true)]
    [InlineData("Évoli Partenaire", true)]
    [InlineData("Évoli ♀", false)]
    [InlineData("Rattatac Dominant", true)]
    [InlineData("Ossatueur Dominant", true)]
    [InlineData("Pikachu (casquette Hoenn)", true)]
    [InlineData("Pikachu (casquette Sinnoh)", true)]
    [InlineData("Pikachu (casquette Unys)", true)]
    [InlineData("Pikachu (casquette Kalos)", true)]
    [InlineData("Pikachu (casquette Alola)", true)]
    [InlineData("Pikachu (casquette Monde)", true)]
    [InlineData("Pikachu (casquette Partenaire)", false)] // distribuée en chromatique
    [InlineData("Pichu (Troizépi)", true)]
    [InlineData("Pichu", false)]
    [InlineData("Amphinobi (Lien Naturel)", true)]
    [InlineData("Amphinobi", false)]
    [InlineData("Lépidonille (motif Poké Ball)", true)]
    [InlineData("Pérégrain (motif Poké Ball)", true)]
    [InlineData("Prismillon (motif Poké Ball)", true)]
    [InlineData("Prismillon (motif Banquise)", false)]
    public void ShinyLocked_OnlyWhatWasNeverShiny(string name, bool locked) =>
        Assert.Equal(locked, GlobalLivingDex.ShinyLocked(Slot(LivingDexMode.Ultimate, name)));

    [Fact]
    public void ShinyLocked_ThePlainPikachuOfTheSixthGeneration_IsNot()
    {
        var plain = Slot(LivingDexMode.Ultimate, "Pikachu Rockeur") with { Form = 0, FormKey = "Normal", Name = "Pikachu" };
        Assert.False(GlobalLivingDex.ShinyLocked(plain));
    }

    [Fact]
    public void ShinyLocked_UrsakingBloodmoon()
    {
        var ursaking = Slots(LivingDexMode.Ultimate).Where(s => s.Species == 901).ToList();
        Assert.Equal([("Normal", false), ("Bloodmoon", true)], ursaking.Select(s => (s.FormKey, GlobalLivingDex.ShinyLocked(s))));
    }

    [Fact]
    public void ShinyLocked_MelmetalGigamax()
    {
        var melmetal = Slot(LivingDexMode.Ultimate, "Melmetal");
        Assert.Equal((false, true), (GlobalLivingDex.ShinyLocked(melmetal), GlobalLivingDex.ShinyLocked(melmetal with { Gigamax = true })));
    }

    [Theory]
    [InlineData(20, 2, EntityContext.Gen7b, "2")] // Rattatac Dominant : pas nommé dans Let's Go
    [InlineData(1, 0, EntityContext.Gen9, "Normal")] // une seule forme : PKHeX ne la nomme pas
    [InlineData(718, 2, EntityContext.Gen7, "10%-C")]
    public void FormKey_NamesTheForm_OrGivesItsNumber(ushort species, byte form, EntityContext context, string key) =>
        Assert.Equal(key, GlobalLivingDex.FormKey(species, form, context));

    [Theory]
    [InlineData(718, 2, "10%")] // Zygarde avec Rassemblement : son pourcentage
    [InlineData(718, 3, "50%")]
    [InlineData(718, 1, "10%")]
    [InlineData(201, 2, "C")] // Zarbi C : une autre espèce garde sa forme
    [InlineData(20, 2, "Alola")] // Dominant : sa forme ordinaire
    public void CompleteKey_FollowsTheRulesOfTheGames(ushort species, byte form, string key) =>
        Assert.Equal(key, GlobalLivingDex.CompleteKey(species, form, EntityContext.Gen7));

    [Theory]
    [InlineData(718, "10%-C", "10%")]
    [InlineData(718, "50%", "50%")]
    [InlineData(25, "Rock-C", "Rock-C")]
    public void CompleteKey_OfAMinecraftForm_DropsOnlyZygardesAssembly(ushort species, string known, string key) =>
        Assert.Equal(key, GlobalLivingDex.CompleteKey(species, known));

    [Fact]
    public void Assign_AnExactFormSlot_IsNotFilledByAnotherForm()
    {
        var shaymins = new[] { Copy(1, 492, context: EntityContext.Gen4), Copy(2, 492, context: EntityContext.Gen4) };
        Assert.Equal(("1", (string?)null), (Owner(LivingDexMode.Complete, shaymins, "Shaymin"), Owner(LivingDexMode.Complete, shaymins, "Shaymin (forme Céleste)")));
    }

    /// <summary>Pokémon de Minecraft : sa clé est celle de Cobblemon ; « Base » : la forme par défaut de l'espèce.</summary>
    private static GlobalLivingDex.Copy Minecraft(int id, ushort species, bool isBase, bool gigamax = false) =>
        new(id, species, 0, EntityContext.Gen9, 0, 0, null, gigamax, false, KnownKey: "standard", Base: isBase);

    [Fact]
    public void Assign_AMinecraftDefaultForm_FillsTheDefaultSlots_ButNotAMinecraftOnlyForm()
    {
        Assert.Equal("1", Owner(LivingDexMode.Ultimate, [Minecraft(1, 6, isBase: true)], "Dracaufeu"));
        Assert.Null(Owner(LivingDexMode.Ultimate, [Minecraft(1, 6, isBase: false)], "Dracaufeu"));
        Assert.Equal("1", Owner(LivingDexMode.Ultimate, [Minecraft(1, 6, isBase: true, gigamax: true)], "Dracaufeu Gigamax"));
        Assert.Null(Owner(LivingDexMode.Ultimate, [Minecraft(1, 6, isBase: false, gigamax: true)], "Dracaufeu Gigamax"));

        // Forme propre à Minecraft (forme 0, faute de numéro chez PKHeX) : seul un exemplaire de cette forme la remplit.
        var minecraftOnly = new GlobalSlot(121, 0, EntityContext.Gen9, "patrick", "Stari Patrickyu", Image: "images/minecraft/patrick.png");
        Assert.Null(Assert.Single(GlobalLivingDex.Assign([minecraftOnly], [Minecraft(1, 121, isBase: true)], LivingDexMode.Ultimate)));
    }

    [Fact]
    public void Note_SaysWhatTheExtraCopyNeeds()
    {
        Assert.Null(GlobalLivingDex.Note(Slot(LivingDexMode.Ultimate, "Dracaufeu"), false));
        var megaX = Slot(LivingDexMode.Ultimate, "Méga-Dracaufeu X");
        Assert.Equal(("avec Dracaufite X", "il faut un Dracaufeu de plus avec Dracaufite X"), (GlobalLivingDex.Note(megaX, true), GlobalLivingDex.Note(megaX, false)));
        var gigamax = Slot(LivingDexMode.Ultimate, "Dracaufeu Gigamax");
        Assert.Equal(("avec le facteur Gigamax", "il faut un Dracaufeu de plus avec le facteur Gigamax"), (GlobalLivingDex.Note(gigamax, true), GlobalLivingDex.Note(gigamax, false)));
        var rayquaza = Slot(LivingDexMode.Ultimate, "Méga-Rayquaza");
        Assert.Equal(("qui connaît Draco-Ascension", "il faut un Rayquaza de plus qui connaît Draco-Ascension"), (GlobalLivingDex.Note(rayquaza, true), GlobalLivingDex.Note(rayquaza, false)));
        Assert.Equal("il faut un Zacian de plus avec Épée Rouillée", GlobalLivingDex.Note(Slot(LivingDexMode.Ultimate, "Zacian Suprême"), false));
    }

    [Theory]
    [InlineData("F", "il faut un Dracaufeu femelle de plus avec Dracaufite X")]
    [InlineData("M", "il faut un Dracaufeu mâle de plus avec Dracaufite X")]
    public void Note_OfAMegaWithAGivenSex_NamesIt(string baseKey, string note) =>
        Assert.Equal(note, GlobalLivingDex.Note(Slot(LivingDexMode.Ultimate, "Méga-Dracaufeu X") with { BaseFormKey = baseKey }, false));

    [Theory]
    [InlineData("Eternal", "il faut un Floette (Éternelle) de plus avec Master Ball")]
    [InlineData("Red", "il faut un Floette (Rouge) de plus avec Master Ball")] // forme 0
    [InlineData("Inconnue", "il faut un Floette de plus avec Master Ball")]
    public void Note_OfAMegaWithAGivenForm_NamesTheForm(string baseKey, string note)
    {
        var floette = Slot(LivingDexMode.Ultimate, "Floette (fleur Rouge)") with { Context = EntityContext.Gen6, HeldItem = 1, BaseFormKey = baseKey };
        Assert.Equal(note, GlobalLivingDex.Note(floette, false));
    }

    [Theory]
    [InlineData("Dracaufeu Gigamax", false, "images/pokemon/6-gmax.png")]
    [InlineData("Dracaufeu Gigamax", true, "images/pokemon/chromatique/6-gmax.png")]
    [InlineData("Pikachu ♀", false, "images/pokemon/femelle/25.png")]
    [InlineData("Pikachu ♂", false, "images/pokemon/25.png")]
    [InlineData("Méga-Dracaufeu X", false, "images/pokemon/6-mega-x.png")]
    [InlineData("Méga-Rayquaza", false, "images/pokemon/384-mega.png")]
    [InlineData("Zacian Suprême", false, "images/pokemon/888-crowned.png")]
    [InlineData("Charmilly (Lait Ruby, Étoile)", false, "images/pokemon/869-ruby-cream-star-sweet.png")]
    public void Sprite_IsTheImageOfTheSlot(string name, bool shiny, string url)
    {
        RealSavesTests.WebRootWithImages();
        Assert.Equal(url, GlobalLivingDex.Sprite(Slot(LivingDexMode.Ultimate, name), shiny));
    }

    /// <summary>Pokémon déposé dans le stockage interne (PID propre à chacun : pas de doublon) ; son numéro en base.</summary>
    private async Task<int> Deposit(string owner, ushort species, byte gender = 0, int index = 0, bool shiny = false, DateTime? at = null)
    {
        var pk = SaveSessionTests.CreatePk5(species, 10, owner, index);
        pk.Gender = gender;
        if (shiny)
            pk.SetShiny();
        return await Deposit(owner, pk, at);
    }

    private async Task<int> Deposit(string owner, PKM pk, DateTime? at = null)
    {
        pk.RefreshChecksum();
        using var db = _db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), pk, owner, at ?? DateTime.UtcNow);
        db.BankPokemon.Add(entry);
        await db.SaveChangesAsync();
        return entry.Id;
    }

    /// <summary>Pokémon d'une sauvegarde d'un autre jeu (Méga en 6e génération, Gigamax et Charmilly en 8e).</summary>
    private static T Pokemon<T>(ushort species, uint pid) where T : PKM, new()
    {
        var pk = new T
        {
            Species = species, Language = (int)LanguageID.French, OriginalTrainerName = "Sacha", TID16 = 4242, PID = pid,
            MetLevel = 50, Move1 = 33,
        };
        pk.Version = pk is PK8 ? GameVersion.SW : GameVersion.OR;
        pk.CurrentLevel = 50;
        pk.ClearNickname();
        return pk;
    }

    [Fact]
    public async Task Global_FirstDepositedFillsTheSlot_ThenTheFirstEntered()
    {
        var id = (await _dex.CreateGlobalAsync("sacha")).Id!.Value;
        var ten = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        await Deposit("sacha", 1, index: 0, at: ten);
        var earlier = await Deposit("sacha", 1, index: 1, at: ten.AddHours(-1)); // entré après, mais déposé avant
        var first = await Deposit("sacha", 4, index: 2, at: ten);
        await Deposit("sacha", 4, index: 3, at: ten); // même heure : le premier entré garde la case

        var national = (await _dex.GetAsync("sacha", id))!;
        Assert.Equal((earlier, first), (national.Entries.Single(e => e.Species == 1).BankId, national.Entries.Single(e => e.Species == 4).BankId));
        Assert.Null(national.Entries.Single(e => e.Species == 7).Location); // case vide : pas de place
    }

    [Fact]
    public async Task Global_MegaGigamaxAndDecorations_ReadInTheCopies()
    {
        var id = (await _dex.CreateGlobalAsync("sacha")).Id!.Value;
        var gigamax = Pokemon<PK8>(6, 0x60600001);
        gigamax.CanGigantamax = true;
        await Deposit("sacha", gigamax);
        var rayquaza = Pokemon<PK6>(384, 0x38400001);
        rayquaza.Move2 = (ushort)Move.DragonAscent;
        await Deposit("sacha", rayquaza);
        var stone = Pokemon<PK6>(6, 0x60600002);
        stone.HeldItem = 660; // Dracaufite X
        await Deposit("sacha", stone);
        var alcremie = Pokemon<PK8>(869, 0x86900001);
        alcremie.FormArgument = 2; // troisième décoration
        await Deposit("sacha", alcremie);

        var ultimate = (await _dex.GetAsync("sacha", id, LivingDexMode.Ultimate))!;
        bool Owned(string name) => ultimate.Entries.Single(e => e.Name == name).Owned;
        string Sweet(byte sweet) => Slots(LivingDexMode.Ultimate).Single(s => s.Species == 869 && s.Form == 0 && s.Sweet == sweet).Name;
        Assert.Equal((true, true, true), (Owned("Dracaufeu Gigamax"), Owned("Méga-Rayquaza"), Owned("Méga-Dracaufeu X")));
        Assert.Equal((true, false), (Owned(Sweet(2)), Owned(Sweet(0))));
        Assert.False(Owned("Méga-Dracaufeu Y"));
    }

    /// <summary>
    /// Melmetal Gigamax : Melmetal n'est dans aucun Pokédex d'Épée / Bouclier (il y vient par HOME), donc dans aucun living
    /// dex par jeu, mais le global a sa case Gigamax ; jamais distribué en chromatique.
    /// </summary>
    [Fact]
    public async Task Global_HasMelmetalGigamax_FilledByAMelmetalWithTheFactor()
    {
        foreach (var mode in new[] { LivingDexMode.Complete, LivingDexMode.Ultimate })
            Assert.Equal(["Melmetal", "Melmetal Gigamax"], Names(mode, 809));
        Assert.Equal(["Melmetal"], GlobalLivingDex.Slots(LivingDexMode.Ultimate, shiny: true).Where(s => s.Species == 809).Select(s => s.Name));
        Assert.Equal("images/pokemon/809-gmax.png", GlobalLivingDex.Sprite(Slot(LivingDexMode.Complete, "Melmetal Gigamax")));

        var id = (await _dex.CreateGlobalAsync("sacha")).Id!.Value;
        await Deposit("sacha", Pokemon<PK8>(809, 0x80900001));
        var complete = (await _dex.GetAsync("sacha", id, LivingDexMode.Complete))!;
        Assert.Equal((true, false), (complete.Entries.Single(e => e.Name == "Melmetal").Owned, complete.Entries.Single(e => e.Name == "Melmetal Gigamax").Owned));
        Assert.Equal("il faut un Melmetal de plus avec le facteur Gigamax", complete.Entries.Single(e => e.Name == "Melmetal Gigamax").Note);

        var gigamax = Pokemon<PK8>(809, 0x80900002);
        gigamax.CanGigantamax = true;
        await Deposit("sacha", gigamax);
        complete = (await _dex.GetAsync("sacha", id, LivingDexMode.Complete))!;
        Assert.Equal((true, true), (complete.Entries.Single(e => e.Name == "Melmetal").Owned, complete.Entries.Single(e => e.Name == "Melmetal Gigamax").Owned));
    }

    [Fact]
    public async Task Global_CountsTheInternalStorage_FirstOfTheList()
    {
        Assert.True((await _dex.CreateGlobalAsync("ondine")).Ok); // le sien ne compte pas pour Sacha
        var created = await _dex.CreateGlobalAsync("sacha");
        Assert.True(created.Ok, created.Message);
        Assert.Equal(new LivingDexResult(false, "Tu as déjà un living dex global."), await _dex.CreateGlobalAsync("sacha"));
        Assert.Contains(LivingDexGame.Global, await _dex.TakenGamesAsync("sacha"));

        await Deposit("sacha", 25, gender: 1);
        await Deposit("sacha", 25, gender: 0, index: 1);
        await Deposit("sacha", 133);
        var bulbasaur = await Deposit("sacha", 1, shiny: true); // chromatique : ignoré
        await Deposit("ondine", 1); // pas le sien

        var national = (await _dex.GetAsync("sacha", created.Id!.Value))!;
        Assert.Equal(("Stockage interne", "Stockage interne", 1025, 2), (national.SaveLabel, national.PublicSaveLabel, national.Entries.Count, national.Owned));
        Assert.False(national.Entries.Single(e => e.Species == 1).Owned); // le Bulbizarre chromatique ne compte pas
        Assert.Equal("Stockage interne", national.Entries.Single(e => e.Species == 25).Location);
        var ultimate = (await _dex.GetAsync("sacha", created.Id!.Value, LivingDexMode.Ultimate))!;
        Assert.Equal(1579, ultimate.Entries.Count);
        Assert.Equal([true, true], ultimate.Entries.Where(e => e.Name is "Pikachu ♂" or "Pikachu ♀").Select(e => e.Owned));
        Assert.Equal("il faut un Dracaufeu de plus avec Dracaufite X", ultimate.Entries.Single(e => e.Name == "Méga-Dracaufeu X").Note);
        // Régional : pas pour le global, il compte en National.
        Assert.Equal(LivingDexMode.National, (await _dex.GetAsync("sacha", created.Id!.Value, LivingDexMode.Regional))!.Mode);

        // Vue générale : en tête ; en Ultime, seul lui.
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "rouge.sav", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav")))).Ok);
        var red = (await _dex.ListCandidatesAsync("sacha")).Single().SaveId;
        Assert.True((await _dex.CreateAsync("sacha", red, LivingDexGame.Red)).Ok);
        var cards = LivingDexGames.Sort(await _dex.ListAsync("sacha", LivingDexMode.Regional), LivingDexSort.Generation, descending: true);
        Assert.Equal([LivingDexGame.Global, LivingDexGame.Red], cards.Select(c => c.Game.Game));
        Assert.Equal((LivingDexMode.National, 2), (cards[0].Mode, cards[0].Owned)); // le Rouge ne compte pas pour le global
        Assert.Equal(("Stockage interne", "Stockage interne"), (cards[0].SaveLabel, cards[0].PublicSaveLabel));
        Assert.Equal([LivingDexGame.Global], (await _dex.ListAsync("sacha", LivingDexMode.Ultimate)).Select(c => c.Game.Game));
        Assert.Empty(await _dex.NamesBySaveAsync("ondine"));

        // Global chromatique : les seuls chromatiques (le Bulbizarre, rangé dans son groupe : « Stockage interne » sert déjà
        // au global), images chromatiques ; en tête juste après le global.
        var shinyGroup = (await _db.Groups().CreateAsync("sacha", "Chromas")).Id!.Value;
        Assert.True((await _db.Groups().MoveAsync("sacha", [bulbasaur], shinyGroup)).Ok);
        var shiny = await _dex.CreateGlobalAsync("sacha", shiny: true, groupId: shinyGroup);
        Assert.Equal((true, "Living dex global chromatique créé."), (shiny.Ok, shiny.Message));
        Assert.Equal("Tu as déjà un living dex global chromatique.", (await _dex.CreateGlobalAsync("sacha", shiny: true)).Message);
        var shinyView = (await _dex.GetAsync("sacha", shiny.Id!.Value))!;
        Assert.Equal((1000, 1, "Chromas, chromatiques"), (shinyView.Entries.Count, shinyView.Owned, shinyView.SaveLabel));
        Assert.True(shinyView.Entries.Single(e => e.Species == 1).Owned);
        Assert.StartsWith("images/pokemon/chromatique/", shinyView.Entries[0].Sprite);
        Assert.Equal([LivingDexGame.Global, LivingDexGame.GlobalShiny, LivingDexGame.Red],
            LivingDexGames.Sort(await _dex.ListAsync("sacha", LivingDexMode.Regional), LivingDexSort.Completion, descending: true).Select(c => c.Game.Game));
        Assert.Equal([LivingDexGame.Global, LivingDexGame.GlobalShiny], // le Rouge n'a que le Régional
            (await _dex.ListAsync("sacha")).Select(c => c.Game.Game));
        Assert.Equal(["Pokémon Rouge"], (await _dex.NamesBySaveAsync("sacha")).Values);
    }
}

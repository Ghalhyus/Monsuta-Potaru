using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>Noms insultants (NameFilter) : contournements repérés, noms innocents permis, règles de l'administration.</summary>
public sealed class NameFilterTests
{
    private static NameFilter With(params NameRule[] rules)
    {
        var filter = new NameFilter();
        filter.Load(rules);
        return filter;
    }

    private static NameRule Rule(NameRuleKind kind, string text) => new() { Kind = kind, Text = text, Key = NameFilter.KeyOf(text) };

    [Theory]
    [InlineData("Connard", "connard")]
    [InlineData("GrosConnard69", "connard")]
    [InlineData("c0nn@rd", "connard")]
    [InlineData("CONNNNARD", "conard")] // lettre répétée
    [InlineData("conn.ard", "connard")]
    [InlineData("c-o-n-n-a-r-d", "connard")]
    [InlineData("ＦＵＣＫ", "fuck")] // pleine chasse des jeux japonais
    [InlineData("fuсk", "fuck")] // « с » cyrillique
    [InlineData("Enculé", "encul")]
    [InlineData("Bâtard", "batard")]
    [InlineData("putes", "pute")] // pluriel
    [InlineData("Pute!", "pute")]
    [InlineData("pd75", "pd")]
    [InlineData("sa1ope", "salope")] // « 1 » pour un l
    [InlineData("n1que", "nique")] // ou pour un i
    [InlineData("f.d.p", "fdp")]
    [InlineData("N T M", "ntm")]
    [InlineData("Sale Juif", "salejuif")]
    [InlineData("HITLER", "hitler")]
    // Listes des jeux, dans les autres langues
    [InlineData("Hurensohn", "hurensohn")]
    [InlineData("Arschloch", "arschloch")]
    [InlineData("SCHEIßE", "scheiss")]
    [InlineData("Vaffanculo", "vaffanculo")]
    [InlineData("SuperStronzo", "stronz")]
    [InlineData("gilipollas", "gilipollas")]
    [InlineData("Cabrón", "cabron")]
    [InlineData("Klootzak", "klootzak")]
    [InlineData("пидор", "пидор")]
    [InlineData("ちんこ", "ちんこ")]
    [InlineData("チンコ", "ちんこ")] // hiragana ou katakana
    [InlineData("씨발", "씨발")]
    [InlineData("操你妈", "操你")]
    [InlineData("DioCane", "dio cane")] // avec ou sans espace
    [InlineData("Con", "con")]
    public void Match_FindsTheWord_BehindItsDisguise(string name, string word) => Assert.Equal(word, new NameFilter().Match(name));

    [Fact]
    public void Match_ReadsNamesThatAreNotValidUnicode()
    {
        // string.Normalize lève ArgumentException sur ces caractères : un seul nom fermait la page de l'administration.
        // Pas en InlineData : un demi-caractère seul (\uD800) ne survit pas aux métadonnées.
        var filter = new NameFilter();
        foreach (var broken in new[] { "\uFFFE", "\uFFFF", "\uD800", "\uDC00" })
        {
            Assert.Null(filter.Match("Sacha" + broken));
            Assert.Equal("merde", filter.Match($"mer{broken}de")); // et il ne sert pas à cacher un mot
            Assert.Equal("connard", filter.Match(broken + "Connard"));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("Sacha")]
    [InlineData("Constance")] // « con » au début
    [InlineData("Dominique")] // « nique » à la fin
    [InlineData("Unique")]
    [InlineData("Salopette")]
    [InlineData("Scunthorpe")]
    [InlineData("Niger")]
    [InlineData("Ignazio")]
    [InlineData("Chien Culotte")] // « encul » à cheval sur deux mots
    [InlineData("P. D. James")]
    [InlineData("Pijouk")] // bloqués à tort par la liste des jeux
    [InlineData("Kutter")]
    [InlineData("Pito")]
    [InlineData("1234")]
    [InlineData("Pan con Queso")] // « con » : le nom entier seulement
    [InlineData("Pique-Nique")]
    [InlineData("Zagreb")] // une entrée russe trop courte l'attrapait
    [InlineData("Montenegro")]
    [InlineData("Computer")] // bloqués par la liste d'origine des jeux Switch
    [InlineData("Analia")]
    [InlineData("Coco")]
    [InlineData("Mariquita")]
    [InlineData("习近平")] // terme politique, pas une insulte
    [InlineData("♂♀")]
    public void Match_LetsInnocentNamesThrough(string? name) => Assert.Null(new NameFilter().Match(name));

    [Fact]
    public void SpeciesNames_AreNeverBlocked_InAnyLanguage()
    {
        // Même interdit par un administrateur : un Pokémon sans surnom resterait caché sans que son joueur y puisse rien.
        var filter = With(Rule(NameRuleKind.Anywhere, "Pikachu"));
        Assert.Null(filter.Match("PIKACHU"));
        Assert.Equal("Pikachu", filter.Match("SuperPikachu"));
        var blocked = from language in NameFilter.GameLanguages
                      from species in Enumerable.Range(1, (int)Species.MAX_COUNT - 1)
                      let name = SpeciesName.GetSpeciesName((ushort)species, (int)language)
                      where filter.IsBlocked(name) || filter.IsBlocked(name.ToUpperInvariant())
                      select name;
        Assert.Empty(blocked);
    }

    [Fact]
    public void BuiltInWords_AreWrittenInTheirComparedForm_AndOnlyOnce()
    {
        var all = NameFilter.BuiltInWords.Concat(NameFilter.BuiltInAnywhere).ToList();
        Assert.All(all, w => Assert.Equal(w, NameFilter.FoldWord(w)));
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.All(NameFilter.BuiltInAnywhere, w => Assert.True(w.Length >= NameFilter.MinAnywhereLength, w));
    }

    [Fact]
    public void GameWordList_IsEmbedded_AndReadsItsFourForms()
    {
        Assert.InRange(GameWordList.Default.Count, 4_000, 10_000);
        var list = new GameWordList(["# commentaire", "", "seul", "debut*", "*fin", "*partout*", "*a○b*"]);
        Assert.Equal(5, list.Count);
        string? Find(string name) => list.Find(NameFilter.Fold(name), NameFilter.Tokens(NameFilter.Fold(name)));
        Assert.Equal("seul", Find("SEUL"));
        Assert.Null(Find("seule"));
        Assert.Equal("debut", Find("Débutant"));
        Assert.Null(Find("undebut"));
        Assert.Equal("fin", Find("Dauphin Enfin"));
        Assert.Null(Find("finir"));
        Assert.Equal("partout", Find("unpartoutdeux"));
        Assert.Equal("a○b", Find("xA○By"));
        Assert.Null(Find("○"));
    }

    [Fact]
    public void GameTexts_AreNotBlocked_InAnyLanguage()
    {
        // Attaques, objets et talents de toutes les langues : des milliers de mots innocents, comme ceux que donnent les joueurs.
        var filter = new NameFilter();
        var blocked = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var language in new[] { "ja", "en", "fr", "it", "de", "es", "ko", "zh-Hans", "zh-Hant" })
        {
            var texts = GameInfo.GetStrings(language);
            blocked.UnionWith(texts.movelist.Concat(texts.itemlist).Concat(texts.abilitylist).Where(t => t.Length <= 20 && filter.IsBlocked(t)));
        }
        Assert.Equal(["Bite", "Bug Bite", "Set de Pique-Nique"], blocked);
    }

    [Fact]
    public void Rules_AddWords_AndAllowExactNames()
    {
        var filter = With(Rule(NameRuleKind.Word, "Naze"), Rule(NameRuleKind.Anywhere, "Gros Nul"), Rule(NameRuleKind.Allowed, "Hitler"));
        Assert.Equal("Naze", filter.Match("naze"));
        Assert.Null(filter.Match("Nazeberry")); // seul seulement
        Assert.Equal("Gros Nul", filter.Match("gros nul"));
        Assert.Equal("Gros Nul", filter.Match("SuperGrosNul"));
        Assert.Null(filter.Match(" HITLER ")); // permis, sans accents ni majuscules
        Assert.Equal("hitler", filter.Match("Adolf Hitler")); // le nom exact seulement

        filter.Load([]); // règles retirées : la liste du site revient
        Assert.Null(filter.Match("naze"));
        Assert.Equal("hitler", filter.Match("Hitler"));
    }

    [Fact]
    public void PokemonProblem_TellsTheNicknameFromTheTrainer()
    {
        var filter = new NameFilter();
        Assert.Equal(NameFilter.HiddenNicknameMessage, filter.PokemonProblem("Connard", "Connard"));
        Assert.Equal(NameFilter.HiddenTrainerMessage, filter.PokemonProblem("Pikachu", "Connard"));
        Assert.Null(filter.PokemonProblem("Pikachu", "Sacha"));
    }

    [Fact]
    public void RealSaves_OnlyTheKnownInsultsAreBlocked()
    {
        var filter = new NameFilter();
        var blocked = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Sauvegardes"), "*.sav"))
        {
            if (!SaveUtil.TryGetSaveFile(File.ReadAllBytes(path), out var sav))
                continue;
            var names = sav.BoxData.Concat(sav.PartyData).Where(p => p.Species > 0).SelectMany(p => new[] { p.Nickname, p.OriginalTrainerName });
            blocked.UnionWith(names.Append(sav.OT).Where(filter.IsBlocked));
        }
        Assert.Equal(["HITLER", "Tagueule"], blocked); // deux surnoms, donnés par leur joueur
    }
}

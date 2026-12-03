using Bunit;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Choix de la sauvegarde qui paie (emplacements, parcs, agrandissements, crédit du mode debug) : recherche sans accents,
/// tris par argent et par nom, sauvegardes trop pauvres grisées avec ce qui manque, choix renvoyé à la fenêtre.
/// </summary>
public sealed class SavePaymentPickerTests : PageTestContext
{
    private static readonly DateTime Day = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly SaveMoneyInfo[] Saves =
    [
        new(1, "Noire — Ghal", "noire.sav", 50_000, 12, Day),
        new(2, "Émeraude — Ghal", "emeraude.sav", 8_000, 3, Day.AddDays(1)),
        new(3, "Diamant — Lucas", "perle-de-lucas.sav", 120_000, null, Day.AddDays(2)),
    ];

    private int? chosen;

    private IRenderedComponent<SavePaymentPicker> Picker(long price, IReadOnlyList<SaveMoneyInfo>? saves = null) =>
        Render<SavePaymentPicker>(p => p
            .Add(c => c.Saves, saves ?? Saves)
            .Add(c => c.Price, price)
            .Add(c => c.SelectedId, chosen)
            .Add(c => c.SelectedIdChanged, (int? id) => chosen = id));

    /// <summary>Libellés des lignes affichées, dans l'ordre.</summary>
    private static List<string> Labels(IRenderedComponent<SavePaymentPicker> cut) =>
        cut.FindAll(".payment-saves button strong").Select(s => s.TextContent).ToList();

    [Fact]
    public void Loading_ThenNoSave_SaysWhereToAddOne()
    {
        var loading = Render<SavePaymentPicker>(p => p.Add(c => c.Saves, (IReadOnlyList<SaveMoneyInfo>?)null).Add(c => c.Price, 100L));
        Assert.Equal("Chargement des sauvegardes…", loading.Find("p").TextContent);

        var none = Picker(100, []);
        Assert.Contains("Aucune sauvegarde stockée pour payer.", none.Markup);
        Assert.Equal("sauvegardes", none.Find("a").GetAttribute("href"));
        Assert.Empty(none.FindAll("input, select"));
    }

    [Fact]
    public void TooPoorSaves_AreGreyed_WithWhatIsMissing_RichestFirst()
    {
        var cut = Picker(price: 30_000);

        Assert.Equal(["Diamant — Lucas", "Noire — Ghal", "Émeraude — Ghal"], Labels(cut)); // par défaut : la plus riche d'abord
        var rows = cut.FindAll(".payment-saves button");
        Assert.Equal([false, false, true], rows.Select(r => r.HasAttribute("disabled")));
        var missing = InventoryService.FormatMoney(22_000);
        Assert.Equal($"Il manque {missing}", rows[2].GetAttribute("title"));
        Assert.Contains($"il manque {missing}", rows[2].TextContent);
        Assert.Null(rows[0].GetAttribute("title"));
        Assert.Contains("perle-de-lucas.sav", rows[0].TextContent);
        Assert.Contains(InventoryService.FormatMoney(120_000), rows[0].TextContent);
        Assert.Contains("Seule la copie du serveur est payée", cut.Markup); // rappel : remettre la sauvegarde dans le jeu
    }

    [Fact]
    public async Task Choosing_ASave_ReturnsIt_ButNotATooPoorOne()
    {
        var cut = Picker(price: 30_000);
        await cut.FindAll(".payment-saves button")[2].ClickAsync(new()); // Émeraude : 8 000 ₽, grisée
        Assert.Null(chosen);
        await cut.FindAll(".payment-saves button")[1].ClickAsync(new());
        Assert.Equal(1, chosen);

        cut.Render(p => p.Add(c => c.SelectedId, chosen)); // la fenêtre la renvoie : ligne active
        var rows = cut.FindAll(".payment-saves button");
        Assert.Equal(["false", "true", "false"], rows.Select(r => r.GetAttribute("aria-selected")));
        Assert.Contains("active", rows[1].ClassList);
    }

    [Fact]
    public async Task Sorts_ByMoneyOrName_IgnoringAccents()
    {
        var cut = Picker(price: 0);
        Assert.Empty(cut.FindAll(".payment-saves button[disabled]")); // prix nul (mode debug) : toutes se choisissent
        Assert.DoesNotContain("Seule la copie du serveur est payée", cut.Markup);

        async Task<List<string>> SortBy(string sort)
        {
            await cut.Find("select.payment-sort").ChangeAsync(new() { Value = sort });
            return Labels(cut);
        }
        Assert.Equal(["Émeraude — Ghal", "Noire — Ghal", "Diamant — Lucas"], await SortBy("argent"));
        Assert.Equal(["Diamant — Lucas", "Émeraude — Ghal", "Noire — Ghal"], await SortBy("nom")); // É entre D et N
        Assert.Equal(["Noire — Ghal", "Émeraude — Ghal", "Diamant — Lucas"], await SortBy("nom-desc"));
        Assert.Equal(["Diamant — Lucas", "Noire — Ghal", "Émeraude — Ghal"], await SortBy("argent-desc"));
    }

    [Fact]
    public async Task Search_FindsTheGameTrainerOrFile_IgnoringCaseAndAccents()
    {
        var cut = Picker(price: 0);
        async Task<List<string>> Search(string text)
        {
            await cut.Find("input.payment-search").InputAsync(new() { Value = text });
            return Labels(cut);
        }
        Assert.Equal(["Émeraude — Ghal"], await Search("EMERAUDE"));
        Assert.Equal(["Noire — Ghal", "Émeraude — Ghal"], await Search("ghal"));
        Assert.Equal(["Diamant — Lucas"], await Search("perle")); // nom du fichier
        Assert.Empty(await Search("  zzz "));
        Assert.Equal("Aucune sauvegarde ne correspond à « zzz ».", cut.Find("p.text-muted").TextContent);
        Assert.Equal(3, (await Search("")).Count);
    }
}

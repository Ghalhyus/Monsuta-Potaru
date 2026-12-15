using Bunit;
using Microsoft.AspNetCore.Components;
using MonsutaPotaru.Components.Layout;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Crédits » (ouverte à tous) : avertissement de site de fans, puis chaque ressource avec son lien, son auteur, son
/// usage et sa licence ; lien dans le bas de page des deux mises en page.
/// </summary>
public sealed class CreditsPageTests : PageTestContext
{
    [Fact]
    public void Credits_ShowTheFanNotice_AndEachResourceWithItsLinkAndLicense()
    {
        var cut = RenderAnonymous<Credits>();

        Assert.Equal("Crédits", cut.Find(".page-header-title").TextContent.Trim());
        var notice = PageTestExtensions.Normalize(cut.Find(".credits-fan").TextContent);
        Assert.Contains("Nintendo, Creatures, GAME FREAK, The Pokémon Company", notice);
        Assert.Contains("site de fans non officiel et gratuit, sans lien avec eux", notice);

        Assert.Equal(["Pokémon", "Images et sons", "Outils"], cut.FindAll(".block-title").Select(t => t.TextContent.Trim()));
        var rows = cut.FindAll(".credits-table tbody tr");
        Assert.Equal(Credits.Groups.Sum(g => g.Credits.Count), rows.Count);
        foreach (var (row, credit) in rows.Zip(Credits.Groups.SelectMany(g => g.Credits)))
        {
            var cells = row.QuerySelectorAll("td");
            var link = cells[0].QuerySelector("a")!;
            Assert.Equal(credit.Name, link.TextContent);
            Assert.StartsWith("https://", link.GetAttribute("href"));
            Assert.Equal("_blank", link.GetAttribute("target"));
            Assert.Contains(credit.Usage, cells[1].TextContent);
            Assert.Equal(credit.License, cells[2].TextContent);
        }

        // Les deux qui demandent d'être cités : Kenmi (Cute Fantasy), les auteurs de SpriteCollab (credits.txt)
        var cuteFantasy = rows.Single(r => r.TextContent.Contains("Cute Fantasy RPG"));
        Assert.Contains("(Kenmi)", cuteFantasy.TextContent);
        Assert.Equal("https://kenmi-art.itch.io/cute-fantasy-rpg", cuteFantasy.QuerySelector("a")!.GetAttribute("href"));
        var spriteCollab = rows.Single(r => r.TextContent.Contains("SpriteCollab"));
        Assert.Contains("CC BY-NC 4.0", spriteCollab.TextContent);
        Assert.Equal("images/donjon/credits.txt", spriteCollab.QuerySelectorAll("a")[1].GetAttribute("href"));
        Assert.Equal("Auteurs de chaque sprite", spriteCollab.QuerySelectorAll("a")[1].TextContent);
    }

    /// <summary>Hors du catalogue des menus : « Gestion des droits » ne peut pas la fermer, même tout fermé.</summary>
    [Fact]
    public void Credits_AreNeverClosedByTheMenuRights()
    {
        Assert.Empty(SiteMenus.PagesFor("credits"));
        var allClosed = SiteMenus.Sections.SelectMany(s => s.Pages.Select(p => p.Key).Prepend(s.Key)).ToHashSet();
        var rights = new MenuRights(allClosed, allClosed);
        Assert.True(rights.AllowsUrl(MenuAudience.Visitors, "credits"));
        Assert.True(rights.AllowsUrl(MenuAudience.Players, "credits"));
        Assert.False(rights.AllowsUrl(MenuAudience.Visitors, "parc")); // fermé, lui
    }

    [Theory]
    [InlineData(SiteThemes.Classic)]
    [InlineData(SiteThemes.Ardoise)]
    public void Footer_LinksToTheCredits_InBothLayouts(string theme)
    {
        var cut = Render<MainLayout>(p => p
            .Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=\"contenu\">Contenu</p>")))
            .AddCascadingValue("SiteTheme", theme));

        var footer = cut.Find("footer.site-footer");
        Assert.Equal("credits", footer.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Crédits", footer.QuerySelector("a")!.TextContent);
        // Sous le contenu de la page
        Assert.InRange(cut.Markup.IndexOf("id=\"contenu\"", StringComparison.Ordinal), 0, cut.Markup.IndexOf("site-footer", StringComparison.Ordinal));
    }
}

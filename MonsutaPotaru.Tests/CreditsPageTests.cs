using Bunit;
using Microsoft.AspNetCore.Components;
using MonsutaPotaru.Components.Layout;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Crédits » (ouverte à tous) : avertissement de site de fans, puis chaque ressource avec son lien, son auteur, son
/// usage et sa licence ; un seul lien vers elle, dans le menu « Informations » des deux mises en page.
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
        var shown = Credits.Groups.SelectMany(g => g.Credits).Where(c => !c.AllTheMons).ToList(); // All the Mons : fermé
        Assert.Equal(shown.Count, rows.Count);
        foreach (var (row, credit) in rows.Zip(shown))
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

        // iTop, dont le thème Ardoise s'inspire (demande de l'utilisateur)
        var itop = rows.Single(r => r.QuerySelector("a")!.TextContent == "iTop");
        Assert.Contains("(Combodo)", itop.TextContent);
        Assert.Contains("Inspiration de l'interface", itop.TextContent);
    }

    /// <summary>Cobblemon et All the Mons : seulement pour qui a All the Mons (« Gestion des droits »).</summary>
    [Fact]
    public void Credits_AllTheMons_OnlyForThoseWhoHaveIt()
    {
        string[] lines = ["Cobblemon", "All the Mons"];
        Assert.Equal(lines, Credits.Groups.SelectMany(g => g.Credits).Where(c => c.AllTheMons).Select(c => c.Name));

        string Names(IRenderedComponent<Credits> page) => string.Join("|", page.FindAll(".credits-table tbody td:first-child a").Select(a => a.TextContent));

        MakeAdmin("ondine");
        SignIn("ondine", SiteRoles.Admin);
        Assert.All(lines, name => Assert.Contains(name, Names(Render<Credits>())));
        Assert.All(lines, name => Assert.DoesNotContain(name, Names(RenderAs<Credits>("sacha")))); // un joueur
    }

    [Fact]
    public void Credits_AllTheMonsOpened_ShowItsLines_EvenToVisitors()
    {
        Db.OpenAllTheMons();

        var cut = RenderAnonymous<Credits>();

        Assert.Equal(Credits.Groups.Sum(g => g.Credits.Count), cut.FindAll(".credits-table tbody tr").Count);
        Assert.Contains("Images des Pokémon de Minecraft", cut.Markup);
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
    public void Credits_AreLinkedOnce_ByTheMenu_InBothLayouts(string theme)
    {
        var cut = Render<MainLayout>(p => p
            .Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=\"contenu\">Contenu</p>")))
            .AddCascadingValue("SiteTheme", theme));

        Assert.Equal("Crédits", Assert.Single(cut.FindAll("a[href=credits]")).TextContent.Trim());
        Assert.Single(cut.FindAll("nav a[href=credits]")); // dans le menu, plus en bas de page
    }
}

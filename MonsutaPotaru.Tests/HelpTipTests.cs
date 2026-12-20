using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Infobulles d'aide (« ? ») : le composant, sa place dans l'en-tête d'une page et d'un bloc, et les pages dont l'aide est
/// passée du texte sous le titre à une infobulle.
/// </summary>
public sealed partial class HelpTipTests : PageTestContext
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>Une deuxième phrase dans le même paragraphe : un point (ou ! ?) suivi d'une majuscule.</summary>
    [GeneratedRegex(@"[.!?] +\p{Lu}")]
    private static partial Regex SecondSentence();

    /// <summary>Longueur d'une ligne de bulle : une phrase courte, environ 12 à 18 mots.</summary>
    private const int MaxLine = 110;

    /// <summary>L'infobulle de l'en-tête (ou du bloc) : un details dans la ligne du titre, l'aide dans sa bulle.</summary>
    private static IElement Tip<T>(IRenderedComponent<T> cut, string heading) where T : IComponent
    {
        var tip = cut.Find($"{heading} > details.help-tip");
        Assert.Equal("summary", tip.FirstElementChild!.LocalName);
        Assert.NotNull(tip.QuerySelector(".help-tip-bubble"));
        return tip;
    }

    /// <summary>Une aide lisible : une phrase courte par paragraphe ou par point de liste, jamais un bloc de texte.</summary>
    private static void AssertReadable(IElement bubble)
    {
        var blocks = bubble.QuerySelectorAll("p, li").Select(e => e.TextContent).ToList();
        if (blocks.Count == 0)
            blocks.Add(bubble.TextContent);
        foreach (var block in blocks)
        {
            var text = Spaces().Replace(block.Trim(), " ");
            Assert.True(text.Length <= MaxLine, $"Ligne trop longue ({text.Length} caractères) : {text}");
            Assert.False(SecondSentence().IsMatch(text), $"Deux phrases sur la même ligne : {text}");
        }
    }

    private static void AssertPageHelp<T>(IRenderedComponent<T> cut, string text) where T : IComponent
    {
        cut.WaitForAssertion(() => Assert.Contains(text, Tip(cut, ".page-header-heading").QuerySelector(".help-tip-bubble")!.TextContent));
        AssertReadable(cut.Find(".page-header-heading .help-tip-bubble"));
        Assert.Empty(cut.FindAll(".page-header-description")); // plus de texte d'aide affiché sous le titre
    }

    private static void AssertBlockHelp<T>(IRenderedComponent<T> cut, string title, string text) where T : IComponent
    {
        cut.WaitForText(title);
        var heading = cut.FindAll(".block-heading").Single(h => h.QuerySelector(".block-title")!.TextContent.Contains(title));
        var tip = heading.QuerySelector(":scope > details.help-tip");
        Assert.NotNull(tip);
        Assert.Contains(text, tip.QuerySelector(".help-tip-bubble")!.TextContent);
        AssertReadable(tip.QuerySelector(".help-tip-bubble")!);
        Assert.DoesNotContain(text, heading.ParentElement!.ParentElement!.QuerySelector(".block-body")!.TextContent);
    }

    [Fact]
    public void HelpTip_IsAQuestionMarkThatOpensItsBubble()
    {
        var cut = Render<HelpTip>(p => p.Add(x => x.Label, "Aide : Parc").AddChildContent("Tes Pokémon vivent ici."));

        var tip = cut.Find("details.help-tip");
        Assert.False(tip.HasAttribute("open")); // fermée au départ
        var summary = tip.QuerySelector("summary.help-tip-button")!;
        Assert.Equal("?", summary.QuerySelector("[aria-hidden=true]")!.TextContent);
        Assert.Equal("Aide : Parc", summary.QuerySelector(".visually-hidden")!.TextContent); // lu par un lecteur d'écran
        Assert.Equal("Tes Pokémon vivent ici.", tip.QuerySelector(".help-tip-bubble")!.TextContent);
    }

    [Fact]
    public void PageHeaderAndBlock_HaveATipOnlyWithHelp()
    {
        var header = Render<PageHeader>(p => p.Add(x => x.Title, "Parc").Add(x => x.Help, (RenderFragment)(b => b.AddContent(0, "Aide du parc"))));
        Assert.Equal("Aide : Parc", Tip(header, ".page-header-heading").QuerySelector(".visually-hidden")!.TextContent);
        Assert.NotNull(header.Find(".page-header-heading.help-tip-anchor > h1"));

        var plain = Render<PageHeader>(p => p.Add(x => x.Title, "Ma collection"));
        Assert.Empty(plain.FindAll("details.help-tip"));

        var block = Render<Block>(p => p.Add(x => x.Title, "Nouvel échange")
            .Add(x => x.Help, (RenderFragment)(b => b.AddContent(0, "Aide de l'échange")))
            .AddChildContent("Contenu"));
        Assert.Equal("Aide de l'échange", Tip(block, ".block-heading").QuerySelector(".help-tip-bubble")!.TextContent);
        Assert.Equal("Contenu", block.Find(".block-body").TextContent);

        var plainBlock = Render<Block>(p => p.Add(x => x.Title, "Demandes reçues"));
        Assert.Empty(plainBlock.FindAll("details.help-tip"));
    }

    [Fact]
    public void PagesOfTheMenu_HaveTheirHelpInATip()
    {
        AssertPageHelp(Render<Park>(), "Tes Pokémon vivent ici");
        AssertPageHelp(Render<InternalTrade>(), "Comme avec un câble entre deux consoles");
        AssertPageHelp(Render<InventoryTransfer>(), "Fais passer des objets");
        AssertPageHelp(Render<LivingDexes>(), "Un exemplaire de chaque Pokémon d'un jeu");
        AssertPageHelp(Render<RibbonList>(), "Suis les rubans de tes Pokémon");
        AssertPageHelp(Render<PlayerSearch>(), "Tape une partie de son pseudo");
        AssertPageHelp(Render<Saves>(), "apparaissent dans « Ma collection » en lecture seule");
        AssertPageHelp(Render<Sync3ds>(), "Le homebrew PokeBank Sync");
        AssertPageHelp(Render<Statistics>(), "Ton argent, tes living dex");

        AssertBlockHelp(Render<Trades>(), "Nouvel échange", "L'échange se fait en direct");
        AssertBlockHelp(Render<Battles>(), "Nouveau combat", "Le combat se fait en direct");
    }

    /// <summary>
    /// Toutes les bulles des pages du menu : une phrase courte par ligne ; et plus aucune explication en clair sous un
    /// champ (form-text) ni sous un titre.
    /// </summary>
    [Fact]
    public async Task EveryTipOfThePages_HasShortSentences()
    {
        MakeAdmin("sacha");
        await AdminService.InitializeAsync(Db.NewContext(), Db.Config, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        var bubbles = AllReadable(Render<Park>()) + AllReadable(Render<InternalTrade>()) + AllReadable(Render<InventoryTransfer>())
            + AllReadable(Render<LivingDexes>()) + AllReadable(Render<RibbonList>()) + AllReadable(Render<PlayerSearch>())
            + AllReadable(Render<Saves>()) + AllReadable(Render<Sync3ds>()) + AllReadable(Render<Statistics>())
            + AllReadable(Render<Trades>()) + AllReadable(Render<Battles>()) + AllReadable(Render<Gts>()) + AllReadable(GtsSearch())
            + AllReadable(Render<Chess>()) + AllReadable(Render<HideSeek>()) + AllReadable(Render<CompletionList>())
            + AllReadable(Render<Bank>()) + AllReadable(Render<Inventory>())
            + AllReadable(Render<AccessRights>()) + AllReadable(Render<Admin>());
        Assert.True(bubbles >= 30, $"{bubbles} bulles seulement");
    }

    /// <summary>La GTS, à l'onglet « Rechercher une offre ».</summary>
    private IRenderedComponent<Gts> GtsSearch()
    {
        var cut = Render<Gts>();
        cut.FindAll(".gts-tabs button")[1].Click();
        cut.WaitForText("« Échanger » demande d'avoir l'un des Pokémon demandés");
        return cut;
    }

    /// <summary>Les bulles d'une page, une fois chargée : toutes lisibles ; rien d'explicatif en clair. Renvoie leur nombre.</summary>
    private static int AllReadable<T>(IRenderedComponent<T> cut) where T : IComponent
    {
        cut.WaitForAssertion(() => Assert.True(cut.FindAll(".help-tip-bubble").Count > 0, $"{typeof(T).Name} : aucune bulle"));
        var bubbles = cut.FindAll(".help-tip-bubble");
        foreach (var bubble in bubbles)
            AssertReadable(bubble);
        Assert.Empty(cut.FindAll(".form-text, .page-header-description"));
        return bubbles.Count;
    }

    [Fact]
    public void LivingDex_HelpIsShort()
    {
        var cut = Render<LivingDexes>();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".page-header-heading .help-tip-bubble")));
        var help = cut.Find(".page-header-heading .help-tip-bubble").TextContent;
        Assert.Contains("living dex global compte un groupe de ton stockage interne", help);
        Assert.DoesNotContain("Rouge, Bleu, Jaune", help); // plus la liste des jeux
        Assert.True(help.Trim().Length < 300, help);
    }

    [Fact]
    public async Task InternalTrade_FirstStepHasItsHelpInATip()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "sacha.sav", TradeServiceTests.Bw2("Sacha", 1, [25], 64))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "regis.sav", TradeServiceTests.Bw2("Regis", 2, [120], 7))).Ok);

        var cut = Render<InternalTrade>();

        AssertBlockHelp(cut, "1. Choisis les deux sauvegardes", "Deux sauvegardes peuvent échanger");
        Assert.NotNull(cut.Find("select.internal-trade-first")); // le reste du bloc est toujours là
    }
}

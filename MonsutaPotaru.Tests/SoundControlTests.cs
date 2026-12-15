using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Bouton du son (<see cref="SoundControl"/>) : le réglage du compte (joueur connecté) ou du navigateur (visiteur), le
/// haut-parleur qui coupe et remet le son, le curseur du volume, ce qui est donné à wwwroot/js/son.js. Le module lui-même
/// est testé par Node (<c>js/son.test.mjs</c>) ; le son entendu, dans le navigateur.
/// </summary>
public sealed class SoundControlTests : PageTestContext
{
    private PreferencesService Preferences => Services.GetRequiredService<PreferencesService>();

    private async Task<(int Volume, bool Muted)> Saved()
    {
        var sorts = await Preferences.SortsAsync("sacha");
        return (sorts.SoundVolume, sorts.SoundMuted);
    }

    /// <summary>Module son.js simulé ; <paramref name="oldTradeMuted"/> : l'ancien son coupé de l'échange.</summary>
    private BunitJSModuleInterop SoundModule(bool oldTradeMuted = false)
    {
        var module = JSInterop.SetupModule("./js/son.js");
        module.Setup<bool>("takeOldTradeMuted").SetResult(oldTradeMuted);
        module.SetupVoid("setSound", _ => true).SetVoidResult();
        return module;
    }

    /// <summary>Le dernier réglage donné à son.js : (volume, coupé).</summary>
    private static (int, bool) LastApplied(BunitJSModuleInterop module)
    {
        var arguments = module.Invocations["setSound"][^1].Arguments;
        return ((int)arguments[0]!, (bool)arguments[1]!);
    }

    private static (string Value, string Button, string Range) Shown(IRenderedComponent<SoundControl> cut) => (
        cut.Find(".sound-control-value").TextContent,
        cut.Find(".sound-control-button").GetAttribute("aria-label")!,
        cut.Find("input[type=range]").GetAttribute("value")!);

    [Fact]
    public async Task SignedIn_ShowsTheAccountSetting_AndSavesEachChange()
    {
        Assert.True((await Preferences.SetSoundAsync("sacha", 70, false)).Ok);
        var module = SoundModule();
        var cut = Render<SoundControl>();

        // Le réglage du compte, donné à son.js dès l'arrivée sur la page
        cut.WaitForAssertion(() => Assert.Equal((70, false), LastApplied(module)));
        Assert.Equal(("70 %", "Couper le son", "70"), Shown(cut));

        // Le haut-parleur coupe le son : appliqué et gardé dans le compte, le volume reste
        await cut.Find(".sound-control-button").ClickAsync(new());
        Assert.Equal(("Coupé", "Remettre le son", "70"), Shown(cut));
        Assert.Equal("true", cut.Find(".sound-control-button").GetAttribute("aria-pressed"));
        Assert.Equal((70, true), LastApplied(module));
        Assert.Equal((70, true), await Saved());

        // Le curseur bouge : le son revient et suit tout de suite, rien n'est enregistré avant qu'il soit lâché
        await cut.Find("input[type=range]").InputAsync(new() { Value = "40" });
        Assert.Equal(("40 %", "Couper le son", "40"), Shown(cut));
        Assert.Equal((40, false), LastApplied(module));
        Assert.Equal((70, true), await Saved());
        await cut.Find("input[type=range]").ChangeAsync(new() { Value = "40" });
        Assert.Equal((40, false), await Saved());

        // Valeur trafiquée (hors de 0 à 100, ou pas un nombre) : rien ne change
        var applied = module.Invocations["setSound"].Count;
        await cut.Find("input[type=range]").ChangeAsync(new() { Value = "500" });
        await cut.Find("input[type=range]").InputAsync(new() { Value = "fort" });
        Assert.Equal(("40 %", "40"), (Shown(cut).Value, Shown(cut).Range));
        Assert.Equal(applied, module.Invocations["setSound"].Count);
        Assert.Equal((40, false), await Saved());

        // À 0 %, couper puis remettre le son le remet à 50 % (sinon on n'entendrait rien)
        await cut.Find("input[type=range]").ChangeAsync(new() { Value = "0" });
        await cut.Find(".sound-control-button").ClickAsync(new());
        await cut.Find(".sound-control-button").ClickAsync(new());
        Assert.Equal(("50 %", "Couper le son", "50"), Shown(cut));
        Assert.Equal((50, false), await Saved());
    }

    [Fact]
    public async Task SignedIn_TakesTheOldTradeMutedOnce_IntoTheAccount()
    {
        var module = SoundModule(oldTradeMuted: true); // coupé autrefois pendant un échange, dans ce navigateur
        var cut = Render<SoundControl>();
        cut.WaitForAssertion(() => Assert.Equal((50, true), LastApplied(module)));
        Assert.Equal("Coupé", Shown(cut).Value);
        Assert.Equal((50, true), await Saved());
    }

    [Fact]
    public async Task SignedIn_AlreadyMuted_KeepsItsSetting_WhenTheOldTradeMutedComes()
    {
        Assert.True((await Preferences.SetSoundAsync("sacha", 20, true)).Ok);
        var module = SoundModule(oldTradeMuted: true);
        var cut = Render<SoundControl>();
        cut.WaitForAssertion(() => Assert.Equal((20, true), LastApplied(module)));
        Assert.Equal((20, true), await Saved());
    }

    [Fact]
    public async Task SignedIn_DeletedAccount_ShowsWhyNothingIsSaved()
    {
        SoundModule();
        SignIn("disparu");
        var cut = Render<SoundControl>();
        await cut.Find(".sound-control-button").ClickAsync(new());
        Assert.Equal("Ce compte n'existe plus.", cut.Find(".sound-control-error").TextContent);
    }

    [Fact]
    public async Task Visitor_UsesTheBrowserSetting_AndSavesNothingInAnAccount()
    {
        AddAuthorization().SetNotAuthorized();
        var module = SoundModule();
        module.Setup<SoundControl.StoredSound>("stored").SetResult(new(20, true));
        var cut = Render<SoundControl>();
        cut.WaitForAssertion(() => Assert.Equal(("Coupé", "Remettre le son", "20"), Shown(cut)));
        Assert.Empty(module.Invocations["takeOldTradeMuted"]); // son.js le reprend lui-même pour un visiteur

        // Son remis : son.js le retient dans le navigateur ; le compte de Sacha ne change pas
        await cut.Find(".sound-control-button").ClickAsync(new());
        Assert.Equal((20, false), LastApplied(module));
        Assert.Equal((50, false), await Saved());
    }

    [Fact]
    public void Visitor_ImpossibleBrowserVolume_GivesTheSiteOne()
    {
        AddAuthorization().SetNotAuthorized();
        var module = SoundModule();
        module.Setup<SoundControl.StoredSound>("stored").SetResult(new(900, false));
        var cut = Render<SoundControl>();
        cut.WaitForAssertion(() => Assert.Equal(("50 %", "Couper le son", "50"), Shown(cut)));
    }
}

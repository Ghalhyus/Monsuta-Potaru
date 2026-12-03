using Bunit;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Jauge des emplacements de la collection : sa couleur ne dépend que du remplissage, pas du thème (verte sous 80 %,
/// jaune de 80 à 95 %, rouge au-delà).
/// </summary>
public sealed class CollectionGaugeTests : PageTestContext
{
    [Theory]
    [InlineData(0, 100, 0, "bg-success")]
    [InlineData(79, 100, 0, "bg-success")]
    [InlineData(799, 1000, 0, "bg-success")] // 79,9 % : encore vert
    [InlineData(80, 100, 0, "bg-warning")]
    [InlineData(95, 100, 0, "bg-warning")]
    [InlineData(951, 1000, 0, "bg-danger")] // 95,1 % : rouge, même si le pourcentage entier affiché vaut 95
    [InlineData(96, 100, 0, "bg-danger")]
    [InlineData(100, 100, 0, "bg-danger")]
    [InlineData(120, 100, 0, "bg-danger")] // limite dépassée
    [InlineData(70, 100, 15, "bg-warning")] // dépôts en attente sur « Dépôt / Retrait » comptés
    [InlineData(90, 100, -20, "bg-success")] // retraits en attente
    [InlineData(0, 0, 0, "bg-danger")]
    public void BarColor_DependsOnFilling(int used, int limit, int pending, string expected)
    {
        var cut = Render<CollectionGauge>(p => p
            .Add(x => x.Usage, new CollectionUsage(used, limit))
            .Add(x => x.Pending, pending));

        var classes = cut.Find(".progress-bar").ClassList;
        Assert.Contains(expected, classes);
        // Une seule couleur à la fois
        Assert.Single(classes, c => c is "bg-success" or "bg-warning" or "bg-danger");
    }
}

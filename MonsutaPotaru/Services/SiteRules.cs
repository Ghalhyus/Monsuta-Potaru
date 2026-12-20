using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MonsutaPotaru.Services;

/// <summary>
/// Règlement du site : le texte est la page <c>/reglement</c> (<c>Pages/Rules.razor</c>). Chaque compte garde la version
/// qu'il a acceptée et quand (<see cref="Data.ApplicationUser.RulesVersion"/>). Un changement qui compte pour les joueurs :
/// augmenter <see cref="Version"/> et changer <see cref="Date"/> ; à la mise en ligne, chacun doit accepter la nouvelle
/// version avant de continuer (<see cref="AccountRestrictions.MustAcceptRules"/>). Une faute corrigée ne change rien ici.
/// </summary>
public static class SiteRules
{
    /// <summary>Version en vigueur.</summary>
    public const int Version = 1;

    /// <summary>Jour de la version en vigueur.</summary>
    public static readonly DateOnly Date = new(2026, 12, 20);

    /// <summary>Âge minimum pour avoir un compte (déclaré par une case : aucune date de naissance n'est demandée).</summary>
    public const int MinimumAge = 18;

    /// <summary>Adresse de la page, relative au site.</summary>
    public const string Page = "reglement";

    /// <summary>Adresse de la page « Confidentialité » (une information : elle ne s'accepte pas), relative au site.</summary>
    public const string PrivacyPage = "confidentialite";

    /// <summary>Adresse de la page « Mentions légales » (éditeur, hébergeur), relative au site.</summary>
    public const string LegalNoticePage = "mentions-legales";

    /// <summary>« Version 1, du 20 décembre 2026 ».</summary>
    public static string VersionText => $"Version {Version}, du {DateText(Date)}";

    /// <summary>« 20 décembre 2026 ».</summary>
    public static string DateText(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"));
}

/// <summary>
/// Les deux cases obligatoires, à l'inscription et quand le règlement change : vérifiées par le serveur à l'envoi du
/// formulaire (pages du compte en rendu statique), pas seulement par le navigateur.
/// </summary>
public class RulesConsent
{
    [Range(typeof(bool), "true", "true", ErrorMessage = "Accepte le règlement pour continuer.")]
    public bool AcceptsRules { get; set; }

    [Range(typeof(bool), "true", "true", ErrorMessage = "Le site est réservé aux adultes pour l'instant.")]
    public bool IsAdult { get; set; }
}

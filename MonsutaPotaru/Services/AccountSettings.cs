namespace MonsutaPotaru.Services;

/// <summary>
/// Réglages des comptes (<see cref="AccountService"/>), lus dans la configuration à chaque usage : durée minimale d'une
/// connexion ratée, pseudo du premier administrateur, dossier des copies de sécurité d'un compte.
/// </summary>
public sealed class AccountSettings(IConfiguration configuration, IWebHostEnvironment env)
{
    /// <summary>
    /// Durée minimale d'une connexion ratée, en millisecondes (<c>Bank:FailedLoginMinimumMs</c>, 1 seconde par défaut) :
    /// une adresse inconnue et un mauvais mot de passe (qui écrit le compteur d'échecs) répondent au même moment.
    /// </summary>
    public TimeSpan FailedLoginMinimum => TimeSpan.FromMilliseconds(configuration.GetValue("Bank:FailedLoginMinimumMs", 1000));

    /// <summary>Pseudo qui devient le premier administrateur du site (<c>Bank:AdminPseudo</c>, <see cref="AdminService.PromoteFirstAdminAsync"/>).</summary>
    public string? AdminPseudo => configuration["Bank:AdminPseudo"];

    /// <summary>Efface le dossier des copies de sécurité d'un compte supprimé (<see cref="BankService.DeleteBackupDirectory"/>).</summary>
    public void DeleteBackups(string userId) => BankService.DeleteBackupDirectory(configuration, env, userId);
}

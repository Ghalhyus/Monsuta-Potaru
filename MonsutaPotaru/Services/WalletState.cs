namespace MonsutaPotaru.Services;

/// <summary>
/// Pokédollars de toutes les sauvegardes stockées, affichés dans la barre du haut, partagés dans le circuit Blazor de
/// l'utilisateur : un achat (collection, parc) ou le mode debug le rafraîchit et la barre se met à jour aussitôt.
/// </summary>
public sealed class WalletState(InventoryService inventory)
{
    public long? Balance { get; private set; }
    public event Action? Changed;

    public async Task RefreshAsync(string userId)
    {
        Balance = await inventory.TotalMoneyAsync(userId);
        Changed?.Invoke();
    }
}

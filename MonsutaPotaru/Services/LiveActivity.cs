namespace MonsutaPotaru.Services;

/// <summary>
/// Ce qu'un compte fait en direct, pour la modération (<see cref="ModerationService"/>) : ses échanges, combats et parties
/// en cours, les demandes qu'il a reçues, et la pastille de la GTS de son menu.
/// </summary>
public sealed class LiveActivity(TradeHub trades, BattleHub battles, ChessHub chess, HideSeekHub hideSeek, GtsEvents gtsEvents)
{
    public const string GoneMessage = "L'autre joueur n'est plus disponible : c'est annulé.";

    /// <summary>Annule les échanges, combats et parties en cours du compte, et refuse les demandes qu'il a reçues.</summary>
    public void EndSessions(string userId)
    {
        foreach (var session in trades.Incoming(userId).Append(trades.Active(userId)).OfType<TradeSession>())
            trades.Cancel(session, userId, GoneMessage);
        foreach (var session in battles.Incoming(userId).Append(battles.Active(userId)).OfType<BattleSession>())
            battles.Leave(session, userId, GoneMessage);
        foreach (var session in chess.Incoming(userId).Append(chess.Active(userId)).OfType<ChessSession>())
            chess.Leave(session, userId, GoneMessage);
        foreach (var session in hideSeek.Incoming(userId).Append(hideSeek.Active(userId)).OfType<HideSeekSession>())
            hideSeek.Leave(session, userId, GoneMessage);
    }

    /// <summary>Boîte de réception de la GTS du compte changée (ses offres retirées) : sa pastille se met à jour.</summary>
    public void NotifyGts(string userId) => gtsEvents.Notify(userId);
}

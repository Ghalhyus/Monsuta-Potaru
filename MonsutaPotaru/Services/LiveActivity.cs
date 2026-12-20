namespace MonsutaPotaru.Services;

/// <summary>
/// Ce qu'un compte fait en direct, pour la modération (<see cref="ModerationService"/>) : ses échanges, combats et parties
/// en cours, les demandes qu'il a reçues, et la pastille de la GTS de son menu. Aussi ce que deux joueurs ont en cours
/// ensemble, quand l'un bloque l'autre (<see cref="BlockService"/>).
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

    /// <summary>
    /// <paramref name="blockerId"/> vient de bloquer <paramref name="blockedId"/> : il quitte leur échange, leur combat et
    /// leur partie en cours, comme s'il quittait la page (un combat ou une partie commencés sont perdus pour lui : bloquer
    /// n'évite pas une défaite), et leurs demandes tombent. Avec les messages habituels, qui ne disent rien du blocage. Une
    /// partie de cache-cache d'un troisième joueur continue : seul l'hôte compte.
    /// </summary>
    public void EndBetween(string blockerId, string blockedId)
    {
        foreach (var session in trades.Incoming(blockerId).Append(trades.Active(blockerId)).OfType<TradeSession>())
        {
            if (session.Other(blockerId).UserId == blockedId)
                trades.Cancel(session, blockerId);
            foreach (var join in trades.JoinRequests(session).Where(j => j.Party.UserId == blockedId))
                trades.RefuseJoin(join, blockerId);
        }
        if (trades.PendingJoin(blockerId) is { } pending && pending.Session.First.UserId == blockedId)
            trades.WithdrawJoin(pending, blockerId);
        foreach (var session in battles.Incoming(blockerId).Append(battles.Active(blockerId)).OfType<BattleSession>()
                     .Where(s => s.Other(blockerId).UserId == blockedId))
            battles.Leave(session, blockerId);
        foreach (var session in chess.Incoming(blockerId).Append(chess.Active(blockerId)).OfType<ChessSession>()
                     .Where(s => s.Other(blockerId).UserId == blockedId))
            chess.Leave(session, blockerId);
        foreach (var session in hideSeek.Incoming(blockerId).Append(hideSeek.Active(blockerId)).OfType<HideSeekSession>()
                     .Where(s => s.IsHost(blockedId) || (s.IsHost(blockerId) && s.Has(blockedId))))
            hideSeek.Leave(session, blockerId);
    }

    /// <summary>Boîte de réception de la GTS du compte changée (ses offres retirées) : sa pastille se met à jour.</summary>
    public void NotifyGts(string userId) => gtsEvents.Notify(userId);
}

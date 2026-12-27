using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Services.GameWorld.Metrics;
using Hagalaz.Services.GameWorld.Model;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services;

public interface IGameSessionConnectionTerminator
{
    void Abort(IGameSession session);
}

public sealed class GameSessionConnectionTerminator : IGameSessionConnectionTerminator
{
    private readonly Raido.Server.RaidoHubConnectionStore _connections;

    public GameSessionConnectionTerminator(Raido.Server.RaidoHubConnectionStore connections) => _connections = connections;

    public void Abort(IGameSession session) => _connections[session.ConnectionId]?.Abort();
}

public sealed class GameSessionLeaseService : BackgroundService
{
    private readonly IGameSessionStore _sessions;
    private readonly IGameSessionAbortState _abortSessions;
    private readonly IGameSessionClaimStore _claims;
    private readonly ILogger<GameSessionLeaseService> _logger;
    private readonly GameSessionAbortCoordinator _abortCoordinator;

    public GameSessionLeaseService(
        IGameSessionStore sessions,
        IGameSessionAbortState abortSessions,
        IGameSessionClaimStore claims,
        ILogger<GameSessionLeaseService> logger,
        GameSessionAbortCoordinator abortCoordinator)
    {
        _sessions = sessions;
        _abortSessions = abortSessions;
        _claims = claims;
        _logger = logger;
        _abortCoordinator = abortCoordinator;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(GameSessionClaimOptions.RenewalInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RenewSessionsAsync(stoppingToken);
        }
    }

    internal async Task RenewSessionsAsync(CancellationToken cancellationToken)
    {
        var pendingCleanupSessions = await _sessions.FindSessionsPendingCleanup(cancellationToken);
        var deferredAbortSessions = await _abortSessions.FindSessionsPendingAbort(cancellationToken);
        foreach (var session in await _sessions.FindAll(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (session is IGameWorldSession worldSession &&
                await _sessions.FindPendingWorldSessionPreviousClaimId(worldSession, cancellationToken) != null)
            {
                continue;
            }

            try
            {
                var renewalStartedAt = DateTimeOffset.UtcNow;
                if (await _claims.RenewAsync(session.MasterId, session.SessionClaimId, cancellationToken))
                {
                    GameWorldMetrics.RecordSessionLeaseRenewal(LeaseRenewalOutcome.Success);
                    session.ClaimLeaseValidUntil =
                        renewalStartedAt + GameSessionClaimOptions.LeaseDuration;
                    continue;
                }

                GameWorldMetrics.RecordSessionLeaseRenewal(LeaseRenewalOutcome.Lost);
                _logger.LogWarning("Lost active game-session claim for account '{masterId}' and session '{sessionClaimId}'. Aborting the connection.",
                    session.MasterId, session.SessionClaimId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                GameWorldMetrics.RecordSessionLeaseRenewal(LeaseRenewalOutcome.Cancelled);
                throw;
            }
            catch (Exception ex)
            {
                GameWorldMetrics.RecordSessionLeaseRenewal(LeaseRenewalOutcome.Error);
                var nextRenewalAttemptAt = DateTimeOffset.UtcNow + GameSessionClaimOptions.RenewalInterval;
                if (nextRenewalAttemptAt < session.ClaimLeaseValidUntil)
                {
                    _logger.LogError(ex, "Failed to renew active game-session claim for account '{masterId}'; keeping the session for the next lease cycle.",
                        session.MasterId);
                    continue;
                }

                _logger.LogWarning(ex, "Failed to renew active game-session claim for account '{masterId}' before the known lease deadline; aborting the connection.",
                    session.MasterId);
            }

            try
            {
                await _abortCoordinator.ReserveAndAbortLostSessionAsync(session, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to reconcile the lost game-session connection for account '{masterId}' and session '{sessionClaimId}'.",
                    session.MasterId,
                    session.SessionClaimId);
            }
        }

        await ReconcileDeferredClaimReleasesAsync(pendingCleanupSessions, cancellationToken);
        await ReconcileDeferredConnectionAbortsAsync(deferredAbortSessions, cancellationToken);
    }

    private async Task ReconcileDeferredClaimReleasesAsync(
        IReadOnlyList<IGameSession> pendingSessions,
        CancellationToken cancellationToken)
    {
        foreach (var pendingSession in pendingSessions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var released = await _claims.ReleaseAsync(
                    pendingSession.MasterId,
                    pendingSession.SessionClaimId,
                    cancellationToken);
                await _sessions.TryRemovePendingSessionCleanup(pendingSession);
                if (released)
                {
                    _logger.LogInformation(
                        "Released deferred world-session claim '{sessionClaimId}' for account '{masterId}'.",
                        pendingSession.SessionClaimId,
                        pendingSession.MasterId);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex,
                    "Failed to reconcile deferred world-session claim '{sessionClaimId}' for account '{masterId}'; it will be retried on the next lease cycle.",
                    pendingSession.SessionClaimId,
                    pendingSession.MasterId);
            }
        }
    }

    private async Task ReconcileDeferredConnectionAbortsAsync(
        IReadOnlyList<IGameSession> deferredSessions,
        CancellationToken cancellationToken)
    {
        foreach (var session in deferredSessions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await _abortCoordinator.AbortPendingSessionAsync(session, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to reconcile deferred connection abort for '{connectionId}'; it will be retried on the next lease cycle.",
                    session.ConnectionId);
            }
        }
    }

}

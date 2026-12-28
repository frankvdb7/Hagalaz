using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model;

using Hagalaz.Services.GameWorld.Model;

namespace Hagalaz.Services.GameWorld.Store
{
    public interface IGameSessionStore
    {
        ValueTask<bool> TryAdd(IGameSession session, CancellationToken cancellationToken = default);

        ValueTask<bool> TryReserveWorldSession(IGameWorldSession session, string? previousSessionClaimId, CancellationToken cancellationToken = default);

        ValueTask<(bool Committed, IGameSession? ReplacedSession)> TryCommitWorldSession(IGameWorldSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<bool> TryMoveToPendingClaimCleanup(IGameSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<bool> IsPendingWorldSession(IGameSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<string?> FindPendingWorldSessionPreviousClaimId(IGameWorldSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<bool> TryRemovePendingWorldSession(IGameSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<bool> TryAddPendingClaimCleanup(IGameSession session, CancellationToken cancellationToken = default);

        ValueTask<bool> TryRemovePendingSessionCleanup(IGameSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<IReadOnlyList<IGameSession>> FindSessionsPendingCleanup(CancellationToken cancellationToken = default);

        ValueTask<(bool Found, IGameSession? Session)> TryGetValue(string connectionId, CancellationToken cancellationToken = default);

        ValueTask<(bool Removed, IGameSession? Session)> TryRemove(IGameSession expectedSession, CancellationToken cancellationToken = default);

        ValueTask<IGameSession?> FindByMasterId(uint masterId, CancellationToken cancellationToken = default);

        ValueTask<IGameWorldSession?> FindWorldSessionByMasterId(uint masterId, CancellationToken cancellationToken = default);

        ValueTask<IReadOnlyList<IGameSession>> FindAll(CancellationToken cancellationToken = default);
    }
}

using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model;

namespace Hagalaz.Services.GameWorld.Store;

/// <summary>
/// Exposes the atomic local state transitions used to reconcile connection aborts.
/// The implementation is the same singleton as <see cref="IGameSessionStore"/>.
/// </summary>
public interface IGameSessionAbortState
{
    ValueTask<bool> TryMoveToPendingAbort(IGameSession expectedSession, CancellationToken cancellationToken = default);

    ValueTask<bool> TryBeginPendingSessionAbort(IGameSession expectedSession, CancellationToken cancellationToken = default);

    ValueTask<bool> TryRemovePendingSessionAbort(IGameSession expectedSession, CancellationToken cancellationToken = default);

    ValueTask<bool> TryReleasePendingSessionAbort(IGameSession expectedSession, CancellationToken cancellationToken = default);

    ValueTask<IReadOnlyList<IGameSession>> FindSessionsPendingAbort(CancellationToken cancellationToken = default);
}

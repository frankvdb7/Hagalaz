using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Services.GameWorld.Model;

namespace Hagalaz.Services.GameWorld.Services
{
    public interface IGameSessionService
    {
        public Task<IGameSession?> FindByMasterId(uint masterId, CancellationToken cancellationToken = default);
        public Task<IGameWorldSession?> FindWorldSessionByMasterId(uint masterId, CancellationToken cancellationToken = default);
        public Task<(IGameSession Session, bool Created)> AddSession(uint masterId, string connectionId, CancellationToken cancellationToken = default);
        public Task<(IGameSession? Session, bool Created)> TryAddWorldSession(uint masterId, string connectionId, CancellationToken cancellationToken = default);
        public Task<(IGameSession? Session, bool Created)> TryAddWorldSession(uint masterId, string connectionId, string? lobbySessionClaimId, CancellationToken cancellationToken = default);
        public Task<bool> CommitWorldSession(IGameSession expectedSession, CancellationToken cancellationToken = default);
        public Task<bool> RemoveSession(IGameSession expectedSession, CancellationToken cancellationToken = default);
    }
}

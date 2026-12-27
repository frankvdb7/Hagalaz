using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Services.GameWorld.Network.Model;

namespace Hagalaz.Services.GameWorld.Services
{
    public interface IGameConnectionService
    {
        public Task<IGameConnection?> FindById(string connectionId);
        public Task<IGameConnection?> FindByMasterId(uint masterId, CancellationToken cancellationToken = default);
        public IAsyncEnumerable<IGameConnection> FindAll();
    }
}

using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class LodestoneService : ILodestoneService
    {
        private static readonly Expression<Func<GameobjectLodestone, LodestoneDto>> ProjectLodestone = src => new LodestoneDto
        {
            ComponentId = src.ButtonId,
            GameObjectId = (int)src.GameobjectId,
            StateId = src.StateId ?? string.Empty,
            CoordX = src.CoordX,
            CoordY = src.CoordY,
            CoordZ = src.CoordZ
        };

        private readonly ILodestoneRepository _lodestoneRepository;

        public LodestoneService(ILodestoneRepository lodestoneRepository)
        {
            _lodestoneRepository = lodestoneRepository;
        }

        public Task<LodestoneDto?> FindByGameObjectId(int id, CancellationToken cancellationToken = default) =>
            _lodestoneRepository.FindAll().Where(l => l.GameobjectId == id).AsNoTracking().Select(ProjectLodestone).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<LodestoneDto>> FindAll(CancellationToken cancellationToken = default) =>
            await _lodestoneRepository.FindAll().AsNoTracking().Select(ProjectLodestone).ToListAsync(cancellationToken);
    }
}
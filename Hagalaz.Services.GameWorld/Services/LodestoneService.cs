using System.Linq;
using System.Linq.Expressions;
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

        public Task<LodestoneDto?> FindByGameObjectId(int id) => _lodestoneRepository.FindAll().Where(l => l.GameobjectId == id).AsNoTracking().Select(ProjectLodestone).FirstOrDefaultAsync();

        public async Task<IReadOnlyList<LodestoneDto>> FindAll() => await _lodestoneRepository.FindAll().AsNoTracking().Select(ProjectLodestone).ToListAsync();
    }
}
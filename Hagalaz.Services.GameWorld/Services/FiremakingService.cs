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
    public class FiremakingService : IFiremakingService
    {
        private static readonly Expression<Func<SkillsFiremakingDefinition, FiremakingDto>> ProjectFiremaking = src => new FiremakingDto
        {
            ItemId = src.ItemId,
            RequiredLevel = src.RequiredLevel,
            Experience = (double)src.Experience,
            FireObjectId = (int)src.FireObjectId,
            Ticks = (int)src.Ticks
        };

        private readonly IFiremakingRepository _firemakingRepository;

        public FiremakingService(IFiremakingRepository firemakingRepository)
        {
            _firemakingRepository = firemakingRepository;
        }

        public Task<FiremakingDto?> FindByLogId(int logId, CancellationToken cancellationToken = default) =>
            _firemakingRepository.FindAll().Where(f => f.ItemId == logId).Select(ProjectFiremaking).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<FiremakingDto>> FindAllLogs(CancellationToken cancellationToken = default) =>
            await _firemakingRepository.FindAll().Select(ProjectFiremaking).ToListAsync(cancellationToken);
    }
}
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class MusicService : IMusicService
    {
        private readonly IMusicLocationRepository _musicLocationRepository;
        private readonly IMusicDefinitionRepository _musicDefinitionRepository;

        public MusicService(IMusicLocationRepository musicLocationRepository, IMusicDefinitionRepository musicDefinitionRepository)
        {
            _musicLocationRepository = musicLocationRepository;
            _musicDefinitionRepository = musicDefinitionRepository;
        }

        public async Task<IReadOnlyList<int>> FindMusicIdsByRegionId(int regionId, CancellationToken cancellationToken = default) => await _musicLocationRepository.FindAll()
            .Where(m => m.RegionId == regionId)
            .Select(m => (int)m.MusicId)
            .ToListAsync(cancellationToken);

        public async Task<MusicDto?> FindMusicByIndex(int index, CancellationToken cancellationToken = default) => await _musicDefinitionRepository.FindAll()
            .Where(m => m.Id == index)
            .Select(m => new MusicDto { Id = m.Id, Name = m.Name, Hint = m.Hint })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
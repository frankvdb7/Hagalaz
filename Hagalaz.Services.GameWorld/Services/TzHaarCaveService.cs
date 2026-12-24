using System.Linq;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class TzHaarCaveService : ITzHaarCaveService
    {
        private readonly ITzhaarWaveDefinitionRepository _waveDefinitionRepository;

        public TzHaarCaveService(ITzhaarWaveDefinitionRepository waveDefinitionRepository)
        {
            _waveDefinitionRepository = waveDefinitionRepository;
        }

        public async Task<IReadOnlyList<WaveDto>> FindAllWaves() => await _waveDefinitionRepository.FindAll()
            .Select(src => new WaveDto
            {
                WaveId = (int)src.WaveId,
                Npcs = new List<WaveDto.NpcWaveDto> { new(src.NpcId, (int)src.Count) }
            })
            .ToListAsync();
    }
}
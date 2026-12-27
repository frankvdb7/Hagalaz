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
    public class PrayerService : IPrayerService
    {
        private static readonly Expression<Func<SkillsPrayerDefinition, PrayerDto>> ProjectPrayer = src => new PrayerDto
        {
            ItemId = src.ItemId,
            Experience = (double)src.Experience,
            Type = Enum.Parse<PrayerDtoType>(src.Type)
        };

        private readonly IPrayerRepository _prayerRepository;

        public PrayerService(IPrayerRepository prayerRepository)
        {
            _prayerRepository = prayerRepository;
        }

        public Task<PrayerDto?> FindById(int itemId, CancellationToken cancellationToken = default) =>
            _prayerRepository.FindAll().Where(p => p.ItemId == itemId).Select(ProjectPrayer).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<PrayerDto>> FindAllByType(PrayerDtoType definitionType, CancellationToken cancellationToken = default)
        {
            var typeName = definitionType.ToString();
            return await _prayerRepository.FindAll().Where(p => p.Type == typeName).Select(ProjectPrayer).ToListAsync(cancellationToken);
        }
    }
}
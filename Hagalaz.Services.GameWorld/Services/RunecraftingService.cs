using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Utilities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class RunecraftingService : IRunecraftingService
    {
        private readonly IRunecraftingRepository _runecraftingRepository;

        public RunecraftingService(IRunecraftingRepository runecraftingRepository)
        {
            _runecraftingRepository = runecraftingRepository;
        }

        public async Task<IReadOnlyList<RunecraftingDto>> FindAllAltars() => await QueryAltars(_runecraftingRepository.FindAll());

        public Task<RunecraftingDto?> FindAltarById(int altarId) => QueryAltar(e => e.AltarId == altarId);

        public Task<RunecraftingDto?> FindAltarByRuinId(int ruinId) => QueryAltar(e => e.RuinId == ruinId);

        public Task<RunecraftingDto?> FindAltarByRiftId(int riftId) => QueryAltar(e => e.RiftId == riftId);

        public Task<RunecraftingDto?> FindAltarByPortalId(int portalId) => QueryAltar(e => e.PortalId == portalId);

        private async Task<RunecraftingDto?> QueryAltar(Expression<Func<SkillsRunecraftingDefinition, bool>> predicate)
        {
            var results = await QueryAltars(_runecraftingRepository.FindAll().Where(predicate));
            return results.FirstOrDefault();
        }

        private static async Task<IReadOnlyList<RunecraftingDto>> QueryAltars(IQueryable<SkillsRunecraftingDefinition> query)
        {
            var rows = await query
                .Select(src => new
                {
                    src.AltarId,
                    src.PortalId,
                    src.RuinId,
                    src.RiftId,
                    src.RuneId,
                    src.TiaraId,
                    src.TalismanId,
                    src.RequiredLevel,
                    src.Experience,
                    src.AltarLocation,
                    src.RuinLocation,
                    src.RiftLocation,
                    src.LevelCountMultipliers
                })
                .ToListAsync();
            return rows.Select(src => new RunecraftingDto
            {
                AltarId = (int)src.AltarId,
                PortalId = (int)src.PortalId,
                RuinId = (int)src.RuinId,
                RiftId = (int)src.RiftId,
                RuneId = src.RuneId,
                TiaraId = src.TiaraId,
                TalismanId = src.TalismanId,
                RequiredLevel = src.RequiredLevel,
                Experience = (double)src.Experience,
                AltarLocation = SkillsMappings.ToLocation(src.AltarLocation),
                RuinLocation = SkillsMappings.ToLocation(src.RuinLocation),
                RiftLocation = SkillsMappings.ToLocation(src.RiftLocation),
                LevelCountMultipliers = StringUtilities.SelectIntFromString(src.LevelCountMultipliers).ToArray()
            }).ToList();
        }
    }
}
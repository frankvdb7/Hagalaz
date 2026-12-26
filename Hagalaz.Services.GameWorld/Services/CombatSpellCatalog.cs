using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services
{
    /// <summary>
    /// Serves combat spell definitions from an in-memory read model loaded once at startup, so the synchronous widget lifecycle never waits on the database.
    /// </summary>
    public class CombatSpellCatalog : ICombatSpellCatalog, IStartupService
    {
        private readonly IServiceProvider _serviceProvider;

        public CombatSpellCatalog(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

        public IReadOnlyList<CombatSpellDto> CombatSpells { get; private set; } = [];

        public async Task LoadAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _serviceProvider.CreateScope();
            var definitions = await scope.ServiceProvider.GetRequiredService<IMagicCombatSpellsRepository>().FindAll()
                .AsNoTracking()
                .Select(src => new
                {
                    src.ButtonId,
                    src.SpellBook,
                    src.BaseDamage,
                    src.BaseExperience,
                    src.ProjectileId,
                    src.CastAnimationId,
                    src.CastGraphicId,
                    src.EndGraphicId,
                    src.AutocastConfig,
                    src.RequiredLevel,
                    src.RequiredRunes,
                    src.RequiredRunesCounts
                })
                .ToListAsync(cancellationToken);
            CombatSpells = definitions
                .Select(src => SkillsMappings.ToCombatSpellDto(
                    src.ButtonId, src.SpellBook, (int)src.BaseDamage, src.BaseExperience, src.ProjectileId,
                    src.CastAnimationId, src.CastGraphicId, src.EndGraphicId, (int)src.AutocastConfig,
                    src.RequiredLevel, src.RequiredRunes, src.RequiredRunesCounts))
                .ToList();
        }
    }
}

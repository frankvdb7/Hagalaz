using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Data;

public sealed class ConstructionDefinitionRepository(HagalazDbContext context)
{
    public Task<SkillsConstructionRoomDefinition[]> FindRoomsAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionRooms.AsNoTracking().OrderBy(row => row.RequiredLevel).ThenBy(row => row.RoomKey).ToArrayAsync(cancellationToken);

    public Task<SkillsConstructionHotspotDefinition[]> FindHotspotsAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionHotspots.AsNoTracking().OrderBy(row => row.RoomKey).ThenBy(row => row.HotspotKey).ToArrayAsync(cancellationToken);

    public Task<SkillsConstructionFurnitureDefinition[]> FindFurnitureAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionFurniture.AsNoTracking().Include(recipe => recipe.Ingredients).OrderBy(row => row.RequiredLevel).ToArrayAsync(cancellationToken);

    public Task<SkillsConstructionProgressionDefinition?> FindProgressionAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionProgression.AsNoTracking().SingleOrDefaultAsync(row => row.Id == 1, cancellationToken);

    public Task<SkillsConstructionKitchenContentDefinition?> FindKitchenContentAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionKitchenContent.AsNoTracking().SingleOrDefaultAsync(row => row.Id == 1, cancellationToken);
}

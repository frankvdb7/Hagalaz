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

    public Task<SkillsConstructionFurnitureDefinition[]> FindFurnitureAsync(CancellationToken cancellationToken) =>
        context.SkillsConstructionFurniture.AsNoTracking().Include(recipe => recipe.Ingredients).OrderBy(row => row.RequiredLevel).ToArrayAsync(cancellationToken);
}

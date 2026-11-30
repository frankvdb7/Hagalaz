using System.Collections.Frozen;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

/// <summary>Serves Thieving definitions from in-memory read models loaded at startup.</summary>
public sealed class ThievingService : IThievingService, IStartupService
{
    private readonly IServiceProvider _serviceProvider;
    private FrozenDictionary<int, ThievingPickpocketDefinitionDto> _pickpocketDefinitions = FrozenDictionary<int, ThievingPickpocketDefinitionDto>.Empty;
    private FrozenDictionary<int, ThievingStallDefinitionDto> _stallDefinitions = FrozenDictionary<int, ThievingStallDefinitionDto>.Empty;

    public ThievingService(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public ThievingPickpocketDefinitionDto? FindPickpocketByNpcId(int npcId) => _pickpocketDefinitions.GetValueOrDefault(npcId);

    public ThievingStallDefinitionDto? FindStallByGameObjectId(int gameObjectId) => _stallDefinitions.GetValueOrDefault(gameObjectId);

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IThievingDefinitionRepository>();
        var pickpocketDefinitions = await repository.FindAllPickpocketDefinitions()
            .Include(definition => definition.Npcs)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var stallDefinitions = await repository.FindAllStallDefinitions()
            .Include(definition => definition.GameObjects)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        _pickpocketDefinitions = pickpocketDefinitions.SelectMany(definition => definition.Npcs.Select(npc => new ThievingPickpocketDefinitionDto
        {
            DefinitionId = definition.DefinitionId,
            NpcId = npc.NpcId,
            RequiredLevel = definition.RequiredLevel,
            Experience = (double)definition.Experience,
            FailureDamage = definition.FailureDamage,
            ExtraLootThievingLevel = definition.ExtraLootThievingLevel,
            ExtraLootAgilityLevel = definition.ExtraLootAgilityLevel
        })).ToFrozenDictionary(definition => definition.NpcId);

        _stallDefinitions = stallDefinitions.SelectMany(definition => definition.GameObjects.Select(gameObject => new ThievingStallDefinitionDto
        {
            DefinitionId = definition.DefinitionId,
            GameObjectId = gameObject.GameObjectId,
            RequiredLevel = definition.RequiredLevel,
            Experience = (double)definition.Experience,
            RespawnTicks = definition.RespawnTicks,
            NpcOwnerId = definition.NpcOwnerId,
            EmptyGameObjectId = definition.EmptyGameObjectId
        })).ToFrozenDictionary(definition => definition.GameObjectId);
    }
}

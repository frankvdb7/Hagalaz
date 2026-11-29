using System.Collections.Frozen;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

/// <summary>
/// Serves Smithing definitions from an in-memory read model loaded at startup.
/// </summary>
public sealed class SmithingService : ISmithingService, IStartupService
{
    private readonly IServiceProvider _serviceProvider;
    private FrozenDictionary<int, SmithingDto> _definitionsByBarId = FrozenDictionary<int, SmithingDto>.Empty;
    private IReadOnlyList<SmithingDto> _definitions = [];

    public SmithingService(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public SmithingDto? FindByBarId(int barId) => _definitionsByBarId.GetValueOrDefault(barId);

    public IReadOnlyList<SmithingDto> FindAll() => _definitions;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var definitions = await scope.ServiceProvider.GetRequiredService<ISmithingDefinitionRepository>().FindAll()
            .Include(bar => bar.OreRequirements)
            .Include(bar => bar.ForgingOptions)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var readModel = definitions.OrderBy(bar => bar.DisplayOrder).ThenBy(bar => bar.BarId).Select(bar => new SmithingDto
        {
            BarId = bar.BarId,
            RequiredSmithingLevel = bar.RequiredSmithingLevel,
            SmeltingExperience = (double)bar.SmeltingExperience,
            ForgingExperience = (double)bar.ForgingExperience,
            RequiredOres = bar.OreRequirements.OrderBy(ore => ore.Position)
                .Select(ore => new ItemDto(ore.OreId, ore.OreCount)).ToArray(),
            ForgingOptions = bar.ForgingOptions.OrderBy(option => option.Position)
                .Select(option => new SmithingForgingOptionDto
                {
                    Position = option.Position,
                    Product = new ItemDto(option.ProductId ?? 0, option.ProductCount),
                    RequiredSmithingLevel = option.RequiredSmithingLevel,
                    RequiredBarCount = option.RequiredBarCount
                }).ToArray()
        }).ToArray();

        _definitions = readModel;
        _definitionsByBarId = readModel.ToFrozenDictionary(bar => bar.BarId);
    }
}

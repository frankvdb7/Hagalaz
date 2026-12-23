using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Seeds the standard jewellery enchanting spell definitions and resource-to-product mappings.
/// Existing rows are preserved so operator changes are not overwritten.
/// </summary>
public sealed class MagicEnchantDefinitionSeeder(HagalazDbContext context, ILogger<MagicEnchantDefinitionSeeder> logger) : IGameWorldSeeder
{
    private static readonly SkillsMagicEnchantDefinition[] _definitions =
    [
        new() { ButtonId = 29, RequiredRunes = "564,555", RequiredRunesCounts = "1,1", RequiredLevel = 7, Experience = 17.5m, GraphicId = 114 },
        new() { ButtonId = 41, RequiredRunes = "564,556", RequiredRunesCounts = "1,3", RequiredLevel = 27, Experience = 37m, GraphicId = 114 },
        new() { ButtonId = 53, RequiredRunes = "564,554", RequiredRunesCounts = "1,5", RequiredLevel = 49, Experience = 59m, GraphicId = 115 },
        new() { ButtonId = 61, RequiredRunes = "564,557", RequiredRunesCounts = "1,10", RequiredLevel = 57, Experience = 67m, GraphicId = 115 },
        new() { ButtonId = 76, RequiredRunes = "564,555,557", RequiredRunesCounts = "1,15,15", RequiredLevel = 68, Experience = 78m, GraphicId = 116 },
        new() { ButtonId = 88, RequiredRunes = "564,557,554", RequiredRunesCounts = "1,20,20", RequiredLevel = 87, Experience = 97m, GraphicId = 452 }
    ];

    private static readonly SkillsMagicEnchantProduct[] _products =
    [
        new() { ButtonId = 29, ResourceId = 1637, ProductId = 2550 },
        new() { ButtonId = 29, ResourceId = 1656, ProductId = 3853 },
        new() { ButtonId = 29, ResourceId = 11072, ProductId = 11074 },
        new() { ButtonId = 29, ResourceId = 1694, ProductId = 1727 },
        new() { ButtonId = 41, ResourceId = 1639, ProductId = 2552 },
        new() { ButtonId = 41, ResourceId = 1658, ProductId = 5521 },
        new() { ButtonId = 41, ResourceId = 11076, ProductId = 11079 },
        new() { ButtonId = 41, ResourceId = 1696, ProductId = 1729 },
        new() { ButtonId = 53, ResourceId = 1641, ProductId = 2568 },
        new() { ButtonId = 53, ResourceId = 1660, ProductId = 11194 },
        new() { ButtonId = 53, ResourceId = 11085, ProductId = 11088 },
        new() { ButtonId = 53, ResourceId = 1698, ProductId = 1725 },
        new() { ButtonId = 61, ResourceId = 1643, ProductId = 2570 },
        new() { ButtonId = 61, ResourceId = 1662, ProductId = 11090 },
        new() { ButtonId = 61, ResourceId = 11092, ProductId = 11095 },
        new() { ButtonId = 61, ResourceId = 1700, ProductId = 1731 },
        new() { ButtonId = 76, ResourceId = 1645, ProductId = 2572 },
        new() { ButtonId = 76, ResourceId = 1664, ProductId = 11105 },
        new() { ButtonId = 76, ResourceId = 11115, ProductId = 11118 },
        new() { ButtonId = 76, ResourceId = 1702, ProductId = 1712 },
        new() { ButtonId = 88, ResourceId = 6575, ProductId = 6583 },
        new() { ButtonId = 88, ResourceId = 6577, ProductId = 11128 },
        new() { ButtonId = 88, ResourceId = 11130, ProductId = 11133 },
        new() { ButtonId = 88, ResourceId = 6581, ProductId = 6585 }
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingDefinitions = (await context.SkillsMagicEnchantDefinitions.AsNoTracking()
            .Select(d => d.ButtonId).ToListAsync(cancellationToken)).ToHashSet();

        foreach (var definition in _definitions.Where(d => !existingDefinitions.Contains(d.ButtonId)))
        {
            context.SkillsMagicEnchantDefinitions.Add(definition);
            logger.LogInformation("Seeded Magic enchanting spell definition {ButtonId}.", definition.ButtonId);
        }

        await context.SaveChangesAsync(cancellationToken);

        var existingProducts = (await context.SkillsMagicEnchantProducts.AsNoTracking()
            .Select(p => p.ResourceId).ToListAsync(cancellationToken)).ToHashSet();

        foreach (var product in _products.Where(p => !existingProducts.Contains(p.ResourceId)))
        {
            context.SkillsMagicEnchantProducts.Add(product);
            logger.LogInformation("Seeded Magic enchanting product {ResourceId} -> {ProductId}.", product.ResourceId, product.ProductId);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}

using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Testing;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests;

internal static class ConstructionTestData
{
    public static ConstructionKitchenContent KitchenContent { get; } = CreateKitchenContent();

    private static ConstructionKitchenContent CreateKitchenContent()
    {
        ConstructionTeapotDefinition Teapot(int empty, int leaves, int firstTea) =>
            new(empty, leaves, [firstTea, firstTea + 2, firstTea + 4, firstTea + 6]);
        return new(7742,
            [
                new(7740, 7742, 2, PercentBoost: 4, AttackDrainPercent: 7, Healing: 10),
                new(7752, 7742, 19, FlatBoost: 1, AttackDrain: 2, StrengthDrain: 2, Healing: 20),
                new(7744, 7742, 2, FlatBoost: 2, AttackDrain: 4, Healing: 10),
                new(7746, 7742, 15, FlatBoost: 1, AttackDrain: 4, Healing: 10),
                new(7748, 7742, 2, FlatBoost: 2, AttackDrain: 4, Healing: 10),
                new(7754, 7742, 7, FlatBoost: 1, PercentBoost: 5, AttackDrain: 2, StrengthDrain: 2, Healing: 10)
            ],
            new(7688, 7690, 7691, 7738, 1927, 1925, 20, 52, 3,
                [Teapot(7702, 7700, 7692), Teapot(7714, 7712, 7704), Teapot(7726, 7724, 7716)],
                [new(7728, 7730, 7731, 1), new(7732, 7733, 7734, 2), new(7735, 7736, 7737, 3)]));
    }

    public static IConstructionCatalog CreateCatalog()
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.HouseContent.Returns(ConstructionTestDefinitions.HouseContent);
        catalog.KitchenContent.Returns(KitchenContent);
        return catalog;
    }
}

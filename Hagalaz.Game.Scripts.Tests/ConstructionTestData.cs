using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests;

internal static class ConstructionTestData
{
    public static ConstructionKitchenContent KitchenContent { get; } = new(7742,
        [
            new(7740, 7742, 2, PercentBoost: 4, AttackDrainPercent: 7, Healing: 10),
            new(7752, 7742, 19, FlatBoost: 1, AttackDrain: 2, StrengthDrain: 2, Healing: 20),
            new(7744, 7742, 2, FlatBoost: 2, AttackDrain: 4, Healing: 10),
            new(7746, 7742, 15, FlatBoost: 1, AttackDrain: 4, Healing: 10),
            new(7748, 7742, 2, FlatBoost: 2, AttackDrain: 4, Healing: 10),
            new(7754, 7742, 7, FlatBoost: 1, PercentBoost: 5, AttackDrain: 2, StrengthDrain: 2, Healing: 10)
        ],
        new(7688, 7690, 7691, 7738, 1927, 1925, 20, 52, 3,
            [new(7702, 7700, [7692, 7694, 7696, 7698]), new(7714, 7712, [7704, 7706, 7708, 7710]), new(7726, 7724, [7716, 7718, 7720, 7722])],
            [new(7728, 7730, 7731, 1), new(7732, 7733, 7734, 2), new(7735, 7736, 7737, 3)]));

    public static IConstructionCatalog CreateCatalog()
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.KitchenContent.Returns(KitchenContent);
        catalog.HouseKitchenItemScriptIds.Returns(ImmutableArray<int>.Empty);
        return catalog;
    }
}

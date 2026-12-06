using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Construction;

[TestClass]
public sealed class ConstructionSkillServiceTests
{
    [TestMethod]
    public void FurnitureChoices_ApplyLevelPredecessorAndWorkbenchRulesForQueryAndExecution()
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        var basicChair = new ConstructionFurnitureDefinition("BasicChair", 1001, 2001, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Chair", FlatpackItemId: 3001);
        var oakChair = new ConstructionFurnitureDefinition("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20,
            "Chair", PredecessorKey: "BasicChair", FlatpackItemId: 3002);
        var workbench = new ConstructionFurnitureDefinition("Workbench", 1003, 2003, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Workbench", FlatpackLevelLimit: 5);
        var mahoganyChair = new ConstructionFurnitureDefinition("MahoganyChair", 1004, 2004, 10, [new(1, 1)], [], 0, 1, 1, 30,
            "Chair", FlatpackItemId: 3003);
        catalog.Furniture.Returns([basicChair, oakChair, workbench, mahoganyChair]);

        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);
        var chairHotspot = new ConstructionHotspotDefinition("Parlour", "Chair", "Chair", 1);
        var workbenchHotspot = new ConstructionHotspotDefinition("Workshop", "Workbench", "Workbench", 2);

        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, ConstructionFurnitureAction.Build).Select(recipe => recipe.Key).ToArray());
        Assert.IsEmpty(service.FindFurnitureChoices(character, chairHotspot, basicChair, ConstructionFurnitureAction.Upgrade));
        CollectionAssert.AreEqual(new[] { basicChair.Key, mahoganyChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, ConstructionFurnitureAction.InstallFlatpack).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, ConstructionFurnitureAction.MakeFlatpack).Select(recipe => recipe.Key).ToArray());

        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(5);
        CollectionAssert.AreEqual(new[] { oakChair.Key }, service.FindFurnitureChoices(character, chairHotspot, basicChair, ConstructionFurnitureAction.Upgrade).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key, oakChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, ConstructionFurnitureAction.MakeFlatpack).Select(recipe => recipe.Key).ToArray());
    }
}

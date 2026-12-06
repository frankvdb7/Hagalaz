using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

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
            "Chair", PredecessorKey: "BasicChair");
        var workbench = new ConstructionFurnitureDefinition("Workbench", 1003, 2003, 1, [new(1, 1)], [], 0, 1, 1, 10,
            "Workbench", FlatpackLevelLimit: 5);
        var mahoganyChair = new ConstructionFurnitureDefinition("MahoganyChair", 1004, 2004, 5, [new(1, 1)], [], 0, 1, 1, 30,
            "Chair", FlatpackItemId: 3003);
        catalog.Furniture.Returns([basicChair, oakChair, workbench, mahoganyChair]);

        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(1);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);
        var chairHotspot = new ConstructionHotspotDefinition("Parlour", "Chair", "Chair", 1);
        var workbenchHotspot = new ConstructionHotspotDefinition("Workshop", "Workbench", "Workbench", 2);

        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, BuildFurniture).Select(recipe => recipe.Key).ToArray());
        Assert.IsEmpty(service.FindFurnitureChoices(character, chairHotspot, basicChair, UpgradeFurniture));
        CollectionAssert.AreEqual(new[] { basicChair.Key, mahoganyChair.Key }, service.FindFurnitureChoices(character, chairHotspot, null, InstallFlatpack).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, MakeFlatpack).Select(recipe => recipe.Key).ToArray());

        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(5);
        CollectionAssert.AreEqual(new[] { oakChair.Key }, service.FindFurnitureChoices(character, chairHotspot, basicChair, UpgradeFurniture).Select(recipe => recipe.Key).ToArray());
        CollectionAssert.AreEqual(new[] { basicChair.Key, mahoganyChair.Key }, service.FindFurnitureChoices(character, workbenchHotspot, workbench, MakeFlatpack).Select(recipe => recipe.Key).ToArray());
    }

    [TestMethod]
    [DataRow(4, 5, true)]
    [DataRow(5, 4, false)]
    public void AvailableRoomsUseEffectiveLevelForRoomRequirementsButPermanentLevelForProgression(
        int permanentLevel, int effectiveLevel, bool isAvailable)
    {
        var catalog = Substitute.For<IConstructionCatalog>();
        catalog.Rooms.Returns([new ConstructionRoomDefinition("Kitchen", "Kitchen", 5, 100, 1, 1)]);
        catalog.Progression.Returns(new ConstructionProgression(1000, 3, 10, [], []));
        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        statistics.LevelForExperience(StatisticsConstants.Construction).Returns(permanentLevel);
        statistics.GetSkillLevel(StatisticsConstants.Construction).Returns(effectiveLevel);
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance, catalog);

        var rooms = service.FindAvailableRooms(character, 2, 2, 0);
        var availableRoom = service.FindAvailableRoom(character, 2, 2, 0, new ConstructionRoomKey("Kitchen"));

        Assert.AreEqual(isAvailable, rooms.Any(room => room.Key == new ConstructionRoomKey("Kitchen")));
        Assert.AreEqual(isAvailable, availableRoom is not null);
    }

    [TestMethod]
    [DataRow(BuildFurniture, true)]
    [DataRow(UpgradeFurniture, true)]
    [DataRow(InstallFlatpack, false)]
    public void CompleteFurniturePlacementAwardsExperienceOnlyForMaterialBuilds(PlayerOwnedHouseAction action, bool awardsExperience)
    {
        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        character.Statistics.Returns(statistics);
        var recipe = new ConstructionFurnitureDefinition("OakChair", 1002, 2002, 5, [new(1, 1)], [], 0, 1, 1, 20, "Chair");
        var service = new ConstructionSkillService(Substitute.For<IItemBuilder>(), NullLogger<ConstructionSkillService>.Instance,
            Substitute.For<IConstructionCatalog>());

        service.CompleteFurniturePlacement(character, recipe, action);

        if (awardsExperience)
            statistics.Received(1).AddExperience(StatisticsConstants.Construction, recipe.BaseExperience);
        else
            statistics.DidNotReceive().AddExperience(Arg.Any<int>(), Arg.Any<double>());
    }
}

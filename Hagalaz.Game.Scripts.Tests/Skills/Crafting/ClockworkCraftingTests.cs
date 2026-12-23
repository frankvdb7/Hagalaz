using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Skills.Crafting;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Crafting;

[TestClass]
public sealed class ClockworkCraftingTests
{
    [TestMethod]
    [DataRow(7, 2353, 2353, 0)]
    [DataRow(8, 2351, 2351, 0)]
    [DataRow(8, 2353, 8792, 1)]
    public void MakeClockwork_RequiresCraftingLevelAndReplacesSteelBarInFullInventory(int craftingLevel, int carriedItem,
        int expectedItem, int experienceAwards)
    {
        var inventory = new ComposedTestContainer(1);
        inventory.SetItem(0, ComposedTestContainer.CreateTestItem(carriedItem));
        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        statistics.GetSkillLevel(StatisticsConstants.Crafting).Returns(craftingLevel);
        character.Inventory.Returns(inventory);
        character.Statistics.Returns(statistics);
        var service = new CraftingSkillService(new TestItemBuilder(ComposedTestContainer.CreateTestItem));

        service.MakeClockwork(character);

        Assert.AreEqual(expectedItem, inventory.Items[0]?.Id);
        statistics.Received(experienceAwards).AddExperience(StatisticsConstants.Crafting, 15);
    }
}

using Hagalaz.Game.Abstractions.Builders.Region;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Prayer;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Prayer;

[TestClass]
public sealed class ChapelOfferingTests
{
    [TestMethod]
    public void OfferingRechecksPrayerBonusAndStopsWhenAltarIsUnavailable()
    {
        const int bones = 526;
        var inventory = new ComposedTestContainer(3);
        for (var slot = 0; slot < 3; slot++)
            inventory.SetItem(slot, ComposedTestContainer.CreateTestItem(bones));

        var character = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        var provider = Substitute.For<IServiceProvider>();
        provider.GetService(typeof(IRegionUpdateBuilder)).Returns(Substitute.For<IRegionUpdateBuilder>());
        character.Inventory.Returns(inventory);
        character.Statistics.Returns(statistics);
        character.ServiceProvider.Returns(provider);
        var altar = Substitute.For<IGameObject>();
        altar.Location.Returns(Location.Create(10, 12, 0, 7));
        var definition = new PrayerDto { ItemId = bones, Experience = 4.5, Type = PrayerDtoType.Bones };
        var multiplier = 3.5;
        using var task = new OfferTask(character, altar, definition, 3, 1, () => multiplier);

        task.Tick();
        multiplier = 3;
        task.Tick();
        multiplier = 0;
        task.Tick();

        Assert.IsTrue(task.IsCancelled);
        Assert.AreEqual(1, inventory.Items.GetCountById(bones));
        statistics.Received(1).AddExperience(StatisticsConstants.Prayer, 15.75);
        statistics.Received(1).AddExperience(StatisticsConstants.Prayer, 13.5);
        statistics.Received(2).AddExperience(StatisticsConstants.Prayer, Arg.Any<double>());
    }
}

using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class HouseFireplaceTests
{
    [TestMethod]
    [DataRow(13609, 13610, false)]
    [DataRow(13611, 13612, false)]
    [DataRow(13613, 13614, true)]
    public void LightingConsumesOneLogAndUpdatesTheSameObjectUntilBurnout(int unlitId, int litId, bool useSelectedLog)
    {
        var fixture = new Fixture(unlitId);
        fixture.Install();
        fixture.AddTinderbox();
        var log = fixture.AddLog();
        fixture.Character.Inventory.TryRemoveItemExact(log).Returns(true);

        if (useSelectedLog)
            Assert.IsTrue(fixture.Script.UseItemOnGameObject(log, fixture.Character));
        else
            fixture.Light();
        var firstBurnout = fixture.Burnout;
        fixture.Light();
        Assert.AreSame(firstBurnout, fixture.Burnout);

        fixture.Character.Inventory.Received(1).TryRemoveItemExact(log);
        fixture.Character.Statistics.Received(1).AddExperience(StatisticsConstants.Firemaking, 80);
        Assert.AreEqual(litId, fixture.Target.Id);
        var timer = fixture.Burnout!;
        for (var tick = 1; tick < 50; tick++)
            timer.Tick();
        Assert.AreEqual(litId, fixture.Target.Id);
        timer.Tick();
        Assert.AreEqual(unlitId, fixture.Target.Id);
        var updates = fixture.Objects.ReceivedCalls().SelectMany(call => call.GetArguments().OfType<GameObjectUpdate>())
            .Where(update => update.Rotation == 2).ToArray();
        Assert.AreEqual(2, updates.Length);
        Assert.AreSame(fixture.Target, updates[0].Instance);
        Assert.AreSame(fixture.Target, updates[1].Instance);
    }

    [TestMethod]
    public void FireRequiresAnInstalledFireplaceAndAvailableFuel()
    {
        var fixture = new Fixture(13609);
        fixture.Light();
        fixture.Install();
        fixture.Light();
        fixture.Character.Received(1).SendChatMessage("You need a tinderbox to light the fireplace.");
        fixture.AddTinderbox();
        fixture.Light();
        fixture.Character.Received(1).SendChatMessage("You need regular logs to light the fireplace.");
        var log = fixture.AddLog();
        fixture.Character.Inventory.TryRemoveItemExact(log).Returns(false);
        fixture.Light();

        fixture.Objects.DidNotReceive().UpdateGameObject(Arg.Any<GameObjectUpdate>());
        fixture.Character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Firemaking, Arg.Any<double>());
        Assert.IsNull(fixture.Burnout);
    }

    [TestMethod]
    public void DestroyingTheFireplaceCancelsItsPendingObjectUpdate()
    {
        var fixture = new Fixture(13609);
        fixture.Install();
        fixture.AddTinderbox();
        var log = fixture.AddLog();
        fixture.Character.Inventory.TryRemoveItemExact(log).Returns(true);
        fixture.Light();

        fixture.Script.OnDestroy();
        var timer = fixture.Burnout!;
        for (var tick = 0; tick < 50; tick++)
            timer.Tick();

        Assert.IsTrue(timer.IsCancelled);
        fixture.Objects.Received(1).UpdateGameObject(Arg.Any<GameObjectUpdate>());
    }

    [TestMethod]
    public void ExperienceFailureStillLeavesTheLitFireplaceWithItsScheduledBurnout()
    {
        var fixture = new Fixture(13609);
        fixture.Install();
        fixture.AddTinderbox();
        var log = fixture.AddLog();
        fixture.Character.Inventory.TryRemoveItemExact(log).Returns(true);
        fixture.Character.Statistics.When(statistics => statistics.AddExperience(StatisticsConstants.Firemaking, 80))
            .Do(_ => throw new InvalidOperationException("Experience subscriber failed."));

        Assert.ThrowsExactly<InvalidOperationException>(fixture.Light);

        Assert.AreEqual(13610, fixture.Target.Id);
        var timer = fixture.Burnout!;
        for (var tick = 0; tick < 50; tick++)
            timer.Tick();
        Assert.AreEqual(13609, fixture.Target.Id);
    }

    private sealed class Fixture
    {
        private readonly IPlayerOwnedHouseService _houses = Substitute.For<IPlayerOwnedHouseService>();
        public ICharacter Character { get; } = Substitute.For<ICharacter>();
        public IGameObject Target { get; } = Substitute.For<IGameObject>();
        public IGameObjectService Objects { get; } = Substitute.For<IGameObjectService>();
        public HouseFireplaceObject Script { get; }
        public ITaskItem? Burnout { get; private set; }

        public Fixture(int unlitId)
        {
            Target.Id.Returns(unlitId);
            Target.Location.Returns(Location.Create(10, 12, 0, 7));
            Target.Rotation.Returns(2);
            Character.Inventory.Items.GetById(590).Returns(static _ => null);
            Character.Inventory.Items.GetById(1511).Returns(static _ => null);
            Objects.When(objects => objects.UpdateGameObject(Arg.Any<GameObjectUpdate>())).Do(call =>
                Target.Id.Returns(call.Arg<GameObjectUpdate>()!.Id));
            var scheduler = Substitute.For<IRsTaskService>();
            scheduler.When(service => service.Schedule(Arg.Any<ITaskItem>())).Do(call => Burnout = call.Arg<ITaskItem>());
            var provider = Substitute.For<IServiceProvider>();
            provider.GetService(typeof(IGameObjectService)).Returns(Objects);
            provider.GetService(typeof(IRsTaskService)).Returns(scheduler);
            Character.ServiceProvider.Returns(provider);
            var builder = Substitute.For<IItemBuilder>();
            var catalog = ConstructionTestData.CreateCatalog();
            var kitchen = new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog);
            var interaction = new HouseConstructionInteraction(_houses, new HouseConstructionMenu(_houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
            Script = new HouseFireplaceObject(interaction);
            Script.Initialize(Target);
        }

        public void Install()
        {
            var recipe = ConstructionTestDefinitions.Furniture("Fireplace", Target.Id, 8325, 3, [new(1761, 3)], [],
                0, 2347, 8794, 30, "Fireplace", Content: new ConstructionFurnitureContent([], LitObjectId: Target.Id + 1));
            _houses.FindInstalledFurniture(Character, Target).Returns(recipe);
        }

        public IItem AddLog() => AddItem(1511);
        public void AddTinderbox() => AddItem(590);
        public void Light() => Script.OnCharacterClickPerform(Character, GameObjectClickType.Option1Click);

        private IItem AddItem(int id)
        {
            var item = Substitute.For<IItem>();
            item.Id.Returns(id);
            Character.Inventory.Items.GetById(id).Returns(item);
            return item;
        }
    }
}

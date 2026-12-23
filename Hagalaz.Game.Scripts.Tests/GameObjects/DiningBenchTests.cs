using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.Events.Creatures;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Construction;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.GameObjects;

[TestClass]
public sealed class DiningBenchTests
{
    [TestMethod]
    [DataRow(0, 0, -1, "walk")]
    [DataRow(0, 0, -1, "walk", "Throne")]
    [DataRow(1, -1, 0, "walk")]
    [DataRow(2, 0, 1, "teleport")]
    [DataRow(3, 1, 0, "logout")]
    public void InstalledFurnitureSeatsOnTheClickedTileAndClearsThePose(int rotation, int x, int y, string exit, string group = "DiningBench")
    {
        var (script, character, bench, houses) = CreateBench(rotation);
        houses.FindInstalledFurniture(character, bench).Returns(ConstructionTestDefinitions.Furniture(
            group, 13300, 8108, 10, [new(960, 4)], [], 0, 2347, 8794, 115, group));

        var initial = character.Location;
        var seat = bench.Location;
        var pose = character.Appearance;
        var locationChanged = Capture<CreatureLocationChangedEvent>();
        var interrupted = Capture<CreatureInterruptedEvent>();
        var detaching = Capture<CharacterDetachingEvent>();
        IStateLifecycle? state = null;
        character.When(c => c.AddState(Arg.Any<IState>())).Do(call => state = (IStateLifecycle)call.Arg<IState>()!);
        character.When(c => c.RemoveState<HouseSeat>()).Do(_ =>
        {
            state?.OnRemoved(character);
            state = null;
        });

        script.OnCharacterClickPerform(character, GameObjectClickType.Option1Click);

        character.Movement.Received(1).Teleport(Arg.Is<ITeleport>(t => t != null && t.Location.Equals(seat)));
        Assert.AreEqual(1426, pose.RenderId);
        character.Location.Returns(seat);
        locationChanged(new CreatureLocationChangedEvent(character, initial));
        Assert.AreEqual(1489, pose.RenderId);
        character.Received(1).FaceLocation(seat.Translate(x, y, 0));
        character.DidNotReceive().AddState(Arg.Any<RestingState>());

        switch (exit)
        {
            case "walk":
                interrupted(new CreatureInterruptedEvent(character, new object()));
                break;
            case "teleport":
                character.Location.Returns(seat.Copy(0));
                locationChanged(new CreatureLocationChangedEvent(character, seat));
                break;
            case "logout":
                detaching(new CharacterDetachingEvent(character));
                break;
        }

        Assert.IsNull(state);
        pose.Received(1).ResetRenderID();
        character.Received(1).UnregisterEventHandler<CreatureLocationChangedEvent>(Arg.Any<EventHappened>());
        character.Received(1).UnregisterEventHandler<CreatureInterruptedEvent>(Arg.Any<EventHappened>());
        character.Received(1).UnregisterEventHandler<CharacterDetachingEvent>(Arg.Any<EventHappened>());

        EventHappened<T> Capture<T>() where T : ICreatureEvent
        {
            EventHappened<T>? registered = null;
            character.RegisterEventHandler(Arg.Any<EventHappened<T>>()).Returns(call =>
            {
                registered = call.Arg<EventHappened<T>>()!;
                return e => registered!((T)e);
            });
            return e => registered!(e);
        }
    }

    [TestMethod]
    public void UninstalledBenchCannotSeatACharacter()
    {
        var (script, character, _, _) = CreateBench(0);

        script.OnCharacterClickPerform(character, GameObjectClickType.Option1Click);

        character.Movement.DidNotReceive().Teleport(Arg.Any<ITeleport>());
        character.DidNotReceive().AddState(Arg.Any<IState>());
    }

    private static (HouseSeatObject Script, ICharacter Character, IGameObject Bench, IPlayerOwnedHouseService Houses) CreateBench(int rotation)
    {
        var character = Substitute.For<ICharacter>();
        character.Appearance.RenderId = 1426;
        character.Location.Returns(Location.Create(10, 11, 0, 7));
        var bench = Substitute.For<IGameObject>();
        bench.Id.Returns(13300);
        bench.Location.Returns(Location.Create(10, 12, 0, 7));
        bench.Rotation.Returns(rotation);
        var houses = Substitute.For<IPlayerOwnedHouseService>();
        var builder = Substitute.For<IItemBuilder>();
        var catalog = ConstructionTestData.CreateCatalog();
        var kitchen = new KitchenSupplies(builder, Substitute.For<IItemService>(), catalog);
        var interaction = new HouseConstructionInteraction(houses, new HouseConstructionMenu(houses, Substitute.For<IHouseFeatureService>(), catalog, Substitute.For<IConstructionSkillService>(), kitchen), catalog);
        var script = new HouseSeatObject(interaction);
        script.Initialize(bench);
        return (script, character, bench, houses);
    }
}

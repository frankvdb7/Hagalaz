using Microsoft.AspNetCore.Connections;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Maps.Updates;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
using Hagalaz.Services.GameWorld.Model.Maps.Regions.Updates;
using Hagalaz.Services.GameWorld.Store;
using NSubstitute;
using Raido.Common.Protocol;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MapRegionClientUpdateTests
{
    [TestMethod]
    public void MajorClientUpdateTick_ContinuesAfterOneCharacterUpdateFails()
    {
        var region = new MapRegion(
            Location.Zero,
            new int[4],
            Substitute.For<INpcService>(),
            Substitute.For<IMapRegionService>(),
            Substitute.For<IGameObjectBuilder>(),
            Substitute.For<IGroundItemBuilder>(),
            new EntityStore());
        var failingCharacter = CreateCharacter(1);
        var healthyCharacter = CreateCharacter(2);
        failingCharacter.Session.When(session => session.SendMessage(Arg.Any<RaidoMessage>()))
            .Do(_ => throw new ConnectionAbortedException("connection failed"));

        region.Add(failingCharacter);
        region.Add(healthyCharacter);
        region.QueueUpdate(new DrawTileStringUpdate("test", 1, 0, 0, Location.Zero));
        region.MajorClientPrepareUpdateTick();

        region.MajorClientUpdateTick(new Dictionary<int, ICharacter>());

        healthyCharacter.Session.Received().SendMessage(Arg.Any<RaidoMessage>());

        region.MajorClientUpdateResetTick();
    }

    [TestMethod]
    public void MajorClientUpdateTick_PropagatesUnexpectedCharacterFailures()
    {
        var region = new MapRegion(
            Location.Zero,
            new int[4],
            Substitute.For<INpcService>(),
            Substitute.For<IMapRegionService>(),
            Substitute.For<IGameObjectBuilder>(),
            Substitute.For<IGroundItemBuilder>(),
            new EntityStore());
        var character = CreateCharacter(1);
        character.Session.When(session => session.SendMessage(Arg.Any<RaidoMessage>()))
            .Do(_ => throw new InvalidOperationException("programming failure"));

        region.Add(character);
        region.QueueUpdate(new DrawTileStringUpdate("test", 1, 0, 0, Location.Zero));
        region.MajorClientPrepareUpdateTick();

        Assert.ThrowsExactly<InvalidOperationException>(
            () => region.MajorClientUpdateTick(new Dictionary<int, ICharacter>()));

        region.MajorClientUpdateResetTick();
    }

    [TestMethod]
    public void MajorClientUpdateTick_PropagatesUnexpectedNpcFailures()
    {
        var region = new MapRegion(
            Location.Zero,
            new int[4],
            Substitute.For<INpcService>(),
            Substitute.For<IMapRegionService>(),
            Substitute.For<IGameObjectBuilder>(),
            Substitute.For<IGroundItemBuilder>(),
            new EntityStore());
        var npc = Substitute.For<INpc>();
        npc.Index.Returns(1);
        npc.When(value => value.MajorClientUpdateTick())
            .Do(_ => throw new InvalidOperationException("NPC update failed"));

        region.Add(npc);
        region.MajorClientPrepareUpdateTick();

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            region.MajorClientUpdateTick(new Dictionary<int, ICharacter>()));

        region.MajorClientUpdateResetTick();
    }

    private static ICharacter CreateCharacter(int index)
    {
        var character = Substitute.For<ICharacter>();
        character.Index.Returns(index);
        var viewport = Substitute.For<IViewport>();
        viewport.InBounds(Arg.Any<ILocation>()).Returns(true);
        character.Viewport.Returns(viewport);
        character.Session.Returns(Substitute.For<IGameSession>());
        return character;
    }
}

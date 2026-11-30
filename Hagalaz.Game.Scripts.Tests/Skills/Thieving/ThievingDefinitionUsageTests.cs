using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Logic.Loot;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Skills.Thieving;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Thieving;

[TestClass]
public sealed class ThievingDefinitionUsageTests
{
    [TestMethod]
    [DataRow(11, 1, 5074)]
    [DataRow(21, 11, 5075)]
    [DataRow(31, 21, 5078)]
    [DataRow(31, 10, 5074)]
    public void PickpocketTask_UsesConfiguredExtraLootThresholds(int thievingLevel, int agilityLevel, int animationId)
    {
        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(thievingLevel);
        statistics.GetSkillLevel(StatisticsConstants.Agility).Returns(agilityLevel);
        var npc = Substitute.For<INpc>();
        npc.Name.Returns("Man");

        _ = new StandardPickPocketTask(performer, npc, new ThievingPickpocketDefinitionDto
        {
            DefinitionId = 1,
            NpcId = 1,
            RequiredLevel = 1,
            Experience = 8.0,
            FailureDamage = 10,
            ExtraLootThievingLevel = 11,
            ExtraLootAgilityLevel = 1
        }, 1, 2);

        performer.Received(1).QueueAnimation(Arg.Is<IAnimation>(animation => animation != null && animation.Id == animationId));
    }

    [TestMethod]
    public async Task Pickpocket_WhenBelowDefinitionLevel_DoesNotQueueTask()
    {
        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(0);
        var npcDefinition = Substitute.For<INpcDefinition>();
        npcDefinition.PickPocketingLootTableId.Returns(123);
        var npc = Substitute.For<INpc>();
        npc.Definition.Returns(npcDefinition);
        var lootService = Substitute.For<ILootService>();
        lootService.FindGameObjectLootTable(123).Returns(Task.FromResult<ILootTable?>(Substitute.For<ILootTable>()));
        await using var provider = new ServiceCollection().AddSingleton(lootService).BuildServiceProvider();
        performer.ServiceProvider.Returns(provider);

        await Hagalaz.Game.Scripts.Skills.Thieving.Thieving.PickPocket(performer, npc, new ThievingPickpocketDefinitionDto
        {
            DefinitionId = 1,
            NpcId = 1,
            RequiredLevel = 1,
            Experience = 8.0,
            FailureDamage = 10,
            ExtraLootThievingLevel = 11,
            ExtraLootAgilityLevel = 1
        });

        performer.Received().SendChatMessage(Arg.Is<string>(message => message != null && message.Contains("need a thieving level")));
        performer.DidNotReceive().QueueTask(Arg.Any<ITaskItem>());
    }

    [TestMethod]
    public void PickpocketTask_WhenItFails_UsesConfiguredDamageForHitsplatAndLifePoints()
    {
        const int failureDamage = 40;
        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(1);
        statistics.GetSkillLevel(StatisticsConstants.Agility).Returns(0);

        var npc = Substitute.For<INpc>();
        npc.Name.Returns("Man");
        npc.Combat.IsDead.Returns(false);
        npc.Definition.AttackAnimation.Returns(1);

        var hitSplatBuilder = Substitute.For<IHitSplatBuilder>();
        var hitSplatSprite = Substitute.For<IHitSplatSprite>();
        var hitSplatSpriteBuilder = Substitute.For<IHitSplatSpriteBuilder>();
        var hitSplatOptional = Substitute.For<IHitSplatOptional>();
        var hitSplat = Substitute.For<IHitSplat>();
        hitSplatBuilder.Create().Returns(hitSplatSprite);
        hitSplatSprite.AddSprite(Arg.Do<Action<IHitSplatSpriteBuilder>>(configure => configure(hitSplatSpriteBuilder)))
            .Returns(hitSplatOptional);
        hitSplatSpriteBuilder.WithSplatType(Arg.Any<HitSplatType>()).Returns(hitSplatSpriteBuilder);
        hitSplatSpriteBuilder.WithDamage(Arg.Any<int>()).Returns(hitSplatSpriteBuilder);
        hitSplatOptional.Build().Returns(hitSplat);

        var lootService = Substitute.For<ILootService>();
        var lootGenerator = Substitute.For<ILootGenerator>();
        using var provider = new ServiceCollection()
            .AddSingleton<IHitSplatBuilder>(hitSplatBuilder)
            .AddSingleton(lootService)
            .AddSingleton(lootGenerator)
            .BuildServiceProvider();
        performer.ServiceProvider.Returns(provider);
        npc.ServiceProvider.Returns(provider);

        var appliedDamage = 0;
        statistics.DamageLifePoints(Arg.Any<int>()).Returns(call =>
        {
            appliedDamage = call.Arg<int>();
            return appliedDamage;
        });

        var task = new StandardPickPocketTask(performer, npc, new ThievingPickpocketDefinitionDto
        {
            DefinitionId = 1,
            NpcId = 1,
            RequiredLevel = 255,
            Experience = 8.0,
            FailureDamage = failureDamage,
            ExtraLootThievingLevel = byte.MaxValue,
            ExtraLootAgilityLevel = byte.MaxValue
        }, 1, 2);

        // RandomStatic uses Random.Shared without an injectable source; this high-failure definition exercises the branch reliably.
        for (var attempt = 0; attempt < 100 && appliedDamage == 0; attempt++)
        {
            task.OnPerform();
        }

        Assert.AreEqual(failureDamage, appliedDamage);
        hitSplatSpriteBuilder.Received(1).WithDamage(failureDamage);
        performer.Received(1).QueueHitSplat(hitSplat);
        statistics.Received(1).DamageLifePoints(failureDamage);
    }

    [TestMethod]
    public async Task Steal_WhenBelowMappedDefinitionLevel_DoesNotQueueTask()
    {
        var definition = new ThievingStallDefinitionDto
        {
            DefinitionId = 1,
            GameObjectId = 4706,
            RequiredLevel = 2,
            Experience = 10.0,
            RespawnTicks = 2,
            NpcOwnerId = -1,
            EmptyGameObjectId = 634
        };
        var thievingService = Substitute.For<IThievingService>();
        thievingService.FindStallByGameObjectId(4706).Returns(definition);

        var gameObject = Substitute.For<IGameObject>();
        gameObject.Id.Returns(4706);
        gameObject.Name.Returns("vegetable stall");
        var location = Location.Create(3200, 3200, 0);
        gameObject.Location.Returns(location);
        var gameObjectDefinition = Substitute.For<IGameObjectDefinition>();
        gameObjectDefinition.LootTableId.Returns(123);
        gameObject.Definition.Returns(gameObjectDefinition);

        var mapRegionService = Substitute.For<IMapRegionService>();
        var mapRegion = Substitute.For<IMapRegion>();
        mapRegionService.FindMapRegion(location.RegionId, location.Dimension).Returns(mapRegion);
        mapRegion.FindStandardGameObject(location.RegionLocalX, location.RegionLocalY, location.Z).Returns(gameObject);

        var lootService = Substitute.For<ILootService>();
        var lootTable = Substitute.For<ILootTable>();
        lootService.FindGameObjectLootTable(123).Returns(Task.FromResult<ILootTable?>(lootTable));
        using var provider = new ServiceCollection()
            .AddSingleton(mapRegionService)
            .AddSingleton(lootService)
            .BuildServiceProvider();

        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(1);
        performer.ServiceProvider.Returns(provider);
        var stall = new Stall(mapRegionService, thievingService);
        stall.Initialize(gameObject);

        await Hagalaz.Game.Scripts.Skills.Thieving.Thieving.Steal(performer, gameObject, stall);

        Assert.AreEqual(definition, stall.Definition);
        performer.Received().SendChatMessage(Arg.Is<string>(message => message != null && message.Contains("thieving level of 2")));
        performer.DidNotReceive().QueueTask(Arg.Any<ITaskItem>());
    }

    [TestMethod]
    public async Task Steal_UsesMappedDefinitionForLootExperienceAndRespawn()
    {
        var definition = new ThievingStallDefinitionDto
        {
            DefinitionId = 1,
            GameObjectId = 4706,
            RequiredLevel = 2,
            Experience = 10.0,
            RespawnTicks = 3,
            NpcOwnerId = -1,
            EmptyGameObjectId = 634
        };
        var thievingService = Substitute.For<IThievingService>();
        thievingService.FindStallByGameObjectId(definition.GameObjectId).Returns(definition);
        var gameObject = Substitute.For<IGameObject>();
        gameObject.Id.Returns(definition.GameObjectId);
        gameObject.Name.Returns("vegetable stall");
        var location = Location.Create(3200, 3200, 0);
        gameObject.Location.Returns(location);
        var gameObjectDefinition = Substitute.For<IGameObjectDefinition>();
        gameObjectDefinition.LootTableId.Returns(123);
        gameObject.Definition.Returns(gameObjectDefinition);

        var mapRegionService = Substitute.For<IMapRegionService>();
        var mapRegion = Substitute.For<IMapRegion>();
        mapRegionService.FindMapRegion(location.RegionId, location.Dimension).Returns(mapRegion);
        mapRegion.FindStandardGameObject(location.RegionLocalX, location.RegionLocalY, location.Z).Returns(gameObject);

        var lootTable = Substitute.For<ILootTable>();
        lootTable.MaxResultCount.Returns(1);
        var lootService = Substitute.For<ILootService>();
        lootService.FindGameObjectLootTable(gameObjectDefinition.LootTableId)
            .Returns(Task.FromResult<ILootTable?>(lootTable));
        var lootGenerator = Substitute.For<ILootGenerator>();
        lootGenerator.GenerateLoot<ILootItem>(Arg.Any<CharacterLootParams>())
            .Returns(Array.Empty<LootResult<ILootItem>>());
        var gameObjectService = Substitute.For<IGameObjectService>();
        var taskService = Substitute.For<IRsTaskService>();
        ITaskItem? respawnTask = null;
        ITaskItem? stealTask = null;
        taskService.When(service => service.Schedule(Arg.Any<ITaskItem>()))
            .Do(call => respawnTask = call.Arg<ITaskItem>());
        using var provider = new ServiceCollection()
            .AddSingleton(mapRegionService)
            .AddSingleton(lootService)
            .AddSingleton(lootGenerator)
            .AddSingleton(Substitute.For<IItemBuilder>())
            .AddSingleton(Substitute.For<IGroundItemBuilder>())
            .AddSingleton(gameObjectService)
            .AddSingleton(taskService)
            .BuildServiceProvider();

        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        performer.Inventory.Returns(new ComposedTestContainer(10));
        performer.ServiceProvider.Returns(provider);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(definition.RequiredLevel);
        performer.QueueTask(Arg.Any<ITaskItem>()).Returns(call =>
        {
            stealTask = call.Arg<ITaskItem>();
            return Substitute.For<IRsTaskHandle>();
        });
        var viewport = Substitute.For<IViewport>();
        viewport.VisibleNpcs.Returns(Array.Empty<INpc>());
        performer.Viewport.Returns(viewport);

        var stall = new Stall(mapRegionService, thievingService);
        stall.Initialize(gameObject);
        await Hagalaz.Game.Scripts.Skills.Thieving.Thieving.Steal(performer, gameObject, stall);

        Assert.AreEqual(definition, stall.Definition);
        Assert.IsNotNull(stealTask);
        var standardStealTask = (StandardStealTask)stealTask!;
        standardStealTask.OnPerform();

        lootService.Received(2).FindGameObjectLootTable(gameObjectDefinition.LootTableId);
        lootGenerator.Received(1).GenerateLoot<ILootItem>(Arg.Is<CharacterLootParams>(parameters =>
            parameters != null && ReferenceEquals(parameters.Table, lootTable) && ReferenceEquals(parameters.Character, performer)));
        statistics.Received(1).AddExperience(StatisticsConstants.Thieving, definition.Experience);
        gameObjectService.Received(1).UpdateGameObject(Arg.Is<GameObjectUpdate>(update =>
            update != null && ReferenceEquals(update.Instance, gameObject) && update.Id == definition.EmptyGameObjectId));

        Assert.IsNotNull(respawnTask);
        var scheduledTask = (RsTask)respawnTask!;
        Assert.AreEqual(definition.RespawnTicks, scheduledTask.ExecuteDelay);
        for (var tick = 0; tick < definition.RespawnTicks - 1; tick++)
        {
            scheduledTask.Tick();
        }

        gameObjectService.DidNotReceive().UpdateGameObject(Arg.Is<GameObjectUpdate>(update => update.Id == gameObject.Id));
        scheduledTask.Tick();
        gameObjectService.Received(1).UpdateGameObject(Arg.Is<GameObjectUpdate>(update =>
            update != null && ReferenceEquals(update.Instance, gameObject) && update.Id == gameObject.Id));
    }
}

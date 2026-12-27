using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Skills.Woodcutting;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Model.Items;
using Microsoft.Extensions.DependencyInjection;
using Hagalaz.Game.Resources;
using NSubstitute;
using Hagalaz.Game.Abstractions.Logic.Loot;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.Maps;

namespace Hagalaz.Game.Scripts.Tests.Skills.Woodcutting
{
    [TestClass]
    public class WoodcuttingSkillServiceTests
    {
        private IServiceProvider _serviceProvider = null!;
        private ICharacterStore _characterStore = null!;
        private IRsTaskService _rsTaskService = null!;
        private IWoodcuttingService _woodcuttingService = null!;
        private ILootService _lootService = null!;
        private WoodcuttingSkillService _woodcuttingSkillService = null!;
        private ILootGenerator _lootGenerator = null!;
        private IItemBuilder _itemBuilder = null!;
        private IGroundItemBuilder _groundItemBuilder = null!;
        private IGameObjectService _gameObjectService = null!;
        private IGameObjectBuilder _gameObjectBuilder = null!;
        private IGameObjectId _gameObjectId = null!;
        private IGameObjectLocation _gameObjectLocation = null!;
        private IGameObjectOptional _gameObjectOptional = null!;
        private IMapRegionService _mapRegionService = null!;
        private IEntityService _entityService = null!;


        [TestInitialize]
        public void TestInitialize()
        {
            _serviceProvider = Substitute.For<IServiceProvider>();
            _characterStore = Substitute.For<ICharacterStore>();
            _rsTaskService = Substitute.For<IRsTaskService>();
            _woodcuttingService = Substitute.For<IWoodcuttingService>();
            _lootService = Substitute.For<ILootService>();
            _lootGenerator = Substitute.For<ILootGenerator>();
            _itemBuilder = Substitute.For<IItemBuilder>();
            _groundItemBuilder = Substitute.For<IGroundItemBuilder>();
            _gameObjectService = Substitute.For<IGameObjectService>();
            _gameObjectBuilder = Substitute.For<IGameObjectBuilder>();
            _gameObjectId = Substitute.For<IGameObjectId>();
            _gameObjectLocation = Substitute.For<IGameObjectLocation>();
            _gameObjectOptional = Substitute.For<IGameObjectOptional>();
            _mapRegionService = Substitute.For<IMapRegionService>();
            _entityService = Substitute.For<IEntityService>();

            var scopeFactory = Substitute.For<IServiceScopeFactory>();
            var scope = Substitute.For<IServiceScope>();
            scope.ServiceProvider.Returns(_serviceProvider);
            scopeFactory.CreateScope().Returns(scope);

            _serviceProvider.GetService(typeof(IWoodcuttingService)).Returns(_woodcuttingService);
            _serviceProvider.GetService(typeof(ILootService)).Returns(_lootService);
            _serviceProvider.GetService(typeof(IServiceScopeFactory)).Returns(scopeFactory);
            _serviceProvider.GetService(typeof(ILootGenerator)).Returns(_lootGenerator);
            _serviceProvider.GetService(typeof(IItemBuilder)).Returns(_itemBuilder);
            _serviceProvider.GetService(typeof(IGroundItemBuilder)).Returns(_groundItemBuilder);
            _serviceProvider.GetService(typeof(IGameObjectService)).Returns(_gameObjectService);
            _serviceProvider.GetService(typeof(IGameObjectBuilder)).Returns(_gameObjectBuilder);
            _serviceProvider.GetService(typeof(IMapRegionService)).Returns(_mapRegionService);
            _serviceProvider.GetService(typeof(IEntityService)).Returns(_entityService);
            _mapRegionService.GetOrCreateMapRegion(Arg.Any<int>(), Arg.Any<int>())
                .Returns(Substitute.For<IMapRegion>());

            _gameObjectBuilder.Create().Returns(_gameObjectId);
            _gameObjectId.WithId(Arg.Any<int>()).Returns(_gameObjectLocation);
            _gameObjectLocation.WithLocation(Arg.Any<ILocation>()).Returns(_gameObjectOptional);
            _gameObjectOptional.WithRotation(Arg.Any<int>()).Returns(_gameObjectOptional);
            _gameObjectOptional.WithShape(Arg.Any<ShapeType>()).Returns(_gameObjectOptional);
            _gameObjectOptional.Build().Returns(Substitute.For<IGameObject>());


            _woodcuttingSkillService = new WoodcuttingSkillService(
                _serviceProvider,
                _characterStore,
                _rsTaskService
            );
        }

        [TestMethod]
        public async Task StartCuttingAsync_WhenInventoryIsFull_ShouldNotAddLogs()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var inventory = new ComposedTestContainer(0);
            character.Inventory.Returns(inventory);
            character.Statistics.GetSkillLevel(Arg.Any<int>()).Returns(99);

            var hatchet = new HatchetDto { ItemId = 1, RequiredLevel = 1, Type = HatchetType.Bronze, ChopAnimationId = 1, CanoeAnimationId = 1, BaseHarvestChance = 0.1 };
            _woodcuttingService.FindAllHatchets(Arg.Any<CancellationToken>()).Returns(Task.FromResult((IReadOnlyList<HatchetDto>)new List<HatchetDto> { hatchet }));
            character.Equipment.Items.GetById(hatchet.ItemId).Returns(Substitute.For<IItem>());

            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(1, 1));
            tree.Id.Returns(1);
            var gameObjectDefinition = Substitute.For<IGameObjectDefinition>();
            tree.Definition.Returns(gameObjectDefinition);
            _lootService.FindGameObjectLootTable(Arg.Any<int>()).Returns(Task.FromResult<ILootTable?>(null));
            var log = new LogDto { ItemID = 2, RequiredLevel = 1, RespawnTime = 1, FallChance = 0.1, BaseHarvestChance = 0.1, WoodcuttingExperience = 10 };
            _woodcuttingService.FindLogByTreeId(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LogDto?>(log));
            var treeDto = new TreeDto { Id = 1, StumpId = 2 };
            _woodcuttingService.FindTreeById(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TreeDto?>(treeDto));

            // Act
            await _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle);

            // Assert
            character.Received().SendChatMessage(GameStrings.InventoryFull, Arg.Any<ChatMessageType>());
            character.DidNotReceive().QueueTask(Arg.Any<RsTask>());
        }

        [TestMethod]
        public async Task StartCuttingAsync_WhenInterruptedDuringSetup_DoesNotQueueCuttingTask()
        {
            var character = Substitute.For<ICharacter>();
            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(2, 1));
            tree.Id.Returns(1);
            var logsCompletion = new TaskCompletionSource<LogDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _woodcuttingService.FindLogByTreeId(tree.Id, Arg.Any<CancellationToken>()).Returns(logsCompletion.Task);

            EventHappened<CreatureInterruptedEvent>? interruptHandler = null;
            character.RegisterEventHandler(
                    Arg.Do<EventHappened<CreatureInterruptedEvent>>(handler => interruptHandler = handler))
                .Returns(Substitute.For<EventHappened>());

            var startup = _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle);
            Assert.IsNotNull(interruptHandler);
            interruptHandler!(new CreatureInterruptedEvent(character, new object()));
            logsCompletion.SetResult(new LogDto
            {
                ItemID = 2,
                RequiredLevel = 1,
                RespawnTime = 1,
                FallChance = 0.1,
                BaseHarvestChance = 0.1,
                WoodcuttingExperience = 10
            });

            await startup;
            character.DidNotReceive().QueueTask(Arg.Any<WoodcuttingTask>());
            character.Received().UnregisterEventHandler<CreatureInterruptedEvent>(Arg.Any<EventHappened>());
        }

        [TestMethod]
        public async Task StartCuttingAsync_WhenTreeIsReplacedDuringSetup_DoesNotQueueCuttingTask()
        {
            var character = Substitute.For<ICharacter>();
            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(4, 1));
            tree.Id.Returns(1);
            var definition = Substitute.For<IGameObjectDefinition>();
            tree.Definition.Returns(definition);

            var logsCompletion = new TaskCompletionSource<LogDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _woodcuttingService.FindLogByTreeId(tree.Id, Arg.Any<CancellationToken>()).Returns(logsCompletion.Task);
            _woodcuttingService.FindTreeById(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TreeDto?>(new TreeDto { Id = 1, StumpId = 0 }));
            _woodcuttingService.FindAllHatchets(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<HatchetDto>>([]));
            _lootService.FindGameObjectLootTable(Arg.Any<int>()).Returns(Task.FromResult<ILootTable?>(null));

            var targetIsLive = true;
            _entityService.TryResolve(tree.Handle, out Arg.Any<IGameObject>()).Returns(callInfo =>
            {
                if (!targetIsLive)
                {
                    callInfo[1] = null;
                    return false;
                }

                callInfo[1] = tree;
                return true;
            });

            var startup = _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle);
            targetIsLive = false;
            logsCompletion.SetResult(new LogDto
            {
                ItemID = 2,
                RequiredLevel = 1,
                RespawnTime = 1,
                FallChance = 0.1,
                BaseHarvestChance = 0.1,
                WoodcuttingExperience = 10,
            });

            await startup;

            character.DidNotReceive().QueueTask(Arg.Any<WoodcuttingTask>());
        }

        [TestMethod]
        public async Task Cut_ShouldNotRewardExperience_WhenNoLogsAreCut()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            character.ServiceProvider.Returns(_serviceProvider);

            var inventory = new ComposedTestContainer(1);
            character.Inventory.Returns(inventory);

            // Since TryAddLoot is an extension method, we can't mock it directly.
            // Instead, we mock its dependencies to control its output.
            // Here, we configure the loot generator to return an empty list, so no items are generated.
            _lootGenerator.GenerateLoot<ILootItem>(Arg.Any<CharacterLootParams>()).Returns(new List<LootResult<ILootItem>>());

            character.Statistics.GetSkillLevel(Arg.Any<int>()).Returns(99);

            var hatchet = new HatchetDto { ItemId = 1, RequiredLevel = 1, Type = HatchetType.Bronze, ChopAnimationId = 1, CanoeAnimationId = 1, BaseHarvestChance = 0.1 };
            _woodcuttingService.FindAllHatchets(Arg.Any<CancellationToken>()).Returns(Task.FromResult((IReadOnlyList<HatchetDto>)new List<HatchetDto> { hatchet }));
            character.Equipment.Items.GetById(hatchet.ItemId).Returns(Substitute.For<IItem>());

            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(3, 1));
            tree.Id.Returns(1);
            var log = new LogDto { ItemID = 2, RequiredLevel = 1, RespawnTime = 1, FallChance = 1.0, BaseHarvestChance = 1.0, WoodcuttingExperience = 10 };
            _woodcuttingService.FindLogByTreeId(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LogDto?>(log));
            var treeDto = new TreeDto { Id = 1, StumpId = 2 };
            _woodcuttingService.FindTreeById(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TreeDto?>(treeDto));

            var gameObjectDefinition = Substitute.For<IGameObjectDefinition>();
            gameObjectDefinition.LootTableId.Returns(1);
            tree.Definition.Returns(gameObjectDefinition);

            var lootTable = Substitute.For<ILootTable>();
            _lootService.FindGameObjectLootTable(gameObjectDefinition.LootTableId).Returns(Task.FromResult<ILootTable?>(lootTable));
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
            _characterStore.CountAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(7));
#pragma warning restore CA2012

            WoodcuttingTask? woodcuttingTask = null;
            character.When(x => x.QueueTask(Arg.Any<WoodcuttingTask>())).Do(x => {
                woodcuttingTask = x.Arg<WoodcuttingTask>();
            });

            // Act
            await _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle);

            Assert.IsNotNull(woodcuttingTask);
            await _lootService.Received(1).FindGameObjectLootTable(gameObjectDefinition.LootTableId);
            await _characterStore.Received(1).CountAsync(Arg.Any<CancellationToken>());

            // Invoke the callback directly
            _characterStore.ClearReceivedCalls();
            woodcuttingTask._finishCallback(tree);

            await _lootService.Received(1).FindGameObjectLootTable(gameObjectDefinition.LootTableId);
            await _characterStore.DidNotReceive().CountAsync(Arg.Any<CancellationToken>());

            // Assert
            character.DidNotReceive().SendChatMessage(WoodcuttingSkillService.LogsReceived, Arg.Any<ChatMessageType>());
            character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Woodcutting, Arg.Any<double>());
        }

        [TestMethod]
        public async Task Cut_WhenTargetBecomesStaleBeforeRespawn_DoesNotReaddIt()
        {
            var character = Substitute.For<ICharacter>();
            character.ServiceProvider.Returns(_serviceProvider);
            character.Statistics.GetSkillLevel(Arg.Any<int>()).Returns(99);

            var inventory = new ComposedTestContainer(1);
            character.Inventory.Returns(inventory);
            _lootGenerator.GenerateLoot<ILootItem>(Arg.Any<CharacterLootParams>()).Returns([]);

            var hatchet = new HatchetDto
            {
                ItemId = 1,
                RequiredLevel = 1,
                Type = HatchetType.Bronze,
                ChopAnimationId = 1,
                CanoeAnimationId = 1,
                BaseHarvestChance = 0.1,
            };
            _woodcuttingService.FindAllHatchets(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<HatchetDto>>([hatchet]));
            character.Equipment.Items.GetById(hatchet.ItemId).Returns(Substitute.For<IItem>());

            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(5, 1));
            tree.Id.Returns(1);
            tree.Location.Returns(Substitute.For<ILocation>());
            tree.Rotation.Returns(0);
            tree.ShapeType.Returns(ShapeType.GroundDefault);
            var definition = Substitute.For<IGameObjectDefinition>();
            definition.LootTableId.Returns(1);
            tree.Definition.Returns(definition);

            var log = new LogDto
            {
                ItemID = 2,
                RequiredLevel = 1,
                RespawnTime = 0,
                FallChance = 1.0,
                BaseHarvestChance = 1.0,
                WoodcuttingExperience = 10,
            };
            _woodcuttingService.FindLogByTreeId(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<LogDto?>(log));
            _woodcuttingService.FindTreeById(tree.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TreeDto?>(new TreeDto { Id = 1, StumpId = 0 }));
            var lootTable = Substitute.For<ILootTable>();
            _lootService.FindGameObjectLootTable(definition.LootTableId).Returns(Task.FromResult<ILootTable?>(lootTable));
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
            _characterStore.CountAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(0));
#pragma warning restore CA2012

            ITaskItem? scheduled = null;
            _rsTaskService.Schedule(Arg.Do<ITaskItem>(task => scheduled = task));
            WoodcuttingTask? woodcuttingTask = null;
            character.When(x => x.QueueTask(Arg.Any<WoodcuttingTask>())).Do(callInfo => woodcuttingTask = callInfo.Arg<WoodcuttingTask>());

            await _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle);
            Assert.IsNotNull(woodcuttingTask);

            woodcuttingTask!._finishCallback(tree);
            Assert.IsNotNull(scheduled);

            _entityService.TryResolve(tree.Handle, out Arg.Any<IGameObject>()).Returns(false);
            scheduled!.Tick();

            _mapRegionService.DidNotReceive().AddGameObject(Arg.Any<IGameObject>());
        }

        [TestMethod]
        public async Task StartCuttingAsync_PropagatesCancellationTokenToServicesAndStore()
        {
            var character = Substitute.For<ICharacter>();
            var tree = Substitute.For<IGameObject>();
            ConfigureTarget(character, tree, new EntityHandle<IGameObject>(23, 1));
            tree.Id.Returns(1);
            var definition = Substitute.For<IGameObjectDefinition>();
            definition.LootTableId.Returns(5);
            tree.Definition.Returns(definition);

            using var cts = new CancellationTokenSource();
            var token = cts.Token;
            _woodcuttingService.FindLogByTreeId(1, token).Returns(Task.FromResult<LogDto?>(new LogDto
            {
                ItemID = 2,
                RequiredLevel = 1,
                RespawnTime = 10,
                FallChance = 0.1,
                BaseHarvestChance = 0.5,
                WoodcuttingExperience = 25
            }));
            _woodcuttingService.FindTreeById(1, token).Returns(Task.FromResult<TreeDto?>(new TreeDto { Id = 1, StumpId = 0 }));
            _woodcuttingService.FindAllHatchets(token).Returns(Task.FromResult<IReadOnlyList<HatchetDto>>([]));
            _lootService.FindGameObjectLootTable(5).Returns(Task.FromResult<ILootTable?>(null));
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
            _characterStore.CountAsync(token).Returns(_ =>
            {
                cts.Cancel();
                return ValueTask.FromCanceled<int>(token);
            });
#pragma warning restore CA2012

            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() =>
                _woodcuttingSkillService.StartCuttingAsync(character, tree.Handle, token));

            await _woodcuttingService.Received(1).FindLogByTreeId(1, token);
            await _woodcuttingService.Received(1).FindTreeById(1, token);
            await _woodcuttingService.Received(1).FindAllHatchets(token);
#pragma warning disable CA2012 // NSubstitute verifies ValueTask-returning members through the call specification.
            await _characterStore.Received(1).CountAsync(token);
#pragma warning restore CA2012
            character.DidNotReceive().QueueTask(Arg.Any<WoodcuttingTask>());
        }

        private void ConfigureTarget(ICharacter character, IGameObject target, EntityHandle<IGameObject> handle)
        {
            character.ServiceProvider.Returns(_serviceProvider);
            target.Handle.Returns(handle);
            _entityService.TryResolve(handle, out Arg.Any<IGameObject>()).Returns(callInfo =>
            {
                callInfo[1] = target;
                return true;
            });
        }
    }
}

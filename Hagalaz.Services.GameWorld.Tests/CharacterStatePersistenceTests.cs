using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Hagalaz.Cache.Abstractions.Types.Providers;
using Hagalaz.Game.Abstractions.Builders.Animation;
using Hagalaz.Game.Abstractions.Builders.Audio;
using Hagalaz.Game.Abstractions.Builders.Graphic;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.HitSplat;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Data;
using Hagalaz.Game.Abstractions.Features;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Logic.Characters.Model;
using Hagalaz.Game.Abstractions.Logic.Dehydrations;
using Hagalaz.Game.Abstractions.Logic.Hydrations;
using Hagalaz.Game.Abstractions.Logic.Skills;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Abstractions.Model.Maps.PathFinding;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Common.Events.Character.Packet;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Configuration;
using Hagalaz.Game.Extensions;
using Hagalaz.Services.GameWorld.Logic.Characters.Model;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Profiles;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Providers;
using Hagalaz.Services.GameWorld.Logic.Hydrators;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterStatePersistenceTests
{
    [TestMethod]
    public void OnDetach_RunsScriptDetachCallbackBeforeDestructionCallback()
    {
        var script = Substitute.For<IDefaultCharacterScript>();
        var character = CreateCharacter(new TestStateService(), out _, [script]);

        character.OnDetach();
        script.Received(1).OnDetach();
        script.DidNotReceive().OnDestroy();

        character.Destroy();
        script.Received(1).OnDestroy();
    }

    [TestMethod]
    public void OnDetach_PublishesDetachingEventBeforeScriptCallbacks()
    {
        var order = new List<string>();
        var eventManager = Substitute.For<IEventManager>();
        eventManager.When(manager => manager.SendEvent(Arg.Any<IEvent>())).Do(call =>
        {
            if (call.Arg<IEvent>() is CharacterDetachingEvent) order.Add("event");
        });
        var script = Substitute.For<IDefaultCharacterScript>();
        script.When(s => s.OnDetach()).Do(_ => order.Add("script"));
        var character = CreateCharacter(new TestStateService(), out _, [script], eventManager,
            Substitute.For<IGameCommandPrompt>(), Substitute.For<ICreatureTaskService>());

        character.OnDetach();

        CollectionAssert.AreEqual(new[] { "event", "script" }, order);
    }

    [TestMethod]
    public void CharacterStateRoundTrip_PreservesDurableStatesAndExcludesRuntimeOnlyStates()
    {
        var stateService = new TestStateService(
            ("default-skulled-state", () => new DefaultSkulledState()),
            ("has-god-wars-hole-rope-state", () => new HasGodWarsHoleRopeState()));
        var source = CreateCharacter(stateService, out _);
        source.AddState(new DefaultSkulledState { TicksLeft = 42 });
        source.AddState(new HasGodWarsHoleRopeState());
        source.AddState(new BowEquippedState());

        var dehydrated = ((IDehydratable<HydratedStateDto>)source).Dehydrate();

        Assert.HasCount(2, dehydrated.StatesEx);
        Assert.IsTrue(dehydrated.StatesEx.Any(state => state.Id == "default-skulled-state" && state.TicksLeft == 42));
        Assert.IsTrue(dehydrated.StatesEx.Any(state => state.Id == "has-god-wars-hole-rope-state" && state.TicksLeft == 0));

        var restored = CreateCharacter(stateService, out _);
        restored.Hydrate(dehydrated);

        Assert.IsTrue(restored.HasState<DefaultSkulledState>());
        Assert.AreEqual(42, restored.GetStates().OfType<DefaultSkulledState>().Single().TicksLeft);
        Assert.IsTrue(restored.HasState<HasGodWarsHoleRopeState>());
        Assert.IsFalse(restored.HasState<BowEquippedState>());
    }

    [TestMethod]
    public void EquipmentHydration_RebuildsRuntimeEquipmentStateAfterStateHydration()
    {
        var stateService = new TestStateService();
        var restored = CreateCharacter(stateService, out var equipmentScript);
        equipmentScript.When(script => script.OnEquipped(Arg.Any<IItem>(), restored))
            .Do(_ => restored.AddState(new BowEquippedState()));

        restored.Hydrate(new HydratedStateDto { StatesEx = [] });
        Assert.IsFalse(restored.HasState<BowEquippedState>());

        ((IHydratable<IReadOnlyList<HydratedItemDto>>)restored.Equipment).Hydrate(
            [new HydratedItemDto(1, 1, (int)EquipmentSlot.Weapon, string.Empty)]);

        Assert.IsTrue(restored.HasState<BowEquippedState>());
        equipmentScript.Received(1).OnEquipped(Arg.Any<IItem>(), restored);
    }

    [TestMethod]
    public void DetachFamiliar_ClearsStateAndAllowsResummon()
    {
        var character = CreateCharacter(new TestStateService(), out _);
        var familiar = Substitute.For<INpc>();
        var familiarScript = Substitute.For<IFamiliarScript>();
        familiarScript.Familiar.Returns(familiar);
        character.AttachFamiliar(familiarScript);

        Assert.IsTrue(character.HasFamiliar());

        character.DetachFamiliar(familiar);

        Assert.IsFalse(character.HasFamiliar());
        character.AttachFamiliar(familiarScript);

        Assert.IsTrue(character.HasFamiliar());
    }

    [TestMethod]
    public void DetachFamiliar_StaleNpcDoesNotClearNewerFamiliar()
    {
        var character = CreateCharacter(new TestStateService(), out _);
        var familiarA = Substitute.For<INpc>();
        var familiarB = Substitute.For<INpc>();
        var scriptA = Substitute.For<IFamiliarScript>();
        var scriptB = Substitute.For<IFamiliarScript>();
        scriptA.Familiar.Returns(familiarA);
        scriptB.Familiar.Returns(familiarB);

        character.AttachFamiliar(scriptA);
        character.AttachFamiliar(scriptB);

        character.DetachFamiliar(familiarA);

        Assert.AreSame(scriptB, character.FamiliarScript);
        Assert.IsTrue(character.HasFamiliar());
    }

    [TestMethod]
    public void FamiliarHydration_ForwardsDataToCharacterScript()
    {
        var familiarScript = Substitute.For<IDefaultCharacterScript, IHydratable<HydratedFamiliarDto>>();
        var character = CreateCharacter(new TestStateService(), out _, new[] { familiarScript });
        var hydrator = new FamiliarHydrator();
        var hydration = new HydratedFamiliarDto { FamiliarId = 6815, TicksRemaining = 50 };

        hydrator.Hydrate(character, new CharacterModel
        {
            Familiar = hydration
        });

        Assert.IsNull(character.FamiliarScript);
        ((IHydratable<HydratedFamiliarDto>)familiarScript).Received(1).Hydrate(hydration);
    }

    [TestMethod]
    public void Appearance_RestoresBeardIndependentlyOfHair()
    {
        CharacterAppearance CreateAppearance() => new(Substitute.For<ICharacter>(), Substitute.For<INpcService>(),
            Substitute.For<IBodyDataRepository>(), Substitute.For<ICharacterNpcScriptProvider>(),
            Substitute.For<ICharacterNpcScriptActivator>(), Substitute.For<IItemPartFactory>());
        var original = CreateAppearance();
        original.SetLook(LookType.HairLook, 5);
        original.SetLook(LookType.BeardLook, 14);
        var restored = CreateAppearance();
        restored.Hydrate(original.Dehydrate());
        Assert.AreEqual(14, restored.GetLook(LookType.BeardLook));
        Assert.AreEqual(5, restored.GetLook(LookType.HairLook));
    }

    [TestMethod]
    public void ItemAppearanceCollectionHydrator_HydratesNestedCharacterAppearance()
    {
        const int itemId = 1337;
        var character = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        var expected = CreateItemAppearance(itemId);

        new ItemAppearanceCollectionHydrator().Hydrate(character, new CharacterModel
        {
            ItemAppearanceCollection = new HydratedItemAppearanceCollectionDto
            {
                Appearances = [expected]
            }
        });

        var actual = ((IDehydratable<HydratedItemAppearanceCollectionDto>)character.Appearance).Dehydrate();

        Assert.HasCount(1, actual.Appearances);
        AssertItemAppearanceEqual(expected, actual.Appearances[0]);
    }

    [TestMethod]
    public void ItemAppearanceCollectionDehydrator_CapturesNestedCharacterAppearanceAndEmptyState()
    {
        const int itemId = 1337;
        var character = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        var expected = CreateItemAppearance(itemId);
        new ItemAppearanceCollectionHydrator().Hydrate(character, new CharacterModel
        {
            ItemAppearanceCollection = new HydratedItemAppearanceCollectionDto
            {
                Appearances = [expected]
            }
        });

        var result = new ItemAppearanceCollectionDehydrator().Dehydrate(character, new CharacterModel());

        Assert.IsNotNull(result.ItemAppearanceCollection);
        Assert.HasCount(1, result.ItemAppearanceCollection.Appearances);
        AssertItemAppearanceEqual(expected, result.ItemAppearanceCollection.Appearances[0]);

        var emptyCharacter = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        var emptyResult = new ItemAppearanceCollectionDehydrator().Dehydrate(emptyCharacter, new CharacterModel());

        Assert.IsNotNull(emptyResult.ItemAppearanceCollection);
        Assert.HasCount(0, emptyResult.ItemAppearanceCollection.Appearances);
    }

    [TestMethod]
    public void ItemAppearanceCollection_RoundTripPreservesPersistenceData()
    {
        const int itemId = 1337;
        var source = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        var expected = CreateItemAppearance(itemId);
        var input = new CharacterModel
        {
            ItemAppearanceCollection = new HydratedItemAppearanceCollectionDto
            {
                Appearances = [expected]
            }
        };

        new ItemAppearanceCollectionHydrator().Hydrate(source, input);
        var dehydrated = new CharacterDehydrationService([new ItemAppearanceCollectionDehydrator()]).Dehydrate(source);

        var restored = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        new ItemAppearanceCollectionHydrator().Hydrate(restored, dehydrated);
        var roundTripped = ((IDehydratable<HydratedItemAppearanceCollectionDto>)restored.Appearance).Dehydrate();

        Assert.HasCount(1, roundTripped.Appearances);
        AssertItemAppearanceEqual(expected, roundTripped.Appearances[0]);
    }

    [TestMethod]
    public void CharacterPersistenceCommand_ReceivesDehydratedItemAppearanceCollection()
    {
        const int itemId = 1337;
        var character = CreateCharacter(new TestStateService(), out _, itemPartFactory: CreateItemPartFactory());
        var expected = CreateItemAppearance(itemId);
        new ItemAppearanceCollectionHydrator().Hydrate(character, new CharacterModel
        {
            ItemAppearanceCollection = new HydratedItemAppearanceCollectionDto
            {
                Appearances = [expected]
            }
        });

        var model = new CharacterDehydrationService([new ItemAppearanceCollectionDehydrator()]).Dehydrate(character) with
        {
            SnapshotRevision = 1
        };
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddAutoMapper(configuration => configuration.AddProfile<CharacterProfile>())
            .BuildServiceProvider();

        var command = CharacterPersistenceService.CreateCommand(
            provider.GetRequiredService<AutoMapper.IMapper>(), model, 42, model.SnapshotRevision);

        Assert.IsNotNull(command.ItemAppearanceCollection);
        Assert.HasCount(1, command.ItemAppearanceCollection.Appearances);
        Assert.AreEqual(itemId, command.ItemAppearanceCollection.Appearances[0].Id);
        CollectionAssert.AreEqual(expected.MaleModels, command.ItemAppearanceCollection.Appearances[0].MaleModels);
        CollectionAssert.AreEqual(expected.FemaleModels, command.ItemAppearanceCollection.Appearances[0].FemaleModels);
        CollectionAssert.AreEqual(expected.ModelColors, command.ItemAppearanceCollection.Appearances[0].ModelColors);
        CollectionAssert.AreEqual(expected.TextureColors, command.ItemAppearanceCollection.Appearances[0].TextureColors);
    }

    [TestMethod]
    public void Destroy_WhenCharacterScriptFails_PublishesCleanupEvent()
    {
        var script = Substitute.For<IDefaultCharacterScript>();
        var failure = new InvalidOperationException("script cleanup failed");
        var attempts = 0;
        script.When(value => value.OnDestroy()).Do(_ =>
        {
            if (++attempts == 1)
                throw failure;
        });
        var character = CreateCharacter(new TestStateService(), out _, new[] { script });

        var actual = Assert.ThrowsExactly<AggregateException>(() => character.Destroy());

        Assert.AreEqual(1, actual.InnerExceptions.Count);
        Assert.AreSame(failure, actual.InnerExceptions[0]);
        script.Received(1).OnDestroy();
        character.EventManager.Received(1).SendEvent(Arg.Any<IEvent>());
    }

    [TestMethod]
    public void ConsoleCommandEvent_QueuesCommandForGameLoopExecution()
    {
        var stateService = new TestStateService();
        var eventManager = new InMemoryEventBus();
        var commandPrompt = Substitute.For<IGameCommandPrompt>();
        var taskService = Substitute.For<ICreatureTaskService>();
        ITaskItem? scheduledTask = null;

        taskService.When(service => service.Queue(Arg.Any<ITaskItem>(), Arg.Any<CancellationToken>()))
            .Do(callInfo => scheduledTask = callInfo.Arg<ITaskItem>());
        commandPrompt.ExecuteAsync("coords", Arg.Any<ICharacter>(), Arg.Is<string[]>(args => args.Length == 0))
            .Returns(new ValueTask<bool>(true));

        var character = CreateCharacter(stateService, out _, null, eventManager, commandPrompt, taskService);
        typeof(Character)
            .GetMethod("RegisterEventHandlers", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(character, null);

        Assert.IsFalse(character.EventManager.SendEvent(new ConsoleCommandEvent(character, "coords")));
        commandPrompt.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<ICharacter>(), Arg.Any<string[]>());

        Assert.IsNotNull(scheduledTask);
        scheduledTask.Tick();

        commandPrompt.Received(1).ExecuteAsync("coords", character, Arg.Is<string[]>(args => args.Length == 0));
    }

    [TestMethod]
    public async Task ExecuteCommandAsync_RethrowsLifetimeCancellation()
    {
        var commandPrompt = Substitute.For<IGameCommandPrompt>();
        commandPrompt.ExecuteAsync("coords", Arg.Any<ICharacter>(), Arg.Any<string[]>()
            ).Returns(new ValueTask<bool>(true));
        var character = CreateCharacter(
            new TestStateService(),
            out _,
            null,
            Substitute.For<IEventManager>(),
            commandPrompt,
            Substitute.For<ICreatureTaskService>());
        var method = typeof(Character).GetMethod("ExecuteCommandAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var task = (Task)method.Invoke(character, ["coords", Array.Empty<string>(), "coords", new CancellationToken(true)])!;

        await Assert.ThrowsAsync<OperationCanceledException>(() => task);
    }

    [TestMethod]
    public async Task OnRegionChange_DoesNotUpdateMusicAfterCharacterTeardown()
    {
        var mapRegionService = Substitute.For<IMapRegionService>();
        var region = Substitute.For<IMapRegion>();
        region.Id.Returns(42);
        mapRegionService.FindMapRegion(Arg.Any<int>(), Arg.Any<int>()).Returns(region);

        var musicLookup = new TaskCompletionSource<IReadOnlyList<int>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var musicService = Substitute.For<IMusicService>();
        musicService.FindMusicIdsByRegionId(42).Returns(musicLookup.Task);

        var taskService = Substitute.For<ICreatureTaskService>();
        ITaskItem? scheduledTask = null;
        taskService.When(service => service.Queue(Arg.Any<ITaskItem>(), Arg.Any<CancellationToken>()))
            .Do(callInfo => scheduledTask = callInfo.Arg<ITaskItem>());
        taskService.Queue(Arg.Any<ITaskItem>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IRsTaskHandle>());

        var character = CreateCharacter(
            new TestStateService(),
            out _,
            null,
            Substitute.For<IEventManager>(),
            Substitute.For<IGameCommandPrompt>(),
            taskService,
            mapRegionService,
            musicService);

        typeof(Character)
            .GetMethod("OnRegionChange", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(character, null);

        Assert.IsNotNull(scheduledTask);
        scheduledTask.Tick();
        character.Destroy();

        musicLookup.SetResult([123]);
        await Task.Yield();
        scheduledTask.Tick();

        var music = ((IDehydratable<HydratedMusicDto>)character.Music).Dehydrate();
        Assert.IsFalse(music.UnlockedMusicIds.Contains(123));
    }

    private static Character CreateCharacter(
        TestStateService stateService,
        out IEquipmentScript equipmentScript,
        IEnumerable<IDefaultCharacterScript>? defaultScripts = null,
        IItemPartFactory? itemPartFactory = null)
    {
        return CreateCharacter(
            stateService,
            out equipmentScript,
            defaultScripts,
            Substitute.For<IEventManager>(),
            Substitute.For<IGameCommandPrompt>(),
            Substitute.For<ICreatureTaskService>(),
            itemPartFactory: itemPartFactory);
    }

    private static Character CreateCharacter(
        TestStateService stateService,
        out IEquipmentScript equipmentScript,
        IEnumerable<IDefaultCharacterScript>? defaultScripts,
        IEventManager eventManager,
        IGameCommandPrompt gameCommandPrompt,
        ICreatureTaskService taskService,
        IMapRegionService? mapRegionService = null,
        IMusicService? musicService = null,
        IItemPartFactory? itemPartFactory = null)
    {
        var serviceProvider = Substitute.For<IServiceProvider>();
        var serviceScope = Substitute.For<IServiceScope>();
        serviceScope.ServiceProvider.Returns(serviceProvider);

        var itemBuilder = Substitute.For<IItemBuilder>();
        var itemId = Substitute.For<IItemId>();
        var itemOptional = Substitute.For<IItemOptional>();
        var item = Substitute.For<IItem>();
        equipmentScript = Substitute.For<IEquipmentScript>();
        item.EquipmentScript.Returns(equipmentScript);
        itemBuilder.Create().Returns(itemId);
        itemId.WithId(Arg.Any<int>()).Returns(itemOptional);
        itemOptional.WithCount(Arg.Any<int>()).Returns(call =>
        {
            item.Count = call.Arg<int>();
            return itemOptional;
        });
        itemOptional.WithExtraData(Arg.Any<string>()).Returns(itemOptional);
        itemOptional.Build().Returns(item);

        var bodyDataRepository = Substitute.For<IBodyDataRepository>();
        bodyDataRepository.BodySlotCount.Returns(14);

        var scripts = Substitute.For<IDefaultCharacterScriptProvider>();
        scripts.GetAllScripts().Returns(defaultScripts ?? Array.Empty<IDefaultCharacterScript>());
        var entityService = Substitute.For<IEntityService>();

        Register(serviceProvider, taskService);
        Register(serviceProvider, Substitute.For<IScopedGameMediator>());
        Register(serviceProvider, Substitute.For<ICharacterContextProvider>());
        Register(serviceProvider, eventManager);
        Register(serviceProvider, Substitute.For<ISmartPathFinder>());
        Register(serviceProvider, Substitute.For<IProjectilePathFinder>());
        Register(serviceProvider, Substitute.For<IMapRegionService>());
        Register(serviceProvider, Substitute.For<ICharacterLocationService>());
        Register(serviceProvider, Substitute.For<INpcService>());
        Register(serviceProvider, bodyDataRepository);
        Register(serviceProvider, Substitute.For<ICharacterNpcScriptProvider>());
        Register(serviceProvider, Substitute.For<IAnimationBuilder>());
        Register(serviceProvider, Substitute.For<IGraphicBuilder>());
        Register(serviceProvider, Substitute.For<IProjectileBuilder>());
        Register(serviceProvider, Substitute.For<IClientMapDefinitionProvider>());
        Register(serviceProvider, Options.Create(new CombatOptions()));
        Register(serviceProvider, Options.Create(new SkillOptions()));
        Register(serviceProvider, scripts);
        Register(serviceProvider, itemBuilder);
        Register<IStateService>(serviceProvider, stateService);
        Register(serviceProvider, entityService);

        var character = new Character(
            serviceScope,
            Substitute.For<IGameSession>(),
            Substitute.For<IGameClient>(),
            Substitute.For<ICharacterContextProvider>(),
            eventManager,
            Substitute.For<IScopedGameMediator>(),
            Substitute.For<ISmartPathFinder>(),
            Substitute.For<IProjectilePathFinder>(),
            Options.Create(new CombatOptions()),
            Options.Create(new SkillOptions()),
            scripts,
            Substitute.For<ICharacterScriptActivator>(),
            stateService,
            entityService,
            mapRegionService ?? Substitute.For<IMapRegionService>(),
            Substitute.For<IMapUpdateService>(),
            musicService ?? Substitute.For<IMusicService>(),
            gameCommandPrompt,
            Substitute.For<Microsoft.Extensions.Logging.ILogger<ICharacter>>(),
            Substitute.For<IAudioBuilder>(),
            Substitute.For<IGameMessageService>(),
            itemBuilder,
            Substitute.For<IGroundItemBuilder>(),
            Substitute.For<IAnimationBuilder>(),
            Substitute.For<IGraphicBuilder>(),
            Substitute.For<IProjectileBuilder>(),
            Substitute.For<IHitSplatBuilder>(),
            Substitute.For<INpcService>(),
            bodyDataRepository,
            Substitute.For<ICharacterNpcScriptProvider>(),
            Substitute.For<ICharacterNpcScriptActivator>(),
            itemPartFactory ?? Substitute.For<IItemPartFactory>(),
            Substitute.For<ICharacterLocationService>(),
            Substitute.For<IItemService>(),
            Substitute.For<IClientMapDefinitionProvider>(),
            Substitute.For<ISlayerService>(),
            Substitute.For<IRatesService>(),
            Substitute.For<ISlayerTaskGenerator>(),
            Substitute.For<ISlayerTaskCompletedDialogue>(),
            Substitute.For<IFarmingService>(),
            Substitute.For<IGameObjectService>(),
            Substitute.For<IWidgetScriptProvider>());
        ((IHydratable<HydratedDetailsDto>)character).Hydrate(new HydratedDetailsDto
        {
            CoordX = 3200,
            CoordY = 3200
        });
        return character;
    }

    private static IItemPartFactory CreateItemPartFactory()
    {
        var factory = Substitute.For<IItemPartFactory>();
        factory.Create(Arg.Any<int>()).Returns(callInfo => new ItemPart(callInfo.Arg<int>())
        {
            MaleModels = [],
            FemaleModels = [],
            ModelColors = [],
            TextureColors = []
        });
        return factory;
    }

    private static HydratedItemAppearanceDto CreateItemAppearance(int itemId) => new()
    {
        Id = itemId,
        MaleModels = [101, 102, 103],
        FemaleModels = [201, 202, 203],
        ModelColors = [301, 302],
        TextureColors = [401]
    };

    private static void AssertItemAppearanceEqual(
        HydratedItemAppearanceDto expected,
        HydratedItemAppearanceDto actual)
    {
        Assert.AreEqual(expected.Id, actual.Id);
        CollectionAssert.AreEqual(expected.MaleModels, actual.MaleModels);
        CollectionAssert.AreEqual(expected.FemaleModels, actual.FemaleModels);
        CollectionAssert.AreEqual(expected.ModelColors, actual.ModelColors);
        CollectionAssert.AreEqual(expected.TextureColors, actual.TextureColors);
    }

    private static void Register<T>(IServiceProvider serviceProvider, T service) where T : class =>
        serviceProvider.GetService(typeof(T)).Returns(service);

    private sealed class TestStateService : IStateService
    {
        private readonly Dictionary<string, Func<IState>> _factories;

        public TestStateService(params (string Id, Func<IState> Factory)[] states)
        {
            _factories = new Dictionary<string, Func<IState>>(StringComparer.Ordinal);
            foreach (var (id, factory) in states)
            {
                _factories.Add(id, factory);
            }
        }

        public bool TryCreateState(string stateId, [NotNullWhen(true)] out IState? state)
        {
            if (_factories.TryGetValue(stateId, out var factory))
            {
                state = factory();
                return true;
            }

            state = null;
            return false;
        }

        public bool TryGetStateId(IState state, [NotNullWhen(true)] out string? stateId)
        {
            foreach (var (id, factory) in _factories)
            {
                if (factory().GetType() == state.GetType())
                {
                    stateId = id;
                    return true;
                }
            }

            stateId = null;
            return false;
        }
    }
}

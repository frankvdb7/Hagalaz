using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Configuration;
using Hagalaz.Game.Messages;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class WorldStatusServiceShutdownTests
{
    [TestMethod]
    [Timeout(10000)]
    public async Task Stop_RemovesReadinessFlushesCharactersPublishesMatchingOfflineBeforeBusStops()
    {
        var events = new List<string>();
        var onlinePublished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var offlinePublished = new TaskCompletionSource<WorldOfflineMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bus = Substitute.For<IBus>();
        var mediator = Substitute.For<IGameMediator>();
        var identity = new WorldInstanceIdentity();
        var lifecycle = new WorldLifecycleState();
        lifecycle.MarkCompleted();
        var onlineMessage = CreateOnlineMessage(identity);

#pragma warning disable CA2012
        mediator.GetResponseAsync<WorldStatusRequest, WorldOnlineMessage>(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<WorldOnlineMessage>(onlineMessage));
#pragma warning restore CA2012
        bus.Publish(Arg.Any<WorldOnlineMessage>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                onlinePublished.TrySetResult(true);
                return Task.CompletedTask;
            });
        bus.Publish(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        bus.Publish(Arg.Any<WorldOfflineMessage>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var message = callInfo.Arg<WorldOfflineMessage>() ?? throw new InvalidOperationException("Offline status message was not supplied.");
                Assert.IsFalse(events.Contains("bus-stopped"));
                events.Add("offline");
                offlinePublished.TrySetResult(message);
                return Task.CompletedTask;
            });

        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        var session = Substitute.For<IGameSession>();
        session.SessionGeneration.Returns(7L);
        character.Session.Returns(session);
        var characterStore = new SingleCharacterStore(character);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, 7L);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                Assert.IsFalse(events.Contains("bus-stopped"));
                events.Add("character-flush");
                return Task.FromResult<CharacterPersistenceReceipt?>(null);
            });

        var busLifetime = new RecordingBusLifetime(events);
        using var host = new HostBuilder()
            .ConfigureServices(collection =>
            {
                AddWorldStatusCoreServices(collection, bus, mediator, identity, lifecycle, onlineMessage, TimeSpan.FromSeconds(1));
                collection.AddSingleton<ICharacterStore>(characterStore);
                collection.AddSingleton<IRsTaskService>(new InlineTaskScheduler());
                collection.AddSingleton<ICharacterPersistenceLifecycle>(persistenceState);
                collection.AddSingleton<ICharacterLogoutState>(new CharacterLogoutState());
                collection.AddScoped<ICharacterDehydrationService>(_ => dehydrationService);
                collection.AddScoped<ICharacterPersistenceService>(_ => persistenceService);
                collection.AddScoped<ICharacterLogoutService>(_ => Substitute.For<ICharacterLogoutService>());
                collection.AddSingleton(busLifetime);
                collection.AddSingleton<IHostedService>(provider => provider.GetRequiredService<RecordingBusLifetime>());
                collection.AddHostedService<WorldStatusService>();
                collection.AddHostedService<CharacterDehydrationWorkerService>();
            })
            .Build();

        await host.StartAsync();
        await onlinePublished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        // The online publish is observed before the service marks the world ready, so wait for readiness.
        var readyDeadline = DateTime.UtcNow.AddSeconds(5);
        while (!lifecycle.CanAcceptWorldSignIns && DateTime.UtcNow < readyDeadline)
        {
            await Task.Delay(10);
        }

        Assert.IsTrue(lifecycle.CanAcceptWorldSignIns);
        await bus.Received(1).Publish(Arg.Any<WorldOnlineMessage>(), Arg.Any<CancellationToken>());

        await host.StopAsync();

        var offline = await offlinePublished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(onlineMessage.Id, offline.Id);
        Assert.AreEqual(identity.InstanceId, offline.InstanceId);
        Assert.AreEqual(identity.Generation, offline.Generation);
        CollectionAssert.AreEqual(new[] { "character-flush", "offline", "bus-stopped" }, events);
        Assert.IsFalse(lifecycle.CanAcceptWorldSignIns);
    }

    [TestMethod]
    [Timeout(10000)]
    public async Task RegistrationPublicationFailure_DoesNotMarkWorldReadyOrPublishOffline()
    {
        var onlinePublishStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bus = Substitute.For<IBus>();
        var mediator = Substitute.For<IGameMediator>();
        var identity = new WorldInstanceIdentity();
        var lifecycle = new WorldLifecycleState();
        lifecycle.MarkCompleted();
        var onlineMessage = CreateOnlineMessage(identity);

#pragma warning disable CA2012
        mediator.GetResponseAsync<WorldStatusRequest, WorldOnlineMessage>(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<WorldOnlineMessage>(onlineMessage));
#pragma warning restore CA2012
        bus.Publish(Arg.Any<WorldOnlineMessage>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                onlinePublishStarted.TrySetResult(true);
                return Task.FromException(new InvalidOperationException("publication failed"));
            });

        using var host = new HostBuilder()
            .ConfigureServices(collection =>
            {
                AddWorldStatusCoreServices(collection, bus, mediator, identity, lifecycle, onlineMessage, TimeSpan.FromHours(1));
                collection.AddHostedService<WorldStatusService>();
            })
            .Build();

        await host.StartAsync();
        await onlinePublishStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsFalse(lifecycle.CanAcceptWorldSignIns);
        await bus.Received(1).Publish(Arg.Any<WorldOnlineMessage>(), Arg.Any<CancellationToken>());

        await host.StopAsync();
        await bus.DidNotReceiveWithAnyArgs().Publish(default(WorldOfflineMessage)!);
    }

    private static void AddWorldStatusCoreServices(
        IServiceCollection services,
        IBus bus,
        IGameMediator mediator,
        WorldInstanceIdentity identity,
        WorldLifecycleState lifecycle,
        WorldOnlineMessage onlineMessage,
        TimeSpan registrationRetryDelay)
    {
        services.AddLogging();
        services.AddSingleton(bus);
        services.AddSingleton(mediator);
        services.AddSingleton(identity);
        services.AddSingleton(lifecycle);
        services.AddSingleton<WorldRegistrationStore>();
        services.AddSingleton(Options.Create(new WorldOptions
        {
            Id = onlineMessage.Id,
            Name = onlineMessage.Name,
            AdvertisedEndpoint = new WorldEndpointOptions { Host = onlineMessage.IpAddress, Port = onlineMessage.Port },
            RegistrationLeaseDuration = TimeSpan.FromMinutes(1),
            RegistrationRenewalInterval = TimeSpan.FromMinutes(1),
            RegistrationRetryDelay = registrationRetryDelay
        }));
    }

    private static WorldOnlineMessage CreateOnlineMessage(WorldInstanceIdentity identity) => new()
    {
        Id = 1,
        Name = "World 1",
        IpAddress = "127.0.0.1",
        Port = 443,
        CharacterCount = 0,
        InstanceId = identity.InstanceId,
        Generation = identity.Generation,
        StartedAt = identity.StartedAt,
        LeaseExpiresAt = DateTimeOffset.UtcNow.AddMinutes(1),
        Settings = new WorldOnlineMessage.WorldSettings
        {
            IsMembersOnly = true,
            IsQuickChatEnabled = false,
            IsPvP = false,
            IsLootShareEnabled = false,
            IsHighLighted = false
        },
        Location = new WorldOnlineMessage.WorldLocation { Name = "Local", Flag = 0 }
    };

    private sealed class RecordingBusLifetime : IHostedService
    {
        private readonly List<string> _events;

        public RecordingBusLifetime(List<string> events) => _events = events;

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _events.Add("bus-stopped");
            return Task.CompletedTask;
        }
    }

    private sealed class SingleCharacterStore : ICharacterStore
    {
        private readonly ICharacter _character;

        public SingleCharacterStore(ICharacter character) => _character = character;

        public ValueTask<IReadOnlyDictionary<int, ICharacter>> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            new(new Dictionary<int, ICharacter> { [_character.Index] = _character });

        public ValueTask<int> CountAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<bool> AddAsync(ICharacter character, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<bool> RemoveAsync(ICharacter character, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<ICharacter?> FindByIdAsync(uint id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<ICharacter?> FindByIndexAsync(int index, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ICharacter? FindByMasterId(uint id) => id == _character.MasterId ? _character : null;
        public bool Remove(ICharacter character) => false;
    }

    private sealed class InlineTaskScheduler : IRsTaskService
    {
        public void Schedule(ITaskItem action) => action.Tick();
        public void Tick() { }
    }
}

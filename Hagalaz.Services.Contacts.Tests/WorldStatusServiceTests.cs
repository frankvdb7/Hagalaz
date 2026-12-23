using Hagalaz.Contacts.Messages;
using Hagalaz.Game.Messages;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.Contacts.Store.Model;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class WorldStatusServiceTests
{
    [TestMethod]
    [Timeout(5000)]
    public async Task ExpiredWorldSession_IsCleanedUpAfterStatusRequest()
    {
        const int worldId = 1;
        const uint masterId = 100;
        using var started = new CancellationTokenSource();
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Returns(started.Token);

        var bus = Substitute.For<IBus>();
        bus.Publish(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        bus.Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var characterService = Substitute.For<ICharacterService>();
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
        characterService.FindCharacterByIdAsync(masterId).Returns(_ => ValueTask.FromResult<CharacterDto?>(new CharacterDto
        {
            MasterId = masterId,
            DisplayName = "TestUser"
        }));
#pragma warning restore CA2012

        var contactSessions = new ContactSessionStore();
        contactSessions.TrySetNewerSession(new ContactSessionContext(masterId, worldId, "World 1", 1, "connection", "instance-a", 1));
        var worldSessions = new WorldSessionStore();
        worldSessions.ObserveOnline(new WorldSessionContext(
            worldId,
            "World 1",
            "instance-a",
            1,
            DateTimeOffset.UtcNow.AddMilliseconds(50)));

        var localizer = Substitute.For<IStringLocalizer<ContactSessionService>>();
        var contactSessionService = new ContactSessionService(
            characterService,
            contactSessions,
            worldSessions,
            bus,
            localizer);
        using var serviceProvider = new ServiceCollection()
            .AddScoped<IContactSessionService>(_ => contactSessionService)
            .BuildServiceProvider();
        var service = new WorldStatusService(
            bus,
            Substitute.For<ILogger<WorldStatusService>>(),
            lifetime,
            worldSessions,
            serviceProvider.GetRequiredService<IServiceScopeFactory>());

        await service.StartAsync(CancellationToken.None);
        started.Cancel();
        await Task.Delay(TimeSpan.FromMilliseconds(1250));
        await service.StopAsync(CancellationToken.None);

        Assert.IsFalse(worldSessions.TryGetValue(worldId, out _));
        await bus.Received(1).Publish(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>());
        await bus.Received(1).Publish(
            Arg.Is<ContactSignOutMessage>(message => message != null && message.Contact.MasterId == masterId),
            Arg.Any<CancellationToken>());
        Assert.IsFalse(contactSessions.TryGetValue(masterId, out _));
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task CleanupFailure_DoesNotStopSubsequentExpiryProcessing()
    {
        using var started = new CancellationTokenSource();
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStarted.Returns(started.Token);

        var bus = Substitute.For<IBus>();
        bus.Publish(Arg.Any<WorldStatusRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new TimeoutException("status request failed")));

        var cleanupService = Substitute.For<IContactSessionService>();
        var cleanupCalls = 0;
        cleanupService
            .RemoveWorldSessions(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<long>())
            .Returns(_ =>
                Interlocked.Increment(ref cleanupCalls) == 1
                    ? Task.FromException(new TimeoutException("cleanup failed"))
                    : Task.CompletedTask);

        var worldSessions = new WorldSessionStore();
        var expiresAt = DateTimeOffset.UtcNow.AddMilliseconds(50);
        worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-a", 1, expiresAt));
        worldSessions.ObserveOnline(new WorldSessionContext(2, "World 2", "instance-b", 1, expiresAt));

        using var serviceProvider = new ServiceCollection()
            .AddScoped<IContactSessionService>(_ => cleanupService)
            .BuildServiceProvider();
        var service = new WorldStatusService(
            bus,
            Substitute.For<ILogger<WorldStatusService>>(),
            lifetime,
            worldSessions,
            serviceProvider.GetRequiredService<IServiceScopeFactory>());

        await service.StartAsync(CancellationToken.None);
        started.Cancel();
        await Task.Delay(TimeSpan.FromMilliseconds(1250));
        await service.StopAsync(CancellationToken.None);

        Assert.AreEqual(2, cleanupCalls);
        await cleanupService.Received(1).RemoveWorldSessions(1, "instance-a", 1);
        await cleanupService.Received(1).RemoveWorldSessions(2, "instance-b", 1);
    }
}

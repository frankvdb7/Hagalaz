#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Contacts.Messages;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.Contacts.Store.Model;
using MassTransit;
using Microsoft.Extensions.Localization;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class ContactSessionServiceTests
{
    [TestMethod]
    public async Task RemoveWorldSessions_RemovesOnlyMatchingWorldAndPublishesSignOut()
    {
        const int worldId = 1;
        const uint removedMasterId = 100;
        const uint retainedMasterId = 200;

        var characterService = Substitute.For<ICharacterService>();
        characterService.FindCharacterByIdAsync(removedMasterId).Returns(_ => ValueTask.FromResult<CharacterDto?>(new CharacterDto
        {
            MasterId = removedMasterId,
            DisplayName = "RemovedUser"
        }));

        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint
            .Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var contactSessions = new ContactSessionStore();
        contactSessions.TrySetNewerSession(new ContactSessionContext(removedMasterId, worldId, "World 1", 1, "removed", "instance-a", 1));
        contactSessions.TrySetNewerSession(new ContactSessionContext(retainedMasterId, 2, "World 2", 1, "retained"));

        var service = new ContactSessionService(
            characterService,
            contactSessions,
            new WorldSessionStore(),
            publishEndpoint,
            Substitute.For<IStringLocalizer<ContactSessionService>>());

        await service.RemoveWorldSessions(worldId, "instance-a", 1);

        Assert.IsFalse(contactSessions.TryGetValue(removedMasterId, out _));
        Assert.IsTrue(contactSessions.TryGetValue(retainedMasterId, out _));
        Assert.IsTrue(contactSessions.TrySetNewerSession(new ContactSessionContext(removedMasterId, worldId, "World 1", 1, "removed", "instance-a", 1)));
        await publishEndpoint.Received(1).Publish(
            Arg.Is<ContactSignOutMessage>(message =>
                message != null &&
                message.Contact.MasterId == removedMasterId &&
                message.SessionGeneration == 1 &&
                message.ConnectionId == "removed"),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RemoveWorldSessions_DoesNotRemoveDifferentWorldGenerationReplacementSession()
    {
        const int worldId = 1;
        const uint firstMasterId = 100;
        const uint secondMasterId = 200;
        var replacementMasterId = 0u;

        var firstSession = new ContactSessionContext(firstMasterId, worldId, "World 1", 1, "first", "instance-a", 1);
        var replacedSession = new ContactSessionContext(secondMasterId, worldId, "World 1", 1, "replaced", "instance-a", 1);
        var contactSessions = new ContactSessionStore();
        contactSessions.TrySetNewerSession(firstSession);
        contactSessions.TrySetNewerSession(replacedSession);

        var characterService = Substitute.For<ICharacterService>();
        var replacementAdded = false;
        characterService
            .FindCharacterByIdAsync(Arg.Any<uint>())
            .Returns(callInfo =>
            {
                var masterId = callInfo.Arg<uint>();
                if (!replacementAdded)
                {
                    replacementAdded = true;
                    replacementMasterId = masterId;
                    Assert.IsTrue(contactSessions.TrySetNewerSession(
                        new ContactSessionContext(masterId, worldId, "World 1", 2, "replacement", "instance-b", 2)));
                }

                return ValueTask.FromResult<CharacterDto?>(new CharacterDto
                {
                    MasterId = masterId,
                    DisplayName = masterId == firstMasterId ? "FirstUser" : "OtherUser"
                });
            });

        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint
            .Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var service = new ContactSessionService(
            characterService,
            contactSessions,
            new WorldSessionStore(),
            publishEndpoint,
            Substitute.For<IStringLocalizer<ContactSessionService>>());

        await service.RemoveWorldSessions(worldId, "instance-a", 1);

        Assert.AreNotEqual(0u, replacementMasterId);
        Assert.IsTrue(contactSessions.TryGetValue(replacementMasterId, out var replacement));
        Assert.AreEqual(worldId, replacement.WorldId);
        Assert.AreEqual("instance-b", replacement.WorldInstanceId);
        Assert.AreEqual(2L, replacement.WorldGeneration);
        var originalReplacementSession = replacementMasterId == firstMasterId ? firstSession : replacedSession;
        Assert.AreNotEqual(originalReplacementSession.SessionGeneration, replacement.SessionGeneration);
        await publishEndpoint.Received(2).Publish(
            Arg.Any<ContactSignOutMessage>(),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task WorldSignInBeforeStaleLobbySignOut_KeepsWorldPresenceOwnedByNewConnection()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var characterService = CreateCharacterService();
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, characterService, publishEndpoint);

        await service.AddLobbySession(1, "instance-a", 1, 42, 1, "lobby-a");
        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.RemoveSession(42, 1, "lobby-a");

        Assert.IsTrue(contactSessions.TryGetValue(42, out var session));
        Assert.AreEqual("world-b", session.ConnectionId);
        Assert.AreEqual(1, session.WorldId);
        Assert.AreEqual("instance-a", session.WorldInstanceId);
        Assert.AreEqual(1L, session.WorldGeneration);
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task StaleLobbySignOutBeforeWorldSignIn_StillEstablishesWorldPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var service = CreateService(
            contactSessions,
            worldSessions,
            CreateCharacterService(),
            CreatePublishEndpoint());

        await service.AddLobbySession(1, "instance-a", 1, 42, 1, "lobby-a");
        await service.RemoveSession(42, 1, "lobby-a");
        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");

        Assert.IsTrue(contactSessions.TryGetValue(42, out var session));
        Assert.AreEqual("world-b", session.ConnectionId);
        Assert.AreEqual(1, session.WorldId);
    }

    [TestMethod]
    public async Task StaleWorldSignOut_DoesNotRemoveNewerWorldPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 1, "world-a");
        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.RemoveSession(42, 1, "world-a");

        Assert.IsTrue(contactSessions.TryGetValue(42, out var session));
        Assert.AreEqual("world-b", session.ConnectionId);
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task CurrentWorldSignOut_RemovesOnlyTheOwnedPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.RemoveSession(42, 2, "world-b");

        Assert.IsFalse(contactSessions.TryGetValue(42, out _));
        await publishEndpoint.Received(1).Publish(
            Arg.Is<ContactSignOutMessage>(message =>
                message != null &&
                message.Contact.MasterId == 42 &&
                message.SessionGeneration == 2 &&
                message.ConnectionId == "world-b"),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task DuplicateWorldSignInForCurrentConnection_DoesNotPublishDuplicatePresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");

        await publishEndpoint.Received(1).Publish(
            Arg.Is<ContactSignInMessage>(message => message != null && message.Contact.MasterId == 42 && message.Contact.WorldId == 1),
            Arg.Any<CancellationToken>());
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SameConnectionLobbyToWorldPromotion_ReplacesLobbyPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddLobbySession(1, "instance-a", 1, 42, 1, "shared-connection");
        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "shared-connection");

        Assert.IsTrue(contactSessions.TryGetValue(42, out var session));
        Assert.AreEqual(2, session.SessionGeneration);
        Assert.AreEqual(1, session.WorldId);
        await publishEndpoint.Received(2).Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>());
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task DelayedWorldSignOutAfterLobbyReplacement_DoesNotRemoveLobbyPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), CreatePublishEndpoint());

        await service.AddWorldSession(1, "instance-a", 1, 42, 1, "world-a");
        await service.AddLobbySession(1, "instance-a", 1, 42, 2, "lobby-b");
        await service.RemoveSession(42, 1, "world-a");

        Assert.IsTrue(contactSessions.TryGetValue(42, out var session));
        Assert.AreEqual(2, session.SessionGeneration);
        Assert.AreEqual("lobby-b", session.ConnectionId);
    }

    [TestMethod]
    public async Task StaleWorldSignInAfterNewerWorldPresence_DoesNotReplaceCurrentPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.AddWorldSession(1, "instance-a", 1, 42, 1, "world-a");

        await AssertCurrentWorldPresence(contactSessions, publishEndpoint);
    }

    [TestMethod]
    public async Task StaleLobbySignInAfterNewerWorldPresence_DoesNotDowngradeWorldPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-b");
        await service.AddLobbySession(1, "instance-a", 1, 42, 1, "lobby-a");

        await AssertCurrentWorldPresence(contactSessions, publishEndpoint);
    }

    [TestMethod]
    public async Task DelayedWorldSignInFromOfflineInstance_DoesNotCreateOrPublishPresence()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-a", 1));
        worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-b", 2));
        worldSessions.ObserveOffline(1, "instance-a", 1);
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, CreateCharacterService(), publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 3, "world-a");

        Assert.IsFalse(contactSessions.TryGetValue(42, out _));
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task WorldSignIn_WhenProducerBecomesUnavailableAfterInsert_RemovesExactPresenceWithoutPublishing()
    {
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-a", 1));
        var characterService = Substitute.For<ICharacterService>();
        characterService
            .FindCharacterByIdAsync(42)
            .Returns(_ =>
            {
                worldSessions.ObserveOffline(1, "instance-a", 1);
                worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-b", 2));
                return ValueTask.FromResult<CharacterDto?>(new CharacterDto
                {
                    MasterId = 42,
                    DisplayName = "User 42"
                });
            });
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, characterService, publishEndpoint);

        await service.AddWorldSession(1, "instance-a", 1, 42, 3, "world-a");

        Assert.IsFalse(contactSessions.TryGetValue(42, out _));
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddWorldSession_WhenLookupIsCanceled_LeavesContactStoreUnchanged()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var contactSessions = new ContactSessionStore();
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));
        var characterService = Substitute.For<ICharacterService>();
        characterService.FindCharacterByIdAsync(42, token)
            .Returns(_ =>
            {
                cts.Cancel();
                return ValueTask.FromCanceled<CharacterDto?>(token);
            });
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, worldSessions, characterService, publishEndpoint);

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(() =>
            service.AddWorldSession(1, "instance-a", 1, 42, 2, "world-a", token));

        Assert.IsFalse(contactSessions.TryGetValue(42, out _));
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RemoveSession_PublishesSignOutWithoutCallerCancellation()
    {
        var contactSessions = new ContactSessionStore();
        contactSessions.TrySetNewerSession(new ContactSessionContext(42, 1, "World 1", 2, "world-a", "instance-a", 1));
        var characterService = Substitute.For<ICharacterService>();
        characterService.FindCharacterByIdAsync(42, CancellationToken.None)
            .Returns(_ => ValueTask.FromResult<CharacterDto?>(new CharacterDto { MasterId = 42, DisplayName = "User 42" }));
        var publishEndpoint = CreatePublishEndpoint();
        var service = CreateService(contactSessions, new WorldSessionStore(), characterService, publishEndpoint);

        await service.RemoveSession(42, 2, "world-a");

        Assert.IsFalse(contactSessions.TryGetValue(42, out _));
        await characterService.Received(1).FindCharacterByIdAsync(42, CancellationToken.None);
        await publishEndpoint.Received(1).Publish(Arg.Any<ContactSignOutMessage>(), CancellationToken.None);
    }

    private static async Task AssertCurrentWorldPresence(ContactSessionStore sessions, IPublishEndpoint publishEndpoint)
    {
        Assert.IsTrue(sessions.TryGetValue(42, out var session));
        Assert.AreEqual(2, session.SessionGeneration);
        Assert.AreEqual("world-b", session.ConnectionId);
        await publishEndpoint.Received(1).Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>());
        await publishEndpoint.DidNotReceive().Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>());
    }

    private static ContactSessionService CreateService(
        ContactSessionStore contactSessions,
        WorldSessionStore worldSessions,
        ICharacterService characterService,
        IPublishEndpoint publishEndpoint)
    {
        var localizer = Substitute.For<IStringLocalizer<ContactSessionService>>();
        localizer["Lobby"].Returns(new LocalizedString("Lobby", "Lobby"));
        return new ContactSessionService(
            characterService,
            contactSessions,
            worldSessions,
            publishEndpoint,
            localizer);
    }

    private static ICharacterService CreateCharacterService()
    {
        var characterService = Substitute.For<ICharacterService>();
        characterService
            .FindCharacterByIdAsync(Arg.Any<uint>())
            .Returns(callInfo =>
            {
                var masterId = callInfo.Arg<uint>();
                return ValueTask.FromResult<CharacterDto?>(new CharacterDto
                {
                    MasterId = masterId,
                    DisplayName = $"User {masterId}"
                });
            });
        return characterService;
    }

    private static IPublishEndpoint CreatePublishEndpoint()
    {
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        publishEndpoint
            .Publish(Arg.Any<ContactSignInMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        publishEndpoint
            .Publish(Arg.Any<ContactSignOutMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        return publishEndpoint;
    }
}
#pragma warning restore CA2012

using Hagalaz.Game.Messages;
using Hagalaz.Services.Contacts.Consumers;
using Hagalaz.Services.Contacts.Services;
using MassTransit;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class SessionPresenceConsumerTests
{
    [TestMethod]
    public async Task WorldSignIn_ForwardsConnectionOwner()
    {
        var service = Substitute.For<IContactSessionService>();
        service
            .AddWorldSession(1, "instance-a", 1, 42, 2, "world-b", Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var consumer = new WorldUserSignInOutConsumer(service);
        var context = CreateContext(new WorldUserSignInMessage(42, 1, "instance-a", 1, 2, "world-b"));

        await consumer.Consume(context);

        await service.Received(1).AddWorldSession(1, "instance-a", 1, 42, 2, "world-b", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task WorldSignOut_ForwardsConnectionOwner()
    {
        var service = Substitute.For<IContactSessionService>();
        service
            .RemoveSession(42, 1, "world-a", Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var consumer = new WorldUserSignInOutConsumer(service);
        var context = CreateContext(new WorldUserSignOutMessage(42, 1, 1, "world-a"));

        await consumer.Consume(context);

        await service.Received(1).RemoveSession(42, 1, "world-a", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LobbySignIn_ForwardsConnectionOwner()
    {
        var service = Substitute.For<IContactSessionService>();
        service
            .AddLobbySession(1, "instance-a", 1, 42, 1, "lobby-a", Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var consumer = new LobbyUserSignInOutConsumer(service);
        var context = CreateContext(new LobbyUserSignInMessage(42, 1, "instance-a", 1, 1, "lobby-a"));

        await consumer.Consume(context);

        await service.Received(1).AddLobbySession(1, "instance-a", 1, 42, 1, "lobby-a", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LobbySignOut_ForwardsConnectionOwner()
    {
        var service = Substitute.For<IContactSessionService>();
        service
            .RemoveSession(42, 1, "lobby-a", Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var consumer = new LobbyUserSignInOutConsumer(service);
        var context = CreateContext(new LobbyUserSignOutMessage(42, 1, 1, "lobby-a"));

        await consumer.Consume(context);

        await service.Received(1).RemoveSession(42, 1, "lobby-a", Arg.Any<CancellationToken>());
    }

    private static ConsumeContext<TMessage> CreateContext<TMessage>(TMessage message)
        where TMessage : class
    {
        var context = Substitute.For<ConsumeContext<TMessage>>();
        context.Message.Returns(message);
        return context;
    }
}

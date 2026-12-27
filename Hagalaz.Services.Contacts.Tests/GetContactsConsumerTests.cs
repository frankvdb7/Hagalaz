#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Contacts.Messages;
using Hagalaz.Services.Contacts.Consumers;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using MassTransit;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class GetContactsConsumerTests
{
    [TestMethod]
    public async Task Consume_CarriesOnlineSessionIdentityAndLeavesOfflineIdentityNull()
    {
        var contactService = Substitute.For<IContactService>();
        contactService
            .FindFriendsByIdAsync(42, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<IReadOnlyList<ContactDto>>(
                new List<ContactDto>
                {
                    new()
                    {
                        MasterId = 7,
                        DisplayName = "Online",
                        WorldId = 1,
                        WorldName = "World 1",
                        SessionGeneration = 11,
                        SessionConnectionId = "new"
                    },
                    new()
                    {
                        MasterId = 8,
                        DisplayName = "Offline"
                    }
                }));
        contactService
            .FindIgnoresByIdAsync(42, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<IReadOnlyList<ContactDto>>(Array.Empty<ContactDto>()));

        GetContactsResponse? response = null;
        var context = Substitute.For<ConsumeContext<GetContactsRequest>>();
        context.Message.Returns(new GetContactsRequest(42, 9, "connection", 17));
        context
            .RespondAsync(Arg.Any<GetContactsResponse>())
            .Returns(callInfo =>
            {
                response = callInfo.Arg<GetContactsResponse>();
                return Task.CompletedTask;
            });

        await new GetContactsConsumer(contactService).Consume(context);

        Assert.IsNotNull(response);
        Assert.AreEqual(42u, response.MasterId);
        Assert.AreEqual(9L, response.SessionGeneration);
        Assert.AreEqual("connection", response.ConnectionId);
        var online = response.Friends.Single(friend => friend.MasterId == 7);
        var offline = response.Friends.Single(friend => friend.MasterId == 8);
        Assert.AreEqual(1, online.WorldId);
        Assert.AreEqual("World 1", online.WorldName);
        Assert.AreEqual(11L, online.SessionGeneration);
        Assert.AreEqual("new", online.SessionConnectionId);
        Assert.IsNull(offline.SessionGeneration);
        Assert.IsNull(offline.SessionConnectionId);
        Assert.AreEqual(17L, response.ObservationBoundary);
    }
}
#pragma warning restore CA2012

#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using AutoMapper;
using Hagalaz.Contacts.Messages;
using Hagalaz.Exceptions;
using Hagalaz.Services.Contacts.Consumers;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.Contacts.Store.Model;
using MassTransit;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class AddContactMessageConsumerTests
{
    private const uint SenderId = 1;
    private const uint ReceiverId = 2;

    private IContactService _contactService = null!;
    private ICharacterService _characterService = null!;
    private IMapper _mapper = null!;
    private ConsumeContext<AddContactMessageRequest> _context = null!;
    private AddContactMessageConsumer _consumer = null!;

    [TestInitialize]
    public void Initialize()
    {
        _contactService = Substitute.For<IContactService>();
        _characterService = Substitute.For<ICharacterService>();
        _mapper = Substitute.For<IMapper>();

        var contactSessions = new ContactSessionStore();
        contactSessions.TrySetNewerSession(new ContactSessionContext(ReceiverId, 1, "World 1", 1, "receiver"));
        var worldSessions = new WorldSessionStore();
        worldSessions.TryAdd(1, new WorldSessionContext(1, "World 1", "instance-a", 1));

        var receiver = new CharacterDto { MasterId = ReceiverId, DisplayName = "Receiver" };
        var sender = new CharacterDto { MasterId = SenderId, DisplayName = "Sender" };
        _characterService.FindCharacterByDisplayName("Receiver").Returns(_ => ValueTask.FromResult<CharacterDto?>(receiver));
        _characterService.FindCharacterByIdAsync(SenderId).Returns(_ => ValueTask.FromResult<CharacterDto?>(sender));
        _mapper.Map<ContactMessageNotification.SenderDto>(sender).Returns(new ContactMessageNotification.SenderDto { MasterId = SenderId, DisplayName = "Sender" });

        _context = Substitute.For<ConsumeContext<AddContactMessageRequest>>();
        _context.Message.Returns(new AddContactMessageRequest
        {
            MasterId = SenderId, ContactDisplayName = "Receiver", MessageLength = 1, MessagePayload = [1]
        });

        _consumer = new AddContactMessageConsumer(_characterService, _contactService, contactSessions, worldSessions, _mapper);
    }

    [TestMethod]
    public async Task Consume_AvailabilityOff_BlocksEvenForFriend()
    {
        SetSettings(off: true);
        SetRecipientFriendOfSender(true);

        await Assert.ThrowsExactlyAsync<NotFoundException>(() => _consumer.Consume(_context));
        await VerifyNotDelivered();
    }

    [TestMethod]
    public async Task Consume_AvailabilityFriends_BlocksWhenSenderNotInRecipientFriends()
    {
        SetSettings(friends: true);
        SetRecipientFriendOfSender(false);
        // Reverse-only friendship: sender has friended receiver, receiver has not friended sender.
        _contactService.FindFriendByIdAsync(SenderId, ReceiverId)
            .Returns(_ => ValueTask.FromResult<ContactDto?>(new ContactDto { MasterId = ReceiverId, DisplayName = "Receiver" }));

        await Assert.ThrowsExactlyAsync<NotFoundException>(() => _consumer.Consume(_context));
        await VerifyNotDelivered();
    }

    [TestMethod]
    public async Task Consume_AvailabilityFriends_AllowsRecipientFriend()
    {
        SetSettings(friends: true);
        SetRecipientFriendOfSender(true);

        await _consumer.Consume(_context);

        await VerifyDelivered();
    }

    [TestMethod]
    public async Task Consume_AvailabilityEveryone_Allows()
    {
        SetSettings(everyone: true);

        await _consumer.Consume(_context);

        await VerifyDelivered();
    }

    [TestMethod]
    public async Task Consume_IgnoredSender_BlocksEvenWhenEveryone()
    {
        SetSettings(everyone: true);
        _contactService.FindIgnoreByIdAsync(ReceiverId, SenderId)
            .Returns(_ => ValueTask.FromResult<ContactDto?>(new ContactDto { MasterId = SenderId, DisplayName = "Sender" }));

        await Assert.ThrowsExactlyAsync<NotAllowedException>(() => _consumer.Consume(_context));
        await VerifyNotDelivered();
    }

    private void SetSettings(bool off = false, bool friends = false, bool everyone = false) =>
        _contactService.FindContactSettingsAsync(ReceiverId).Returns(_ => ValueTask.FromResult<ContactSettingsDto?>(new ContactSettingsDto
        {
            Availability = new ContactSettingsDto.AvailabilitySettingsDto { Off = off, Friends = friends, Everyone = everyone }
        }));

    private void SetRecipientFriendOfSender(bool isFriend) =>
        _contactService.FindFriendByIdAsync(ReceiverId, SenderId)
            .Returns(_ => ValueTask.FromResult(isFriend ? new ContactDto { MasterId = SenderId, DisplayName = "Sender" } : null));

    private Task VerifyDelivered() =>
        _context.Received(1).Publish(Arg.Any<ContactMessageNotification>(), Arg.Any<CancellationToken>());

    private Task VerifyNotDelivered() =>
        _context.DidNotReceive().Publish(Arg.Any<ContactMessageNotification>(), Arg.Any<CancellationToken>());
}
#pragma warning restore CA2012

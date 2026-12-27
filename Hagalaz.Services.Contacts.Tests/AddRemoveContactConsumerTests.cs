#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Contacts.Messages;
using Hagalaz.Contacts.Messages.Model;
using Hagalaz.Services.Contacts.Consumers;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.Contacts.Store.Model;
using MassTransit;
using NSubstitute;
using ContactDto = Hagalaz.Services.Contacts.Services.Model.ContactDto;
using ContactSettingsDto = Hagalaz.Services.Contacts.Services.Model.ContactSettingsDto;

namespace Hagalaz.Services.Contacts.Tests
{
    [TestClass]
    public class AddRemoveContactConsumerTests
    {
        private IContactService _contactService = null!;
        private ICharacterService _characterService = null!;
        private ContactSessionStore _contactSessions = null!;
        private AddRemoveContactConsumer _consumer = null!;

        [TestInitialize]
        public void Initialize()
        {
            _contactService = Substitute.For<IContactService>();
            _characterService = Substitute.For<ICharacterService>();
            _contactSessions = new ContactSessionStore();
            _consumer = new AddRemoveContactConsumer(_contactSessions, _contactService, _characterService);
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_PublishesCorrectWorldIdForMaster()
        {
            // Arrange
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            int masterWorldId = 1;
            int contactWorldId = 2;

            var masterCharacter = new Services.Model.CharacterDto { MasterId = masterId, DisplayName = "Master" };
            var contactCharacter = new Services.Model.CharacterDto { MasterId = contactId, DisplayName = contactName };

            _characterService.FindCharacterByIdAsync(masterId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(masterCharacter));
            _characterService.FindCharacterByDisplayName(contactName, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(contactCharacter));
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));

            _contactSessions.TrySetNewerSession(new ContactSessionContext(masterId, masterWorldId, "World 1", 1, "master"));
            _contactSessions.TrySetNewerSession(new ContactSessionContext(contactId, contactWorldId, "World 2", 1, "contact"));

            var context = CreateAddContactRequestContext(masterId, contactName);
            AddContactResponse? response = null;
            context
                .RespondAsync(Arg.Any<AddContactResponse>())
                .Returns(callInfo =>
                {
                    response = callInfo.Arg<AddContactResponse>();
                    return Task.CompletedTask;
                });

            // Act
            await _consumer.Consume(context);

            // Assert
            Assert.IsNotNull(response);
            Assert.AreEqual(contactWorldId, response.Contact.WorldId);
            Assert.AreEqual(1L, response.Contact.SessionGeneration);
            Assert.AreEqual("contact", response.Contact.SessionConnectionId);
            await context.Received(1).Publish(Arg.Is<ContactAddedMessage>(m =>
                m != null &&
                m.Master.MasterId == masterId &&
                m.Master.WorldId == masterWorldId &&
                m.Master.SessionGeneration == 1 &&
                m.Master.SessionConnectionId == "master" &&
                m.Contact.MasterId == contactId &&
                m.Contact.WorldId == contactWorldId &&
                m.Contact.SessionGeneration == 1 &&
                m.Contact.SessionConnectionId == "contact"
            ), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public async Task Consume_AddContactRequest_PublishesMasterMutualStatusFromReciprocalFriendship(bool reciprocal, bool expectedMutual)
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));
            _contactService.FindFriendByIdAsync(contactId, masterId, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult(reciprocal ? new ContactDto { MasterId = contactId, DisplayName = contactName } : null));

            var context = CreateAddContactRequestContext(masterId, contactName);

            await _consumer.Consume(context);

            await context.Received(1).Publish(Arg.Is<ContactAddedMessage>(m =>
                m != null &&
                m.Master.AreMutualFriends == expectedMutual &&
                m.Contact.AreMutualFriends == expectedMutual), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_IgnoreAdd_RespondsButDoesNotPublishFriendNotification()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.AddContactAsync(masterId, contactId, true, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));
            _contactService.FindFriendByIdAsync(contactId, masterId, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<ContactDto?>(new ContactDto { MasterId = contactId, DisplayName = contactName }));

            var context = Substitute.For<ConsumeContext<AddContactRequest>>();
            context.Message.Returns(new AddContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = true });

            await _consumer.Consume(context);

            await context.Received(1).RespondAsync(Arg.Any<AddContactResponse>());
            await context.DidNotReceive().Publish(Arg.Any<ContactAddedMessage>(), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_FailedResult_RespondsWithFailureAndDoesNotPublish()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            _characterService.FindCharacterByIdAsync(masterId, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = masterId, DisplayName = "Master" }));
            _characterService.FindCharacterByDisplayName(contactName, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = contactId, DisplayName = contactName }));
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Fail));

            var context = Substitute.For<ConsumeContext<AddContactRequest>>();
            context.Message.Returns(new AddContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await _consumer.Consume(context);

            await context.Received(1).RespondAsync(Arg.Is<ContactMutationFailedResponse>(r => r != null && r.MasterId == masterId));
            await context.DidNotReceive().RespondAsync(Arg.Any<AddContactResponse>());
            await context.DidNotReceive().Publish(Arg.Any<ContactAddedMessage>(), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_RemoveContactRequest_FailedResult_RespondsWithFailureAndDoesNotPublish()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            _characterService.FindCharacterByIdAsync(masterId, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = masterId, DisplayName = "Master" }));
            _characterService.FindCharacterByDisplayName(contactName, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = contactId, DisplayName = contactName }));
            _contactService.RemoveContactAsync(masterId, contactId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Fail));

            var context = Substitute.For<ConsumeContext<RemoveContactRequest>>();
            context.Message.Returns(new RemoveContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await _consumer.Consume(context);

            await context.Received(1).RespondAsync(Arg.Is<ContactMutationFailedResponse>(r => r != null && r.MasterId == masterId));
            await context.DidNotReceive().RespondAsync(Arg.Any<RemoveContactResponse>());
            await context.DidNotReceive().Publish(Arg.Any<ContactRemovedMessage>(), Arg.Any<CancellationToken>());
        }

        private void SetupCharacters(uint masterId, uint contactId, string contactName)
        {
            var master = new Services.Model.CharacterDto { MasterId = masterId, DisplayName = "Master" };
            var contact = new Services.Model.CharacterDto { MasterId = contactId, DisplayName = contactName };
            _characterService.FindCharacterByIdAsync(masterId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(master));
            _characterService.FindCharacterByDisplayName(contactName, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(contact));
        }

        private static ConsumeContext<AddContactRequest> CreateAddContactRequestContext(uint masterId, string contactName)
        {
            var context = Substitute.For<ConsumeContext<AddContactRequest>>();
            context.Message.Returns(new AddContactRequest
            {
                MasterId = masterId,
                ContactDisplayName = contactName,
                Ignore = false
            });
            return context;
        }

        [TestMethod]
        public async Task Consume_RemoveContactRequest_Success_RespondsOnceAndPublishesOnce()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.RemoveContactAsync(masterId, contactId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));

            var context = Substitute.For<ConsumeContext<RemoveContactRequest>>();
            context.Message.Returns(new RemoveContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await _consumer.Consume(context);

            await context.Received(1).RespondAsync(Arg.Is<RemoveContactResponse>(r => r != null && r.MasterId == masterId && r.Contact.MasterId == contactId));
            await context.DidNotReceive().RespondAsync(Arg.Any<ContactMutationFailedResponse>());
            await context.Received(1).Publish(Arg.Is<ContactRemovedMessage>(m =>
                m != null && m.Master.MasterId == masterId && m.Contact.MasterId == contactId), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_RemoveContactRequest_Redelivery_NotFoundThrowsAndDoesNotPublishAgain()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.RemoveContactAsync(masterId, contactId, Arg.Any<CancellationToken>())
                .Returns(Common.Model.Result.Success, Common.Model.Result.NotFound);

            var context = Substitute.For<ConsumeContext<RemoveContactRequest>>();
            context.Message.Returns(new RemoveContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await _consumer.Consume(context);
            await Assert.ThrowsExactlyAsync<Exceptions.NotFoundException>(() => _consumer.Consume(context));

            await _contactService.Received(2).RemoveContactAsync(masterId, contactId, Arg.Any<CancellationToken>());
            await context.Received(1).Publish(Arg.Any<ContactRemovedMessage>(), Arg.Any<CancellationToken>());
            await context.Received(1).RespondAsync(Arg.Any<RemoveContactResponse>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_Redelivery_DuplicateFailsWithoutSecondPublish()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>())
                .Returns(Common.Model.Result.Success, Common.Model.Result.Fail);

            var context = Substitute.For<ConsumeContext<AddContactRequest>>();
            context.Message.Returns(new AddContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await _consumer.Consume(context);
            await _consumer.Consume(context);

            await _contactService.Received(2).AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>());
            await context.Received(1).Publish(Arg.Any<ContactAddedMessage>(), Arg.Any<CancellationToken>());
            await context.Received(1).RespondAsync(Arg.Any<AddContactResponse>());
            await context.Received(1).RespondAsync(Arg.Any<ContactMutationFailedResponse>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_UnexpectedServiceException_StillFaults()
        {
            uint masterId = 100;
            uint contactId = 200;
            string contactName = "ContactUser";
            _characterService.FindCharacterByIdAsync(masterId, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = masterId, DisplayName = "Master" }));
            _characterService.FindCharacterByDisplayName(contactName, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<Services.Model.CharacterDto?>(new Services.Model.CharacterDto { MasterId = contactId, DisplayName = contactName }));
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromException<Common.Model.Result>(new InvalidOperationException("db down")));

            var context = Substitute.For<ConsumeContext<AddContactRequest>>();
            context.Message.Returns(new AddContactRequest { MasterId = masterId, ContactDisplayName = contactName, Ignore = false });

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _consumer.Consume(context));
            await context.DidNotReceive().Publish(Arg.Any<ContactAddedMessage>(), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_SetsCorrectAvailabilityFromSettings()
        {
            // Arrange
            const uint masterId = 100;
            const uint contactId = 200;
            const string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));

            // Contact has Friends-only availability
            var contactFriendOfMaster = new ContactDto
            {
                MasterId = contactId,
                DisplayName = contactName,
                Settings = new ContactSettingsDto { Availability = new ContactSettingsDto.AvailabilitySettingsDto { Friends = true, Everyone = false, Off = false } }
            };
            _contactService.FindFriendByIdAsync(contactId, masterId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<ContactDto?>(contactFriendOfMaster));

            var context = CreateAddContactRequestContext(masterId, contactName);

            // Act
            await _consumer.Consume(context);

            // Assert
            await context.Received(1).Publish(Arg.Is<ContactAddedMessage>(m =>
                m != null && m.Contact.Settings != null && m.Contact.Settings.Availability == ContactAvailability.Friends
            ), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task Consume_AddContactRequest_HandlesNullAvailabilityGracefully()
        {
            // Arrange
            const uint masterId = 100;
            const uint contactId = 200;
            const string contactName = "ContactUser";
            SetupCharacters(masterId, contactId, contactName);
            _contactService.AddContactAsync(masterId, contactId, false, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(Common.Model.Result.Success));

            // contactSettings is NOT null, but Availability IS null
            var contactSettings = new ContactSettingsDto { Availability = null! };
            _contactService.FindContactSettingsAsync(contactId, Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<ContactSettingsDto?>(contactSettings));

            var context = CreateAddContactRequestContext(masterId, contactName);

            // Act
            await _consumer.Consume(context);

            // Assert
            await context.Received(1).Publish(Arg.Is<ContactAddedMessage>(m =>
                m != null && m.Contact.Settings != null && m.Contact.Settings.Availability == ContactAvailability.Everyone
            ), Arg.Any<CancellationToken>());
        }
    }
}
#pragma warning restore CA2012

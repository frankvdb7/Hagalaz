using Hagalaz.Contacts.Messages;
using MassTransit;
using Hagalaz.Exceptions;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Store;

namespace Hagalaz.Services.Contacts.Consumers
{
    public class AddContactMessageConsumer : IConsumer<AddContactMessageRequest>
    {
        private readonly ICharacterService _characterService;
        private readonly IContactService _contactService;
        private readonly ContactSessionStore _contactSessionStore;
        private readonly WorldSessionStore _worldSessionStore;

        public AddContactMessageConsumer(
            ICharacterService characterService, IContactService contactService, ContactSessionStore contactSessionStore, WorldSessionStore worldSessionStore)
        {
            _characterService = characterService;
            _contactService = contactService;
            _contactSessionStore = contactSessionStore;
            _worldSessionStore = worldSessionStore;
        }

        public async Task Consume(ConsumeContext<AddContactMessageRequest> context)
        {
            var message = context.Message;
            var cancellationToken = context.CancellationToken;
            var receiver = await _characterService.FindCharacterByDisplayName(message.ContactDisplayName, cancellationToken);
            if (receiver == null || !_contactSessionStore.TryGetValue(receiver.MasterId, out var session) ||
                !_worldSessionStore.TryGetValue(session.WorldId, out _))
            {
                throw new NotFoundException(nameof(receiver));
            }

            var ignore = await _contactService.FindIgnoreByIdAsync(receiver.MasterId, message.MasterId, cancellationToken);
            if (ignore != null)
            {
                throw new NotAllowedException(nameof(ignore));
            }

            // Enforce the recipient's private-chat availability. Denials look like an unknown recipient so presence/privacy is not leaked.
            var settings = await _contactService.FindContactSettingsAsync(receiver.MasterId, cancellationToken);
            if (settings != null &&
                (settings.Availability.Off ||
                 (settings.Availability.Friends && await _contactService.FindFriendByIdAsync(receiver.MasterId, message.MasterId, cancellationToken) == null)))
            {
                throw new NotFoundException(nameof(receiver));
            }

            var sender = await _characterService.FindCharacterByIdAsync(message.MasterId, cancellationToken);
            if (sender == null)
            {
                throw new NotFoundException(nameof(sender));
            }

            var senderDto = ContactMappings.ToSenderDto(sender);
            await context.Publish(new ContactMessageNotification()
                {
                    MasterId = receiver.MasterId, MessageLength = message.MessageLength, MessagePayload = message.MessagePayload, Sender = senderDto
                }, cancellationToken);

            await context.RespondAsync(new AddContactMessageResponse());
        }
    }
}
using Hagalaz.Contacts.Messages;
using Hagalaz.Contacts.Messages.Model;
using MassTransit;
using Hagalaz.Exceptions;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Store;

namespace Hagalaz.Services.Contacts.Consumers
{
    public class SetContactSettingsConsumer : IConsumer<SetContactSettingsRequest>
    {
        private readonly IContactService _contactService;
        private readonly ICharacterService _characterService;
        private readonly ContactSessionStore _contactSessionStore;
        private readonly WorldSessionStore _worldSessionStore;

        public SetContactSettingsConsumer(IContactService contactService,
            ICharacterService characterService,
            ContactSessionStore contactSessionStore,
            WorldSessionStore worldSessionStore)
        {
            _contactService = contactService;
            _characterService = characterService;
            _contactSessionStore = contactSessionStore;
            _worldSessionStore = worldSessionStore;
        }

        public async Task Consume(ConsumeContext<SetContactSettingsRequest> context)
        {
            var message = context.Message;
            var cancellationToken = context.CancellationToken;
            var settings = ContactMappings.ToModelSettings(message.Settings);
            var result = await _contactService.SetContactSettingsAsync(message.MasterId, settings, cancellationToken);
            if (result.IsNotFound)
            {
                throw new NotFoundException(nameof(message.MasterId));
            }
            if (!result.Succeeded)
            {
                throw new Exception("Something went wrong");
            }
            await context.RespondAsync(new SetContactSettingsResponse { });
            if (!_contactSessionStore.TryGetValue(message.MasterId, out var contactSession))
            {
                return;
            }
            if (!_worldSessionStore.TryGetValue(contactSession.WorldId, out var worldSession))
            {
                return;
            }

            var character = await _characterService.FindCharacterByIdAsync(message.MasterId, cancellationToken);
            if (character == null)
            {
                return;
            }
            await context.Publish(new ContactSettingsChangedMessage(message.MasterId, new ContactDto
            {
                MasterId = message.MasterId,
                DisplayName = character.DisplayName,
                PreviousDisplayName = character.PreviousDisplayName,
                WorldId = worldSession.WorldId,
                WorldName = worldSession.WorldName,
                Settings = message.Settings
            }), cancellationToken);
        }
    }
}

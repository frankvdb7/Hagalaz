using Hagalaz.Contacts.Messages;
using Hagalaz.Contacts.Messages.Model;
using MassTransit;
using Hagalaz.Exceptions;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Store;

namespace Hagalaz.Services.Contacts.Consumers
{
    public class AddRemoveContactConsumer : IConsumer<AddContactRequest>, IConsumer<RemoveContactRequest>
    {
        private readonly ContactSessionStore _contactSessions;
        private readonly IContactService _contactService;
        private readonly ICharacterService _characterService;

        public AddRemoveContactConsumer(ContactSessionStore contactSessions, IContactService contactService, ICharacterService characterService)
        {
            _contactSessions = contactSessions;
            _contactService = contactService;
            _characterService = characterService;
        }

        public async Task Consume(ConsumeContext<AddContactRequest> context)
        {
            var message = context.Message;
            var cancellationToken = context.CancellationToken;
            var character = await _characterService.FindCharacterByIdAsync(message.MasterId, cancellationToken);
            if (character == null)
            {
                throw new NotFoundException(nameof(character));
            }

            var characterContact = await _characterService.FindCharacterByDisplayName(message.ContactDisplayName, cancellationToken);
            if (characterContact == null)
            {
                throw new NotFoundException(nameof(characterContact));
            }

            var result = await _contactService.AddContactAsync(message.MasterId, characterContact.MasterId, message.Ignore, cancellationToken);
            if (result.IsNotFound)
            {
                throw new NotFoundException(nameof(character));
            }

            if (!result.Succeeded)
            {
                await context.RespondAsync(new ContactMutationFailedResponse { MasterId = message.MasterId });
                return;
            }

            var contactFriend = await _contactService.FindFriendByIdAsync(characterContact.MasterId, message.MasterId, cancellationToken);
            var contactSession = _contactSessions.GetOrDefault(characterContact.MasterId);

            // Fetch actual contact settings if mutual friendship is not yet established.
            var contactSettings = contactFriend?.Settings ?? await _contactService.FindContactSettingsAsync(characterContact.MasterId, cancellationToken);
            var contactDto = ContactMappings.ToMessageContact(characterContact) with
            {
                AreMutualFriends = contactFriend != null,
                WorldId = contactSession?.WorldId,
                WorldName = contactSession?.WorldName,
                SessionGeneration = contactSession?.SessionGeneration,
                SessionConnectionId = contactSession?.ConnectionId,
                Rank = FriendsChatRank.Friend,
                Settings = new ContactSettingsDto(contactSettings?.Availability?.Off == true ? ContactAvailability.Off :
                    contactSettings?.Availability?.Friends == true ? ContactAvailability.Friends : ContactAvailability.Everyone)
            };

            var characterSession = _contactSessions.GetOrDefault(message.MasterId);
            var masterDto = ContactMappings.ToMessageContact(character) with
            {
                AreMutualFriends = contactFriend != null,
                WorldId = characterSession?.WorldId,
                WorldName = characterSession?.WorldName,
                SessionGeneration = characterSession?.SessionGeneration,
                SessionConnectionId = characterSession?.ConnectionId
            };
            var responseTask = context.RespondAsync(new AddContactResponse
            {
                MasterId = message.MasterId,
                Contact = contactDto
            });
            // Ignore adds are not friendships: the other party must not be told, nor treated as mutual.
            var publishTask = message.Ignore
                ? Task.CompletedTask
                : context.Publish(new ContactAddedMessage(masterDto, contactDto), cancellationToken);
            await Task.WhenAll(responseTask, publishTask);
        }

        public async Task Consume(ConsumeContext<RemoveContactRequest> context)
        {
            var message = context.Message;
            var cancellationToken = context.CancellationToken;
            var character = await _characterService.FindCharacterByIdAsync(message.MasterId, cancellationToken);
            if (character == null)
            {
                throw new NotFoundException(nameof(character));
            }
            var characterContact = await _characterService.FindCharacterByDisplayName(message.ContactDisplayName, cancellationToken);
            if (characterContact == null)
            {
                throw new NotFoundException(nameof(characterContact));
            }

            var result = await _contactService.RemoveContactAsync(message.MasterId, characterContact.MasterId, cancellationToken);
            if (result.IsNotFound)
            {
                throw new NotFoundException(nameof(character));
            }

            if (!result.Succeeded)
            {
                await context.RespondAsync(new ContactMutationFailedResponse { MasterId = message.MasterId });
                return;
            }

            var masterDto = ContactMappings.ToMessageContact(character);
            var contactDto = ContactMappings.ToMessageContact(characterContact);

            var respondTask = context.RespondAsync(new RemoveContactResponse
            {
                MasterId = message.MasterId, Contact = contactDto
            });
            
            var publishTask = context.Publish(new ContactRemovedMessage(masterDto, contactDto), cancellationToken);
            await Task.WhenAll(respondTask, publishTask);
        }
    }
}

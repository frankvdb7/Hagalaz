using System.Threading.Tasks;
using Hagalaz.Contacts.Messages;
using Hagalaz.Game.Messages.Protocol;
using Hagalaz.Game.Messages.Protocol.Model;
using Hagalaz.Services.GameWorld.Features;
using Hagalaz.Services.GameWorld.Services;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Network.Consumers
{
    public class ContactRemovedConsumer : IConsumer<ContactRemovedMessage>
    {
        private readonly IGameConnectionService _connectionService;

        public ContactRemovedConsumer(IGameConnectionService connectionService)
        {
            _connectionService = connectionService;
        }

        public async Task Consume(ConsumeContext<ContactRemovedMessage> context)
        {
            var message = context.Message;
            var characterContact = await _connectionService.FindByMasterId(message.Contact.MasterId, context.CancellationToken);
            var masterFriend = characterContact?.Features?.Get<IContactsFeature>()?.Friends?.Get(message.Master.MasterId);
            if (characterContact == null || masterFriend == null)
            {
                return;
            }
            masterFriend.AreMutualFriends = false;
            var masterContact = ContactMappings.ToProtocolContact(message.Master);
            await characterContact.SendMessage(new FriendsListMessage()
            {
                Friends = new List<ContactDto>()
                {
                    masterContact
                },
                Notify = true
            });
        }
    }
}
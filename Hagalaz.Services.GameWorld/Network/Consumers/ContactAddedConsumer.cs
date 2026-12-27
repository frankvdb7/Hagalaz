using System.Threading.Tasks;
using Hagalaz.Contacts.Messages;
using Hagalaz.Game.Messages.Protocol;
using Hagalaz.Game.Messages.Protocol.Model;
using Hagalaz.Services.GameWorld.Features;
using Hagalaz.Services.GameWorld.Services;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Network.Consumers
{
    public class ContactAddedConsumer : IConsumer<ContactAddedMessage>
    {
        private readonly IGameConnectionService _connectionService;

        public ContactAddedConsumer(IGameConnectionService connectionService)
        {
            _connectionService = connectionService;
        }

        public async Task Consume(ConsumeContext<ContactAddedMessage> context)
        {
            var message = context.Message;
            var characterContact = await _connectionService.FindByMasterId(message.Contact.MasterId, context.CancellationToken);
            var contacts = characterContact?.Features?.Get<IContactsFeature>();
            var masterFriend = contacts?.Friends?.Get(message.Master.MasterId);
            if (characterContact == null || contacts == null || masterFriend == null)
            {
                return;
            }
            masterFriend.AreMutualFriends = message.Master.AreMutualFriends;
            if (message.Master.SessionGeneration is { } sessionGeneration &&
                message.Master.SessionConnectionId is { } connectionId)
            {
                // Generation-fenced: a stale observation cannot revive an older signed-out owner.
                contacts.TryApplySignIn(
                    message.Master.MasterId,
                    sessionGeneration,
                    connectionId,
                    message.Master.WorldId,
                    message.Master.WorldName);
            }
            var masterContact = ContactSnapshotApplicator.ReconcileFriendContact(
                masterFriend,
                ContactMappings.ToProtocolContact(message.Master),
                contacts.GetPresence(message.Master.MasterId));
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
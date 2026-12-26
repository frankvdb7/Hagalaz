using System.Linq;
using Hagalaz.Contacts.Messages;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Extensions;
using Hagalaz.Game.Messages.Protocol;
using Hagalaz.Game.Messages.Protocol.Model;

namespace Hagalaz.Services.GameWorld.Features;

internal static class ContactSnapshotApplicator
{
    public static bool TryApply(
        GetContactsResponse response,
        IGameSession session,
        IContactsFeature contacts)
    {
        if (response.MasterId != session.MasterId ||
            response.SessionGeneration != session.SessionGeneration ||
            response.ConnectionId != session.ConnectionId)
        {
            return false;
        }

        var friends = response.Friends.Select(ContactMappings.ToFriend).ToList();
        var ignores = response.Ignores.Select(ContactMappings.ToIgnore).ToList();
        var onlineOwners = new List<ContactPresenceOwner>();
        foreach (var contact in response.Friends)
        {
            if (contact.SessionGeneration is { } sessionGeneration &&
                contact.SessionConnectionId is { } connectionId)
            {
                onlineOwners.Add(new ContactPresenceOwner(
                    contact.MasterId,
                    sessionGeneration,
                    connectionId,
                    contact.WorldId,
                    contact.WorldName));
            }
        }

        contacts.ReplaceFriends(friends, onlineOwners, response.ObservationBoundary);
        contacts.Ignores.Set(ignores);

        var friendContacts = response.Friends.Select(ContactMappings.ToProtocolContact).ToList();
        for (var i = 0; i < friendContacts.Count; i++)
        {
            var friendContact = friendContacts[i];
            var friend = contacts.Friends.Get(unchecked((uint)friendContact.MasterId));
            friendContacts[i] = friend is null
                ? friendContact with { WorldId = null, WorldName = null }
                : ReconcileFriendContact(friend, friendContact, contacts.GetPresence(unchecked((uint)friendContact.MasterId)));
        }

        session.SendMessage(new FriendsListMessage { Friends = friendContacts });
        session.SendMessage(new IgnoreListMessage { Ignores = response.Ignores.Select(ContactMappings.ToProtocolContact).ToList() });
        return true;
    }

    public static ContactDto ReconcileFriendContact(
        Friend friend,
        ContactDto contact,
        ContactPresenceView presence)
    {
        if (!presence.IsOnline)
        {
            return contact with { WorldId = null, WorldName = null };
        }

        var visibleWorldId = friend.GetWorldId(presence.WorldId);
        return contact with
        {
            WorldId = visibleWorldId,
            WorldName = visibleWorldId is null ? null : presence.WorldName
        };
    }
}

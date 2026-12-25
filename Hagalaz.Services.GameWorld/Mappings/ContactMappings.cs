using Hagalaz.Game.Abstractions.Features.Chat;
using Hagalaz.Game.Abstractions.Features.FriendsChat;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Messages.Protocol.Model;
using MsgContactDto = Hagalaz.Contacts.Messages.Model.ContactDto;

namespace Hagalaz.Services.GameWorld;

internal static class ContactMappings
{
    public static ContactDto ToProtocolContact(MsgContactDto src) => new()
    {
        MasterId = Convert.ToInt32(src.MasterId),
        DisplayName = src.DisplayName,
        PreviousDisplayName = src.PreviousDisplayName,
        Rank = src.Rank.HasValue ? (FriendsChatRank)src.Rank.Value : null,
        WorldName = src.WorldName,
        WorldId = src.WorldId
    };

    public static Friend ToFriend(MsgContactDto src) => new()
    {
        MasterId = Convert.ToInt32(src.MasterId),
        Rank = src.Rank.HasValue ? (FriendsChatRank)src.Rank.Value : default,
        Availability = src.Settings != null ? (Availability)src.Settings.Availability : default,
        AreMutualFriends = src.AreMutualFriends
    };

    public static Ignore ToIgnore(MsgContactDto src) => new()
    {
        MasterId = Convert.ToInt32(src.MasterId)
    };
}

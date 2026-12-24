using System.Linq.Expressions;
using Hagalaz.Configuration;
using Hagalaz.Contacts.Messages;
using Hagalaz.Contacts.Messages.Model;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Text.Json;
using ModelContactDto = Hagalaz.Services.Contacts.Services.Model.ContactDto;
using ModelContactSettingsDto = Hagalaz.Services.Contacts.Services.Model.ContactSettingsDto;
using MsgContactDto = Hagalaz.Contacts.Messages.Model.ContactDto;

namespace Hagalaz.Services.Contacts;

internal static class ContactMappings
{
    public static readonly Expression<Func<Character, CharacterDto>> ProjectCharacter = src => new CharacterDto
    {
        MasterId = src.Id,
        DisplayName = src.DisplayName,
        PreviousDisplayName = src.PreviousDisplayName,
        Claims = src.Aspnetuserroles
            .Where(userRole => userRole.Role.Name != null)
            .Select(userRole => new CharacterDto.ClaimDto { Name = userRole.Role.Name! })
            .ToList()
    };

    public static readonly Expression<Func<CharactersContact, ModelContactDto>> ProjectContact = src => new ModelContactDto
    {
        MasterId = src.ContactId,
        Rank = (FriendsChatRank?)src.FcRank,
        DisplayName = src.Contact.DisplayName,
        PreviousDisplayName = src.Contact.PreviousDisplayName
    };

    public static ModelContactSettingsDto ToContactSettings(string profileData)
    {
        var jsonDictionary = new JsonDictionary(ProfileConstants.DefaultOptions);
        jsonDictionary.FromJson(profileData);
        var setting = jsonDictionary.GetValue<byte>(ProfileConstants.ChatSettingsFriendsFilter);
        return new ModelContactSettingsDto
        {
            Availability = ToAvailabilitySettings(setting)
        };
    }

    public static ModelContactSettingsDto.AvailabilitySettingsDto ToAvailabilitySettings(byte friendsFlag) =>
        new()
        {
            Everyone = friendsFlag == 0,
            Friends = friendsFlag == 1,
            Off = friendsFlag == 2
        };

    public static byte ToAvailabilityFlag(ModelContactSettingsDto.AvailabilitySettingsDto availabilitySettings)
    {
        if (availabilitySettings.Everyone)
        {
            return 0;
        }

        return availabilitySettings.Friends ? (byte)1 : (byte)2;
    }

    public static ModelContactSettingsDto ToModelSettings(Hagalaz.Contacts.Messages.Model.ContactSettingsDto settings) =>
        new()
        {
            Availability = new ModelContactSettingsDto.AvailabilitySettingsDto
            {
                Everyone = settings.Availability == ContactAvailability.Everyone,
                Friends = settings.Availability == ContactAvailability.Friends,
                Off = settings.Availability == ContactAvailability.Off
            }
        };

    public static MsgContactDto ToMessageContact(CharacterDto character) =>
        new()
        {
            MasterId = character.MasterId,
            DisplayName = character.DisplayName,
            PreviousDisplayName = character.PreviousDisplayName
        };

    public static ContactMessageNotification.SenderDto ToSenderDto(CharacterDto character) =>
        new()
        {
            MasterId = character.MasterId,
            DisplayName = character.DisplayName,
            PreviousDisplayName = character.PreviousDisplayName,
            Claims = character.Claims?
                .Select(claim => new ContactMessageNotification.ClaimDto { Name = claim.Name })
                .ToList()
        };
}

using Hagalaz.Configuration;
using Hagalaz.Contacts.Messages.Model;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Text.Json;
using MsgContactSettingsDto = Hagalaz.Contacts.Messages.Model.ContactSettingsDto;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public class MappingTests
{
    private const string GameModeratorRole = "GameModerator";

    [TestMethod]
    public void CharacterProjection_UsesAssignedIdentityRolesAsClaims()
    {
        var character = new Character { Id = 1, DisplayName = "Character" };
        var role = new Aspnetrole { Id = 1, Name = GameModeratorRole };
        character.Aspnetuserroles.Add(new Aspnetuserrole { UserId = character.Id, RoleId = role.Id, Role = role, User = character });

        var dto = new[] { character }.AsQueryable().Select(ContactMappings.ProjectCharacter).Single();

        Assert.IsNotNull(dto.Claims);
        CollectionAssert.AreEqual(new[] { GameModeratorRole }, dto.Claims!.Select(claim => claim.Name).ToArray());
    }

    [TestMethod]
    public void CharacterProjection_ReturnsNoClaimsWhenNoIdentityRolesAreAssigned()
    {
        var character = new Character { Id = 1, DisplayName = "Character" };

        var dto = new[] { character }.AsQueryable().Select(ContactMappings.ProjectCharacter).Single();

        Assert.IsNotNull(dto.Claims);
        Assert.AreEqual(0, dto.Claims!.Count);
    }

    [TestMethod]
    [DataRow((byte)0, true, false, false)]
    [DataRow((byte)1, false, true, false)]
    [DataRow((byte)2, false, false, true)]
    public void ToContactSettings_ParsesFriendsFilterFlagFromProfileJson(byte flag, bool everyone, bool friends, bool off)
    {
        var dictionary = new JsonDictionary(ProfileConstants.DefaultOptions);
        dictionary.SetValue(ProfileConstants.ChatSettingsFriendsFilter, flag);

        var settings = ContactMappings.ToContactSettings(dictionary.ToJson());

        Assert.AreEqual(everyone, settings.Availability.Everyone);
        Assert.AreEqual(friends, settings.Availability.Friends);
        Assert.AreEqual(off, settings.Availability.Off);
        Assert.AreEqual(flag, ContactMappings.ToAvailabilityFlag(settings.Availability));
    }

    [TestMethod]
    [DataRow(ContactAvailability.Everyone, true, false, false)]
    [DataRow(ContactAvailability.Friends, false, true, false)]
    [DataRow(ContactAvailability.Off, false, false, true)]
    public void ToModelSettings_MapsAvailabilityEnum(ContactAvailability availability, bool everyone, bool friends, bool off)
    {
        var settings = ContactMappings.ToModelSettings(new MsgContactSettingsDto(availability));

        Assert.AreEqual(everyone, settings.Availability.Everyone);
        Assert.AreEqual(friends, settings.Availability.Friends);
        Assert.AreEqual(off, settings.Availability.Off);
    }

    [TestMethod]
    public void ToSenderDto_PreservesClaimsAndPreviousDisplayName()
    {
        var character = new CharacterDto
        {
            MasterId = 42,
            DisplayName = "Current",
            PreviousDisplayName = "Old",
            Claims = [new CharacterDto.ClaimDto { Name = GameModeratorRole }]
        };

        var sender = ContactMappings.ToSenderDto(character);

        Assert.AreEqual(42u, sender.MasterId);
        Assert.AreEqual("Current", sender.DisplayName);
        Assert.AreEqual("Old", sender.PreviousDisplayName);
        CollectionAssert.AreEqual(new[] { GameModeratorRole }, sender.Claims!.Select(c => c.Name).ToArray());
    }
}

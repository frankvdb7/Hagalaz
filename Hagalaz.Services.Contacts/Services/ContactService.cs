using System.Runtime.CompilerServices;
using Hagalaz.Configuration;
using Hagalaz.Contacts.Messages.Model;
using Microsoft.EntityFrameworkCore;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Common.Model;
using Hagalaz.Services.Contacts.Data;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Text.Json;

namespace Hagalaz.Services.Contacts.Services
{
    using ContactDto = Model.ContactDto;
    using ContactSettingsDto = Model.ContactSettingsDto;

    public class ContactService : IContactService
    {
        private readonly ICharacterUnitOfWork _unitOfWork;
        private readonly ContactSessionStore _contactStore;
        private readonly ILogger<ContactService> _logger;

        public ContactService(ICharacterUnitOfWork unitOfWork, ContactSessionStore contactStore, ILogger<ContactService> logger)
        {
            _unitOfWork = unitOfWork;
            _contactStore = contactStore;
            _logger = logger;
        }

        public async ValueTask<IReadOnlyList<ContactDto>> FindFriendsByIdAsync(uint masterId, CancellationToken cancellationToken = default) =>
            await MapContactsAsync(_unitOfWork.CharacterContactsRepository.FindFriendsByMasterId(masterId), masterId, cancellationToken).ToListAsync(cancellationToken);

        public async ValueTask<ContactDto?> FindFriendByIdAsync(uint masterId, uint contactId, CancellationToken cancellationToken = default) =>
            await _unitOfWork.CharacterContactsRepository.FindFriendsByMasterId(masterId)
                .Where(c => c.ContactId == contactId)
                .Select(ContactMappings.ProjectContact)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);

        public async ValueTask<IReadOnlyList<ContactDto>> FindIgnoresByIdAsync(uint masterId, CancellationToken cancellationToken = default) =>
            await _unitOfWork.CharacterContactsRepository.FindIgnoresByMasterId(masterId)
                .Select(ContactMappings.ProjectContact)
                .ToListAsync(cancellationToken);

        public async ValueTask<ContactDto?> FindIgnoreByIdAsync(uint masterId, uint contactId, CancellationToken cancellationToken = default) =>
            await _unitOfWork.CharacterContactsRepository.FindIgnoresByMasterId(masterId)
                .Where(c => c.ContactId == contactId)
                .Select(ContactMappings.ProjectContact)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);

        public async ValueTask<Result> AddContactAsync(uint masterId, uint contactId, bool ignore, CancellationToken cancellationToken = default)
        {
            // can't add yourself to the contacts
            if (masterId == contactId)
            {
                return Result.Fail;
            }

            var result = Result.Success;
            try
            {
                _unitOfWork.CharacterContactsRepository.AddContact(new CharactersContact()
                {
                    MasterId = masterId,
                    ContactId = contactId,
                    Type = ignore ? (byte)1 : (byte)0,
                    FcRank = (sbyte)FriendsChatRank.Friend
                });
                await _unitOfWork.CommitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                await _unitOfWork.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                result = Result.Fail;
                _logger.LogError(ex, "Failed to add contact");
                await _unitOfWork.RollbackAsync();
            }

            return result;
        }

        public async ValueTask<Result> RemoveContactAsync(uint masterId, uint contactId, CancellationToken cancellationToken = default)
        {
            // can't remove yourself from the contacts
            if (masterId == contactId)
            {
                return Result.Fail;
            }

            var contact = await _unitOfWork.CharacterContactsRepository.FindContactByIdAsync(masterId, contactId).FirstOrDefaultAsync(cancellationToken);
            if (contact == null)
            {
                return Result.NotFound;
            }

            var result = Result.Success;
            try
            {
                _unitOfWork.CharacterContactsRepository.RemoveContact(contact);
                await _unitOfWork.CommitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                await _unitOfWork.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                result = Result.Fail;
                _logger.LogError(ex, "Failed to remove contact");
                await _unitOfWork.RollbackAsync();
            }

            return result;
        }

        public async ValueTask<Result> SetContactSettingsAsync(uint masterId, ContactSettingsDto settings, CancellationToken cancellationToken = default)
        {
            var profile = await _unitOfWork.CharacterProfilesRepository.FindById(masterId).FirstOrDefaultAsync(cancellationToken);
            if (profile == null)
            {
                return Result.NotFound;
            }

            try
            {
                var availability = ContactMappings.ToAvailabilityFlag(settings.Availability);
                var dictionary = new JsonDictionary(ProfileConstants.DefaultOptions);
                dictionary.FromJson(profile.Data);
                dictionary.SetValue(ProfileConstants.ChatSettingsFriendsFilter, availability);
                profile.Data = dictionary.ToJson();
                await _unitOfWork.CommitAsync(cancellationToken);
                return Result.Success;
            }
            catch (OperationCanceledException)
            {
                await _unitOfWork.RollbackAsync();
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to set contact settings");
                await _unitOfWork.RollbackAsync();
                return Result.Fail;
            }
        }

        public async ValueTask<ContactSettingsDto?> FindContactSettingsAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var data = await _unitOfWork.CharacterProfilesRepository.FindById(masterId)
                .Select(profile => profile.Data)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
            return data == null ? null : ContactMappings.ToContactSettings(data);
        }


        private async IAsyncEnumerable<ContactDto> MapContactsAsync(
            IQueryable<CharactersContact> contacts,
            uint masterId,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var contact in await contacts.Select(ContactMappings.ProjectContact).ToListAsync(cancellationToken))
            {
                var mutualFriend = await FindFriendByIdAsync(contact.MasterId, masterId, cancellationToken);
                var settings = await FindContactSettingsAsync(contact.MasterId, cancellationToken);

                if (settings != null)
                {
                    if (settings.Availability.Off)
                    {
                        // offline contact
                        yield return contact with
                        {
                            AreMutualFriends = mutualFriend != null, Settings = settings
                        };
                        continue;
                    }
                    else if (settings.Availability.Friends && mutualFriend == null)
                    {
                        // offline contact
                        yield return contact with
                        {
                            AreMutualFriends = false, Settings = settings
                        };
                        continue;
                    }
                }

                var contactSession = _contactStore.GetOrDefault(contact.MasterId);
                if (contactSession == null)
                {
                    // offline contact
                    yield return contact with
                    {
                        AreMutualFriends = mutualFriend != null, Settings = settings
                    };
                    continue;
                }

                // online contact
                yield return contact with
                {
                    WorldId = contactSession.WorldId,
                    WorldName = contactSession.WorldName,
                    SessionGeneration = contactSession.SessionGeneration,
                    SessionConnectionId = contactSession.ConnectionId,
                    AreMutualFriends = mutualFriend != null,
                    Settings = settings
                };
            }
        }
    }
}

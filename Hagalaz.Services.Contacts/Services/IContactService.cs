using Hagalaz.Services.Common.Model;
using Hagalaz.Services.Contacts.Services.Model;

namespace Hagalaz.Services.Contacts.Services
{
    public interface IContactService
    {
        ValueTask<IReadOnlyList<ContactDto>> FindFriendsByIdAsync(uint id, CancellationToken cancellationToken = default);
        ValueTask<ContactDto?> FindFriendByIdAsync(uint id, uint contactId, CancellationToken cancellationToken = default);
        ValueTask<IReadOnlyList<ContactDto>> FindIgnoresByIdAsync(uint id, CancellationToken cancellationToken = default);
        ValueTask<ContactDto?> FindIgnoreByIdAsync(uint id, uint contactId, CancellationToken cancellationToken = default);
        ValueTask<Result> AddContactAsync(uint id, uint contactId, bool ignore, CancellationToken cancellationToken = default);
        ValueTask<Result> RemoveContactAsync(uint id, uint contactId, CancellationToken cancellationToken = default);
        ValueTask<Result> SetContactSettingsAsync(uint id, ContactSettingsDto settings, CancellationToken cancellationToken = default);
        ValueTask<ContactSettingsDto?> FindContactSettingsAsync(uint id, CancellationToken cancellationToken = default);
    }
}

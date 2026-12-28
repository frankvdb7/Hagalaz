using Hagalaz.Services.Contacts.Services.Model;

namespace Hagalaz.Services.Contacts.Services
{
    public interface ICharacterService
    {
        ValueTask<CharacterDto?> FindCharacterByIdAsync(uint id, CancellationToken cancellationToken = default);
        ValueTask<CharacterDto?> FindCharacterByDisplayName(string name, CancellationToken cancellationToken = default);
    }
}

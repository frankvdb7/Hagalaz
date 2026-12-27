using Hagalaz.Services.Contacts.Data;
using Hagalaz.Services.Contacts.Services.Model;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.Contacts.Services
{
    public class CharacterService : ICharacterService
    {
        private readonly ICharacterUnitOfWork _unitOfWork;

        public CharacterService(ICharacterUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async ValueTask<CharacterDto?> FindCharacterByDisplayName(string name, CancellationToken cancellationToken = default)
        {
            return await _unitOfWork.CharacterRepository.FindByDisplayNameAsync(name)
                .Select(ContactMappings.ProjectCharacter)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async ValueTask<CharacterDto?> FindCharacterByIdAsync(uint id, CancellationToken cancellationToken = default)
        {
            return await _unitOfWork.CharacterRepository.FindByIdAsync(id)
                .Select(ContactMappings.ProjectCharacter)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}

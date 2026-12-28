using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data;

namespace Hagalaz.Services.Authorization.Data
{
    public class CharacterUnitOfWork : ICharacterUnitOfWork
    {
        private readonly HagalazDbContext _context;
        private ICharacterOffenceRepository? _characterOffenceRepository;
        
        public ICharacterOffenceRepository CharacterOffenceRepository => _characterOffenceRepository ??= new CharacterOffenceRepository(_context);
        
        public CharacterUnitOfWork(HagalazDbContext context) => _context = context;
        
        public async ValueTask CommitAsync(CancellationToken cancellationToken = default) => await _context.SaveChangesAsync(cancellationToken);

        public ValueTask RollbackAsync() => _context.DisposeAsync();
    }
}
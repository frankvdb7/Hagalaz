using System.Threading;
using System.Threading.Tasks;

namespace Hagalaz.Services.Common.Data
{
    public interface IUnitOfWork
    {
        ValueTask CommitAsync(CancellationToken cancellationToken = default);
        ValueTask RollbackAsync();
    }
}
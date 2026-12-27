using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Services
{
    public interface IAuthenticationService
    {
        ValueTask<SignInResult> SignInLobbyAsync(SignInRequest request, CancellationToken cancellationToken = default);
        ValueTask<SignInResult> SignInWorldAsync(SignInRequest request, CancellationToken cancellationToken = default);
        ValueTask<WorldReconnectAuthenticationResult> AuthenticateWorldReconnectAsync(WorldReconnectAuthenticationRequest request, CancellationToken cancellationToken = default);
        Task SignOutAsync(CancellationToken cancellationToken = default);
    }
}

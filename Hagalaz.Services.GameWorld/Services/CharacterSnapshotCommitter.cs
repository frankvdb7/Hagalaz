using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class CharacterSnapshotCommitter(
    CharacterPersistenceState snapshots,
    IServiceScopeFactory scopeFactory,
    ILogger<CharacterSnapshotCommitter> logger)
{
    internal async Task CaptureAndWaitForCommitAsync(ICharacter character, CancellationToken token)
    {
        var lifecycleGeneration = character.Session.SessionGeneration;
        var committed = snapshots.WaitForNextCommitAsync(character.MasterId, lifecycleGeneration);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            if (snapshots.TryAllocateRevision(character.MasterId, lifecycleGeneration, out var revision))
            {
                var snapshot = scope.ServiceProvider.GetRequiredService<ICharacterDehydrationService>().Dehydrate(character) with
                {
                    SnapshotRevision = revision
                };
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                await scope.ServiceProvider.GetRequiredService<ICharacterPersistenceService>()
                    .PersistAsync(character.MasterId, lifecycleGeneration, snapshot, force: true, timeout.Token);
            }
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Immediate character snapshot handoff failed for {MasterId}; the normal snapshot path will retry", character.MasterId);
        }

        await committed.WaitAsync(token);
    }
}

using System.Threading.Tasks;
using Hagalaz.Characters.Messages;
using Hagalaz.Services.GameWorld.Services;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Network.Consumers;

public sealed class CharacterPersistenceAcknowledgedConsumer : IConsumer<PersistCharacterAcknowledged>
{
    private readonly ICharacterPersistenceAcknowledgement _persistenceAcknowledgement;

    public CharacterPersistenceAcknowledgedConsumer(ICharacterPersistenceAcknowledgement persistenceAcknowledgement) =>
        _persistenceAcknowledgement = persistenceAcknowledgement;

    public Task Consume(ConsumeContext<PersistCharacterAcknowledged> context)
    {
        if (context.Message.Outcome is not { } outcome)
        {
            return Task.CompletedTask;
        }

        _persistenceAcknowledgement.Acknowledge(
            context.Message.MasterId,
            context.Message.CorrelationId,
            context.Message.SnapshotRevision,
            outcome);
        return Task.CompletedTask;
    }
}

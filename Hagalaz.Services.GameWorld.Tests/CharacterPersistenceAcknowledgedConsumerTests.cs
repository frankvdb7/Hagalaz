using Hagalaz.Characters.Messages;
using Hagalaz.Services.GameWorld.Network.Consumers;
using Hagalaz.Services.GameWorld.Services;
using MassTransit;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterPersistenceAcknowledgedConsumerTests
{
    [TestMethod]
    public async Task Consume_ForwardsExactAcknowledgementToPersistenceAcknowledgement()
    {
        var persistenceAcknowledgement = Substitute.For<ICharacterPersistenceAcknowledgement>();
        var consumer = new CharacterPersistenceAcknowledgedConsumer(persistenceAcknowledgement);
        var correlationId = Guid.NewGuid();
        var context = Substitute.For<ConsumeContext<PersistCharacterAcknowledged>>();
        context.Message.Returns(new PersistCharacterAcknowledged(
            correlationId,
            42,
            7,
            CharacterPersistenceOutcome.Committed));

        await consumer.Consume(context);

        persistenceAcknowledgement.Received(1).Acknowledge(
            42,
            correlationId,
            7,
            CharacterPersistenceOutcome.Committed);
    }

    [TestMethod]
    public async Task Consume_WithoutOutcomeDoesNotCompleteLogoutOrAcknowledge()
    {
        var persistenceAcknowledgement = Substitute.For<ICharacterPersistenceAcknowledgement>();
        var consumer = new CharacterPersistenceAcknowledgedConsumer(persistenceAcknowledgement);
        var context = Substitute.For<ConsumeContext<PersistCharacterAcknowledged>>();
        context.Message.Returns(new PersistCharacterAcknowledged(Guid.NewGuid(), 42, 7));

        await consumer.Consume(context);

        persistenceAcknowledgement.DidNotReceive().Acknowledge(
            Arg.Any<uint>(),
            Arg.Any<Guid>(),
            Arg.Any<long>(),
            Arg.Any<CharacterPersistenceOutcome>());
    }
}

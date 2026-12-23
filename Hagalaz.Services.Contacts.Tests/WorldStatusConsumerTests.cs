using Hagalaz.Game.Messages;
using Hagalaz.Services.Contacts.Consumers;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.Contacts.Store.Model;
using MassTransit;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests
{
    [TestClass]
    public class WorldStatusConsumerTests
    {
        private WorldSessionStore _worldSessions = null!;
        private IContactSessionService _contactSessionService = null!;
        private ILogger<WorldStatusConsumer> _logger = null!;
        private WorldStatusConsumer _consumer = null!;

        [TestInitialize]
        public void Initialize()
        {
            _worldSessions = new WorldSessionStore();
            _contactSessionService = Substitute.For<IContactSessionService>();
            _logger = Substitute.For<ILogger<WorldStatusConsumer>>();
            _consumer = new WorldStatusConsumer(_worldSessions, _contactSessionService, _logger);
        }

        [TestMethod]
        public async Task Consume_WorldOfflineMessage_RemovesContactsThroughSessionService()
        {
            const int worldId = 1;
            _worldSessions.TryAdd(worldId, new WorldSessionContext(worldId, "World 1", "instance-a", 1));

            var context = Substitute.For<ConsumeContext<WorldOfflineMessage>>();
            context.Message.Returns(new WorldOfflineMessage(worldId, "instance-a", 1));

            await _consumer.Consume(context);

            await _contactSessionService.Received(1).RemoveWorldSessions(worldId, "instance-a", 1);
            Assert.IsFalse(_worldSessions.TryGetValue(worldId, out _));
        }

        [TestMethod]
        public async Task Consume_OfflineSelectedGeneration_RetainsSurvivingGeneration()
        {
            const int worldId = 1;
            _worldSessions.ObserveOnline(new WorldSessionContext(worldId, "World 1", "instance-a", 1));
            _worldSessions.ObserveOnline(new WorldSessionContext(worldId, "World 1", "instance-b", 2));

            var context = Substitute.For<ConsumeContext<WorldOfflineMessage>>();
            context.Message.Returns(new WorldOfflineMessage(worldId, "instance-a", 1));

            await _consumer.Consume(context);

            Assert.IsTrue(_worldSessions.TryGetValue(worldId, out var replacement));
            Assert.AreEqual("instance-b", replacement!.InstanceId);
            await _contactSessionService.Received(1).RemoveWorldSessions(worldId, "instance-a", 1);
        }

        [TestMethod]
        public async Task Consume_StaleOfflineMessage_DoesNotRemoveReplacementWorld()
        {
            const int worldId = 1;
            _worldSessions.ObserveOnline(new WorldSessionContext(worldId, "World 1", "instance-b", 2));

            var context = Substitute.For<ConsumeContext<WorldOfflineMessage>>();
            context.Message.Returns(new WorldOfflineMessage(worldId, "instance-a", 1));

            await _consumer.Consume(context);

            Assert.IsTrue(_worldSessions.TryGetValue(worldId, out var replacement));
            Assert.AreEqual("instance-b", replacement!.InstanceId);
        }

        [TestMethod]
    public void WorldSessionStore_ExpiresCrashedGeneration()
        {
            const int worldId = 1;
            var now = DateTimeOffset.UtcNow;
            _worldSessions.ObserveOnline(new WorldSessionContext(
                worldId,
                "World 1",
                "instance-a",
                1,
                now.AddSeconds(1)),
                now);

            var updates = _worldSessions.Expire(now.AddSeconds(2));

            Assert.AreEqual(1, updates.Count);
            Assert.IsFalse(updates[0].IsAvailable);
        Assert.IsFalse(_worldSessions.TryGetValue(worldId, out _));
    }

    [TestMethod]
    public void WorldSessionStore_TryGetAvailableExact_RejectsStaleInstanceAndGeneration()
    {
        _worldSessions.ObserveOnline(new WorldSessionContext(1, "World 1", "instance-b", 2));

        Assert.IsFalse(_worldSessions.TryGetAvailableExact(1, "instance-a", 1, out _));
        Assert.IsTrue(_worldSessions.TryGetAvailableExact(1, "instance-b", 2, out var current));
        Assert.AreEqual("instance-b", current.InstanceId);
    }
}
}

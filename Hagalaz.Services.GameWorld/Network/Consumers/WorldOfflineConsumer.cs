using System.Threading.Tasks;
using Hagalaz.Game.Messages;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Network.Consumers
{
    [ExcludeFromConfigureEndpoints]
    public class WorldOfflineConsumer : IConsumer<WorldOfflineMessage>
    {
        private readonly IWorldInfoService _worldInfoService;
        private readonly WorldRegistrationStore _registrations;

        public WorldOfflineConsumer(
            IWorldInfoService worldInfoService,
            WorldRegistrationStore registrations)
        {
            _worldInfoService = worldInfoService;
            _registrations = registrations;
        }

        public async Task Consume(ConsumeContext<WorldOfflineMessage> context)
        {
            var update = _registrations.ObserveOffline(context.Message);
            if (update.ActiveMessage == null)
            {
                await _worldInfoService.UpdateWorldCharacterInfoAsync(new WorldCharacterInfo(update.WorldId, 0, false));
                return;
            }

            await _worldInfoService.AddOrUpdateWorldInfoAsync(WorldMappings.ToServiceWorldInfo(update.ActiveMessage));
            await _worldInfoService.UpdateWorldCharacterInfoAsync(
                new WorldCharacterInfo(update.WorldId, update.ActiveMessage.CharacterCount, true));
        }
    }
}

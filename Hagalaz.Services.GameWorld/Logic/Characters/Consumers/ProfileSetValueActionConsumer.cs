using System.Collections.Generic;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters.Actions;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters.Events;
using Hagalaz.Game.Abstractions.Providers;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Logic.Characters.Consumers;

public class ProfileSetValueActionConsumer<T>(ICharacterContextAccessor contextAccessor)
    : IConsumer<ProfileSetValueAction<T>>
    where T : struct
{
    public async Task Consume(ConsumeContext<ProfileSetValueAction<T>> context)
    {
        var character = contextAccessor.Context.Character;
        var message = context.Message;
        var oldValue = character.Profile.GetValue<T>(message.Key);
        var newValue = message.Value;
        if (EqualityComparer<T>.Default.Equals(oldValue, newValue))
        {
            return;
        }

        character.Profile.SetValue(message.Key, newValue);
        await context.Publish(new ProfileValueChanged<T>(message.Key, newValue, oldValue), context.CancellationToken);
    }
}

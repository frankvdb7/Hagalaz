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
    public Task Consume(ConsumeContext<ProfileSetValueAction<T>> context)
    {
        var profile = contextAccessor.Context.Character.Profile;
        var (key, value) = context.Message;
        var oldValue = profile.GetValue<T>(key);
        if (EqualityComparer<T>.Default.Equals(oldValue, value))
        {
            return Task.CompletedTask;
        }

        profile.SetValue(key, value);
        return context.Publish(new ProfileValueChanged<T>(key, value, oldValue), context.CancellationToken);
    }
}

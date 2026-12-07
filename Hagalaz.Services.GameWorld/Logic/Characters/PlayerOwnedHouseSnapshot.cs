using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
using Hagalaz.Services.GameWorld.Logic.Hydrators;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Logic.Characters;

internal sealed class PlayerOwnedHouseSnapshot : ICharacterHydrator, ICharacterDehydrator
{
    public void Hydrate(ICharacter character, CharacterModel model)
    {
        if (character is IPlayerOwnedHouseOwner owner)
            owner.HousePlan = model.HousePlan;
    }

    public CharacterModel Dehydrate(ICharacter character, CharacterModel model)
    {
        return model with { HousePlan = (character as IPlayerOwnedHouseOwner)?.HousePlan };
    }
}

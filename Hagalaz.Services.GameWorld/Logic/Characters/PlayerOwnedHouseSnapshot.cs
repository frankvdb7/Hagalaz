using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
using Hagalaz.Services.GameWorld.Logic.Hydrators;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Logic.Characters;

internal sealed class PlayerOwnedHouseSnapshot(PlayerOwnedHouseService houses) : ICharacterHydrator, ICharacterDehydrator
{
    public void Hydrate(ICharacter character, CharacterModel model)
    {
        if (character is IPlayerOwnedHouseOwner owner)
            owner.HousePlan = model.HousePlan;
    }

    public CharacterModel Dehydrate(ICharacter character, CharacterModel model)
    {
        model = model with { HousePlan = (character as IPlayerOwnedHouseOwner)?.HousePlan };
        return model.Details is { } details && houses.SnapshotReturnTile(character) is { } location
            ? model with { Details = details with { CoordX = location.X, CoordY = location.Y, CoordZ = location.Z } }
            : model;
    }
}

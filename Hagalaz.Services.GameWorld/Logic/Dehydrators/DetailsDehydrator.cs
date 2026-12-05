using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Logic.Dehydrators
{
    internal sealed class DetailsDehydrator(PlayerOwnedHouseService houses) : ICharacterDehydrator
    {
        public CharacterModel Dehydrate(ICharacter character, CharacterModel model)
        {
            if (character is IDehydratable<HydratedDetailsDto> dehydratable)
            {
                return model with
                {
                    Details = SnapshotDetails(character, dehydratable.Dehydrate())
                };
            }
            return model;
        }

        private HydratedDetailsDto SnapshotDetails(ICharacter character, HydratedDetailsDto details)
        {
            return houses.SnapshotReturnTile(character) is { } location
                ? details with { CoordX = location.X, CoordY = location.Y, CoordZ = location.Z }
                : details;
        }
    }
}

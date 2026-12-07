using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Logic.Dehydrators
{
    internal sealed class DetailsDehydrator(HouseVisitService visits) : ICharacterDehydrator
    {
        public CharacterModel Dehydrate(ICharacter character, CharacterModel model)
        {
            if (character is IDehydratable<HydratedDetailsDto> dehydratable)
            {
                var details = dehydratable.Dehydrate();
                if (visits.SnapshotReturnTile(character) is { } location)
                    details = details with { CoordX = location.X, CoordY = location.Y, CoordZ = location.Z };
                return model with
                {
                    Details = details
                };
            }
            return model;
        }
    }
}

using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Services.GameWorld.Providers
{
    public class CharacterContextAccessor :  ICharacterContextProvider
    {
        public ICharacterContext Context { get; set; } = null!;
    }
}

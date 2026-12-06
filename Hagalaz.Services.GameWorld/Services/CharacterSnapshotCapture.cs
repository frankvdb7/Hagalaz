using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class CharacterSnapshotCapture(
    ICharacterDehydrationService dehydration,
    CharacterPersistenceState persistence)
{
    internal CharacterModel Capture(ICharacter character) => dehydration.Dehydrate(character) with
    {
        SnapshotRevision = persistence.NextRevision(character.MasterId)
    };
}

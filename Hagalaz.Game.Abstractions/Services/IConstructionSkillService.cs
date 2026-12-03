using System;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IConstructionSkillService
{
    int HousePrice { get; }
    bool CanAddRoom(ICharacter character, int x, int y, int roomCount);

    // The housing owner calls these on the game scheduler. ApplyLayout stages the matching layout
    // in the same turn after payment succeeds, before XP and the subsequent snapshot are published.
    bool TryBuyHouse(ICharacter character, Action applyLayout);
    bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room, Action applyLayout);
    bool TryBuildChair(ICharacter character, ConstructionChairDefinition chair, Action applyLayout);
}

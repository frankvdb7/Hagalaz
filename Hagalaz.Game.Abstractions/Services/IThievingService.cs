using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

/// <summary>Provides the persisted Thieving definitions used by game scripts.</summary>
public interface IThievingService
{
    ThievingPickpocketDefinitionDto? FindPickpocketByNpcId(int npcId);

    ThievingStallDefinitionDto? FindStallByGameObjectId(int gameObjectId);
}

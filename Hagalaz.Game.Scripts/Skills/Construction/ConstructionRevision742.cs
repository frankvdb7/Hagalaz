using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public static class ConstructionRevision742
{
    public static ConstructionHouseContent House { get; } = new(
        new ConstructionWorldPosition(2951, 3222, 0, 0), 15478,
        new ConstructionWorldPosition(2953, 3224, 0, 0), 13405, 15361, [15313, 15314],
        ConstructionRoomKey.Garden, new ConstructionRoomGridPosition(3, 3, 0));
}

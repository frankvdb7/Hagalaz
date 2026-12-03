using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

public sealed class ConstructionCatalog(IServiceScopeFactory scopeFactory) : IConstructionCatalog, IStartupService
{
    // Pinned cache ground-floor templates. Basement destinations need a separate floor mapping.
    private static readonly ImmutableDictionary<string, (string Name, int X, int Y)> GroundTemplates =
        new (string Key, string Name, int X, int Y)[]
        {
            ("Garden", "Garden", 232, 633), ("Parlour", "Parlour", 232, 639),
            ("Kitchen", "Kitchen", 234, 639), ("DiningRoom", "Dining room", 236, 639),
            ("Workshop", "Workshop", 232, 637), ("Bedroom", "Bedroom", 238, 639),
            ("SkillHall", "Skill hall", 233, 638), ("GamesRoom", "Games room", 237, 636),
            ("CombatRoom", "Combat room", 235, 636), ("QuestHall", "Quest hall", 237, 638),
            ("Menagerie", "Menagerie", 239, 634), ("Study", "Study", 236, 637),
            ("CostumeRoom", "Costume room", 238, 633), ("Chapel", "Chapel", 234, 637),
            ("PortalChamber", "Portal chamber", 233, 636), ("FormalGarden", "Formal garden", 234, 633),
            ("ThroneRoom", "Throne room", 238, 637)
        }.ToImmutableDictionary(room => room.Key, room => (room.Name, room.X, room.Y), StringComparer.Ordinal);

    public ImmutableArray<ConstructionRoomDefinition> Rooms { get; private set; } = [];
    public ImmutableArray<ConstructionChairDefinition> Chairs { get; private set; } = [];

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ConstructionDefinitionRepository>();
        var roomRows = await repository.FindRoomsAsync(cancellationToken);
        var chairRows = await repository.FindChairsAsync(cancellationToken);

        var rooms = roomRows.Where(row => GroundTemplates.ContainsKey(row.RoomKey)).Select(row =>
        {
            var template = GroundTemplates[row.RoomKey];
            if (row.RequiredLevel is < 1 or > 99 || row.CoinCost <= 0)
                throw new InvalidOperationException($"The Construction room definition '{row.RoomKey}' is invalid.");
            return new ConstructionRoomDefinition(row.RoomKey, template.Name, row.RequiredLevel, row.CoinCost, template.X, template.Y);
        }).ToImmutableArray();
        if (rooms.Length != GroundTemplates.Count)
            throw new InvalidOperationException("The Construction ground-floor room definitions are incomplete.");

        var chairs = chairRows.Select(CreateChair).ToImmutableArray();
        if (!chairs.Any(chair => chair.Key == "CrudeWoodenChair") ||
            chairs.Select(chair => chair.ObjectId).Distinct().Count() != chairs.Length ||
            chairs.Select(chair => chair.PreviewItemId).Distinct().Count() != chairs.Length)
            throw new InvalidOperationException("The Construction chair catalog is missing the starter chair or has duplicate product IDs.");

        Rooms = rooms;
        Chairs = chairs;
    }

    private static ConstructionChairDefinition CreateChair(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition chair)
    {
        if (chair.RequiredLevel is < 1 or > 99 || chair.PlacedObjectId <= 0 || chair.PreviewItemId == 0 ||
            chair.PlankItemId == 0 || chair.PlankCount == 0 || chair.HammerItemId == 0 || chair.SawItemId == 0 || chair.Experience <= 0)
            throw new InvalidOperationException($"The Construction chair definition '{chair.FurnitureKey}' is invalid.");

        var nails = chair.NailItemIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(value =>
            ushort.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var itemId) ? (int)itemId : 0).ToImmutableArray();
        if ((chair.NailCount == 0) != nails.IsEmpty || nails.Contains(0) || nails.Contains(chair.PlankItemId) || nails.Distinct().Count() != nails.Length)
            throw new InvalidOperationException($"The Construction chair definition '{chair.FurnitureKey}' has invalid nail item IDs.");

        return new(chair.FurnitureKey, chair.PlacedObjectId, chair.PreviewItemId, chair.RequiredLevel, chair.PlankItemId, chair.PlankCount,
            nails, chair.NailCount, chair.HammerItemId, chair.SawItemId, (double)chair.Experience);
    }
}

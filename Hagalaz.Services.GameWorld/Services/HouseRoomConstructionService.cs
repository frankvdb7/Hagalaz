using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseRoomConstructionService(IConstructionSkillService construction, IConstructionCatalog catalog,
    HouseVisitService visits)
{
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionVisit(character, target, action, pending) is not { } visit)
            return false;
        if (action == RemoveRoom)
            return visit.Scene.IsExit(target);
        return character is IPlayerOwnedHouseOwner { HousePlan: { } plan } && TryBuildContext(target, plan, visit, out _);
    }

    internal IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } ||
            FindActionVisit(character, target, action, pending) is not { } visit)
            return [];

        return FindOptions(character, target, action, plan, visit);
    }

    internal async Task ExecuteAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseRoomOption option, CancellationToken token)
    {
        if (action is not (BuildRoom or RemoveRoom) ||
            character is not IPlayerOwnedHouseOwner { HousePlan: { } currentPlan } ||
            FindActionVisit(character, target, action, pending: false) is not { } visit ||
            option.Generation != visit.Generation)
            return;

        ConstructionRoomDefinition? room = null;
        HouseRoomPlacement? removedRoom = null;
        PlayerOwnedHousePlan next;
        if (action == BuildRoom)
        {
            if (!TryBuildContext(target, currentPlan, visit, out var context))
                return;
            room = FindBuildRoom(character, currentPlan, visit, option, context);
            if (room is null)
                return;
            var position = context.Destination;
            next = currentPlan with { Rooms = currentPlan.Rooms.Add(new HouseRoomPlacement(position, room.Key.Value, (byte)option.Rotation, [])) };
        }
        else if (TryFindRemovableRoom(currentPlan, character, visit, option) is { } candidate)
        {
            removedRoom = candidate;
            next = currentPlan with { Rooms = currentPlan.Rooms.Remove(candidate) };
        }
        else
            return;

        if (room is not null && visit.Scene.ValidateRoomPlacement(next.Rooms[^1], token) is { } validationError)
        {
            visits.ReportUnbuildablePlan(character, validationError);
            return;
        }

        if (room is not null && !construction.TryBuildRoom(character, room))
            return;

        await visits.CommitPlanChangeAsync(character, visit, next, null, () =>
        {
            var removedPosition = removedRoom?.Position;
            visit.Scene.ApplyRoomChange(next, room is null ? null : next.Rooms[^1], removedPosition);
            if (removedPosition == HouseRoomGeometry.PositionOf(character.Location))
                MoveToEntrance(character, visit);
            character.UpdateMap(true);
        }, token);
    }

    private IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        PlayerOwnedHousePlan plan, HouseVisit visit)
    {
        if (action == RemoveRoom)
            return plan.Rooms.Where(room => CanRemove(plan, room, character, visit))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Position.X, room.Position.Y, room.Rotation, visit.Generation)).ToArray();

        if (!TryBuildContext(target, plan, visit, out var context))
            return [];

        var sourceTemplate = (FindRoom(context.Source.RoomKey), (int)context.Source.Rotation);
        return construction.FindAvailableRooms(character, context.Destination.X, context.Destination.Y, plan.Rooms.Length).SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => visit.Scene.Connects(sourceTemplate, (recipe, rotation), context.Side))
                .Select(rotation => new HouseRoomOption(recipe.Key.Value, context.Destination.X, context.Destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    private ConstructionRoomDefinition? FindBuildRoom(ICharacter character, PlayerOwnedHousePlan plan,
        HouseVisit visit, HouseRoomOption option, RoomBuildContext context)
    {
        if (option.Rotation is < 0 or > 3 || option.X != context.Destination.X || option.Y != context.Destination.Y)
            return null;

        var recipe = construction.FindAvailableRoom(character, context.Destination.X, context.Destination.Y, plan.Rooms.Length,
            new ConstructionRoomKey(option.RoomKey));
        return recipe is not null && visit.Scene.Connects((FindRoom(context.Source.RoomKey), (int)context.Source.Rotation),
            (recipe, option.Rotation), context.Side)
            ? recipe : null;
    }

    private bool TryBuildContext(IGameObject target, PlayerOwnedHousePlan plan, HouseVisit visit, out RoomBuildContext context)
    {
        context = default;
        if (!visit.Scene.CanBuildAtDoor(target))
            return false;

        var sourcePosition = HouseRoomGeometry.PositionOf(target.Location);
        var destination = HouseRoomGeometry.Adjacent(sourcePosition, target.Rotation);
        if (destination.Floor != 0 || plan.Rooms.SingleOrDefault(room => room.Position == sourcePosition) is not { } source)
            return false;

        context = new RoomBuildContext(destination, source, target.Rotation);
        return true;
    }

    private HouseRoomPlacement? TryFindRemovableRoom(PlayerOwnedHousePlan plan, ICharacter character,
        HouseVisit visit, HouseRoomOption option)
    {
        if (option.Rotation is < 0 or > 3)
            return null;

        var room = plan.Rooms.SingleOrDefault(candidate => candidate.Position == new HouseRoomPosition(option.X, option.Y, 0) &&
            candidate.RoomKey == option.RoomKey && candidate.Rotation == option.Rotation);
        return room is not null && CanRemove(plan, room, character, visit) ? room : null;
    }

    private ConstructionRoomDefinition FindRoom(string key) =>
        catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey(key));

    private HouseVisit? FindActionVisit(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (pending || action is not (BuildRoom or RemoveRoom) ||
            visits.FindBuildingVisitForTarget(character, target) is not { } visit)
            return null;

        return action == RemoveRoom && !visit.Scene.IsExit(target) ? null : visit;
    }

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, HouseVisit visit) =>
        room.Position != plan.Entrance && room.Position != HouseRoomGeometry.PositionOf(character.Location) &&
        visit.Scene.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) });

    private static void MoveToEntrance(ICharacter character, HouseVisit visit)
    {
        var exit = visit.Scene.ExitLocation;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

    private readonly record struct RoomBuildContext(HouseRoomPosition Destination, HouseRoomPlacement Source, int Side);

}

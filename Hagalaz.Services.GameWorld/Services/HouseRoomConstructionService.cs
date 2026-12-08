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

internal sealed class HouseRoomConstructionService(IConstructionSkillService construction, HouseVisitService visits, HouseScenePreparer scenePreparer)
{
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (FindActionVisit(character, target, action) is not { } visit)
            return false;
        return action == RemoveRoom ||
            character is IPlayerOwnedHouseOwner { HousePlan: { } plan } && TryBuildContext(target, plan, visit, out _);
    }

    internal IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } ||
            FindActionVisit(character, target, action) is not { } visit)
            return [];

        return FindOptions(character, target, action, plan, visit);
    }

    internal async Task ExecuteAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseRoomOption option, CancellationToken token)
    {
        if (action is not (BuildRoom or RemoveRoom) ||
            character is not IPlayerOwnedHouseOwner owner || owner.HousePlan is not { } currentPlan ||
            FindActionVisit(character, target, action) is not { } visit ||
            option.Generation != visit.Generation)
            return;

        if (action == BuildRoom)
        {
            if (!TryBuildContext(target, currentPlan, visit, out var context))
                return;
            var room = FindBuildRoom(character, currentPlan, visit, option, context);
            if (room is null)
                return;
            var placement = new HouseRoomPlacement(context.Destination, room.Key.Value, (byte)option.Rotation, []);
            var next = currentPlan with { Rooms = currentPlan.Rooms.Add(placement) };
            PreparedHouseRoom projection;
            try
            {
                projection = await scenePreparer.PrepareRoomPlacementAsync(visit.Scene.Assets, placement, token);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                visits.ReportUnbuildablePlan(character, exception);
                return;
            }

            if (!construction.TryBuildRoom(character, room))
                return;

            owner.HousePlan = next;
            await visits.CommitPlanChangeAsync(visit, () =>
            {
                visit.Scene.AddRoom(next, placement, projection);
                character.UpdateMap(true);
            }, token);
            return;
        }

        if (TryFindRemovableRoom(currentPlan, character, visit, option) is not { } removedRoom)
            return;

        var removedPlan = currentPlan with { Rooms = currentPlan.Rooms.Remove(removedRoom) };
        owner.HousePlan = removedPlan;
        await visits.CommitPlanChangeAsync(visit, () =>
        {
            visit.Scene.RemoveRoom(removedRoom.Position);
            if (removedRoom.Position == HouseRoomGeometry.PositionOf(character.Location))
                visits.MoveToEntrance(character, visit);
            character.UpdateMap(true);
        }, token);
    }

    private IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        PlayerOwnedHousePlan plan, HouseVisit visit)
    {
        if (action == RemoveRoom)
        {
            var removable = visit.Scene.FindRemovableRooms(plan, HouseRoomGeometry.PositionOf(character.Location));
            return plan.Rooms.Where(room => removable.Contains(room.Position))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Position.X, room.Position.Y, room.Rotation, visit.Generation)).ToArray();
        }

        if (!TryBuildContext(target, plan, visit, out var context))
            return [];

        var sourceTemplate = (visit.Scene.RoomDefinition(context.Source.Position), (int)context.Source.Rotation);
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
        return recipe is not null && visit.Scene.Connects((visit.Scene.RoomDefinition(context.Source.Position), (int)context.Source.Rotation),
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

    private HouseVisit? FindActionVisit(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildRoom or RemoveRoom) ||
            visits.FindBuildingVisitForTarget(character, target) is not { } visit)
            return null;

        return action == RemoveRoom && !visit.Scene.IsExit(target) ? null : visit;
    }

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, HouseVisit visit) =>
        room.Position != plan.Entrance && room.Position != HouseRoomGeometry.PositionOf(character.Location) &&
        visit.Scene.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) });

    private readonly record struct RoomBuildContext(HouseRoomPosition Destination, HouseRoomPlacement Source, int Side);

}

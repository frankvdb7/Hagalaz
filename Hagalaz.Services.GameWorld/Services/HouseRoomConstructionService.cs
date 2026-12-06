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
    CharacterSnapshotCommitter snapshots, HouseVisitService visits)
{
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
        => FindActionVisit(character, target, action, pending) is not null;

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
            character is not IPlayerOwnedHouseOwner { HousePlan: { } currentPlan } owner ||
            FindActionVisit(character, target, action, pending: false) is not { } visit ||
            !FindOptions(character, target, action, currentPlan, visit).Contains(option))
            return;

        var position = new HouseRoomPosition(option.X, option.Y, 0);
        ConstructionRoomDefinition? room = null;
        PlayerOwnedHousePlan next;
        if (action == BuildRoom)
        {
            room = FindRoom(option.RoomKey);
            next = currentPlan with { Rooms = currentPlan.Rooms.Add(new HouseRoomPlacement(position, room.Key.Value, (byte)option.Rotation, [])) };
        }
        else
            next = currentPlan with { Rooms = currentPlan.Rooms.Remove(currentPlan.Rooms.Single(placed => placed.Position == position)) };

        if (!ValidatePlanChange(character, visit, next, token))
            return;

        if (room is not null && !construction.TryBuildRoom(character, room))
        {
            character.SendChatMessage("You don't meet the requirements for that construction.");
            return;
        }

        owner.HousePlan = next;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (!visits.IsCurrent(visit))
            return;

        try
        {
            var removedRoom = action == RemoveRoom ? position : (HouseRoomPosition?)null;
            visit.AdvanceGeneration();
            visit.Scene.RebuildRooms(next, removedRoom);
            if (removedRoom == HouseRoomGeometry.PositionOf(character.Location))
                MoveToEntrance(character, visit);
            character.UpdateMap(true);
        }
        catch (Exception exception)
        {
            visits.CloseAfterProjectionFailure(visit, exception);
        }
    }

    private IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        PlayerOwnedHousePlan plan, HouseVisit visit)
    {
        if (action == RemoveRoom)
            return plan.Rooms.Where(room => CanRemove(plan, room, character, visit))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Position.X, room.Position.Y, room.Rotation, visit.Generation)).ToArray();

        var position = HouseRoomGeometry.PositionOf(target.Location);
        var destination = HouseRoomGeometry.Adjacent(position, target.Rotation);
        if (destination.Floor != 0 || !construction.CanAddRoom(character, destination.X, destination.Y, plan.Rooms.Length))
            return [];

        var source = plan.Rooms.Single(room => room.Position == position);
        var sourceTemplate = (FindRoom(source.RoomKey), (int)source.Rotation);
        return catalog.Rooms.SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => visit.Scene.Connects(sourceTemplate, (recipe, rotation), target.Rotation))
                .Select(rotation => new HouseRoomOption(recipe.Key.Value, destination.X, destination.Y, rotation, visit.Generation)))
            .ToArray();
    }

    private ConstructionRoomDefinition FindRoom(string key) =>
        catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey(key));

    private bool ValidatePlanChange(ICharacter character, HouseVisit visit, PlayerOwnedHousePlan plan, CancellationToken token)
    {
        try
        {
            visit.Scene.ValidatePlan(plan);
            return true;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            visits.ReportUnbuildablePlan(character, exception);
            return false;
        }
    }

    private HouseVisit? FindActionVisit(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (pending || action is not (BuildRoom or RemoveRoom) ||
            visits.FindBuildingVisitForTarget(character, target) is not { } visit)
            return null;

        var targetEligible = action == BuildRoom ? visit.Scene.CanBuildAtDoor(target) : visit.Scene.IsExit(target);
        return targetEligible ? visit : null;
    }

    private bool CanRemove(PlayerOwnedHousePlan plan, HouseRoomPlacement room, ICharacter character, HouseVisit visit) =>
        room.Position != plan.Entrance && room.Position != HouseRoomGeometry.PositionOf(character.Location) &&
        visit.Scene.IsConnected(plan with { Rooms = plan.Rooms.Remove(room) });

    private static void MoveToEntrance(ICharacter character, HouseVisit visit)
    {
        var exit = visit.Scene.ExitLocation;
        character.Movement.Teleport(Teleport.Create(Location.Create(exit.X - 1, exit.Y, exit.Z, exit.Dimension)));
    }

}

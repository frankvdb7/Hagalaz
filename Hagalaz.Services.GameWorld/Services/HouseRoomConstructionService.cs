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
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseStairDirection direction)
    {
        if (FindActionVisit(character, target, action) is not { } visit)
            return false;
        return action == RemoveRoom ||
            character is IPlayerOwnedHouseOwner { HousePlan: { } plan } && TryBuildContext(target, plan, visit, direction, out _);
    }

    internal IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target,
        PlayerOwnedHouseAction action, HouseStairDirection direction)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } ||
            FindActionVisit(character, target, action) is not { } visit)
            return [];

        return FindOptions(character, target, action, plan, visit, direction);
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
            var direction = option.Floor == HouseRoomGeometry.Basement ? HouseStairDirection.Down : HouseStairDirection.Up;
            if (!TryBuildContext(target, currentPlan, visit, direction, out var context))
                return;
            var room = FindBuildRoom(character, currentPlan, visit, option, context);
            if (room is null)
                return;
            var access = context.Staircase;
            if (access is null && room.Key.Value == HouseRoomGeometry.Oubliette)
            {
                var ground = context.Destination with { Floor = 0 };
                if (currentPlan.Rooms.Any(room => room.Position == ground && room.Rotation == option.Rotation) &&
                    visit.Scene.FindTrapdoor(ground) is { } trapdoor)
                    access = new HouseFurnishing("Ladder", trapdoor.Key.Value);
            }

            var placement = new HouseRoomPlacement(context.Destination, room.Key.Value, (byte)option.Rotation,
                access is { } furnishing ? [furnishing] : []);
            var next = currentPlan with { Rooms = currentPlan.Rooms.Add(placement) };
            PreparedHouseRoom projection;
            try
            {
                projection = visit.Scene.PrepareRoomPlacement(scenePreparer, placement);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                visits.ReportUnbuildablePlan(character, exception);
                return;
            }

            var spiral = projection.Projection.Staircase is { IsSpiralStaircase: true } recipe ? recipe : null;
            if (!construction.TryBuildRoom(character, room, spiral))
                return;

            owner.HousePlan = next;
            if (spiral is not null)
                construction.CompleteFurniturePlacement(character, spiral, BuildFurniture);

            await visits.CommitPlanChangeAsync(visit, () =>
            {
                visit.Scene.AddRoom(next, placement, projection);
                character.UpdateMap(true);
            }, token);
            return;
        }

        if (TryFindRemovableRoom(currentPlan, character, visit, target, option) is not { } removedRoom)
            return;

        var removedPlan = currentPlan with { Rooms = currentPlan.Rooms.Remove(removedRoom) };
        owner.HousePlan = removedPlan;
        await visits.CommitPlanChangeAsync(visit, () =>
        {
            visit.Scene.RemoveRoom(removedRoom.Position);
            if (removedRoom.Position == visit.Scene.PositionOf(character.Location))
                visits.MoveToEntrance(character, visit);
            character.UpdateMap(true);
        }, token);
    }

    private IReadOnlyList<HouseRoomOption> FindOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        PlayerOwnedHousePlan plan, HouseVisit visit, HouseStairDirection direction)
    {
        if (action == RemoveRoom)
        {
            var removable = visit.Scene.FindRemovableRooms(plan, visit.Scene.PositionOf(character.Location));
            return plan.Rooms.Where(room => removable.Contains(room.Position) && CanSelectRemoval(visit.Scene, target, room.Position))
                .Select(room => new HouseRoomOption(room.RoomKey, room.Position.X, room.Position.Y, room.Rotation, visit.Generation,
                    room.Position.Floor)).ToArray();
        }

        if (!TryBuildContext(target, plan, visit, direction, out var context))
            return [];

        return construction.FindAvailableRooms(character, context.Destination.X, context.Destination.Y, plan.Rooms.Length).SelectMany(recipe => Enumerable.Range(0, 4)
                .Where(rotation => CanPlaceRoom(visit, plan, context, recipe, rotation))
                .Select(rotation => new HouseRoomOption(recipe.Key.Value, context.Destination.X, context.Destination.Y, rotation,
                    visit.Generation, context.Destination.Floor)))
            .ToArray();
    }

    private ConstructionRoomDefinition? FindBuildRoom(ICharacter character, PlayerOwnedHousePlan plan,
        HouseVisit visit, HouseRoomOption option, RoomBuildContext context)
    {
        if (option.Rotation is < 0 or > 3 || option.X != context.Destination.X || option.Y != context.Destination.Y ||
            option.Floor != context.Destination.Floor)
            return null;

        var recipe = construction.FindAvailableRoom(character, context.Destination.X, context.Destination.Y, plan.Rooms.Length,
            new ConstructionRoomKey(option.RoomKey));
        return recipe is not null && CanPlaceRoom(visit, plan, context, recipe, option.Rotation)
            ? recipe : null;
    }

    private static bool CanPlaceRoom(HouseVisit visit, PlayerOwnedHousePlan plan, RoomBuildContext context, ConstructionRoomDefinition recipe, int rotation)
    {
        var floor = context.Destination.Floor;
        if (recipe.Key.Value == "CostumeRoom" && plan.Rooms.Any(room => room.RoomKey == recipe.Key.Value))
            return false;
        if (!HouseRoomGeometry.SupportsFloor(recipe.Key, floor))
            return false;
        if (floor == 1 && context.Staircase is not null && recipe.Key.Value is not ("SkillHall" or "QuestHall"))
            return false;
        if (floor == HouseRoomGeometry.Basement &&
            (context.RequiredBasementRoom is { } roomKey ? recipe.Key.Value != roomKey : recipe.Key.Value == HouseRoomGeometry.DungeonStairs))
            return false;
        if (context.Staircase is not null)
            return rotation == context.Source.Rotation;

        return visit.Scene.Connects((visit.Scene.RoomDefinition(context.Source.Position), context.Source.Rotation),
            (HouseRoomGeometry.TemplateFor(recipe, floor), rotation), context.Side, floor);
    }

    private bool TryBuildContext(IGameObject target, PlayerOwnedHousePlan plan, HouseVisit visit,
        HouseStairDirection direction, out RoomBuildContext context)
    {
        context = default;
        var sourcePosition = visit.Scene.PositionOf(target.Location);
        if (plan.Rooms.SingleOrDefault(room => room.Position == sourcePosition) is not { } source)
            return false;

        if (sourcePosition.Floor == 0 && visit.Scene.FindFurnitureTarget(target) is { Recipe: { } recipe } slot &&
            (recipe.Content.DownstairsObjectId > 0 || recipe.Content.IsDungeonEntrance || recipe.Content.OublietteLadderObjectId > 0))
        {
            var floor = direction switch
            {
                HouseStairDirection.Up => 1,
                HouseStairDirection.Down => HouseRoomGeometry.Basement,
                _ => HouseRoomGeometry.CanReachFromGround(recipe, slot.Descends, 1) ? 1 : HouseRoomGeometry.Basement
            };
            var linkedPosition = sourcePosition with { Floor = floor };
            if (recipe.Content.OpenTrapdoorObjectId > 0 && target.Id != recipe.Content.OpenTrapdoorObjectId ||
                !HouseRoomGeometry.CanReachFromGround(recipe, slot.Descends, floor) || plan.Rooms.Any(room => room.Position == linkedPosition))
                return false;

            var stairs = recipe.Content.IsDungeonEntrance ? new HouseFurnishing("StairsOrRug", HouseRoomGeometry.GardenReturnStaircase.Value) :
                new HouseFurnishing(slot.Definition.Key, recipe.Key.Value);
            var basementRoom = floor != HouseRoomGeometry.Basement ? null : recipe.Content.OublietteLadderObjectId > 0
                ? HouseRoomGeometry.Oubliette : HouseRoomGeometry.DungeonStairs;
            if (basementRoom == HouseRoomGeometry.Oubliette)
                stairs = stairs with { HotspotKey = "Ladder" };
            context = new RoomBuildContext(linkedPosition, source, 0, stairs, basementRoom);
            return true;
        }

        if (!visit.Scene.CanBuildAtDoor(target))
            return false;

        var destination = HouseRoomGeometry.Adjacent(sourcePosition, target.Rotation);
        if (destination.Floor == 1 && !plan.Rooms.Any(room => room.Position == (destination with { Floor = 0 })))
            return false;

        context = new RoomBuildContext(destination, source, target.Rotation);
        return true;
    }

    private HouseRoomPlacement? TryFindRemovableRoom(PlayerOwnedHousePlan plan, ICharacter character,
        HouseVisit visit, IGameObject target, HouseRoomOption option)
    {
        if (option.Rotation is < 0 or > 3)
            return null;

        var room = plan.Rooms.SingleOrDefault(candidate => candidate.Position == new HouseRoomPosition(option.X, option.Y, option.Floor) &&
            candidate.RoomKey == option.RoomKey && candidate.Rotation == option.Rotation);
        return room is not null && CanSelectRemoval(visit.Scene, target, room.Position) &&
            visit.Scene.CanRemoveRoom(plan, room.Position, visit.Scene.PositionOf(character.Location)) ? room : null;
    }

    private static bool CanSelectRemoval(HouseScene scene, IGameObject target, HouseRoomPosition position)
    {
        if (scene.IsExit(target))
            return true;
        if (position.Floor == 0 || scene.PositionOf(target.Location).Floor != 0)
            return false;

        var direction = position.Floor == HouseRoomGeometry.Basement ? HouseStairDirection.Down : HouseStairDirection.Up;
        return scene.FindOppositeStaircase(target, direction) is { } linked && scene.PositionOf(linked.Location) == position;
    }

    private HouseVisit? FindActionVisit(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action is not (BuildRoom or RemoveRoom) ||
            visits.FindBuildingVisitForTarget(character, target) is not { } visit)
            return null;

        if (action == RemoveRoom && !visit.Scene.IsExit(target) &&
            (visit.Scene.PositionOf(target.Location).Floor != 0 || !visit.Scene.IsConnectedStaircase(target)))
            return null;

        return visit;
    }

    private readonly record struct RoomBuildContext(HouseRoomPosition Destination, HouseRoomPlacement Source, int Side,
        HouseFurnishing? Staircase = null, string? RequiredBasementRoom = null);

}

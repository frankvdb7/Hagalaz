using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class HouseFurnitureConstructionService(IConstructionSkillService construction,
    CharacterSnapshotCommitter snapshots, HouseVisitService visits, ITeleportSpellCatalog teleports)
{
    internal IReadOnlyList<HousePortalFrameOption> FindPortalFrames(ICharacter character, IGameObject focus)
    {
        if (visits.FindActiveVisitForTarget(character, focus) is not { } visit ||
            visit.Scene.FindFurnitureTarget(focus) is not { Recipe.HotspotGroup: var group } focusSlot ||
            group != ConstructionFurnitureGroup.PortalFocus)
            return [];

        return visit.Scene.FindInstalledPortalFrames(focusSlot.Position)
            .Select(slot => new HousePortalFrameOption(slot.Definition.Key, slot.PortalFrame)).ToArray();
    }

    internal TeleportSpellDto? FindPortalArrival(ICharacter character, IGameObject frame) =>
        visits.FindActiveVisitForTarget(character, frame)?.Scene.FindFurnitureTarget(frame) is
            { Recipe.HotspotGroup: var group, Portal: { } portal } && group == ConstructionFurnitureGroup.PortalFrame
            ? portal.FindSpell(teleports) : null;

    internal async Task ExecutePortalDirectionAsync(ICharacter character, IGameObject focus, IGameObject frame, string destinationKey,
        CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            visits.FindActiveVisitForTarget(character, focus) is not { } visit ||
            visit.Scene.FindFurnitureTarget(focus) is not { Recipe.HotspotGroup: var focusGroup } focusSlot ||
            focusGroup != ConstructionFurnitureGroup.PortalFocus ||
            visit.Scene.FindFurnitureTarget(frame) is not { Recipe: { } recipe } slot ||
            recipe.HotspotGroup != ConstructionFurnitureGroup.PortalFrame || slot.Position != focusSlot.Position ||
            slot.Portal?.Key == destinationKey || visits.HouseContent.FindPortalDestination(destinationKey) is not { } destination ||
            destination.FindSpell(teleports) is not { } spell)
            return;

        var prepared = PrepareFurniture(character, slot, recipe, false, token, destination);
        if (prepared is null || !construction.TryPayForPortalDirection(character, spell))
            return;

        owner.HousePlan = ChangeFurniture(plan, slot, recipe, portal: destination);
        construction.CompletePortalDirection(character, spell);
        await visits.CommitPlanChangeAsync(visit, () =>
        {
            slot.Portal = destination;
            slot.Place(recipe, prepared, false);
        }, token);
    }

    internal IReadOnlyList<int> FindStoredCostumeItems(ICharacter character, IGameObject target) =>
        visits.FindActiveVisitForTarget(character, target)?.Scene.FindFurnitureTarget(target) is
            { Recipe.Content.StorageCapacity: > 0 } slot ? slot.StoredItemIds : [];

    internal async Task ExecuteStoreCostumeItemAsync(ICharacter character, IGameObject target, int itemId, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            visits.FindActiveVisitForTarget(character, target) is not { } visit ||
            visit.Scene.FindFurnitureTarget(target) is not { Recipe: { Content.StorageCapacity: > 0 } recipe } slot)
            return;

        if (recipe.Content.OpenObjectId > 0 && target.Id != recipe.Content.OpenObjectId)
        {
            character.SendChatMessage("Open it first before storing items.");
            return;
        }

        if (slot.StoredItemIds.Contains(itemId))
        {
            character.SendChatMessage("You already have one of those stored here.");
            return;
        }

        if (slot.StoredItemIds.Length >= recipe.Content.StorageCapacity)
        {
            character.SendChatMessage("This storage unit is full.");
            return;
        }

        if (!construction.TryStoreCostumeItem(character, recipe.HotspotGroup, itemId))
            return;

        var nextStored = slot.StoredItemIds.Add(itemId);
        owner.HousePlan = ChangeFurniture(plan, slot, recipe, storedItemIds: nextStored);
        await visits.CommitPlanChangeAsync(visit, () => slot.StoredItemIds = nextStored, token);
    }

    internal async Task ExecuteWithdrawCostumeItemAsync(ICharacter character, IGameObject target, int itemId, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            visits.FindActiveVisitForTarget(character, target) is not { } visit ||
            visit.Scene.FindFurnitureTarget(target) is not { Recipe: { Content.StorageCapacity: > 0 } recipe } slot ||
            recipe.Content.OpenObjectId > 0 && target.Id != recipe.Content.OpenObjectId ||
            !slot.StoredItemIds.Contains(itemId))
            return;

        if (!construction.TryWithdrawCostumeItem(character, itemId))
            return;

        var nextStored = slot.StoredItemIds.Remove(itemId);
        owner.HousePlan = ChangeFurniture(plan, slot, recipe, storedItemIds: nextStored);
        await visits.CommitPlanChangeAsync(visit, () => slot.StoredItemIds = nextStored, token);
    }

    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action != RemoveFurniture || FindActionTarget(character, target, action) is not { } current)
            return false;

        return current.Slot.Recipe is not null;
    }

    internal IReadOnlyList<ConstructionFurnitureDefinition> FindChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (FindActionTarget(character, target, action) is not { } current)
            return [];

        var choices = construction.FindFurnitureChoices(character, current.Slot.Definition, current.Slot.Recipe, action);
        return current.Slot.Position.Floor == 0 ? choices :
            choices.Where(recipe => CanPlaceOnFloor(recipe, current.Slot.Position.Floor)).ToArray();
    }

    internal Task ExecuteChoiceAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        bool descends, CancellationToken token) =>
        action == MakeFlatpack ? ExecuteMakeFlatpackAsync(character, target, recipeKey, token) :
            ExecutePlacementAsync(character, target, action, recipeKey, descends, token);

    internal async Task ExecuteRemoveAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner owner || owner.HousePlan is not { } plan ||
            FindActionTarget(character, target, RemoveFurniture) is not { } current ||
            current.Slot.Recipe is null)
            return;

        var (visit, slot) = current;
        var next = ChangeFurniture(plan, slot, null);
        owner.HousePlan = next;
        await visits.CommitPlanChangeAsync(visit, slot.Remove, token);
    }

    internal async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, ConstructionFurnitureKey recipeKey, CancellationToken token)
    {
        if (FindActionTarget(character, target, MakeFlatpack) is not { } current)
            return;

        var product = construction.FindFurnitureChoice(character, current.Slot.Definition, current.Slot.Recipe, MakeFlatpack, recipeKey);
        if (product is null)
            return;

        if (construction.TryMakeFlatpack(character, product))
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
    }

    private async Task ExecutePlacementAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        bool descends, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner owner || owner.HousePlan is not { } plan ||
            FindActionTarget(character, target, action) is not { } current)
            return;

        var (visit, slot) = current;
        var furniture = construction.FindFurnitureChoice(character, slot.Definition, slot.Recipe, action, recipeKey);
        if (furniture is null || !CanPlaceOnFloor(furniture, slot.Position.Floor) ||
            descends && (action != BuildFurniture || !HouseRoomGeometry.CanBuildDescending(furniture, slot.Position.Floor)))
            return;

        var prepared = PrepareFurniture(character, slot, furniture, descends, token);
        if (prepared is null)
            return;

        var next = ChangeFurniture(plan, slot, furniture, descends);
        var ladder = FindLadderForTrapdoor(visit.Scene, plan, slot, furniture);
        IGameObject?[]? preparedLadder = null;
        if (ladder is not null)
        {
            preparedLadder = PrepareFurniture(character, ladder, furniture, false, token);
            if (preparedLadder is null)
                return;
            next = ChangeFurniture(next, ladder, furniture);
        }

        if (!construction.TryPayForFurniturePlacement(character, furniture, action))
            return;

        owner.HousePlan = next;
        construction.CompleteFurniturePlacement(character, furniture, action);
        await visits.CommitPlanChangeAsync(visit, () =>
        {
            slot.Place(furniture, prepared, descends);
            if (preparedLadder is not null)
                ladder!.Place(furniture, preparedLadder, false);
        }, token);
    }

    private static bool CanPlaceOnFloor(ConstructionFurnitureDefinition recipe, int floor) =>
        floor == 0 || recipe.Content.DownstairsObjectId == 0 && recipe.Content.OublietteLadderObjectId == 0;

    private static HouseScene.FurnitureSlot? FindLadderForTrapdoor(HouseScene scene, PlayerOwnedHousePlan plan,
        HouseScene.FurnitureSlot trapdoor, ConstructionFurnitureDefinition recipe)
    {
        if (recipe.Content.OublietteLadderObjectId == 0)
            return null;

        var room = plan.Rooms.Single(placement => placement.Position == trapdoor.Position);
        var basement = room.Position with { Floor = HouseRoomGeometry.Basement };
        return plan.Rooms.Any(placement => placement.Position == basement && placement.RoomKey == HouseRoomGeometry.Oubliette &&
            placement.Rotation == room.Rotation) ? scene.FindEmptyOublietteLadder(basement) : null;
    }

    private (HouseVisit Visit, HouseScene.FurnitureSlot Slot)? FindActionTarget(ICharacter character, IGameObject target,
        PlayerOwnedHouseAction action)
    {
        if (action is not (BuildFurniture or UpgradeFurniture or RemoveFurniture or InstallFlatpack or MakeFlatpack))
            return null;

        var visit = action == MakeFlatpack
            ? visits.FindActiveVisitForTarget(character, target)
            : visits.FindBuildingVisitForTarget(character, target);
        if (visit?.Scene.FindFurnitureTarget(target) is not { } slot ||
            action == RemoveFurniture && (visit.Scene.IsConnectedStaircase(target) || !slot.StoredItemIds.IsEmpty))
            return null;

        return (visit, slot);
    }

    private IGameObject?[]? PrepareFurniture(ICharacter character, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, bool descends, CancellationToken token, HousePortalDestination? portal = null)
    {
        try
        {
            return slot.Prepare(furniture, descends, portal);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            visits.ReportUnbuildablePlan(character, exception);
            return null;
        }
    }

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition? recipe, bool descends = false, HousePortalDestination? portal = null,
        ImmutableArray<int>? storedItemIds = null)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var furnishings = room.Furnishings.RemoveAll(furnishing => furnishing.HotspotKey == slot.Definition.Key);
        portal ??= slot.Portal;
        var stored = storedItemIds ?? slot.StoredItemIds;
        var storedOrNull = recipe is null || stored.IsDefaultOrEmpty ? (ImmutableArray<int>?)null : stored;
        if (recipe is not null || portal is not null)
        {
            var configuration = portal is null ? null : new HousePortalConfiguration(portal.Key);
            furnishings = furnishings.Add(new HouseFurnishing(slot.Definition.Key, recipe?.Key.Value, configuration, descends, storedOrNull));
        }
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

}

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
    CharacterSnapshotCommitter snapshots, HouseVisitService visits)
{
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionTarget(character, target, action, pending) is not { } current)
            return false;

        return action == RemoveFurniture ? current.Slot.Recipe is not null :
            construction.FindFurnitureChoices(character, current.Slot.Definition, current.Slot.Recipe, action).Count > 0;
    }

    internal IReadOnlyList<ConstructionFurnitureDefinition> FindChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionTarget(character, target, action, pending) is not { } current)
            return [];

        return construction.FindFurnitureChoices(character, current.Slot.Definition, current.Slot.Recipe, action);
    }

    internal Task ExecuteChoiceAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        CancellationToken token) =>
        action == MakeFlatpack ? ExecuteMakeFlatpackAsync(character, target, recipeKey, token) :
            ExecutePlacementAsync(character, target, action, recipeKey, token);

    internal async Task ExecuteRemoveAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } ||
            FindActionTarget(character, target, RemoveFurniture, pending: false) is not { } current ||
            current.Slot.Recipe is null)
            return;

        var (visit, slot) = current;
        var next = ChangeFurniture(plan, slot, null);
        await visits.CommitPlanChangeAsync(character, visit, next, null, slot.Remove, token);
    }

    internal async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, ConstructionFurnitureKey recipeKey, CancellationToken token)
    {
        if (FindActionTarget(character, target, MakeFlatpack, pending: false) is not { } current ||
            current.Slot.Recipe is null)
            return;

        var product = construction.FindFurnitureChoices(character, current.Slot.Definition, current.Slot.Recipe, MakeFlatpack)
            .FirstOrDefault(recipe => recipe.Key == recipeKey);
        if (product is null)
            return;

        if (construction.TryMakeFlatpack(character, product))
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
    }

    private async Task ExecutePlacementAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } ||
            FindActionTarget(character, target, action, pending: false) is not { } current)
            return;

        var (visit, slot) = current;
        var furniture = construction.FindFurnitureChoices(character, slot.Definition, slot.Recipe, action)
            .FirstOrDefault(recipe => recipe.Key == recipeKey);
        if (furniture is null)
            return;

        var prepared = PrepareFurniture(character, visit, slot, furniture, token);
        if (prepared is null)
            return;

        if (!construction.TryPayForFurniturePlacement(character, furniture, action))
            return;

        var next = ChangeFurniture(plan, slot, furniture);
        await visits.CommitPlanChangeAsync(character, visit, next,
            () => construction.CompleteFurniturePlacement(character, furniture, action),
            () => slot.Place(furniture, prepared), token);
    }

    private (HouseVisit Visit, HouseScene.FurnitureSlot Slot)? FindActionTarget(ICharacter character, IGameObject target,
        PlayerOwnedHouseAction action, bool pending)
    {
        if (pending || action is not (BuildFurniture or UpgradeFurniture or RemoveFurniture or InstallFlatpack or MakeFlatpack))
            return null;

        var visit = action == MakeFlatpack
            ? visits.FindActiveVisitForTarget(character, target)
            : visits.FindBuildingVisitForTarget(character, target);
        if (visit?.Scene.FindFurnitureTarget(target) is not { } slot)
            return null;

        return (visit, slot);
    }

    private IGameObject?[]? PrepareFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, CancellationToken token)
    {
        try
        {
            return slot.Prepare(furniture);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            visits.ReportUnbuildablePlan(character, exception);
            return null;
        }
    }

    private static PlayerOwnedHousePlan ChangeFurniture(PlayerOwnedHousePlan plan, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition? recipe)
    {
        var room = plan.Rooms.Single(room => room.Position == slot.Position);
        var furnishings = room.Furnishings.RemoveAll(furnishing => furnishing.HotspotKey == slot.Definition.Key);
        if (recipe is not null)
            furnishings = furnishings.Add(new HouseFurnishing(slot.Definition.Key, recipe.Key.Value));
        return plan with { Rooms = plan.Rooms.Replace(room, room with { Furnishings = furnishings }) };
    }

}

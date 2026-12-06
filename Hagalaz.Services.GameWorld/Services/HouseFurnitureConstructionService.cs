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

        return action switch
        {
            MakeFlatpack => ChoicesForAction(character, current.Slot, action).Count > 0,
            RemoveFurniture => current.Slot.Recipe is not null,
            InstallFlatpack or BuildFurniture or UpgradeFurniture => ChoicesForAction(character, current.Slot, action).Count > 0,
            _ => false
        };
    }

    internal IReadOnlyList<ConstructionFurnitureKey> FindChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionTarget(character, target, action, pending) is not { } current)
            return [];

        return ChoicesForAction(character, current.Slot, action).Select(recipe => recipe.Key).ToArray();
    }

    internal Task ExecuteBuildAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        CancellationToken token) =>
        ExecutePlacementAsync(character, target, action, recipeKey, token);

    internal Task ExecuteInstallFlatpackAsync(ICharacter character, IGameObject target, int flatpackItemId, CancellationToken token)
    {
        if (FindActionTarget(character, target, InstallFlatpack, pending: false) is not { } current)
            return Task.CompletedTask;

        var recipe = ChoicesForAction(character, current.Slot, InstallFlatpack)
            .FirstOrDefault(candidate => candidate.FlatpackItemId == flatpackItemId);
        return recipe is null ? Task.CompletedTask : ExecutePlacementAsync(character, target, InstallFlatpack, recipe.Key, token);
    }

    internal async Task ExecuteRemoveAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            FindActionTarget(character, target, RemoveFurniture, pending: false) is not { } current ||
            current.Slot.Recipe is null)
            return;

        var (visit, slot) = current;
        var next = ChangeFurniture(plan, slot, null);
        if (visit.Scene.ValidatePlanChange(next, token) is { } validationError)
        {
            visits.ReportUnbuildablePlan(character, validationError);
            return;
        }

        owner.HousePlan = next;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (!visits.IsCurrent(visit))
            return;

        try
        {
            visit.AdvanceGeneration();
            slot.Remove();
        }
        catch (Exception exception)
        {
            visits.CloseAfterProjectionFailure(visit, exception);
        }
    }

    internal async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, ConstructionFurnitureKey recipeKey, CancellationToken token)
    {
        if (FindActionTarget(character, target, MakeFlatpack, pending: false) is not { } current ||
            current.Slot.Recipe is not { FlatpackLevelLimit: > 0 } workbench)
            return;

        var product = construction.FindFurnitureChoices(character, current.Slot.Definition, workbench, ConstructionFurnitureAction.MakeFlatpack)
            .FirstOrDefault(recipe => recipe.Key == recipeKey);
        if (product is null)
            return;

        if (construction.TryMakeFlatpack(character, product))
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
        else
            character.SendChatMessage("You don't meet the requirements to make that flatpack.");
    }

    private async Task ExecutePlacementAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey,
        CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            FindActionTarget(character, target, action, pending: false) is not { } current)
            return;

        var (visit, slot) = current;
        var furniture = ChoicesForAction(character, slot, action).FirstOrDefault(recipe => recipe.Key == recipeKey);
        if (furniture is null)
            return;

        var next = ChangeFurniture(plan, slot, furniture);
        if (visit.Scene.ValidatePlanChange(next, token) is { } validationError)
        {
            visits.ReportUnbuildablePlan(character, validationError);
            return;
        }

        var prepared = PrepareFurniture(character, visit, slot, furniture, token);
        if (prepared is null)
            return;

        var installingFlatpack = action == InstallFlatpack;
        var paid = installingFlatpack
            ? construction.TryInstallFlatpack(character, furniture)
            : construction.TrySpendFurnitureMaterials(character, furniture);
        if (!paid)
        {
            character.SendChatMessage("You don't meet the requirements for that construction.");
            return;
        }

        owner.HousePlan = next;
        if (!installingFlatpack)
            construction.AwardFurnitureExperience(character, furniture);
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrent(visit))
            PublishFurniture(character, visit, slot, furniture, prepared);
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

    private IReadOnlyList<ConstructionFurnitureDefinition> ChoicesForAction(ICharacter character, HouseScene.FurnitureSlot slot,
        PlayerOwnedHouseAction action)
    {
        var constructionAction = action switch
        {
            BuildFurniture => ConstructionFurnitureAction.Build,
            UpgradeFurniture => ConstructionFurnitureAction.Upgrade,
            MakeFlatpack => ConstructionFurnitureAction.MakeFlatpack,
            InstallFlatpack => ConstructionFurnitureAction.InstallFlatpack,
            _ => (ConstructionFurnitureAction?)null
        };
        return constructionAction is { } choiceAction
            ? construction.FindFurnitureChoices(character, slot.Definition, slot.Recipe, choiceAction)
            : [];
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

    private void PublishFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, IGameObject?[] prepared)
    {
        try
        {
            visit.AdvanceGeneration();
            slot.Place(furniture, prepared);
        }
        catch (Exception exception)
        {
            visits.CloseAfterProjectionFailure(visit, exception);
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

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

internal sealed class HouseFurnitureConstructionService(IConstructionSkillService construction, IConstructionCatalog catalog,
    CharacterSnapshotCommitter snapshots, HouseVisitService visits)
{
    internal bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionTarget(character, target, action, pending) is not { } current)
            return false;

        return action switch
        {
            MakeFlatpack => current.Slot.Recipe is { FlatpackLevelLimit: > 0 } workbench && FlatpackProducts(workbench).Any(),
            RemoveFurniture => current.Slot.Recipe is not null,
            InstallFlatpack => PlacementChoices(current.Slot, action).Any(),
            BuildFurniture or UpgradeFurniture => PlacementChoices(current.Slot, action).Any(),
            _ => false
        };
    }

    internal IReadOnlyList<int> FindProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (FindActionTarget(character, target, action, pending) is not { } current)
            return [];

        return ChoicesForAction(current.Slot, action).Select(recipe => recipe.PreviewItemId).ToArray();
    }

    internal Task ExecuteBuildAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int previewItemId,
        CancellationToken token) =>
        ExecutePlacementAsync(character, target, action, previewItemId, token);

    internal Task ExecuteInstallFlatpackAsync(ICharacter character, IGameObject target, int flatpackItemId, CancellationToken token) =>
        ExecutePlacementAsync(character, target, InstallFlatpack, flatpackItemId, token);

    internal async Task ExecuteRemoveAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            FindActionTarget(character, target, RemoveFurniture, pending: false) is not { } current ||
            current.Slot.Recipe is null)
            return;

        var (visit, slot) = current;
        var next = ChangeFurniture(plan, slot, null);
        if (!ValidatePlanChange(character, visit, next, token))
            return;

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

    internal async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, int previewItemId, CancellationToken token)
    {
        if (FindActionTarget(character, target, MakeFlatpack, pending: false) is not { } current ||
            current.Slot.Recipe is not { FlatpackLevelLimit: > 0 } workbench)
            return;

        var product = FlatpackProducts(workbench).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
        if (product is null)
            return;

        if (construction.TryMakeFlatpack(character, product))
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
        else
            character.SendChatMessage("You don't meet the requirements to make that flatpack.");
    }

    private async Task ExecutePlacementAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int itemId,
        CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            FindActionTarget(character, target, action, pending: false) is not { } current)
            return;

        var (visit, slot) = current;
        var furniture = PlacementChoices(slot, action).FirstOrDefault(recipe =>
            action == InstallFlatpack ? recipe.FlatpackItemId == itemId : recipe.PreviewItemId == itemId);
        if (furniture is null)
            return;

        var next = ChangeFurniture(plan, slot, furniture);
        var prepared = PrepareFurniture(character, visit, slot, furniture, next, token);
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

    private IEnumerable<ConstructionFurnitureDefinition> ChoicesForAction(HouseScene.FurnitureSlot slot,
        PlayerOwnedHouseAction action)
    {
        if (action == MakeFlatpack)
            return slot.Recipe is { FlatpackLevelLimit: > 0 } workbench
                ? FlatpackProducts(workbench)
                : Enumerable.Empty<ConstructionFurnitureDefinition>();

        return PlacementChoices(slot, action);
    }

    private IEnumerable<ConstructionFurnitureDefinition> PlacementChoices(HouseScene.FurnitureSlot slot,
        PlayerOwnedHouseAction action)
    {
        var eligible = action switch
        {
            BuildFurniture or InstallFlatpack => slot.Recipe is null,
            UpgradeFurniture => slot.Recipe is not null,
            _ => false
        };
        if (!eligible)
            return Enumerable.Empty<ConstructionFurnitureDefinition>();

        var choices = FurnitureChoices(slot);
        return action == InstallFlatpack ? choices.Where(recipe => recipe.FlatpackItemId != 0) : choices;
    }

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(ConstructionFurnitureDefinition workbench) =>
        catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= workbench.FlatpackLevelLimit);

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(HouseScene.FurnitureSlot slot) =>
        catalog.Furniture.Where(recipe => recipe.HotspotGroup == slot.Definition.FurnitureGroup && recipe.PredecessorKey == slot.Recipe?.Key);

    private IGameObject?[]? PrepareFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, PlayerOwnedHousePlan next, CancellationToken token)
    {
        if (!ValidatePlanChange(character, visit, next, token))
            return null;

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

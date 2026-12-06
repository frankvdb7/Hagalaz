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
        if (pending || action is not (BuildFurniture or UpgradeFurniture or RemoveFurniture or InstallFlatpack or MakeFlatpack))
            return false;

        var visit = visits.FindActiveVisitForTarget(character, target);
        if (visit is null || (!visit.BuildingMode && action != MakeFlatpack))
            return false;

        var slot = visit.Scene.FindFurnitureTarget(target);
        return slot is not null && SupportsAction(slot, action);
    }

    internal IReadOnlyList<int> FindProducts(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, bool pending)
    {
        if (pending || action is not (BuildFurniture or UpgradeFurniture or MakeFlatpack))
            return [];

        var visit = visits.FindActiveVisitForTarget(character, target);
        if (visit is null || (!visit.BuildingMode && action != MakeFlatpack))
            return [];

        var slot = visit.Scene.FindFurnitureTarget(target);
        if (slot is null)
            return [];

        IEnumerable<ConstructionFurnitureDefinition> recipes;
        if (action == MakeFlatpack)
        {
            if (slot.Recipe is not { FlatpackLevelLimit: > 0 } workbench)
                return [];

            recipes = FlatpackProducts(workbench);
        }
        else
        {
            if (action == BuildFurniture && slot.Recipe is not null || action == UpgradeFurniture && slot.Recipe is null)
                return [];

            recipes = FurnitureChoices(slot);
        }

        return recipes.Select(recipe => recipe.PreviewItemId).ToArray();
    }

    internal Task ExecuteBuildAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, int previewItemId,
        CancellationToken token) =>
        ExecutePlacementAsync(character, target, previewItemId,
            action == UpgradeFurniture ? FurniturePlacement.Upgrade : FurniturePlacement.Build, token);

    internal Task ExecuteInstallFlatpackAsync(ICharacter character, IGameObject target, int flatpackItemId, CancellationToken token) =>
        ExecutePlacementAsync(character, target, flatpackItemId, FurniturePlacement.InstallFlatpack, token);

    internal async Task ExecuteRemoveAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            visits.FindActiveVisitForTarget(character, target) is not { BuildingMode: true } visit ||
            visit.Scene.FindFurnitureTarget(target) is not { Recipe: not null } slot)
            return;

        var next = ChangeFurniture(plan, slot, null);
        try
        {
            visit.Scene.ValidatePlan(next);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            visits.ReportUnbuildablePlan(character, exception);
            return;
        }

        owner.HousePlan = next;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (!visits.IsCurrent(visit))
            return;

        try
        {
            visit.Generation++;
            slot.Remove();
        }
        catch (Exception exception)
        {
            visits.CloseAfterProjectionFailure(visit, exception);
        }
    }

    internal async Task ExecuteMakeFlatpackAsync(ICharacter character, IGameObject target, int previewItemId, CancellationToken token)
    {
        if (visits.FindActiveVisitForTarget(character, target) is not { } visit ||
            visit.Scene.FindFurnitureTarget(target)?.Recipe is not { FlatpackLevelLimit: > 0 } workbench)
            return;

        var product = FlatpackProducts(workbench).FirstOrDefault(recipe => recipe.PreviewItemId == previewItemId);
        if (product is null)
            return;

        if (construction.TryMakeFlatpack(character, product))
            await snapshots.CaptureAndWaitForCommitAsync(character, token);
        else
            character.SendChatMessage("You don't meet the requirements to make that flatpack.");
    }

    private async Task ExecutePlacementAsync(ICharacter character, IGameObject target, int itemId, FurniturePlacement placement,
        CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner { HousePlan: { } plan } owner ||
            visits.FindActiveVisitForTarget(character, target) is not { BuildingMode: true } visit ||
            visit.Scene.FindFurnitureTarget(target) is not { } slot)
            return;

        if (placement == FurniturePlacement.Upgrade ? slot.Recipe is null : slot.Recipe is not null)
            return;

        var furniture = FurnitureChoices(slot).FirstOrDefault(recipe => placement switch
        {
            FurniturePlacement.Build or FurniturePlacement.Upgrade => recipe.PreviewItemId == itemId,
            FurniturePlacement.InstallFlatpack => recipe.FlatpackItemId != 0 && recipe.FlatpackItemId == itemId,
            _ => false
        });
        if (furniture is null)
            return;

        var next = ChangeFurniture(plan, slot, furniture);
        var prepared = PrepareFurniture(character, visit, slot, furniture, next, token);
        if (prepared is null)
            return;

        var paid = placement switch
        {
            FurniturePlacement.Build or FurniturePlacement.Upgrade => construction.TrySpendFurnitureMaterials(character, furniture),
            FurniturePlacement.InstallFlatpack => construction.TryInstallFlatpack(character, furniture),
            _ => throw new ArgumentOutOfRangeException(nameof(placement), placement, null)
        };
        if (!paid)
        {
            character.SendChatMessage("You don't meet the requirements for that construction.");
            return;
        }

        owner.HousePlan = next;
        if (placement is FurniturePlacement.Build or FurniturePlacement.Upgrade)
            construction.AwardFurnitureExperience(character, furniture);
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrent(visit))
            PublishFurniture(character, visit, slot, furniture, prepared);
    }

    private bool SupportsAction(HouseScene.FurnitureSlot slot, PlayerOwnedHouseAction action) => action switch
    {
        MakeFlatpack => slot.Recipe is { FlatpackLevelLimit: > 0 },
        UpgradeFurniture => slot.Recipe is not null && FurnitureChoices(slot).Any(),
        RemoveFurniture => slot.Recipe is not null,
        BuildFurniture or InstallFlatpack => slot.Recipe is null,
        _ => false
    };

    private IEnumerable<ConstructionFurnitureDefinition> FlatpackProducts(ConstructionFurnitureDefinition workbench) =>
        catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= workbench.FlatpackLevelLimit);

    private IEnumerable<ConstructionFurnitureDefinition> FurnitureChoices(HouseScene.FurnitureSlot slot) =>
        catalog.Furniture.Where(recipe => recipe.HotspotGroup == slot.Definition.FurnitureGroup && recipe.PredecessorKey == slot.Recipe?.Key);

    private IGameObject?[]? PrepareFurniture(ICharacter character, HouseVisit visit, HouseScene.FurnitureSlot slot,
        ConstructionFurnitureDefinition furniture, PlayerOwnedHousePlan next, CancellationToken token)
    {
        try
        {
            visit.Scene.ValidatePlan(next);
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
            visit.Generation++;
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

    private enum FurniturePlacement
    {
        Build,
        Upgrade,
        InstallFlatpack
    }
}

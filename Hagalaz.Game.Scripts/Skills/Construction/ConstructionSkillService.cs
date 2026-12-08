using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionSkillService(IItemBuilder items, ILogger<ConstructionSkillService> logger,
    IConstructionCatalog catalog) : IConstructionSkillService
{
    internal static void ValidateCatalog(IReadOnlyList<ConstructionFurnitureDefinition> furniture)
    {
        var productIds = furniture.Select(recipe => recipe.PreviewItemId)
            .Concat(furniture.Select(recipe => recipe.FlatpackItemId).Where(id => id != 0)).ToArray();
        if (!furniture.Any(recipe => recipe.Key == ConstructionFurnitureKey.CrudeWoodenChair) ||
            productIds.Distinct().Count() != productIds.Length)
            throw new InvalidOperationException("The Construction furniture catalog is missing the starter chair or has duplicate product IDs.");

        foreach (var recipe in furniture.Where(recipe => recipe.PredecessorKey is not null))
            if (!furniture.Any(previous => previous.Key == recipe.PredecessorKey && previous.HotspotGroup == recipe.HotspotGroup &&
                previous.RequiredLevel < recipe.RequiredLevel))
                throw new InvalidOperationException($"The Construction recipe '{recipe.Key}' has an invalid predecessor.");
    }

    public int HousePrice => catalog.Progression.HousePrice;

    public bool IsHousePortal(IGameObject target) =>
        target.Id == catalog.HouseContent.EntranceObjectId &&
        (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension) ==
        (catalog.HouseContent.Entrance.X, catalog.HouseContent.Entrance.Y, catalog.HouseContent.Entrance.Z,
            catalog.HouseContent.Entrance.Dimension);

    public IReadOnlyList<ConstructionRoomDefinition> FindAvailableRooms(ICharacter character, int x, int y, int roomCount)
    {
        if (AvailableRoomLevel(character, x, y, roomCount) is not { } effectiveLevel)
            return [];

        return catalog.Rooms.Where(room => IsRoomAvailable(room, effectiveLevel)).ToArray();
    }

    public ConstructionRoomDefinition? FindAvailableRoom(ICharacter character, int x, int y, int roomCount, ConstructionRoomKey roomKey)
    {
        if (AvailableRoomLevel(character, x, y, roomCount) is not { } effectiveLevel)
            return null;

        var room = catalog.Rooms.SingleOrDefault(candidate => candidate.Key == roomKey);
        return room is not null && IsRoomAvailable(room, effectiveLevel) ? room : null;
    }

    private int? AvailableRoomLevel(ICharacter character, int x, int y, int roomCount)
    {
        if (x is < 0 or >= 7 || y is < 0 or >= 7)
            return null;

        var permanentLevel = character.Statistics.LevelForExperience(StatisticsConstants.Construction);
        var width = catalog.Progression.PlotWidthAt(permanentLevel);
        var start = (7 - width) / 2;
        return x >= start && x < start + width && y >= start && y < start + width && roomCount < catalog.Progression.RoomLimitAt(permanentLevel)
            ? character.Statistics.GetSkillLevel(StatisticsConstants.Construction) : null;
    }

    private static bool IsRoomAvailable(ConstructionRoomDefinition room, int effectiveLevel) => room.RequiredLevel <= effectiveLevel;

    public IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character,
        ConstructionHotspotDefinition hotspot, ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action)
    {
        if (!CanSelectFurniture(installed, action))
            return [];

        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        return catalog.Furniture.Where(recipe => IsFurnitureAvailable(recipe, hotspot, installed, action, level)).ToArray();
    }

    public ConstructionFurnitureDefinition? FindFurnitureChoice(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, ConstructionFurnitureKey key)
    {
        if (!CanSelectFurniture(installed, action))
            return null;

        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        return catalog.Furniture.FirstOrDefault(recipe => recipe.Key == key && IsFurnitureAvailable(recipe, hotspot, installed, action, level));
    }

    private static bool CanSelectFurniture(ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action) => action switch
    {
        PlayerOwnedHouseAction.MakeFlatpack => installed is { FlatpackLevelLimit: > 0 },
        PlayerOwnedHouseAction.UpgradeFurniture => installed is not null,
        PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.InstallFlatpack => installed is null,
        _ => false
    };

    private static bool IsMaterialPlacement(PlayerOwnedHouseAction action) =>
        action is PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.UpgradeFurniture;

    private static bool IsFurnitureAvailable(ConstructionFurnitureDefinition recipe, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, int level)
    {
        if (action == PlayerOwnedHouseAction.MakeFlatpack)
            return recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= installed!.FlatpackLevelLimit && recipe.RequiredLevel <= level;

        if (recipe.HotspotGroup != hotspot.FurnitureGroup || recipe.PredecessorKey != installed?.Key)
            return false;

        return action == PlayerOwnedHouseAction.InstallFlatpack
            ? recipe.FlatpackItemId != 0
            : IsMaterialPlacement(action) && recipe.RequiredLevel <= level;
    }

    public bool TryBuyHouse(ICharacter character) => TryPurchaseWithCoins(character, 1, HousePrice);

    public void RemoveHouseSupplies(ICharacter character)
    {
        var supplies = character.Inventory.Items.Where(item => item?.ItemScript is IHouseSupplyItemScript).ToArray();
        if (supplies.Length == 0)
            return;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        foreach (var item in supplies)
            character.Inventory.TryRemoveItemExact(item!, character.Inventory.Items.GetInstanceSlot(item!));

        Commit(transaction, character);
    }

    public bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room) =>
        TryPurchaseWithCoins(character, room.RequiredLevel, room.CoinCost);

    private bool TryPurchaseWithCoins(ICharacter character, int requiredLevel, int cost)
    {
        if (TrySpendCoins(character, requiredLevel, cost))
            return true;
        ReportRequirementsNotMet(character);
        return false;
    }

    public bool TryMakeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        if (recipe.FlatpackItemId != 0 && TryCraft(character, recipe, recipe.FlatpackItemId))
        {
            AwardFurnitureExperience(character, recipe);
            return true;
        }

        character.SendChatMessage("You don't meet the requirements to make that flatpack.");
        return false;
    }

    public bool TryPayForFurniturePlacement(ICharacter character, ConstructionFurnitureDefinition recipe, PlayerOwnedHouseAction action)
    {
        var paid = IsMaterialPlacement(action)
            ? TryCraft(character, recipe, outputItemId: null)
            : action == PlayerOwnedHouseAction.InstallFlatpack && TryConsumeFlatpack(character, recipe);
        if (!paid)
            ReportRequirementsNotMet(character);
        return paid;
    }

    public void CompleteFurniturePlacement(ICharacter character, ConstructionFurnitureDefinition recipe, PlayerOwnedHouseAction action)
    {
        if (IsMaterialPlacement(action))
            AwardFurnitureExperience(character, recipe);
    }

    private bool TryConsumeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        if (recipe.FlatpackItemId == 0)
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(recipe.FlatpackItemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    private void AwardFurnitureExperience(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        try
        {
            character.Statistics.AddExperience(StatisticsConstants.Construction, recipe.BaseExperience);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Construction committed but the experience update failed for {MasterId} and recipe {RecipeKey}",
                character.MasterId, recipe.Key);
        }
    }

    private static void ReportRequirementsNotMet(ICharacter character) =>
        character.SendChatMessage("You don't meet the requirements for that construction.");

    private bool TryCraft(ICharacter character, ConstructionFurnitureDefinition recipe, int? outputItemId)
    {
        if (!HasLevel(character, recipe.RequiredLevel) ||
            (recipe.RequiredCookingLevel > 0 && character.Statistics.GetSkillLevel(StatisticsConstants.Cooking) < recipe.RequiredCookingLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        var inventory = character.Inventory.Items;
        if (!inventory.Contains(recipe.HammerItemId) || !inventory.Contains(recipe.SawItemId))
            return false;

        foreach (var ingredient in recipe.Ingredients)
            if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(ingredient.ItemId).WithCount(ingredient.Count).Build()))
                return false;

        var nailsRemaining = recipe.NailCount;
        foreach (var nailId in recipe.NailItemIds)
        {
            var count = Math.Min(nailsRemaining, inventory.GetCountById(nailId));
            if (count > 0 && !character.Inventory.TryRemoveItemExact(items.Create().WithId(nailId).WithCount(count).Build()))
                return false;
            nailsRemaining -= count;
            if (nailsRemaining == 0)
                break;
        }
        if (nailsRemaining != 0)
            return false;

        if (outputItemId is { } itemId && !character.Inventory.AddItem(items.Create().WithId(itemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    private bool TrySpendCoins(ICharacter character, int requiredLevel, int cost)
    {
        if (!HasLevel(character, requiredLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
        if (!character.MoneyPouch.TryRemoveExact(cost))
            return false;

        Commit(transaction, character);
        return true;
    }

    private static bool HasLevel(ICharacter character, int requiredLevel) =>
        character.Statistics.GetSkillLevel(StatisticsConstants.Construction) >= requiredLevel;

    private void Commit(ItemContainerTransaction transaction, ICharacter character)
    {
        try
        {
            transaction.Commit();
        }
        catch (Exception exception) when (exception is ItemContainerPostCommitCompletionException or ItemContainerPostCommitPublicationException)
        {
            logger.LogWarning(exception, "Construction inventory change committed but an inventory notification failed for {MasterId}", character.MasterId);
        }
    }
}

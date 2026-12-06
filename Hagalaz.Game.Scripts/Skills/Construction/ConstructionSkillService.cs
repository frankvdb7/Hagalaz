using System;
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
    public int HousePrice => catalog.Progression.HousePrice;

    public bool IsHousePortal(IGameObject target) =>
        target.Id == catalog.HouseContent.EntranceObjectId && target.Location.X == catalog.HouseContent.Entrance.X &&
        target.Location.Y == catalog.HouseContent.Entrance.Y && target.Location.Z == catalog.HouseContent.Entrance.Z &&
        target.Location.Dimension == catalog.HouseContent.Entrance.Dimension;

    public bool CanPerformPortalAction(bool hasHouse, PlayerOwnedHouseAction action)
    {
        return action switch
        {
            PlayerOwnedHouseAction.BuyHouse => !hasHouse,
            PlayerOwnedHouseAction.Enter or PlayerOwnedHouseAction.EnterBuildingMode => hasHouse,
            _ => false
        };
    }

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
        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        return catalog.Furniture.Where(recipe => IsFurnitureAvailable(recipe, hotspot, installed, action, level)).ToArray();
    }

    public ConstructionFurnitureDefinition? FindFurnitureChoice(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, ConstructionFurnitureKey key)
    {
        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        return catalog.Furniture.FirstOrDefault(recipe => recipe.Key == key && IsFurnitureAvailable(recipe, hotspot, installed, action, level));
    }

    private static bool IsFurnitureAvailable(ConstructionFurnitureDefinition recipe, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, int level)
    {
        if (action == PlayerOwnedHouseAction.MakeFlatpack)
            return installed is { FlatpackLevelLimit: > 0 } workbench && recipe.FlatpackItemId != 0 &&
                   recipe.RequiredLevel <= workbench.FlatpackLevelLimit && recipe.RequiredLevel <= level;

        if (action is not (PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.UpgradeFurniture or PlayerOwnedHouseAction.InstallFlatpack))
            return false;
        if (action == PlayerOwnedHouseAction.UpgradeFurniture && installed is null)
            return false;
        if (action is PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.InstallFlatpack && installed is not null)
            return false;
        if (recipe.HotspotGroup != hotspot.FurnitureGroup || recipe.PredecessorKey != installed?.Key)
            return false;
        if (action != PlayerOwnedHouseAction.InstallFlatpack && recipe.RequiredLevel > level)
            return false;

        return action != PlayerOwnedHouseAction.InstallFlatpack || recipe.FlatpackItemId != 0;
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
        var paid = action switch
        {
            PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.UpgradeFurniture => TryCraft(character, recipe, outputItemId: null),
            PlayerOwnedHouseAction.InstallFlatpack => TryConsumeFlatpack(character, recipe),
            _ => false
        };
        if (!paid)
            ReportRequirementsNotMet(character);
        return paid;
    }

    public void CompleteFurniturePlacement(ICharacter character, ConstructionFurnitureDefinition recipe, PlayerOwnedHouseAction action)
    {
        if (action is PlayerOwnedHouseAction.BuildFurniture or PlayerOwnedHouseAction.UpgradeFurniture)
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

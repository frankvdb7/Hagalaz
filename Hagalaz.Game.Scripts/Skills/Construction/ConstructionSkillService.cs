using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Farming;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionSkillService(IItemBuilder items, ILogger<ConstructionSkillService> logger,
    IConstructionCatalog catalog) : IConstructionSkillService
{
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
        return catalog.Furniture.Where(recipe => IsFurnitureAvailable(character, recipe, hotspot, installed, action, level)).ToArray();
    }

    public ConstructionFurnitureDefinition? FindFurnitureChoice(ICharacter character, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, ConstructionFurnitureKey key)
    {
        if (!CanSelectFurniture(installed, action))
            return null;

        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        return catalog.Furniture.FirstOrDefault(recipe => recipe.Key == key && IsFurnitureAvailable(character, recipe, hotspot, installed, action, level));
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

    private static bool IsFurnitureAvailable(ICharacter character, ConstructionFurnitureDefinition recipe, ConstructionHotspotDefinition hotspot,
        ConstructionFurnitureDefinition? installed, PlayerOwnedHouseAction action, int level)
    {
        if (action == PlayerOwnedHouseAction.MakeFlatpack)
            return recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= installed!.FlatpackLevelLimit && recipe.RequiredLevel <= level;

        if (!recipe.FitsHotspot(hotspot) || recipe.PredecessorKey != installed?.Key)
            return false;

        return action == PlayerOwnedHouseAction.InstallFlatpack
            ? recipe.FlatpackItemId != 0
            : IsMaterialPlacement(action) && recipe.RequiredLevel <= level && MeetsRunecraftingRequirement(character, recipe);
    }

    public bool TryBuyHouse(ICharacter character) => TryPurchaseWithCoins(character, 1, HousePrice);

    public bool TryPayForPortalDirection(ICharacter character, TeleportSpellDto spell)
    {
        if (!character.Magic.CheckMagicLevel(spell.RequiredLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        foreach (var (rune, count) in spell.RequiredRunes.Zip(spell.RequiredRuneCounts))
        {
            if (!character.Inventory.TryRemoveItemExact(items.Create().WithId((int)rune).WithCount(checked(count * 100)).Build()))
            {
                character.SendChatMessage("You don't have enough runes to direct this portal.");
                return false;
            }
        }

        Commit(transaction, character);
        return true;
    }

    public void CompletePortalDirection(ICharacter character, TeleportSpellDto spell) =>
        AwardExperience(character, StatisticsConstants.Magic, spell.Experience * 5, "portal direction");

    public bool TryStoreCostumeItem(ICharacter character, ConstructionFurnitureGroup group, int itemId)
    {
        var item = character.Inventory.Items.GetById(itemId);
        if (item is null || item.ItemDefinition.Noted || item.ItemDefinition.Stackable || !IsEligibleForCostumeStorage(group, item))
        {
            character.SendChatMessage("You can't store that item here.");
            return false;
        }

        if (item.ExtraData.Length > 0)
        {
            character.SendChatMessage("You cannot store items with charges or special state here.");
            return false;
        }

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(itemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    public bool TryWithdrawCostumeItem(ICharacter character, int itemId)
    {
        if (character.Inventory.Items.FreeSlots <= 0)
        {
            character.SendChatMessage("Not enough space in your inventory.");
            return false;
        }

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.AddItem(items.Create().WithId(itemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    private static bool IsEligibleForCostumeStorage(ConstructionFurnitureGroup group, IItem item) => group switch
    {
        var value when value == ConstructionFurnitureGroup.CapeRack => item.EquipmentDefinition.Slot == EquipmentSlot.Cape,
        var value when value == ConstructionFurnitureGroup.ToyBox => item.EquipmentDefinition.Slot != EquipmentSlot.NoSlot || !item.ItemDefinition.Tradeable,
        var value when value == ConstructionFurnitureGroup.FancyDressBox || value == ConstructionFurnitureGroup.ArmourCase ||
            value == ConstructionFurnitureGroup.MagicWardrobe || value == ConstructionFurnitureGroup.TreasureChest =>
            item.EquipmentDefinition.Slot != EquipmentSlot.NoSlot,
        _ => false
    };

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

    public bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room, ConstructionFurnitureDefinition? staircase = null) =>
        TryPurchaseWithCoins(character, room.RequiredLevel, room.CoinCost, staircase);

    private bool TryPurchaseWithCoins(ICharacter character, int requiredLevel, int cost, ConstructionFurnitureDefinition? staircase = null)
    {
        if (TrySpendCoins(character, requiredLevel, cost, staircase))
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
        if (!IsMaterialPlacement(action))
            return;

        AwardFurnitureExperience(character, recipe);
        if (recipe.Content.IsGardenPlant)
            AwardFurnitureExperience(character, recipe, StatisticsConstants.Farming);
        if (recipe.Content.RequiredRunecraftingLevel > 0)
            AwardExperience(character, StatisticsConstants.Runecrafting, 25, recipe.Key.Value);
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

    private void AwardFurnitureExperience(ICharacter character, ConstructionFurnitureDefinition recipe, int skill = StatisticsConstants.Construction) =>
        AwardExperience(character, skill, recipe.BaseExperience, recipe.Key.Value);

    private void AwardExperience(ICharacter character, int skill, double experience, string source)
    {
        try
        {
            character.Statistics.AddExperience(skill, experience);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Construction committed but the experience update failed for {MasterId}, source {Source}, and skill {Skill}",
                character.MasterId, source, skill);
        }
    }

    private static void ReportRequirementsNotMet(ICharacter character) =>
        character.SendChatMessage("You don't meet the requirements for that construction.");

    private bool TryCraft(ICharacter character, ConstructionFurnitureDefinition recipe, int? outputItemId)
    {
        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!TryConsumeFurnitureMaterials(character, recipe) ||
            outputItemId is { } itemId && !character.Inventory.AddItem(items.Create().WithId(itemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    private bool TryConsumeFurnitureMaterials(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        if (!HasLevel(character, recipe.RequiredLevel) || !MeetsRunecraftingRequirement(character, recipe) ||
            (recipe.RequiredCookingLevel > 0 && character.Statistics.GetSkillLevel(StatisticsConstants.Cooking) < recipe.RequiredCookingLevel))
            return false;

        var inventory = character.Inventory.Items;
        var toolsReady = recipe.Content.IsGardenPlant
            ? TryWaterGardenPlant(character)
            : inventory.Contains(recipe.HammerItemId) && inventory.Contains(recipe.SawItemId);
        if (!toolsReady)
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
        return nailsRemaining == 0;
    }

    private bool TryWaterGardenPlant(ICharacter character)
    {
        var inventory = character.Inventory.Items;
        if (inventory.Contains(WateringCan.Magic))
            return true;

        var can = inventory.FirstOrDefault(item => item?.Id is >= WateringCan.FirstCharged and <= WateringCan.Full);
        if (can is null)
            return false;

        character.Inventory.ReplaceItem(inventory.GetInstanceSlot(can), items.Create().WithId(WateringCan.AfterWatering(can.Id)).Build());
        return true;
    }

    private bool TrySpendCoins(ICharacter character, int requiredLevel, int cost, ConstructionFurnitureDefinition? staircase)
    {
        if (!HasLevel(character, requiredLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
        if (!character.MoneyPouch.TryRemoveExact(cost) || staircase is not null && !TryConsumeFurnitureMaterials(character, staircase))
            return false;

        Commit(transaction, character);
        return true;
    }

    private static bool HasLevel(ICharacter character, int requiredLevel) =>
        character.Statistics.GetSkillLevel(StatisticsConstants.Construction) >= requiredLevel;

    private static bool MeetsRunecraftingRequirement(ICharacter character, ConstructionFurnitureDefinition recipe) =>
        recipe.Content.RequiredRunecraftingLevel == 0 ||
        character.Statistics.GetSkillLevel(StatisticsConstants.Runecrafting) >= recipe.Content.RequiredRunecraftingLevel;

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

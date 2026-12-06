using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionSkillService(IItemBuilder items, ILogger<ConstructionSkillService> logger,
    IConstructionCatalog catalog) : IConstructionSkillService
{
    public int HousePrice => catalog.Progression.HousePrice;

    public ConstructionPortalAction? FindPortalAction(IGameObject target, bool hasHouse)
    {
        if (target.Id != 15478 || (target.Location.X, target.Location.Y, target.Location.Z, target.Location.Dimension) != (2951, 3222, 0, 0))
            return null;

        return hasHouse ? ConstructionPortalAction.EnterHouse : ConstructionPortalAction.BuyHouse;
    }

    public IReadOnlyList<ConstructionRoomDefinition> FindAvailableRooms(ICharacter character, int x, int y, int roomCount)
    {
        if (x is < 0 or >= 7 || y is < 0 or >= 7)
            return [];

        var level = character.Statistics.LevelForExperience(StatisticsConstants.Construction);
        var width = catalog.Progression.PlotWidthAt(level);
        var start = (7 - width) / 2;
        if (x < start || x >= start + width || y < start || y >= start + width || roomCount >= catalog.Progression.RoomLimitAt(level))
            return [];

        return catalog.Rooms.Where(room => room.RequiredLevel <= level).ToArray();
    }

    public IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character,
        ConstructionHotspotDefinition hotspot, ConstructionFurnitureDefinition? installed, ConstructionFurnitureAction action)
    {
        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        if (action == ConstructionFurnitureAction.MakeFlatpack)
        {
            if (installed is not { FlatpackLevelLimit: > 0 } workbench)
                return [];

            return catalog.Furniture.Where(recipe => recipe.FlatpackItemId != 0 && recipe.RequiredLevel <= workbench.FlatpackLevelLimit &&
                recipe.RequiredLevel <= level).ToArray();
        }

        if ((action == ConstructionFurnitureAction.Upgrade && installed is null) ||
            ((action is ConstructionFurnitureAction.Build or ConstructionFurnitureAction.InstallFlatpack) && installed is not null))
            return [];

        return catalog.Furniture.Where(recipe => recipe.HotspotGroup == hotspot.FurnitureGroup &&
            recipe.PredecessorKey == installed?.Key && (action == ConstructionFurnitureAction.InstallFlatpack || recipe.RequiredLevel <= level) &&
            (action != ConstructionFurnitureAction.InstallFlatpack || recipe.FlatpackItemId != 0)).ToArray();
    }

    public bool TryBuyHouse(ICharacter character)
    {
        if (TrySpendCoins(character, 1, HousePrice))
            return true;

        character.SendChatMessage("You don't meet the requirements for that construction.");
        return false;
    }

    public bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room) =>
        TrySpendCoins(character, room.RequiredLevel, room.CoinCost);

    public bool TrySpendFurnitureMaterials(ICharacter character, ConstructionFurnitureDefinition recipe) =>
        TryCraft(character, recipe, outputItemId: null);

    public bool TryMakeFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        if (recipe.FlatpackItemId == 0 || !TryCraft(character, recipe, recipe.FlatpackItemId))
            return false;

        AwardFurnitureExperience(character, recipe);
        return true;
    }

    public void AwardFurnitureExperience(ICharacter character, ConstructionFurnitureDefinition recipe)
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

    public bool TryInstallFlatpack(ICharacter character, ConstructionFurnitureDefinition recipe)
    {
        if (recipe.FlatpackItemId == 0)
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(recipe.FlatpackItemId).WithCount(1).Build()))
            return false;

        Commit(transaction, character);
        return true;
    }

    private bool TryCraft(ICharacter character, ConstructionFurnitureDefinition recipe, int? outputItemId)
    {
        if (!HasLevel(character, recipe.RequiredLevel) ||
            (recipe.RequiredCookingLevel > 0 && character.Statistics.GetSkillLevel(StatisticsConstants.Cooking) < recipe.RequiredCookingLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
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

using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseTea(IPlayerOwnedHouseService houses, IItemBuilder items, ILogger<HouseTea> logger, IConstructionCatalog catalog)
{
    private ConstructionTeaDefinition Definition => catalog.KitchenContent.Tea;

    public int KettleItemId => Definition.KettleItemId;

    public int FullKettleItemId => Definition.FullKettleItemId;

    public bool TryBoil(ICharacter character, IGameObject stove, IItem kettle, ConstructionFurnitureDefinition? installed = null)
    {
        if (kettle.Id != Definition.FullKettleItemId || !CanBoil(installed ?? houses.FindInstalledFurniture(character, stove)))
            return false;

        if (character.Inventory.Items.GetInstanceSlot(kettle) < 0)
            return false;

        character.SendChatMessage("You put the kettle on to boil.");
        character.QueueTask(new RsTask(() =>
        {
            if (!CanBoil(houses.FindInstalledFurniture(character, stove)) || !Replace(character, kettle, Definition.HotKettleItemId))
                return;

            character.SendChatMessage("The kettle boils.");
        }, Definition.BoilTicks));
        return true;
    }

    private static bool CanBoil(ConstructionFurnitureDefinition? stove) =>
        stove is { HotspotGroup: var group, Content.SupportsKettle: true } && group == ConstructionFurnitureGroup.KitchenStove;

    public bool TryPrepare(ICharacter character, IItem first, IItem second)
    {
        if (!houses.IsInHouse(character) || ReferenceEquals(first, second))
            return false;

        return TryCombine(character, first, second) || TryCombine(character, second, first);
    }

    private bool TryCombine(ICharacter character, IItem ingredient, IItem vessel)
    {
        if (ingredient.Id == Definition.LeavesItemId && Definition.Teapots.FirstOrDefault(teapot => teapot.EmptyItemId == vessel.Id) is { } emptyPot)
            return Transform(character, ingredient, 0, vessel, emptyPot.WithLeavesItemId);

        if (ingredient.Id == Definition.HotKettleItemId && Definition.Teapots.FirstOrDefault(teapot => teapot.WithLeavesItemId == vessel.Id) is { } preparedPot)
        {
            if (character.Statistics.GetSkillLevel(StatisticsConstants.Cooking) < Definition.CookingLevel)
            {
                character.SendChatMessage($"You need level {Definition.CookingLevel} Cooking to brew tea.");
                return true;
            }

            if (!Transform(character, ingredient, Definition.KettleItemId, vessel, preparedPot.TeaItemIds[0]))
                return false;

            character.Statistics.AddExperience(StatisticsConstants.Cooking, Definition.BrewingExperience);
            return true;
        }

        if (Definition.Teapots.FirstOrDefault(teapot => TeaAfterPour(teapot, ingredient.Id) is not null) is { } brewedPot &&
            Definition.Cups.FirstOrDefault(cup => cup.EmptyItemId == vessel.Id) is { } emptyCup)
            return Transform(character, ingredient, TeaAfterPour(brewedPot, ingredient.Id)!.Value, vessel, emptyCup.PlainItemId);

        if (ingredient.Id == Definition.MilkItemId && Definition.Cups.FirstOrDefault(cup => cup.PlainItemId == vessel.Id) is { } plainCup)
            return Transform(character, ingredient, Definition.BucketItemId, vessel, plainCup.MilkyItemId);

        return false;
    }

    public bool TryEmpty(ICharacter character, IItem item, bool isCup)
    {
        var empty = isCup ? FindBrewedCup(item.Id)?.EmptyItemId : Definition.Teapots.FirstOrDefault(teapot => TeaAfterPour(teapot, item.Id) is not null)?.EmptyItemId;
        return empty is { } id && houses.IsInHouse(character) && Replace(character, item, id);
    }

    public (int EmptyCupId, int Boost) GetDrink(IItem item) =>
        FindBrewedCup(item.Id) is { } cup ? (cup.EmptyItemId, cup.ConstructionBoost) : default;

    private ConstructionTeaCupDefinition? FindBrewedCup(int itemId) =>
        Definition.Cups.FirstOrDefault(cup => cup.PlainItemId == itemId || cup.MilkyItemId == itemId);

    private static int? TeaAfterPour(ConstructionTeapotDefinition teapot, int itemId)
    {
        var index = teapot.TeaItemIds.IndexOf(itemId);
        if (index < 0)
            return null;

        return index == teapot.TeaItemIds.Length - 1 ? teapot.EmptyItemId : teapot.TeaItemIds[index + 1];
    }

    private bool Replace(ICharacter character, IItem original, int replacementId)
    {
        var slot = character.Inventory.Items.GetInstanceSlot(original);
        if (slot < 0)
            return false;

        character.Inventory.ReplaceItem(slot, items.Create().WithId(replacementId).Build());
        return true;
    }

    private bool Transform(ICharacter character, IItem ingredient, int ingredientResult, IItem vessel, int vesselResult)
    {
        var inventory = character.Inventory;
        using var transaction = ItemContainerTransaction.Begin(inventory);
        var ingredientSlot = inventory.Items.GetInstanceSlot(ingredient);
        var vesselSlot = inventory.Items.GetInstanceSlot(vessel);
        if (ingredientSlot < 0 || vesselSlot < 0)
            return false;

        if (ingredientResult != 0)
            inventory.ReplaceItem(ingredientSlot, items.Create().WithId(ingredientResult).Build());
        else if (!inventory.TryRemoveItemExact(ingredient, ingredientSlot))
            return false;

        inventory.ReplaceItem(vesselSlot, items.Create().WithId(vesselResult).Build());
        try
        {
            transaction.Commit();
        }
        catch (Exception exception) when (exception is ItemContainerPostCommitCompletionException or ItemContainerPostCommitPublicationException)
        {
            logger.LogWarning(exception, "House tea inventory changes committed but an inventory notification failed for {MasterId}", character.MasterId);
        }

        return true;
    }
}

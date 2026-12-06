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

public sealed class HouseTea(IPlayerOwnedHouseService houses, IItemBuilder items, ILogger<HouseTea> logger)
{
    public const int Kettle = 7688;
    public const int FullKettle = 7690;
    private const int HotKettle = 7691;
    private const int Leaves = 7738;
    private const int Milk = 1927;
    private const int Bucket = 1925;
    private const int CookingLevel = 20;
    private const int BrewingExperience = 52;
    private const int BoilTicks = 3;

    private sealed record Teapot(int Empty, int WithLeaves, int Full)
    {
        public bool ContainsTea(int itemId) => itemId >= Full && itemId <= Full + 6 && (itemId - Full) % 2 == 0;
        public int AfterPour(int itemId) => itemId == Full + 6 ? Empty : itemId + 2;
    }

    private sealed record Cup(int Empty, int Plain, int Milky, int Boost);

    private static readonly Teapot[] Teapots = [new(7702, 7700, 7692), new(7714, 7712, 7704), new(7726, 7724, 7716)];
    private static readonly Cup[] Cups = [new(7728, 7730, 7731, 1), new(7732, 7733, 7734, 2), new(7735, 7736, 7737, 3)];

    public bool TryBoil(ICharacter character, IGameObject stove, IItem kettle, ConstructionFurnitureDefinition? installed = null)
    {
        if (kettle.Id != FullKettle || !CanBoil(installed ?? houses.FindInstalledFurniture(character, stove)))
            return false;

        if (character.Inventory.Items.GetInstanceSlot(kettle) < 0)
            return false;

        character.SendChatMessage("You put the kettle on to boil.");
        character.QueueTask(new RsTask(() =>
        {
            if (!CanBoil(houses.FindInstalledFurniture(character, stove)) || !Replace(character, kettle, HotKettle))
                return;

            character.SendChatMessage("The kettle boils.");
        }, BoilTicks));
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
        if (ingredient.Id == Leaves && Teapots.FirstOrDefault(teapot => teapot.Empty == vessel.Id) is { } emptyPot)
            return Transform(character, ingredient, 0, vessel, emptyPot.WithLeaves);

        if (ingredient.Id == HotKettle && Teapots.FirstOrDefault(teapot => teapot.WithLeaves == vessel.Id) is { } preparedPot)
        {
            if (character.Statistics.GetSkillLevel(StatisticsConstants.Cooking) < CookingLevel)
            {
                character.SendChatMessage($"You need level {CookingLevel} Cooking to brew tea.");
                return true;
            }

            if (!Transform(character, ingredient, Kettle, vessel, preparedPot.Full))
                return false;

            character.Statistics.AddExperience(StatisticsConstants.Cooking, BrewingExperience);
            return true;
        }

        if (Teapots.FirstOrDefault(teapot => teapot.ContainsTea(ingredient.Id)) is { } brewedPot &&
            Cups.FirstOrDefault(cup => cup.Empty == vessel.Id) is { } emptyCup)
            return Transform(character, ingredient, brewedPot.AfterPour(ingredient.Id), vessel, emptyCup.Plain);

        if (ingredient.Id == Milk && Cups.FirstOrDefault(cup => cup.Plain == vessel.Id) is { } plainCup)
            return Transform(character, ingredient, Bucket, vessel, plainCup.Milky);

        return false;
    }

    public bool TryEmpty(ICharacter character, IItem item, bool isCup)
    {
        var empty = isCup ? FindBrewedCup(item.Id)?.Empty : Teapots.FirstOrDefault(teapot => teapot.ContainsTea(item.Id))?.Empty;
        return empty is { } id && houses.IsInHouse(character) && Replace(character, item, id);
    }

    public (int EmptyCupId, int Boost) GetDrink(IItem item) =>
        FindBrewedCup(item.Id) is { } cup ? (cup.Empty, cup.Boost) : default;

    private static Cup? FindBrewedCup(int itemId) => Cups.FirstOrDefault(cup => cup.Plain == itemId || cup.Milky == itemId);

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

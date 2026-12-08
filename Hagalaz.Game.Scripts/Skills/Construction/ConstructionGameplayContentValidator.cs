using System;
using System.Collections.Immutable;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionGameplayContentValidator : IConstructionGameplayContentValidator
{
    public void Validate(ConstructionHouseContent house, ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        if (!rooms.Any(room => room.Key == house.StarterRoomKey) || house.StarterRoomPosition.Floor != 0)
            throw new InvalidOperationException("The configured Construction starter room is unavailable.");

        ValidateKitchenContent(kitchen);
        ValidateFurnitureBehaviorContent(kitchen, furniture);
        ValidateFurnitureCatalog(furniture);
    }

    private static void ValidateKitchenContent(ConstructionKitchenContent kitchen)
    {
        if (kitchen is null || kitchen.Drinks.IsDefaultOrEmpty || kitchen.Tea is not { } tea ||
            tea.Teapots.IsDefaultOrEmpty || tea.Cups.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction kitchen content definition is incomplete.");

        if (tea.Teapots.Any(pot => pot.TeaItemIds.IsDefaultOrEmpty))
            throw new InvalidOperationException("A Construction teapot definition has no tea item identities.");

        var itemIds = HouseKitchenItemScriptFactory.ItemScriptIds(kitchen);
        if (tea.MilkItemId <= 0 || tea.BucketItemId <= 0 || tea.MilkItemId == tea.BucketItemId ||
            itemIds.Any(id => id <= 0) || itemIds.Distinct().Count() != itemIds.Length ||
            itemIds.Contains(tea.MilkItemId) || itemIds.Contains(tea.BucketItemId))
            throw new InvalidOperationException("The Construction kitchen item identities are invalid.");

        if (tea.CookingLevel is < 1 or > 99 || tea.BrewingExperience <= 0 || tea.BoilTicks <= 0 ||
            tea.Cups.Any(cup => cup.ConstructionBoost <= 0))
            throw new InvalidOperationException("The Construction tea requirements are invalid.");

        if (kitchen.Drinks.Any(drink => drink.EmptyContainerItemId != kitchen.BeerGlassItemId ||
                drink.SkillId < 0 || drink.SkillId >= StatisticsConstants.SkillsCount ||
                drink.FlatBoost < 0 || drink.PercentBoost < 0 || drink.AttackDrain < 0 || drink.AttackDrainPercent < 0 ||
                drink.StrengthDrain < 0 || drink.Healing < 0))
            throw new InvalidOperationException("A Construction drink definition is invalid.");
    }

    private static void ValidateFurnitureBehaviorContent(ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        if (furniture.FirstOrDefault(HasInvalidBehaviorContent) is { } invalidRecipe)
            throw new InvalidOperationException($"The Construction furniture behavior for '{invalidRecipe.Key}' is incomplete or incompatible.");

        if (furniture.FirstOrDefault(recipe => recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel &&
                !kitchen.Drinks.Any(drink => drink.ItemId == recipe.Content.BarrelDrinkId)) is { } barrel)
            throw new InvalidOperationException($"The Construction barrel '{barrel.Key}' has no matching drink definition.");
    }

    private static bool HasInvalidBehaviorContent(ConstructionFurnitureDefinition recipe)
    {
        var content = recipe.Content;
        var fireplace = recipe.HotspotGroup == ConstructionFurnitureGroup.Fireplace;
        var barrel = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel;
        var rug = recipe.HotspotGroup == ConstructionFurnitureGroup.Rug;
        var stove = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenStove;
        return fireplace != (content.LitObjectId > 0) || barrel != (content.BarrelDrinkId > 0) ||
            rug != (content.RugCornerObjectId > 0) || content.SupportsKettle && !stove;
    }

    private static void ValidateFurnitureCatalog(ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        var productIds = furniture.Select(recipe => recipe.PreviewItemId)
            .Concat(furniture.Select(recipe => recipe.FlatpackItemId).Where(id => id != 0)).ToArray();
        if (!furniture.Any(recipe => recipe.Key == ConstructionFurnitureKey.CrudeWoodenChair) ||
            productIds.Distinct().Count() != productIds.Length)
            throw new InvalidOperationException("The Construction furniture catalog is missing the starter chair or has duplicate product IDs.");

        if (furniture.Any(recipe => recipe.PredecessorKey is not null && !furniture.Any(previous =>
                previous.Key == recipe.PredecessorKey && previous.HotspotGroup == recipe.HotspotGroup &&
                previous.RequiredLevel < recipe.RequiredLevel)))
            throw new InvalidOperationException("A Construction recipe has an invalid predecessor.");
    }
}

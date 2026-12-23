using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Widgets.CharacterDesign;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionGameplayContentValidator : IConstructionGameplayContentValidator
{
    public void Validate(ConstructionHouseContent house, ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        if (!rooms.Any(room => room.Key == house.StarterRoomKey) || house.StarterRoomPosition.Floor != 0)
            throw new InvalidOperationException("The configured Construction starter room is unavailable.");

        ValidateKitchenContent(kitchen);
        ValidateFeatureContent(house.Features);
        ValidateFurnitureBehaviorContent(house, kitchen, furniture);
        ValidateFurnitureCatalog(furniture);
        ValidateFurnitureObjects(furniture, house.Features?.PortalDestinations);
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

    private static void ValidateFeatureContent(ConstructionFeatureContent? features)
    {
        if (features is null)
            return;

        if (features.Fireplace.LogItemId <= 0 || features.Fireplace.Experience <= 0 || features.Fireplace.BurnTicks <= 0 ||
            features.ChapelLamp.IncenseItemId <= 0 || features.ChapelLamp.BurnTicks <= 0 ||
            features.Lectern.SoftClayItemId <= 0 || features.Lectern.TeleportTablets.IsDefaultOrEmpty ||
            features.Lectern.EnchantTablets.IsDefaultOrEmpty ||
            features.Lectern.TeleportTablets.Any(t => t.SpellButtonId <= 0 || t.TabletItemId <= 0 || t.RequiredEagleTier < 0) ||
            features.Lectern.EnchantTablets.Any(t => !Enum.IsDefined(t.SpellId) || t.TabletItemId <= 0 || t.RequiredDemonTier <= 0) ||
            features.StudyCrystal.Elements.IsDefaultOrEmpty || features.StudyCrystal.StaffFamilies.IsDefaultOrEmpty ||
            features.StudyCrystal.Elements.Any(e => string.IsNullOrWhiteSpace(e.Name) || e.RuneItemId <= 0) ||
            features.StudyCrystal.StaffFamilies.Any(f => f.RuneCost < 0 || f.StaffItemIds.Length != features.StudyCrystal.Elements.Length || f.StaffItemIds.Any(id => id <= 0)) ||
            features.JunkRepairs.IsDefaultOrEmpty || features.JunkRepairs.Any(IsInvalidJunkRepair) ||
            features.BedroomAppearance.Beards.IsDefaultOrEmpty || features.BedroomAppearance.MaleHair.IsDefaultOrEmpty ||
            features.BedroomAppearance.FemaleHair.IsDefaultOrEmpty || features.BedroomAppearance.MaleHands.IsDefaultOrEmpty ||
            features.BedroomAppearance.FemaleHands.IsDefaultOrEmpty || features.BedroomAppearance.MaleSleeves.IsDefaultOrEmpty ||
            features.BedroomAppearance.FemaleSleeves.IsDefaultOrEmpty || features.BedroomAppearance.MaleTops.IsDefaultOrEmpty ||
            features.BedroomAppearance.FemaleTops.IsDefaultOrEmpty || features.BedroomAppearance.MaleLegs.IsDefaultOrEmpty ||
            features.BedroomAppearance.FemaleLegs.IsDefaultOrEmpty ||
            features.PortalDestinations.IsDefaultOrEmpty ||
            features.PortalDestinations.Any(d => string.IsNullOrWhiteSpace(d.Key) || d.SpellButtonId <= 0 || d.ModelOffset < 0) ||
            features.PortalDestinations.Select(d => d.Key).Distinct().Count() != features.PortalDestinations.Length)
            throw new InvalidOperationException("The Construction feature content definition is invalid.");
    }

    private static bool IsInvalidJunkRepair(ConstructionJunkRepairRule rule)
    {
        if (rule.DamagedItemId <= 0 || rule.MinimumRepairTier is < 1 or > 3 ||
            rule.SkillId < 0 || rule.SkillId >= StatisticsConstants.SkillsCount || rule.Experience <= 0 ||
            rule.Results.IsDefaultOrEmpty)
            return true;

        var previous = 0;
        foreach (var result in rule.Results)
        {
            if (result.ItemId <= 0 || result.UpperRoll <= previous || result.UpperRoll > 100)
                return true;
            previous = result.UpperRoll;
        }

        return previous != 100;
    }

    private static void ValidateFurnitureBehaviorContent(ConstructionHouseContent house, ConstructionKitchenContent kitchen,
        ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        if (furniture.FirstOrDefault(recipe => HasInvalidBehaviorContent(recipe, house.Features)) is { } invalidRecipe)
            throw new InvalidOperationException($"The Construction furniture behavior for '{invalidRecipe.Key}' is incomplete or incompatible.");

        if (furniture.FirstOrDefault(recipe => recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel &&
                !kitchen.Drinks.Any(drink => drink.ItemId == recipe.Content.BarrelDrinkId)) is { } barrel)
            throw new InvalidOperationException($"The Construction barrel '{barrel.Key}' has no matching drink definition.");
    }

    private static bool HasInvalidBehaviorContent(ConstructionFurnitureDefinition recipe, ConstructionFeatureContent? features)
    {
        var content = recipe.Content;
        var requiresLitObject = recipe.HotspotGroup == ConstructionFurnitureGroup.Fireplace ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.ChapelLamp;
        var barrel = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel;
        var requiresCorner = recipe.HotspotGroup == ConstructionFurnitureGroup.Rug ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.ChapelRug ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.HallStairsOrRug && content.DownstairsObjectId == 0 ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.FormalGardenHedge;
        var allowsCorner = requiresCorner || recipe.HotspotGroup.Value == "OublietteFloor";
        var stove = recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenStove;
        var altar = recipe.HotspotGroup == ConstructionFurnitureGroup.ChapelAltar;
        var capeRack = recipe.HotspotGroup == ConstructionFurnitureGroup.CapeRack;
        var openableCostume = recipe.HotspotGroup == ConstructionFurnitureGroup.FancyDressBox ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.ArmourCase ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.MagicWardrobe ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.ToyBox ||
            recipe.HotspotGroup == ConstructionFurnitureGroup.TreasureChest;
        var costumeStorage = capeRack || openableCostume;
        var hasStorageCapacity = costumeStorage || recipe.HotspotGroup.Value == "MenageriePetHouse";
        return requiresLitObject != (content.LitObjectId > 0) || barrel != (content.BarrelDrinkId > 0) ||
            requiresCorner && content.CornerObjectId == 0 || !allowsCorner && content.CornerObjectId > 0 || content.SupportsKettle && !stove ||
            content.BurnsIncense && recipe.HotspotGroup != ConstructionFurnitureGroup.ChapelLamp ||
            content.IsDungeonEntrance && recipe.HotspotGroup != ConstructionFurnitureGroup.GardenCentrepiece &&
                recipe.HotspotGroup != ConstructionFurnitureGroup.FormalGardenCentrepiece ||
            content.RequiredRunecraftingLevel is < 0 or > 99 ||
            (content.RequiredRunecraftingLevel > 0) != (recipe.HotspotGroup.Value == "RuneCase") ||
            content.FirstDirectedPortalObjectId < 0 ||
            (content.FirstDirectedPortalObjectId > 0) != (recipe.HotspotGroup == ConstructionFurnitureGroup.PortalFrame) ||
            content.ThroneRoomBenchObjectId < 0 ||
            content.ThroneRoomBenchObjectId > 0 && recipe.HotspotGroup != ConstructionFurnitureGroup.DiningBench ||
            content.OpenTrapdoorObjectId < 0 || content.OublietteLadderObjectId < 0 ||
            (content.OpenTrapdoorObjectId > 0) != (content.OublietteLadderObjectId > 0) ||
            content.OpenTrapdoorObjectId > 0 && recipe.HotspotGroup.Value != "ThroneTrapdoor" ||
            content.OpenObjectId < 0 || (content.OpenObjectId > 0) != openableCostume ||
            content.StorageCapacity < 0 || (content.StorageCapacity > 0) != hasStorageCapacity ||
            content.DownstairsObjectId < 0 ||
            content.DownstairsObjectId > 0 && recipe.HotspotGroup != ConstructionFurnitureGroup.HallStairsOrRug ||
            content.MaxStaffRuneCost < 0 || content.MaxStaffRuneCost > 0 && recipe.HotspotGroup != ConstructionFurnitureGroup.StudyCrystal ||
            content.LecternEagleTier is < 0 or > 2 || content.LecternDemonTier is < 0 or > 3 ||
            content.LecternEagleTier > 0 && content.LecternDemonTier > 0 ||
            (content.LecternEagleTier > 0 || content.LecternDemonTier > 0) && recipe.HotspotGroup != ConstructionFurnitureGroup.StudyLectern ||
            !content.ClockworkProducts.IsDefaultOrEmpty && (recipe.HotspotGroup != ConstructionFurnitureGroup.ClockmakingBench ||
                content.ClockworkProducts.Any(p => p.ItemId <= 0 || string.IsNullOrWhiteSpace(p.Name))) ||
            content.RepairTier is < 0 or > 3 || (content.RepairTier > 0) != (recipe.HotspotGroup == ConstructionFurnitureGroup.WorkshopRepair) ||
            !content.TeleportDestinations.IsDefaultOrEmpty && content.TeleportDestinations.Any(d => string.IsNullOrWhiteSpace(d.Name) || d.Distance < 0) ||
            (content.AppearanceOptions is not null) != (recipe.HotspotGroup == ConstructionFurnitureGroup.Wardrobe || recipe.HotspotGroup == ConstructionFurnitureGroup.Dresser) ||
            content.AppearanceOptions is { } appearance && HasInvalidAppearanceOptions(appearance, features?.BedroomAppearance) ||
            (altar ? content.PrayerOfferingMultiplier is < 1 or > 2.5 : content.PrayerOfferingMultiplier != 0);
    }

    private static bool HasInvalidAppearanceOptions(ConstructionAppearanceOptions options, ConstructionBedroomAppearanceContent? appearance) =>
        options.Beards < 0 || options.MaleHair < 0 || options.FemaleHair < 0 ||
        options.HairColours < 0 || options.HairColours > DesignInterface.HairColours.Length ||
        options.FemaleHairColours < 0 || options.FemaleHairColours > DesignInterface.HairColours.Length ||
        options.ShoeColours < 0 || options.ShoeColours > DesignInterface.FeetColours.Length ||
        options.TopColours < 0 || options.TopColours > DesignInterface.ClothColours.Length ||
        options.LegColours < 0 || options.LegColours > DesignInterface.ClothColours.Length ||
        appearance is not null && (options.Beards > appearance.Beards.Length ||
            options.MaleHair > appearance.MaleHair.Length || options.FemaleHair > appearance.FemaleHair.Length);

    private static void ValidateFurnitureCatalog(ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        var previews = furniture.GroupBy(recipe => recipe.PreviewItemId).ToArray();
        var sharedMenuPreview = previews.Any(group => group.Count() > 1 &&
            (group.Any(recipe => recipe.FlatpackItemId != 0) || group.Select(recipe => recipe.HotspotGroup).Distinct().Count() != group.Count()));
        var productIds = previews.Select(group => group.Key)
            .Concat(furniture.Select(recipe => recipe.FlatpackItemId).Where(id => id != 0)).ToArray();
        if (!furniture.Any(recipe => recipe.Key == ConstructionFurnitureKey.CrudeWoodenChair) ||
            sharedMenuPreview || productIds.Distinct().Count() != productIds.Length)
            throw new InvalidOperationException("The Construction furniture catalog is missing the starter chair or has duplicate product IDs.");

        if (furniture.Any(recipe => recipe.PredecessorKey is not null && !furniture.Any(previous =>
                previous.Key == recipe.PredecessorKey && previous.HotspotGroup == recipe.HotspotGroup &&
                previous.RequiredLevel < recipe.RequiredLevel)))
            throw new InvalidOperationException("A Construction recipe has an invalid predecessor.");
    }

    private static void ValidateFurnitureObjects(ImmutableArray<ConstructionFurnitureDefinition> furniture,
        IEnumerable<HousePortalDestination>? portalDestinations = null)
    {
        var objects = new Dictionary<int, (int PreviewId, Type Script, ConstructionToolStorePiece? ToolStore)>();
        foreach (var recipe in furniture)
        {
            var toolStore = recipe.Content.ToolStorePieces;
            if (!toolStore.IsDefaultOrEmpty && (toolStore[0].ObjectId != recipe.ObjectId || toolStore.Any(piece =>
                    piece.ObjectId <= 0 || piece.ItemIds.IsDefaultOrEmpty || piece.ItemIds.Any(id => id <= 0) ||
                    piece.ItemIds.Distinct().Count() != piece.ItemIds.Length)))
                throw new InvalidOperationException($"Construction recipe '{recipe.Key}' has an invalid tool store.");

            var placedIds = recipe.PlacedObjectIds(portalDestinations).ToArray();
            if (placedIds.Distinct().Count() != placedIds.Length)
                throw new InvalidOperationException($"Construction recipe '{recipe.Key}' assigns one object ID to multiple pieces.");

            var script = HouseFurnitureScriptFactory.ScriptFor(recipe);
            foreach (var objectId in placedIds)
            {
                var storePiece = recipe.FindToolStorePiece(objectId);
                if (objects.TryAdd(objectId, (recipe.PreviewItemId, script, storePiece)))
                    continue;

                var previous = objects[objectId];
                var sameToolStore = storePiece is not null && previous.ToolStore is { } installed &&
                    installed.ItemIds.SequenceEqual(storePiece.ItemIds);
                if (previous.Script != script || previous.PreviewId != recipe.PreviewItemId && !sameToolStore)
                    throw new InvalidOperationException($"Construction object {objectId} has conflicting furniture registrations.");
            }
        }
    }
}

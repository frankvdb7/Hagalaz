using System.Text.Json;
using System.Text.Json.Nodes;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Testcontainers.MySql;

namespace Hagalaz.Services.GameWorld.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class ConstructionCatalogIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _database = await GameWorldTestDatabase.StartAsync("hagalaz-construction-definitions");
        await using var context = GameWorldTestDatabase.CreateContext(_database);
        await new ConstructionDefinitionSeeder(context).SeedAsync();
    }

    [ClassCleanup]
    public static Task CleanupAsync() => GameWorldTestDatabase.StopAsync(_database);

    [TestMethod]
    public async Task Seeder_InsertsTheParlourAndChair()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var parlour = await context.Database.SqlQuery<ParlourRow>(
            $"""SELECT required_level AS RequiredLevel, coin_cost AS CoinCost FROM skills_construction_rooms WHERE room_key = {"Parlour"}""")
            .SingleAsync();
        var chair = await context.Database.SqlQuery<ChairRow>(
            $"""
            SELECT recipe.required_level AS RequiredLevel, ingredient.item_id AS PlankItemId, ingredient.item_count AS PlankCount,
                   nail_count AS NailCount, hammer_item_id AS HammerItemId, saw_item_id AS SawItemId, experience AS Experience
            FROM skills_construction_furniture AS recipe
            JOIN skills_construction_furniture_ingredients AS ingredient ON ingredient.furniture_key = recipe.furniture_key
            WHERE recipe.furniture_key = {"CrudeWoodenChair"} AND ingredient.ingredient_order = 0
            """).SingleAsync();

        Assert.AreEqual(new ParlourRow(1, 1000), parlour);
        Assert.AreEqual(new ChairRow(1, 960, 2, 2, 2347, 8794, 66m), chair);
    }

    [TestMethod]
    public async Task LoadAsync_ReadsSeededDefinitionsForGameplay()
    {
        var catalog = await LoadCatalogAsync();

        Assert.HasCount(22, catalog.Rooms);
        Assert.AreEqual(new ConstructionRoomDefinition(new ConstructionRoomKey("Parlour"), "Parlour", 232, 639, 1, 1000),
            catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey("Parlour")));
        Assert.HasCount(133, catalog.Hotspots);
        var rugs = catalog.Hotspots.Single(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Parlour") && hotspot.Key == "Rug");
        Assert.AreEqual(new ConstructionFurnitureGroup("Rug"), rugs.FurnitureGroup);
        CollectionAssert.AreEqual(new[] { 15413, 15414, 15415 }, rugs.MarkerIds().ToArray());
        var bedroomHotspots = catalog.Hotspots.Where(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Bedroom")).ToArray();
        var bedroomRug = bedroomHotspots.Single(hotspot => hotspot.Key == "Rug");
        Assert.AreEqual(rugs.FurnitureGroup, bedroomRug.FurnitureGroup);
        CollectionAssert.AreEqual(new[] { 15264, 15265, 15266 }, bedroomRug.MarkerIds().ToArray());
        var bedroomCurtains = bedroomHotspots.Single(hotspot => hotspot.Key == "Curtains");
        Assert.AreEqual(new ConstructionFurnitureGroup("Curtain"), bedroomCurtains.FurnitureGroup);
        CollectionAssert.AreEqual(new[] { 15263 }, bedroomCurtains.MarkerIds().ToArray());
        Assert.HasCount(394, catalog.Furniture);
        var garden = catalog.Hotspots.Where(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Garden")).ToArray();
        Assert.HasCount(7, garden);
        foreach (var hotspot in garden.Where(hotspot => hotspot.Key.Contains("Plant", StringComparison.Ordinal)))
        {
            var choices = catalog.Furniture.Where(recipe => recipe.HotspotGroup == hotspot.FurnitureGroup)
                .OrderBy(recipe => recipe.RequiredLevel).ToArray();
            CollectionAssert.AreEqual(new[] { 8431, 8433, 8435 }, choices.Select(recipe => recipe.Ingredients.Single().ItemId).ToArray());
            Assert.IsTrue(choices.All(recipe => recipe.Content.IsGardenPlant && recipe.FlatpackItemId == 0));
        }
        var tree = garden.Single(hotspot => hotspot.Key == "Tree");
        var bigTree = garden.Single(hotspot => hotspot.Key == "BigTree");
        var treeChoices = catalog.Furniture.Where(recipe => recipe.HotspotGroup == tree.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel).ToArray();
        var bigTreeChoices = catalog.Furniture.Where(recipe => recipe.HotspotGroup == bigTree.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(8173, 7).ToArray(), treeChoices.Select(recipe => recipe.PreviewItemId).ToArray());
        CollectionAssert.AreEqual(treeChoices.Select(recipe => recipe.PreviewItemId).ToArray(), bigTreeChoices.Select(recipe => recipe.PreviewItemId).ToArray());
        Assert.AreEqual(13423, treeChoices[4].ObjectId);
        Assert.AreEqual(13415, bigTreeChoices[4].ObjectId);
        var formalGarden = catalog.Hotspots.Where(hotspot => hotspot.RoomKey == new ConstructionRoomKey("FormalGarden")).ToArray();
        Assert.HasCount(7, formalGarden);
        foreach (var hotspot in formalGarden.Where(hotspot => hotspot.Key.Contains("Plant", StringComparison.Ordinal)))
        {
            var choices = catalog.Furniture.Where(recipe => recipe.HotspotGroup == hotspot.FurnitureGroup)
                .OrderBy(recipe => recipe.RequiredLevel).ToArray();
            CollectionAssert.AreEqual(new[] { 66, 71, 76 }, choices.Select(recipe => recipe.RequiredLevel).ToArray());
            Assert.IsTrue(choices.All(recipe => recipe.Content.IsGardenPlant && recipe.FlatpackItemId == 0));
        }
        var fence = formalGarden.Single(hotspot => hotspot.Key == "Fence");
        var fences = catalog.Furniture.Where(recipe => recipe.HotspotGroup == fence.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel).ToArray();
        Assert.HasCount(7, fences);
        Assert.AreEqual((960, 10, 0), (fences[1].Ingredients.Single().ItemId, fences[1].Ingredients.Single().Count, fences[1].NailCount));
        var hedge = formalGarden.Single(hotspot => hotspot.Key == "Hedge");
        var hedges = catalog.Furniture.Where(recipe => recipe.HotspotGroup == hedge.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel).ToArray();
        Assert.HasCount(7, hedges);
        CollectionAssert.AreEqual(new[] { 13474, 13476, 13475 }, hedge.MarkerIds().Select(marker => hedges[^1].PlacedObjectIdFor(hedge, marker)).ToArray());
        var bedHotspot = bedroomHotspots.Single(hotspot => hotspot.Key == "Bed");
        CollectionAssert.AreEqual(new[] { 15260 }, bedHotspot.MarkerIds().ToArray());
        var beds = catalog.Furniture.Where(recipe => recipe.HotspotGroup == bedHotspot.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel);
        CollectionAssert.AreEqual(new[] { 8576, 8578, 8580, 8582, 8584, 8586, 8588 }, beds.Select(recipe => recipe.FlatpackItemId).ToArray());
        var rug = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("BrownRug"));
        Assert.AreEqual((13588, 13589, 13590), (rug.CornerObjectId, rug.CompanionObjectId, rug.ObjectId));
        var chapelRug = catalog.Hotspots.Single(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Chapel") && hotspot.Key == "Rug");
        var chapelRugs = catalog.Furniture.Where(recipe => recipe.HotspotGroup == chapelRug.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel).ToArray();
        CollectionAssert.AreEqual(new[] { 8316, 8317, 8318 }, chapelRugs.Select(recipe => recipe.PreviewItemId).ToArray());
        CollectionAssert.AreEqual(new[] { 13589, 13588 }, chapelRug.MarkerIds().Select(marker => chapelRugs[0].PlacedObjectIdFor(chapelRug, marker)).ToArray());
        var window = catalog.Hotspots.Single(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Chapel") && hotspot.Key == "Window");
        var windows = catalog.Furniture.Where(recipe => recipe.HotspotGroup == window.FurnitureGroup).ToArray();
        Assert.HasCount(3, windows);
        var shutters = windows.Single(recipe => recipe.Key == new ConstructionFurnitureKey("ChapelShutteredWindow"));
        Assert.AreEqual((13730, 13253, 49, 8, 8, 228d),
            (window.PrimaryMarkerId, shutters.ObjectId, shutters.RequiredLevel, shutters.Ingredients.Single().Count, shutters.NailCount, shutters.BaseExperience));
        foreach (var room in new[] { "SkillHall", "QuestHall" })
        {
            var hall = catalog.Hotspots.Single(hotspot => hotspot.RoomKey == new ConstructionRoomKey(room) && hotspot.Key == "StairsOrRug");
            var previews = catalog.Furniture.Where(recipe => recipe.HotspotGroup == hall.FurnitureGroup).OrderBy(recipe => recipe.RequiredLevel)
                .Select(recipe => recipe.PreviewItemId).ToArray();
            CollectionAssert.AreEqual(new[] { 8317, 8249, 8252, 8318, 8258, 8255, 8259 }, previews);
        }
        CollectionAssert.AreEqual(new[] { 8510, 8512, 8514 }, catalog.Furniture.Where(recipe => recipe.HotspotGroup == new ConstructionFurnitureGroup("Bookcase"))
            .OrderBy(recipe => recipe.RequiredLevel).Select(recipe => recipe.FlatpackItemId).ToArray());
        var spiral = catalog.Furniture.Single(recipe => recipe.IsSpiralStaircase && recipe.PreviewItemId == 8258);
        CollectionAssert.AreEqual(new[] { (8780, 10), (3420, 7) }, spiral.Ingredients
            .Select(ingredient => (ingredient.ItemId, ingredient.Count)).ToArray());
        var lathe = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("WorkbenchWithLathe"));
        Assert.AreEqual((new ConstructionFurnitureGroup("Workbench"), 13708, 8379, 77, 2353, 1, new ConstructionFurnitureKey("WorkbenchWithVice")),
            (lathe.HotspotGroup, lathe.ObjectId, lathe.PreviewItemId, lathe.RequiredLevel, lathe.Ingredients[1].ItemId, lathe.Ingredients[1].Count, lathe.PredecessorKey));
        var toolStore = catalog.Hotspots.Single(hotspot => hotspot.Key == "ToolStore");
        var toolStoreTiers = catalog.Furniture.Where(recipe => recipe.HotspotGroup == toolStore.FurnitureGroup)
            .OrderBy(recipe => recipe.RequiredLevel).ToArray();
        Assert.HasCount(5, toolStoreTiers);
        CollectionAssert.AreEqual(new[] { 13699, 13700, 0, 0, 0 },
            toolStore.MarkerIds().Select(marker => toolStoreTiers[1].PlacedObjectIdFor(toolStore, marker)).ToArray());
        CollectionAssert.AreEqual(new[] { 13699, 13700, 13701, 13702, 13703 },
            toolStore.MarkerIds().Select(marker => toolStoreTiers[^1].PlacedObjectIdFor(toolStore, marker)).ToArray());
        Assert.AreEqual("ToolStore4", toolStoreTiers[^1].PredecessorKey?.Value);
        CollectionAssert.AreEqual(new[] { 5341, 952, 5325, 5343, 5331, 5329 },
            toolStoreTiers[^1].FindToolStorePiece(13703)!.ItemIds.ToArray());
        var chair = catalog.Furniture.Single(chair => chair.Key == ConstructionFurnitureKey.CrudeWoodenChair);
        Assert.AreEqual((1, 960, 2, 2, 2347, 8794, 66d),
            (chair.RequiredLevel, chair.Ingredients.Single().ItemId, chair.Ingredients.Single().Count, chair.NailCount, chair.HammerItemId, chair.SawItemId, chair.BaseExperience));
        CollectionAssert.AreEqual(new[] { 1539, 4820, 4821, 4822, 4823, 4824 }, chair.NailItemIds.ToArray());
        Assert.AreEqual(7742, catalog.KitchenContent.BeerGlassItemId);
        Assert.AreEqual(7754, catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("ChefsDelightBarrel")).Content!.BarrelDrinkId);
        Assert.AreEqual(52, catalog.KitchenContent.Tea.BrewingExperience);
        var registrations = new List<(int ItemId, Type ScriptType)>();
        await foreach (var registration in new HouseKitchenItemScriptFactory(catalog).GetScripts())
            registrations.Add(registration);
        CollectionAssert.AreEqual(new[]
        {
            7688, 7690, 7691, 7692, 7694, 7696, 7698, 7700, 7702, 7704, 7706, 7708, 7710, 7712, 7714,
            7716, 7718, 7720, 7722, 7724, 7726, 7728, 7730, 7731, 7732, 7733, 7734, 7735, 7736, 7737,
            7738, 7740, 7742, 7744, 7746, 7748, 7752, 7754
        }, registrations.Select(entry => entry.ItemId).ToArray());
        foreach (var ordinaryItemId in new[] { 1923, 1925, 1927, 1933, 1944, 1957, 1985 })
            Assert.IsFalse(registrations.Any(entry => entry.ItemId == ordinaryItemId), $"Ordinary item {ordinaryItemId} must not receive the house-kitchen script.");
        Assert.IsTrue(registrations.All(entry => entry.ScriptType == typeof(HouseKitchenItem)));
        Assert.AreEqual(1, catalog.KitchenContent.Tea.Cups.Single(cup => cup.EmptyItemId == 7728).ConstructionBoost);
    }

    [TestMethod]
    public async Task LoadAsync_RejectsRoomLimitBeyondThePersistedPlanBound()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionProgression.Select(row => row.RoomLimitsJson).SingleAsync();
        await context.SkillsConstructionProgression.ExecuteUpdateAsync(update =>
            update.SetProperty(row => row.RoomLimitsJson, "[{\"RequiredLevel\":1,\"Limit\":20},{\"RequiredLevel\":99,\"Limit\":33}]"));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionProgression.ExecuteUpdateAsync(update => update.SetProperty(row => row.RoomLimitsJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_RejectsDuplicateProgressionLevels()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionProgression.Select(row => row.PlotWidthsJson).SingleAsync();
        await context.SkillsConstructionProgression.ExecuteUpdateAsync(update =>
            update.SetProperty(row => row.PlotWidthsJson, "[{\"RequiredLevel\":15,\"Limit\":4},{\"RequiredLevel\":15,\"Limit\":5}]"));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionProgression.ExecuteUpdateAsync(update => update.SetProperty(row => row.PlotWidthsJson, original));
        }
    }

    [TestMethod]
    [DataRow("Drinks")]
    [DataRow("Teapots")]
    [DataRow("Cups")]
    [DataRow("Tea")]
    [DataRow("DrinkEffect")]
    [DataRow("Teapot")]
    [DataRow("TeaCup")]
    public async Task LoadAsync_RejectsMissingArraysAndInvalidKitchenDefinitions(string missingArray)
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .Select(row => row.ContentJson).SingleAsync();
        var content = JsonNode.Parse(original)!;
        if (missingArray == "Drinks")
            content.AsObject().Remove(missingArray);
        else if (missingArray == "Tea")
            content.AsObject().Remove(missingArray);
        else if (missingArray == "DrinkEffect")
            content["Drinks"]![0]!["Healing"] = -1;
        else if (missingArray == "Teapot")
            content["Tea"]!["Teapots"]![0]!["EmptyItemId"] = 0;
        else if (missingArray == "TeaCup")
            content["Tea"]!["Cups"]![0]!["ConstructionBoost"] = 0;
        else
            content["Tea"]!.AsObject().Remove(missingArray);
        await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson, content.ToJsonString()));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_RejectsPartialRoomTemplateMapping()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Parlour").ExecuteUpdateAsync(update => update
            .SetProperty(room => room.DisplayName, (string?)null)
            .SetProperty(room => room.TemplateSourceX, 233)
            .SetProperty(room => room.TemplateSourceY, (int?)null));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Parlour").ExecuteUpdateAsync(update => update
                .SetProperty(room => room.DisplayName, "Parlour")
                .SetProperty(room => room.TemplateSourceX, 232)
                .SetProperty(room => room.TemplateSourceY, 639));
        }
    }

    [TestMethod]
    public async Task LoadAsync_RequiresTheStarterGardenTemplate()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Garden").ExecuteUpdateAsync(update => update
            .SetProperty(room => room.DisplayName, (string?)null)
            .SetProperty(room => room.TemplateSourceX, (int?)null)
            .SetProperty(room => room.TemplateSourceY, (int?)null));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Garden").ExecuteUpdateAsync(update => update
                .SetProperty(room => room.DisplayName, "Garden")
                .SetProperty(room => room.TemplateSourceX, 232)
                .SetProperty(room => room.TemplateSourceY, 633));
        }
    }

    [TestMethod]
    [DataRow("WoodenLarder", "{\"SupplyItemIds\":[0]}")]
    [DataRow("WoodenLarder", "{\"SupplyItemIds\":[7738,7738]}")]
    [DataRow("ChefsDelightBarrel", "{\"BarrelDrinkId\":-1}")]
    [DataRow("ChefsDelightBarrel", "{\"BarrelDrinkId\":123456}")]
    [DataRow("ClayFireplace", "{\"LitObjectId\":0}")]
    [DataRow("BrownRug", "{\"RugCornerObjectId\":0}")]
    [DataRow("WoodenBookcase", "{\"SupportsKettle\":true}")]
    public async Task LoadAsync_RejectsInvalidFurnitureContent(string furnitureKey, string invalidContent)
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
            .Select(recipe => recipe.ContentJson).SingleAsync();
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, invalidContent));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, original));
        }
    }

    [TestMethod]
    [DataRow(999999, true)]
    [DataRow(15478, false)]
    [DataRow(15410, false)]
    [DataRow(13405, false)]
    public async Task LoadAsync_RejectsUnknownPrimaryObjectsAndConflictingObjectRoles(int objectId, bool unknownObject)
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        const string furnitureKey = "ClayFireplace";
        var originalObjectId = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
            .Select(recipe => recipe.PlacedObjectId).SingleAsync();
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.PlacedObjectId, objectId));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => LoadCatalogAsync(unknownObject ? [objectId] : []));
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.PlacedObjectId, originalObjectId));
        }
    }

    [TestMethod]
    [DataRow("kettle")]
    [DataRow("cup")]
    [DataRow("milk")]
    [DataRow("bucket")]
    public async Task LoadAsync_RejectsConflictingKitchenItemIdentities(string conflictingItem)
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .Select(row => row.ContentJson).SingleAsync();
        var content = JsonSerializer.Deserialize<ConstructionKitchenContent>(original)!;
        var conflictingItemId = conflictingItem switch
        {
            "kettle" => content.Tea.FullKettleItemId,
            "cup" => content.Tea.Cups[0].EmptyItemId,
            "milk" => content.Tea.MilkItemId,
            "bucket" => content.Tea.BucketItemId,
            _ => throw new ArgumentOutOfRangeException(nameof(conflictingItem))
        };
        var conflictingDrink = content.Drinks[0] with { ItemId = conflictingItemId };
        await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson,
                JsonSerializer.Serialize(content with { Drinks = content.Drinks.SetItem(0, conflictingDrink) })));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_RejectsFireplaceLitObjectThatConflictsWithItsUnlitObject()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
            .Select(recipe => recipe.ContentJson).SingleAsync();
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(original)! with { LitObjectId = 13609 };
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, JsonSerializer.Serialize(content)));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync());
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_RejectsUnknownAlternateObjectDefinitions()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
            .Select(recipe => recipe.ContentJson).SingleAsync();
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(original)! with { LitObjectId = 999999 };
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, JsonSerializer.Serialize(content)));

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => LoadCatalogAsync(999999));
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ClayFireplace")
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_UsesChangedBarrelOutputWithItsConfiguredDrinkEffect()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        const int addedDrinkId = 50000;
        var originalFurniture = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
            .Select(recipe => recipe.ContentJson).SingleAsync();
        var originalKitchenContent = await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .Select(row => row.ContentJson).SingleAsync();
        var furnitureContent = JsonSerializer.Deserialize<ConstructionFurnitureContent>(originalFurniture)! with { BarrelDrinkId = addedDrinkId };
        var kitchenContent = JsonSerializer.Deserialize<ConstructionKitchenContent>(originalKitchenContent)! with
        {
            Drinks = JsonSerializer.Deserialize<ConstructionKitchenContent>(originalKitchenContent)!.Drinks.Add(
                new ConstructionDrinkDefinition(addedDrinkId, 7742, 2, FlatBoost: 3))
        };
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, JsonSerializer.Serialize(furnitureContent)));
        await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson, JsonSerializer.Serialize(kitchenContent)));

        try
        {
            var catalog = await LoadCatalogAsync();
            var barrel = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("ChefsDelightBarrel"));
            Assert.AreEqual(addedDrinkId, barrel.Content!.BarrelDrinkId);
            Assert.IsTrue(catalog.KitchenContent.Drinks.Any(drink => drink.ItemId == addedDrinkId));
            var registrations = new List<(int ItemId, Type ScriptType)>();
            await foreach (var registration in new HouseKitchenItemScriptFactory(catalog).GetScripts())
                registrations.Add(registration);
            Assert.IsTrue(registrations.Contains((addedDrinkId, typeof(HouseKitchenItem))));
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, originalFurniture));
            await context.SkillsConstructionKitchenContent.Where(row => row.Id == 1)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.ContentJson, originalKitchenContent));
        }
    }

    private static async Task<ConstructionCatalog> LoadCatalogAsync(params int[] missingObjectIds)
    {
        var missing = missingObjectIds.ToHashSet();
        var gameObjects = Substitute.For<IGameObjectService>();
        gameObjects.FindGameObjectDefinitionsByIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IReadOnlyDictionary<int, IGameObjectDefinition>>(
                call.Arg<IEnumerable<int>>()!.ToDictionary(id => id, id =>
                {
                    var definition = Substitute.For<IGameObjectDefinition>();
                    definition.Name.Returns(missing.Contains(id) ? "null" : "Construction object");
                    return definition;
                })));
        await using var provider = GameWorldTestDatabase.CreateServiceProvider(_database!,
            services =>
            {
                services.AddScoped<ConstructionDefinitionRepository>();
                services.AddScoped(_ => gameObjects);
            });
        var catalog = new ConstructionCatalog(provider.GetRequiredService<IServiceScopeFactory>(),
            new ConstructionGameplayContentValidator());
        await catalog.LoadAsync();
        return catalog;
    }

    private sealed record ParlourRow(byte RequiredLevel, int CoinCost);
    private sealed record ChairRow(byte RequiredLevel, ushort PlankItemId, byte PlankCount, byte NailCount, ushort HammerItemId,
        ushort SawItemId, decimal Experience);
}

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

        Assert.HasCount(17, catalog.Rooms);
        Assert.AreEqual(new ConstructionRoomDefinition(new ConstructionRoomKey("Parlour"), new ConstructionRoomTemplate("Parlour", 232, 639), 1, 1000),
            catalog.Rooms.Single(room => room.Key == new ConstructionRoomKey("Parlour")));
        Assert.HasCount(22, catalog.Hotspots);
        var rugs = catalog.Hotspots.Single(hotspot => hotspot.RoomKey == new ConstructionRoomKey("Parlour") && hotspot.Key == "Rug");
        Assert.AreEqual(new ConstructionFurnitureGroup("Rug"), rugs.FurnitureGroup);
        CollectionAssert.AreEqual(new[] { 15413, 15414, 15415 }, rugs.MarkerIds().ToArray());
        Assert.HasCount(73, catalog.Furniture);
        var rug = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("BrownRug"));
        Assert.AreEqual((13588, 13589, 13590), (rug.RugCornerObjectId, rug.CompanionObjectId, rug.ObjectId));
        CollectionAssert.AreEqual(new[] { 8510, 8512, 8514 }, catalog.Furniture.Where(recipe => recipe.HotspotGroup == new ConstructionFurnitureGroup("Bookcase"))
            .OrderBy(recipe => recipe.RequiredLevel).Select(recipe => recipe.FlatpackItemId).ToArray());
        var lathe = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("WorkbenchWithLathe"));
        Assert.AreEqual((new ConstructionFurnitureGroup("Workbench"), 13708, 8379, 77, 2353, 1, new ConstructionFurnitureKey("WorkbenchWithVice")),
            (lathe.HotspotGroup, lathe.ObjectId, lathe.PreviewItemId, lathe.RequiredLevel, lathe.Ingredients[1].ItemId, lathe.Ingredients[1].Count, lathe.PredecessorKey));
        var chair = catalog.Furniture.Single(chair => chair.Key == ConstructionFurnitureKey.CrudeWoodenChair);
        Assert.AreEqual((1, 960, 2, 2, 2347, 8794, 66d),
            (chair.RequiredLevel, chair.Ingredients.Single().ItemId, chair.Ingredients.Single().Count, chair.NailCount, chair.HammerItemId, chair.SawItemId, chair.BaseExperience));
        CollectionAssert.AreEqual(new[] { 1539, 4820, 4821, 4822, 4823, 4824 }, chair.NailItemIds.ToArray());
        Assert.AreEqual(7742, catalog.KitchenContent.BeerGlassItemId);
        Assert.AreEqual(7754, catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("ChefsDelightBarrel")).Content!.BarrelDrinkId);
        Assert.AreEqual(52, catalog.KitchenContent.Tea.BrewingExperience);
        CollectionAssert.AreEqual(new[]
        {
            7688, 7690, 7691, 7692, 7694, 7696, 7698, 7700, 7702, 7704, 7706, 7708, 7710, 7712, 7714,
            7716, 7718, 7720, 7722, 7724, 7726, 7728, 7730, 7731, 7732, 7733, 7734, 7735, 7736, 7737,
            7738, 7740, 7742, 7744, 7746, 7748, 7752, 7754
        }, catalog.KitchenContent.ItemScriptIds.ToArray());
        foreach (var ordinaryItemId in new[] { 1923, 1925, 1927, 1933, 1944, 1957, 1985 })
            Assert.IsFalse(catalog.KitchenContent.ItemScriptIds.Contains(ordinaryItemId), $"Ordinary item {ordinaryItemId} must not receive the house-kitchen script.");
        var registrations = new List<(int ItemId, Type ScriptType)>();
        await foreach (var registration in new HouseKitchenItemScriptFactory(catalog).GetScripts())
            registrations.Add(registration);
        CollectionAssert.AreEqual(catalog.KitchenContent.ItemScriptIds.ToArray(), registrations.Select(entry => entry.ItemId).ToArray());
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
            Assert.IsTrue(catalog.KitchenContent.ItemScriptIds.Contains(addedDrinkId));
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
        var catalog = new ConstructionCatalog(provider.GetRequiredService<IServiceScopeFactory>());
        await catalog.LoadAsync();
        return catalog;
    }

    private sealed record ParlourRow(byte RequiredLevel, int CoinCost);
    private sealed record ChairRow(byte RequiredLevel, ushort PlankItemId, byte PlankCount, byte NailCount, ushort HammerItemId,
        ushort SawItemId, decimal Experience);
}

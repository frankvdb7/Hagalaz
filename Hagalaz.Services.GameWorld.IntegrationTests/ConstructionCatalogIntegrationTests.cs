using System.Text.Json;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        Assert.AreEqual(new ConstructionRoomDefinition("Parlour", "Parlour", 1, 1000, 232, 639),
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
        Assert.IsTrue(catalog.KitchenItemIds.Contains(7754));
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
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadCatalogAsync);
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
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadCatalogAsync);
        }
        finally
        {
            await context.SkillsConstructionProgression.ExecuteUpdateAsync(update => update.SetProperty(row => row.PlotWidthsJson, original));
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
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadCatalogAsync);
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
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadCatalogAsync);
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
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoadCatalogAsync);
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == furnitureKey)
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, original));
        }
    }

    [TestMethod]
    public async Task LoadAsync_UsesChangedBarrelOutputWithItsConfiguredDrinkEffect()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        var original = await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
            .Select(recipe => recipe.ContentJson).SingleAsync();
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(original)! with { BarrelDrinkId = 7740 };
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, JsonSerializer.Serialize(content)));

        try
        {
            var catalog = await LoadCatalogAsync();
            var barrel = catalog.Furniture.Single(recipe => recipe.Key == new ConstructionFurnitureKey("ChefsDelightBarrel"));
            Assert.AreEqual(7740, barrel.Content!.BarrelDrinkId);
            Assert.IsTrue(catalog.KitchenItemIds.Contains(7740));
            Assert.IsTrue(catalog.KitchenContent.Drinks.Any(drink => drink.ItemId == 7740));
        }
        finally
        {
            await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "ChefsDelightBarrel")
                .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, original));
        }
    }

    private static async Task<ConstructionCatalog> LoadCatalogAsync()
    {
        await using var provider = GameWorldTestDatabase.CreateServiceProvider(_database!,
            services => services.AddScoped<ConstructionDefinitionRepository>());
        var catalog = new ConstructionCatalog(provider.GetRequiredService<IServiceScopeFactory>());
        await catalog.LoadAsync();
        return catalog;
    }

    private sealed record ParlourRow(byte RequiredLevel, int CoinCost);
    private sealed record ChairRow(byte RequiredLevel, ushort PlankItemId, byte PlankCount, byte NailCount, ushort HammerItemId,
        ushort SawItemId, decimal Experience);
}

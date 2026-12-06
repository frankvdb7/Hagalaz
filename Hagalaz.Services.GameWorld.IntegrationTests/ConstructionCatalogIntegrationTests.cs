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
        await using var provider = GameWorldTestDatabase.CreateServiceProvider(_database!,
            services => services.AddScoped<ConstructionDefinitionRepository>());
        var catalog = new ConstructionCatalog(provider.GetRequiredService<IServiceScopeFactory>());

        await catalog.LoadAsync();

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
    }

    private sealed record ParlourRow(byte RequiredLevel, int CoinCost);
    private sealed record ChairRow(byte RequiredLevel, ushort PlankItemId, byte PlankCount, byte NailCount, ushort HammerItemId,
        ushort SawItemId, decimal Experience);
}

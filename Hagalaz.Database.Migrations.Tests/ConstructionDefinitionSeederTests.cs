using System.Text.Json;
using Hagalaz.Data;
using Hagalaz.Database.Migrations.Seeding;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ConstructionDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await SeedTestDatabase.StartAsync("hagalaz-construction-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_CreatesRoomChoicesAndFurnitureAndPreservesExistingDefinitions()
    {
        await using var context = SeedTestDatabase.CreateContext(_database ?? throw new InvalidOperationException("The MySQL test container was not initialized."));
        await context.Database.MigrateAsync("20261130173300_AddThievingDefinitions");
        CollectionAssert.AreEqual(new[] { "20261203222533_AddPlayerOwnedHousing" },
            (await context.Database.GetPendingMigrationsAsync()).ToArray());
        await context.Database.MigrateAsync();
        Assert.IsFalse(await context.SkillsConstructionFurniture.AnyAsync());
        Assert.IsFalse(await context.SkillsConstructionHotspots.AnyAsync());

        var seeder = new ConstructionDefinitionSeeder(context);
        await seeder.SeedAsync();
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Parlour")
            .ExecuteUpdateAsync(update => update
                .SetProperty(room => room.DisplayName, "My Parlour")
                .SetProperty(room => room.TemplateSourceX, 233)
                .SetProperty(room => room.TemplateSourceY, 638)
                .SetProperty(room => room.RequiredLevel, (byte)2)
                .SetProperty(room => room.CoinCost, 1050));
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "DungeonStairs")
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.DisplayName, (string?)null)
                .SetProperty(room => room.TemplateSourceX, (int?)null).SetProperty(room => room.TemplateSourceY, (int?)null));
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Oubliette")
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.RequiredLevel, (byte)66).SetProperty(room => room.CoinCost, 151000)
                .SetProperty(room => room.DisplayName, (string?)null)
                .SetProperty(room => room.TemplateSourceX, (int?)null).SetProperty(room => room.TemplateSourceY, (int?)null));
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "CrudeWoodenChair")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.NailItemIds, "1539")
                .SetProperty(recipe => recipe.ContentJson, "{\"supplyItemIds\":[7777],\"productCategory\":\"Custom\"}"));
        await context.SkillsConstructionFurniture.Where(recipe => recipe.FurnitureKey == "CarvedTeakDiningBench")
            .ExecuteUpdateAsync(update => update.SetProperty(recipe => recipe.ContentJson, "{\"SupplyItemIds\":[],\"localNote\":\"Keep\"}"));
        await context.SkillsConstructionKitchenContent.Where(content => content.Id == 1)
            .ExecuteUpdateAsync(update => update.SetProperty(content => content.ContentJson, "{\"BeerGlassItemId\":7700}"));
        await context.SkillsConstructionHotspots.Where(hotspot => hotspot.RoomKey == "Parlour" && hotspot.HotspotKey == "ChairEast")
            .ExecuteUpdateAsync(update => update.SetProperty(hotspot => hotspot.PrimaryMarkerId, 50000));
        context.ChangeTracker.Clear();
        await seeder.SeedAsync();

        var rooms = await context.SkillsConstructionRooms.AsNoTracking().ToDictionaryAsync(room => room.RoomKey);
        Assert.HasCount(23, rooms);
        Assert.AreEqual(("My Parlour", 233, 638, (byte)2, 1050),
            (rooms["Parlour"].DisplayName, rooms["Parlour"].TemplateSourceX, rooms["Parlour"].TemplateSourceY,
                rooms["Parlour"].RequiredLevel, rooms["Parlour"].CoinCost));
        foreach (var key in new[] { "DungeonCorridor", "DungeonJunction", "DungeonStairs" })
        {
            Assert.AreEqual((byte)70, rooms[key].RequiredLevel);
            Assert.AreEqual(7500, rooms[key].CoinCost);
        }

        Assert.AreEqual(("Dungeon stairs", 234, 635),
            (rooms["DungeonStairs"].DisplayName, rooms["DungeonStairs"].TemplateSourceX, rooms["DungeonStairs"].TemplateSourceY));
        Assert.AreEqual(10000, rooms["DungeonPit"].CoinCost);
        Assert.AreEqual((byte)75, rooms["TreasureRoom"].RequiredLevel);
        Assert.AreEqual(250000, rooms["TreasureRoom"].CoinCost);
        Assert.AreEqual(((byte)66, 151000, "Oubliette", 238, 635),
            (rooms["Oubliette"].RequiredLevel, rooms["Oubliette"].CoinCost, rooms["Oubliette"].DisplayName,
                rooms["Oubliette"].TemplateSourceX, rooms["Oubliette"].TemplateSourceY));
        var hotspots = await context.SkillsConstructionHotspots.AsNoTracking().ToDictionaryAsync(hotspot => (hotspot.RoomKey, hotspot.HotspotKey));
        Assert.HasCount(133, hotspots);
        Assert.AreEqual(50000, hotspots[("Parlour", "ChairEast")].PrimaryMarkerId);
        var rugHotspot = hotspots[("Parlour", "Rug")];
        Assert.AreEqual(("Rug", 15413, (int?)15414, (int?)15415),
            (rugHotspot.FurnitureGroup, rugHotspot.PrimaryMarkerId, rugHotspot.CompanionMarkerId, rugHotspot.CornerMarkerId));
        var bedroomRug = hotspots[("Bedroom", "Rug")];
        Assert.AreEqual(("Rug", 15264, (int?)15265, (int?)15266),
            (bedroomRug.FurnitureGroup, bedroomRug.PrimaryMarkerId, bedroomRug.CompanionMarkerId, bedroomRug.CornerMarkerId));
        Assert.AreEqual(("Curtain", 15263),
            (hotspots[("Bedroom", "Curtains")].FurnitureGroup, hotspots[("Bedroom", "Curtains")].PrimaryMarkerId));
        Assert.AreEqual(("Bed", 15260),
            (hotspots[("Bedroom", "Bed")].FurnitureGroup, hotspots[("Bedroom", "Bed")].PrimaryMarkerId));

        var chairs = await context.SkillsConstructionFurniture.AsNoTracking().Include(recipe => recipe.Ingredients).ToListAsync();
        Assert.HasCount(394, chairs);
        using (var benchContent = JsonDocument.Parse(chairs.Single(recipe => recipe.FurnitureKey == "CarvedTeakDiningBench").ContentJson))
        {
            Assert.AreEqual(13694, benchContent.RootElement.GetProperty("ThroneRoomBenchObjectId").GetInt32());
            Assert.AreEqual("Keep", benchContent.RootElement.GetProperty("localNote").GetString());
        }
        var gildedBed = chairs.Single(recipe => recipe.FurnitureKey == "GildedFourPosterBed");
        Assert.AreEqual((13154, (ushort)8037, (ushort)8588, (byte)60, 1330m),
            (gildedBed.PlacedObjectId, gildedBed.PreviewItemId, gildedBed.FlatpackItemId, gildedBed.RequiredLevel, gildedBed.Experience));
        CollectionAssert.AreEqual(new[] { (8782, 5), (8790, 2), (8784, 2) },
            gildedBed.Ingredients.OrderBy(row => row.Order).Select(row => ((int)row.ItemId, (int)row.Count)).ToArray());
        var chair = chairs.Single(chair => chair.FurnitureKey == "CrudeWoodenChair");
        Assert.AreEqual("CrudeWoodenChair", chair.FurnitureKey);
        Assert.AreEqual((byte)1, chair.RequiredLevel);
        Assert.AreEqual((ushort)960, chair.Ingredients.Single().ItemId);
        Assert.AreEqual((byte)2, chair.Ingredients.Single().Count);
        Assert.AreEqual((byte)2, chair.NailCount);
        Assert.AreEqual("1539", chair.NailItemIds);
        using (var furnitureContent = JsonDocument.Parse(chair.ContentJson))
        {
            CollectionAssert.AreEqual(new[] { 7777 }, furnitureContent.RootElement.GetProperty("supplyItemIds").EnumerateArray()
                .Select(item => item.GetInt32()).ToArray());
            Assert.AreEqual("Custom", furnitureContent.RootElement.GetProperty("productCategory").GetString());
        }
        using (var kitchenContent = JsonDocument.Parse(await context.SkillsConstructionKitchenContent.Select(content => content.ContentJson).SingleAsync()))
            Assert.AreEqual(7700, kitchenContent.RootElement.GetProperty("BeerGlassItemId").GetInt32());
        Assert.AreEqual(66m, chair.Experience);
        Assert.AreEqual((ushort)8496, chair.FlatpackItemId);
        var mahogany = chairs.Single(chair => chair.FurnitureKey == "MahoganyArmchair");
        Assert.AreEqual((13587, (ushort)8315, (byte)50, (ushort)8782, (byte)0, 280m),
            (mahogany.PlacedObjectId, mahogany.PreviewItemId, mahogany.RequiredLevel, mahogany.Ingredients.Single().ItemId, mahogany.NailCount, mahogany.Experience));
        var teakTable = chairs.Single(recipe => recipe.FurnitureKey == "TeakKitchenTable");
        Assert.AreEqual((13579, (ushort)8248, (ushort)8532), (teakTable.PlacedObjectId, teakTable.PreviewItemId, teakTable.FlatpackItemId));
        var firepit = chairs.Single(recipe => recipe.FurnitureKey == "Firepit");
        Assert.AreEqual(((ushort)2353, (byte)1, (ushort)1761, (byte)2),
            (firepit.Ingredients.Single(row => row.Order == 0).ItemId, firepit.Ingredients.Single(row => row.Order == 0).Count,
             firepit.Ingredients.Single(row => row.Order == 1).ItemId, firepit.Ingredients.Single(row => row.Order == 1).Count));
        var teakShelves = chairs.Single(recipe => recipe.FurnitureKey == "TeakShelves2");
        Assert.AreEqual((13551, 13558, (ushort)8784, (byte)2),
            (teakShelves.PlacedObjectId, teakShelves.CompanionObjectId, teakShelves.Ingredients.Single(row => row.Order == 2).ItemId, teakShelves.Ingredients.Single(row => row.Order == 2).Count));
        var barrel = chairs.Single(recipe => recipe.FurnitureKey == "ChefsDelightBarrel");
        Assert.AreEqual(((byte)54, (ushort)5755, (ushort)2353, (ushort)8526),
            (barrel.RequiredCookingLevel, barrel.Ingredients.Single(row => row.Order == 1).ItemId, barrel.Ingredients.Single(row => row.Order == 2).ItemId, barrel.FlatpackItemId));
        var opulentTable = chairs.Single(recipe => recipe.FurnitureKey == "OpulentDiningTable");
        CollectionAssert.AreEqual(new[] { (8782, 6), (8790, 4), (8784, 4), (8786, 2) },
            opulentTable.Ingredients.OrderBy(row => row.Order).Select(row => ((int)row.ItemId, (int)row.Count)).ToArray());
        var opulentRug = chairs.Single(recipe => recipe.FurnitureKey == "OpulentRug");
        Assert.AreEqual((13596, 13595, (byte)65, 360m),
            (opulentRug.PlacedObjectId, opulentRug.CompanionObjectId, opulentRug.RequiredLevel, opulentRug.Experience));
        CollectionAssert.AreEqual(new[] { (8790, 4), (8784, 1) },
            opulentRug.Ingredients.OrderBy(row => row.Order).Select(row => ((int)row.ItemId, (int)row.Count)).ToArray());
        var workbenches = chairs.Where(row => row.HotspotGroup == "Workbench").OrderBy(row => row.RequiredLevel).ToArray();
        CollectionAssert.AreEqual(new[] { 13704, 13705, 13706, 13707, 13708 }, workbenches.Select(row => row.PlacedObjectId).ToArray());
        CollectionAssert.AreEqual(new string?[] { null, null, null, "SteelFramedWorkbench", "WorkbenchWithVice" },
            workbenches.Select(row => row.PredecessorKey).ToArray());
        CollectionAssert.AreEqual(new byte[] { 20, 40, 60, 80, 99 }, workbenches.Select(row => row.FlatpackLevelLimit).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0, 0, 4, 1, 1 }, workbenches.Select(row => row.Ingredients.SingleOrDefault(ingredient => ingredient.Order == 1)?.Count ?? (byte)0).ToArray());
    }
}

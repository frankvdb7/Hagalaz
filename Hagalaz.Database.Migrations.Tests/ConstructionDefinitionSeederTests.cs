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
    public async Task Seed_CreatesAllRoomChoicesAndBaselineChairAndPreservesExistingDefinitions()
    {
        await using var context = SeedTestDatabase.CreateContext(_database ?? throw new InvalidOperationException("The MySQL test container was not initialized."));
        await context.Database.MigrateAsync();

        var seeder = new ConstructionDefinitionSeeder(context);
        await seeder.SeedAsync();
        await context.SkillsConstructionRooms.Where(room => room.RoomKey == "Parlour")
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.CoinCost, 1050));
        context.ChangeTracker.Clear();
        await seeder.SeedAsync();

        var rooms = await context.SkillsConstructionRooms.AsNoTracking().ToDictionaryAsync(room => room.RoomKey);
        Assert.HasCount(23, rooms);
        Assert.AreEqual(1050, rooms["Parlour"].CoinCost);
        foreach (var key in new[] { "DungeonCorridor", "DungeonJunction", "DungeonStairs" })
        {
            Assert.AreEqual((byte)70, rooms[key].RequiredLevel);
            Assert.AreEqual(7500, rooms[key].CoinCost);
        }

        Assert.AreEqual(10000, rooms["DungeonPit"].CoinCost);
        Assert.AreEqual((byte)75, rooms["TreasureRoom"].RequiredLevel);
        Assert.AreEqual(250000, rooms["TreasureRoom"].CoinCost);

        var chairs = await context.SkillsConstructionFurniture.AsNoTracking().ToListAsync();
        Assert.HasCount(7, chairs);
        var chair = chairs.Single(chair => chair.FurnitureKey == "CrudeWoodenChair");
        Assert.AreEqual("CrudeWoodenChair", chair.FurnitureKey);
        Assert.AreEqual((byte)1, chair.RequiredLevel);
        Assert.AreEqual((ushort)960, chair.PlankItemId);
        Assert.AreEqual((byte)2, chair.PlankCount);
        Assert.AreEqual((byte)2, chair.NailCount);
        Assert.AreEqual(66m, chair.Experience);
        var mahogany = chairs.Single(chair => chair.FurnitureKey == "MahoganyArmchair");
        Assert.AreEqual((13587, (ushort)8315, (byte)50, (ushort)8782, (byte)0, 280m),
            (mahogany.PlacedObjectId, mahogany.PreviewItemId, mahogany.RequiredLevel, mahogany.PlankItemId, mahogany.NailCount, mahogany.Experience));
    }
}

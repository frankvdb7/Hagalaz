using Hagalaz.Data;
using Hagalaz.Database.Migrations.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ThievingDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await SeedTestDatabase.StartAsync("hagalaz-thieving-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.SkillsThievingPickpocketNpcs.ExecuteDeleteAsync();
        await context.SkillsThievingPickpocketDefinitions.ExecuteDeleteAsync();
        await context.SkillsThievingStallGameObjects.ExecuteDeleteAsync();
        await context.SkillsThievingStallDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_CreatesEveryCurrentDefinitionAndMappingOnlyOnce()
    {
        await SeedAsync();
        await SeedAsync();

        await using var context = CreateContext();
        Assert.HasCount(18, await context.SkillsThievingPickpocketDefinitions.AsNoTracking().ToListAsync());
        Assert.HasCount(104, await context.SkillsThievingPickpocketNpcs.AsNoTracking().ToListAsync());
        Assert.HasCount(23, await context.SkillsThievingStallDefinitions.AsNoTracking().ToListAsync());
        Assert.HasCount(13, await context.SkillsThievingStallGameObjects.AsNoTracking().ToListAsync());
    }

    [TestMethod]
    [Timeout(180000)]
    [DataRow((ushort)1, (byte)1, 8.0, (byte)10, (byte)11, (byte)1, 1)]
    [DataRow((ushort)13195, (byte)70, 150.0, (byte)60, byte.MaxValue, byte.MaxValue, 15)]
    [DataRow((ushort)2126, (byte)90, 556.5, (byte)10, byte.MaxValue, byte.MaxValue, 18)]
    public async Task Seed_StoresPickpocketValuesAndMappings(ushort npcId, byte requiredLevel, double experience, byte failureDamage, byte extraThieving, byte extraAgility, int definitionId)
    {
        await SeedAsync();

        await using var context = CreateContext();
        var mapping = await context.SkillsThievingPickpocketNpcs.AsNoTracking().SingleAsync(row => row.NpcId == npcId);
        var definition = await context.SkillsThievingPickpocketDefinitions.AsNoTracking().SingleAsync(row => row.DefinitionId == definitionId);
        Assert.AreEqual(definitionId, mapping.DefinitionId);
        Assert.AreEqual(requiredLevel, definition.RequiredLevel);
        Assert.AreEqual((decimal)experience, definition.Experience);
        Assert.AreEqual(failureDamage, definition.FailureDamage);
        Assert.AreEqual(extraThieving, definition.ExtraLootThievingLevel);
        Assert.AreEqual(extraAgility, definition.ExtraLootAgilityLevel);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_PreservesMappedAndUnmappedStallDefinitions()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var vegetable = await context.SkillsThievingStallDefinitions.AsNoTracking()
            .Include(definition => definition.GameObjects).SingleAsync(definition => definition.DefinitionId == 1);
        Assert.AreEqual((byte)2, vegetable.RequiredLevel);
        Assert.AreEqual(10.0m, vegetable.Experience);
        Assert.AreEqual(2, vegetable.RespawnTicks);
        Assert.AreEqual((short)-1, vegetable.NpcOwnerId);
        Assert.AreEqual(634, vegetable.EmptyGameObjectId);
        CollectionAssert.AreEqual(new[] { 4706, 4708 }, vegetable.GameObjects.Select(row => row.GameObjectId).Order().ToArray());

        var unmappedSeedStall = await context.SkillsThievingStallDefinitions.AsNoTracking()
            .Include(definition => definition.GameObjects).SingleAsync(definition => definition.DefinitionId == 10);
        Assert.AreEqual(2047, unmappedSeedStall.EmptyGameObjectId);
        Assert.IsEmpty(unmappedSeedStall.GameObjects);

        var goldChestMapping = await context.SkillsThievingStallGameObjects.AsNoTracking().SingleAsync(row => row.GameObjectId == 59731);
        var goldChest = await context.SkillsThievingStallDefinitions.AsNoTracking().SingleAsync(row => row.DefinitionId == goldChestMapping.DefinitionId);
        Assert.AreEqual((byte)80, goldChest.RequiredLevel);
        Assert.AreEqual(130.0m, goldChest.Experience);
        Assert.AreEqual(-1, goldChest.EmptyGameObjectId);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_DoesNotOverwriteAnExistingDefinition()
    {
        await SeedAsync();
        await using (var context = CreateContext())
        {
            await context.SkillsThievingPickpocketDefinitions.Where(row => row.DefinitionId == 1)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Experience, 99m));
        }

        await SeedAsync();

        await using var verify = CreateContext();
        Assert.AreEqual(99m, (await verify.SkillsThievingPickpocketDefinitions.AsNoTracking().SingleAsync(row => row.DefinitionId == 1)).Experience);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new ThievingDefinitionSeeder(context, NullLogger<ThievingDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

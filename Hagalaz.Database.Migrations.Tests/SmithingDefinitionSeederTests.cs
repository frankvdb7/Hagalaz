using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SmithingDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await SeedTestDatabase.StartAsync("hagalaz-smithing-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.SkillsSmithingBarDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_CreatesEveryCurrentBarOreAndForgingSlotOnce()
    {
        await SeedAsync();
        await SeedAsync();

        await using var context = CreateContext();
        var bars = await context.SkillsSmithingBarDefinitions.AsNoTracking().OrderBy(bar => bar.DisplayOrder).ToListAsync();
        Assert.HasCount(13, bars);
        Assert.HasCount(18, await context.SkillsSmithingOreRequirements.AsNoTracking().ToListAsync());
        Assert.HasCount(116, await context.SkillsSmithingForgingOptions.AsNoTracking().ToListAsync());
        CollectionAssert.AreEqual(
            new ushort[] { 2349, 9467, 2351, 2355, 2353, 2357, 2359, 2361, 2363, 21783, 21784, 21785, 21786 },
            bars.Select(bar => bar.BarId).ToArray());
    }

    [TestMethod]
    [Timeout(180000)]
    [DataRow((ushort)2349, (byte)1, 6.2, 12.5, "436:1,438:1", 29)]
    [DataRow((ushort)2351, (byte)15, 12.5, 25.0, "440:1", 29)]
    [DataRow((ushort)2353, (byte)30, 17.5, 37.0, "440:1,453:2", 29)]
    [DataRow((ushort)2359, (byte)50, 30.0, 50.0, "447:1,453:4", 29)]
    [DataRow((ushort)2361, (byte)70, 37.5, 62.0, "449:1,453:6", 0)]
    [DataRow((ushort)2363, (byte)85, 50.0, 75.0, "451:1,453:8", 0)]
    [DataRow((ushort)21783, (byte)80, 50.0, 0.0, "21779:1", 0)]
    public async Task Seed_StoresRepresentativeSmeltingAndForgingValues(
        ushort barId, byte requiredLevel, double smeltingExperience, double forgingExperience, string ores, int forgingOptionCount)
    {
        await SeedAsync();

        await using var context = CreateContext();
        var definition = await context.SkillsSmithingBarDefinitions.AsNoTracking().SingleAsync(bar => bar.BarId == barId);
        Assert.AreEqual(requiredLevel, definition.RequiredSmithingLevel);
        Assert.AreEqual((decimal)smeltingExperience, definition.SmeltingExperience);
        Assert.AreEqual((decimal)forgingExperience, definition.ForgingExperience);

        var actualOres = await context.SkillsSmithingOreRequirements.AsNoTracking().Where(ore => ore.BarId == barId)
            .OrderBy(ore => ore.Position).Select(ore => $"{ore.OreId}:{ore.OreCount}").ToListAsync();
        Assert.AreEqual(ores, string.Join(',', actualOres));
        Assert.AreEqual(forgingOptionCount, await context.SkillsSmithingForgingOptions.AsNoTracking().CountAsync(option => option.BarId == barId));
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_PreservesPopulatedAndEmptyForgingSlotPositions()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var options = await context.SkillsSmithingForgingOptions.AsNoTracking().Where(option => option.BarId == 2349)
            .OrderBy(option => option.Position).ToListAsync();

        Assert.AreEqual(29, options.Count);
        Assert.AreEqual((byte)8, options[8].Position);
        Assert.AreEqual((ushort)1794, options[8].ProductId);
        Assert.AreEqual((byte)9, options[9].Position);
        Assert.IsNull(options[9].ProductId);
        Assert.AreEqual((byte)10, options[10].Position);
        Assert.IsNull(options[10].ProductId);
        Assert.AreEqual((byte)11, options[11].Position);
        Assert.AreEqual((ushort)39, options[11].ProductId);
        Assert.AreEqual((ushort)15, options[11].ProductCount);
        Assert.AreEqual((byte)18, options[18].Position);
        Assert.IsNull(options[18].ProductId);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_DoesNotOverwriteAnExistingBarDefinition()
    {
        await SeedAsync();
        await using (var context = CreateContext())
        {
            await context.SkillsSmithingBarDefinitions.Where(bar => bar.BarId == 2349)
                .ExecuteUpdateAsync(update => update.SetProperty(bar => bar.SmeltingExperience, 99m));
        }

        await SeedAsync();

        await using var verify = CreateContext();
        Assert.AreEqual(99m, (await verify.SkillsSmithingBarDefinitions.AsNoTracking().SingleAsync(bar => bar.BarId == 2349)).SmeltingExperience);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new SmithingDefinitionSeeder(context, NullLogger<SmithingDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

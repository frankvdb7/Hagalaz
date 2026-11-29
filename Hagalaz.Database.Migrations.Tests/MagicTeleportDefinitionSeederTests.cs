using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MagicTeleportDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await SeedTestDatabase.StartAsync("hagalaz-magic-teleport-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.SkillsMagicTeleportDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_PersistsAllThreeBooksAndTheExistingOverlappingKeys()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var definitions = await context.SkillsMagicTeleportDefinitions.AsNoTracking().ToListAsync();
        Assert.AreEqual(26, definitions.Count);
        Assert.AreEqual(8, definitions.Count(definition => definition.SpellBook == SkillsMagicTeleportBook.StandartBook));
        Assert.AreEqual(8, definitions.Count(definition => definition.SpellBook == SkillsMagicTeleportBook.AncientBook));
        Assert.AreEqual(10, definitions.Count(definition => definition.SpellBook == SkillsMagicTeleportBook.LunarBook));
        Assert.AreEqual(3, definitions.Count(definition => definition.ButtonId == 40));

        var camelot = definitions.Single(definition => definition.SpellBook == SkillsMagicTeleportBook.StandartBook && definition.ButtonId == 51);
        Assert.AreEqual((ushort)2757, camelot.CoordX);
        Assert.AreEqual((ushort)3478, camelot.CoordY);
        Assert.AreEqual((byte)45, camelot.RequiredLevel);
        Assert.AreEqual(55.5m, camelot.Experience);
        Assert.AreEqual("563,556", camelot.RequiredRunes);
        Assert.AreEqual("1,5", camelot.RequiredRunesCount);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_AddsEachCompositeKeyOnceAndPreservesExistingValues()
    {
        await using (var context = CreateContext())
        {
            context.SkillsMagicTeleportDefinitions.Add(new SkillsMagicTeleportDefinition
            {
                ButtonId = 40,
                SpellBook = SkillsMagicTeleportBook.AncientBook,
                CoordX = 1111,
                CoordY = 2222,
                CoordZ = 0,
                Distance = 1,
                RequiredLevel = 1,
                Experience = 999m,
                RequiredRunes = "563",
                RequiredRunesCount = "1"
            });
            await context.SaveChangesAsync();
        }

        await SeedAsync();
        await SeedAsync();

        await using var verify = CreateContext();
        Assert.AreEqual(26, await verify.SkillsMagicTeleportDefinitions.CountAsync());
        var preserved = await verify.SkillsMagicTeleportDefinitions.AsNoTracking()
            .SingleAsync(definition => definition.SpellBook == SkillsMagicTeleportBook.AncientBook && definition.ButtonId == 40);
        Assert.AreEqual((ushort)1111, preserved.CoordX);
        Assert.AreEqual(999m, preserved.Experience);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new MagicTeleportDefinitionSeeder(context, NullLogger<MagicTeleportDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

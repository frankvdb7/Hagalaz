using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MagicMiscSpellDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await SeedTestDatabase.StartAsync("hagalaz-magic-misc-spell-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.SkillsMagicMiscSpellDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    [DataRow("BonesToBananas", (byte)15, 25.0, "557,555,561", "2,2,1")]
    [DataRow("BonesToPeaches", (byte)60, 35.5, "561,555,557", "2,4,4")]
    [DataRow("LowLevelAlchemy", (byte)21, 31.0, "554,561", "3,1")]
    [DataRow("HighLevelAlchemy", (byte)55, 65.0, "554,561", "5,1")]
    [DataRow("EnchantSapphire", (byte)7, 17.5, "564,555", "1,1")]
    [DataRow("EnchantEmerald", (byte)27, 37.0, "564,556", "1,3")]
    [DataRow("EnchantRuby", (byte)49, 59.0, "564,554", "1,5")]
    [DataRow("EnchantDiamond", (byte)57, 67.0, "564,557", "1,10")]
    [DataRow("EnchantDragonstone", (byte)68, 78.0, "564,555,557", "1,15,15")]
    [DataRow("EnchantOnyx", (byte)87, 97.0, "564,557,554", "1,20,20")]
    public async Task Seed_PersistsTheOriginalRequirementsAndExperience(string spellId, byte level, double experience, string runes, string runeCounts)
    {
        await SeedAsync();

        await using var context = CreateContext();
        var definition = await context.SkillsMagicMiscSpellDefinitions.AsNoTracking().SingleAsync(row => row.SpellId == spellId);
        Assert.AreEqual(level, definition.RequiredLevel);
        Assert.AreEqual((decimal)experience, definition.BaseExperience);
        Assert.AreEqual(runes, definition.RequiredRunes);
        Assert.AreEqual(runeCounts, definition.RequiredRuneCounts);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_AddsEveryDefinitionOnceAndDoesNotOverwriteExistingValues()
    {
        await using (var context = CreateContext())
        {
            context.SkillsMagicMiscSpellDefinitions.Add(new SkillsMagicMiscSpellDefinition
            {
                SpellId = "LowLevelAlchemy", RequiredLevel = 1, BaseExperience = 999m, RequiredRunes = "554", RequiredRuneCounts = "1"
            });
            await context.SaveChangesAsync();
        }

        await SeedAsync();
        await SeedAsync();

        await using var verify = CreateContext();
        Assert.AreEqual(10, await verify.SkillsMagicMiscSpellDefinitions.CountAsync());
        var preserved = await verify.SkillsMagicMiscSpellDefinitions.AsNoTracking().SingleAsync(row => row.SpellId == "LowLevelAlchemy");
        Assert.AreEqual((byte)1, preserved.RequiredLevel);
        Assert.AreEqual(999m, preserved.BaseExperience);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new MagicMiscSpellDefinitionSeeder(context, NullLogger<MagicMiscSpellDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

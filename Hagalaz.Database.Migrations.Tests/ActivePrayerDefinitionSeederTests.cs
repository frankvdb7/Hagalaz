using Hagalaz.Data;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ActivePrayerDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) =>
        _database = await SeedTestDatabase.StartAsync("hagalaz-active-prayer-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.SkillsActivePrayerDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_CreatesAllStandardPrayersAndAncientCursesOnlyOnce()
    {
        await SeedAsync();
        await SeedAsync();

        await using var context = CreateContext();
        var rows = await context.SkillsActivePrayerDefinitions.AsNoTracking().ToListAsync();
        Assert.HasCount(50, rows);
        Assert.HasCount(30, rows.Where(row => row.PrayerBook == nameof(PrayerBook.StandardBook)).ToList());
        Assert.HasCount(20, rows.Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook)).ToList());
        var expectedDeactivations = ActivePrayerDefinitionSeeder.CreateDefinitions().Sum(d => d.Deactivations.Count);
        var actualDeactivations = await context.SkillsActivePrayerDeactivations.AsNoTracking().CountAsync();
        Assert.AreEqual(expectedDeactivations, actualDeactivations);
    }

    [TestMethod]
    [Timeout(180000)]
    [DataRow(nameof(PrayerBook.StandardBook), (byte)0, nameof(NormalPrayer.ThickSkin), (byte)1, 1200, (byte)0, "5,12,25,27,28,29")]
    [DataRow(nameof(PrayerBook.CursesBook), (byte)19, nameof(AncientCurses.Turmoil), (byte)95, 200, (byte)19, "1,2,3,4,10,11,12,13,14,15,16")]
    public async Task Seed_PreservesRepresentativeDefinitions(
        string book,
        byte slot,
        string expectedKey,
        byte expectedLevel,
        int expectedDrainMs,
        byte expectedBit,
        string expectedDeactivations)
    {
        await SeedAsync();

        var row = await SeedTestDatabase.WithContextAsync(
            _database!,
            context => context.SkillsActivePrayerDefinitions.AsNoTracking()
                .Include(definition => definition.Deactivations)
                .SingleAsync(definition => definition.PrayerBook == book && definition.SlotIndex == slot));

        Assert.AreEqual(expectedKey, row.PrayerKey);
        Assert.AreEqual(expectedLevel, row.RequiredLevel);
        Assert.AreEqual(expectedDrainMs, row.BaseDrainIntervalMs);
        Assert.AreEqual(expectedBit, row.ActivationBit);
        Assert.AreEqual(
            expectedDeactivations,
            string.Join(',', row.Deactivations.Select(deactivation => deactivation.DeactivatesSlotIndex).Order()));
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_DoesNotOverwriteOperatorEdits()
    {
        await SeedAsync();
        await SeedTestDatabase.WithContextAsync(
            _database!,
            context => context.SkillsActivePrayerDefinitions
                .Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 19)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.RequiredLevel, (byte)96)
                    .SetProperty(row => row.BaseDrainIntervalMs, 250)));

        await SeedAsync();

        var editedTurmoil = await SeedTestDatabase.WithContextAsync(
            _database!,
            context => context.SkillsActivePrayerDefinitions.AsNoTracking()
                .SingleAsync(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 19));
        Assert.AreEqual((byte)96, editedTurmoil.RequiredLevel);
        Assert.AreEqual(250, editedTurmoil.BaseDrainIntervalMs);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new ActivePrayerDefinitionSeeder(context, NullLogger<ActivePrayerDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

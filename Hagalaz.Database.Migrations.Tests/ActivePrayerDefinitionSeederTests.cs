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
    public async Task Seed_PreservesRepresentativeValuesAndDoesNotOverwriteOperatorEdits()
    {
        await SeedAsync();

        await using (var verify = CreateContext())
        {
            var thickSkin = await verify.SkillsActivePrayerDefinitions.AsNoTracking()
                .Include(row => row.Deactivations)
                .SingleAsync(row => row.PrayerBook == nameof(PrayerBook.StandardBook) && row.SlotIndex == 0);
            Assert.AreEqual(nameof(NormalPrayer.ThickSkin), thickSkin.PrayerKey);
            Assert.AreEqual((byte)1, thickSkin.RequiredLevel);
            Assert.AreEqual(1200, thickSkin.BaseDrainIntervalMs);
            Assert.AreEqual((byte)0, thickSkin.ActivationBit);
            CollectionAssert.AreEquivalent(new byte[] { 5, 12, 25, 27, 28, 29 }, thickSkin.Deactivations.Select(d => d.DeactivatesSlotIndex).ToArray());

            var turmoil = await verify.SkillsActivePrayerDefinitions.AsNoTracking()
                .Include(row => row.Deactivations)
                .SingleAsync(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 19);
            Assert.AreEqual(nameof(AncientCurses.Turmoil), turmoil.PrayerKey);
            Assert.AreEqual((byte)95, turmoil.RequiredLevel);
            Assert.AreEqual(200, turmoil.BaseDrainIntervalMs);
            Assert.AreEqual((byte)19, turmoil.ActivationBit);
            Assert.HasCount(11, turmoil.Deactivations);
        }

        await using (var edit = CreateContext())
        {
            await edit.SkillsActivePrayerDefinitions
                .Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 19)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.RequiredLevel, (byte)96)
                    .SetProperty(row => row.BaseDrainIntervalMs, 250));
        }

        await SeedAsync();

        await using var afterReseed = CreateContext();
        var editedTurmoil = await afterReseed.SkillsActivePrayerDefinitions.AsNoTracking()
            .SingleAsync(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 19);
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

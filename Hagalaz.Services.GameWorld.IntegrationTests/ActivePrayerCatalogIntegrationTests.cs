using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Services.GameWorld.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class ActivePrayerCatalogIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _database = await GameWorldTestDatabase.StartAsync("hagalaz-gameworld-active-prayer-test");
        await using var context = GameWorldTestDatabase.CreateContext(_database);
        await new ActivePrayerDefinitionSeeder(context, NullLogger<ActivePrayerDefinitionSeeder>.Instance).SeedAsync();
    }

    [ClassCleanup]
    public static Task CleanupAsync() => GameWorldTestDatabase.StopAsync(_database);

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_ResolvesSeededDefinitionsAfterProviderIsDisposed()
    {
        ActivePrayerCatalog catalog;
        await using (var provider = CreateServiceProvider())
        {
            catalog = new ActivePrayerCatalog(provider);
            await catalog.LoadAsync();
        }

        Assert.HasCount(30, catalog.StandardPrayers);
        Assert.HasCount(20, catalog.AncientCurses);

        var piety = catalog.GetDefinition(NormalPrayer.Piety);
        Assert.AreEqual(70, piety.RequiredLevel);
        Assert.AreEqual(150, piety.BaseDrainIntervalMs);
        Assert.AreEqual(26, piety.ActivationBit);
        Assert.Contains(0, piety.DeactivatesSlots);

        var soulSplit = catalog.GetDefinition(AncientCurses.SoulSplit);
        Assert.AreEqual(92, soulSplit.RequiredLevel);
        Assert.AreEqual(200, soulSplit.BaseDrainIntervalMs);
        Assert.AreEqual(18, soulSplit.ActivationBit);
        Assert.Contains(9, soulSplit.DeactivatesSlots);
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_RejectsInvalidPersistedDrainInterval()
    {
        await using (var context = GameWorldTestDatabase.CreateContext(_database!))
        {
            await context.SkillsActivePrayerDefinitions
                .Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 18)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.BaseDrainIntervalMs, 0));
        }

        try
        {
            await using var provider = CreateServiceProvider();
            var catalog = new ActivePrayerCatalog(provider);
            await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.LoadAsync());
        }
        finally
        {
            await using var context = GameWorldTestDatabase.CreateContext(_database!);
            await context.SkillsActivePrayerDefinitions
                .Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 18)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.BaseDrainIntervalMs, 200));
        }
    }

    private static ServiceProvider CreateServiceProvider() =>
        GameWorldTestDatabase.CreateServiceProvider(
            _database!,
            services => services.AddScoped<IActivePrayerDefinitionRepository, ActivePrayerDefinitionRepository>());
}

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
    public async Task LoadAsync_LoadsSeededCountsAndStandardPrayerAfterProviderIsDisposed()
    {
        var catalog = await LoadCatalogAsync();

        Assert.HasCount(30, catalog.StandardPrayers);
        Assert.HasCount(20, catalog.AncientCurses);

        var piety = catalog.GetDefinition(NormalPrayer.Piety);
        Assert.AreEqual(70, piety.RequiredLevel);
        Assert.AreEqual(150, piety.BaseDrainIntervalMs);
        Assert.AreEqual(26, piety.ActivationBit);
        Assert.Contains(0, piety.DeactivatesSlots);
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_ResolvesAncientCurseDefinitionAfterProviderIsDisposed()
    {
        var catalog = await LoadCatalogAsync();

        var soulSplit = catalog.GetDefinition(AncientCurses.SoulSplit);
        Assert.AreEqual(92, soulSplit.RequiredLevel);
        Assert.AreEqual(200, soulSplit.BaseDrainIntervalMs);
        Assert.AreEqual(18, soulSplit.ActivationBit);
        Assert.Contains(9, soulSplit.DeactivatesSlots);
    }

    [TestMethod]
    [Timeout(120000)]
    public Task LoadAsync_RejectsInvalidPersistedDrainInterval() =>
        GameWorldTestDatabase.WithTemporaryMutationAsync(
            _database!,
            context => UpdateSoulSplitDrainAsync(context, 0),
            context => UpdateSoulSplitDrainAsync(context, 200),
            () => Assert.ThrowsAsync<InvalidOperationException>(LoadCatalogAsync));

    private static Task<int> UpdateSoulSplitDrainAsync(Hagalaz.Data.HagalazDbContext context, int drainMs) =>
        context.SkillsActivePrayerDefinitions
            .Where(row => row.PrayerBook == nameof(PrayerBook.CursesBook) && row.SlotIndex == 18)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.BaseDrainIntervalMs, drainMs));

    private static Task<ActivePrayerCatalog> LoadCatalogAsync() =>
        GameWorldTestDatabase.LoadAfterDisposingProviderAsync(
            _database!,
            services => services.AddScoped<IActivePrayerDefinitionRepository, ActivePrayerDefinitionRepository>(),
            provider => new ActivePrayerCatalog(provider));
}

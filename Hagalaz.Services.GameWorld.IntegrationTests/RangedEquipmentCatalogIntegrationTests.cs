using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Services.GameWorld.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class RangedEquipmentCatalogIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _database = await GameWorldTestDatabase.StartAsync("hagalaz-gameworld-ranged-test");
        await using var context = GameWorldTestDatabase.CreateContext(_database);
        await new RangedEquipmentDefinitionSeeder(context, NullLogger<RangedEquipmentDefinitionSeeder>.Instance).SeedAsync();
    }

    [ClassCleanup]
    public static Task CleanupAsync() => GameWorldTestDatabase.StopAsync(_database);

    [TestMethod]
    [Timeout(120000)]
    public async Task BowCompatibility_ResolvesSeededArrowRulesAfterProviderIsDisposed()
    {
        var catalog = await LoadCatalogAsync();
        var magicShortbow = catalog.FindWeaponCompatibility(861);
        Assert.IsNotNull(magicShortbow);
        Assert.IsTrue(magicShortbow.IsCompatibleWith(catalog.FindAmmoDefinition(19152)!));
        Assert.IsFalse(magicShortbow.IsCompatibleWith(catalog.FindAmmoDefinition(11212)!));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task SelfAmmoProfile_IdentifiesCrystalBowInfiniteFamily()
    {
        var catalog = await LoadCatalogAsync();
        var crystalBow = catalog.FindWeaponCompatibility(4214);
        Assert.IsNotNull(crystalBow);
        Assert.IsTrue(crystalBow.UsesSelfAmmunition);
        Assert.AreEqual(RangedAmmoFamily.CrystalBowInfinite, crystalBow.SelfAmmoFamily);
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task AmmoCatalog_LoadsSeededCountsAndBoltActivationChance()
    {
        var catalog = await LoadCatalogAsync();
        Assert.AreEqual(0.15, catalog.FindAmmoDefinition(9242)!.ActivationChance);
        Assert.HasCount(56, catalog.FindAmmoByKind(RangedAmmoKind.Arrow));
        Assert.HasCount(79, catalog.FindAmmoByKind(RangedAmmoKind.Bolt));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_RejectsInvalidPersistedData()
    {
        await using (var context = GameWorldTestDatabase.CreateContext(_database!))
        {
            await context.CombatRangedAmmoDefinitions
                .Where(a => a.ItemId == 9242)
                .ExecuteUpdateAsync(update => update.SetProperty(a => a.ActivationChance, 1.5000m));
        }

        try
        {
            await using var provider = CreateServiceProvider();
            var catalog = new RangedEquipmentCatalog(provider);
            await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.LoadAsync());
        }
        finally
        {
            await using var context = GameWorldTestDatabase.CreateContext(_database!);
            await context.CombatRangedAmmoDefinitions
                .Where(a => a.ItemId == 9242)
                .ExecuteUpdateAsync(update => update.SetProperty(a => a.ActivationChance, 0.1500m));
        }
    }

    private static async Task<RangedEquipmentCatalog> LoadCatalogAsync()
    {
        await using var provider = CreateServiceProvider();
        var catalog = new RangedEquipmentCatalog(provider);
        Assert.IsNull(catalog.FindWeaponCompatibility(861));
        Assert.IsNull(catalog.FindAmmoDefinition(9242));
        await catalog.LoadAsync();
        return catalog;
    }

    private static ServiceProvider CreateServiceProvider() =>
        GameWorldTestDatabase.CreateServiceProvider(
            _database!,
            services => services.AddScoped<IRangedEquipmentDefinitionRepository, RangedEquipmentDefinitionRepository>());
}

using Hagalaz.Data;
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
        _database = new MySqlBuilder("mysql:8.4")
            .WithDatabase("hagalaz-gameworld-ranged-test")
            .WithUsername("root")
            .WithPassword("hagalaz-gameworld-ranged-test")
            .WithCommand("--character-set-server=utf8mb4", "--collation-server=utf8mb4_0900_ai_ci")
            .Build();
        await _database.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await new RangedEquipmentDefinitionSeeder(context, NullLogger<RangedEquipmentDefinitionSeeder>.Instance).SeedAsync();
    }

    [ClassCleanup]
    public static async Task CleanupAsync()
    {
        if (_database != null)
        {
            await _database.DisposeAsync();
        }
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_ServesSeededDefinitionsFromMemoryAfterProviderIsDisposed()
    {
        RangedEquipmentCatalog catalog;
        await using (var provider = CreateServiceProvider())
        {
            catalog = new RangedEquipmentCatalog(provider);
            Assert.IsNull(catalog.FindWeaponCompatibility(861));
            Assert.IsNull(catalog.FindAmmoDefinition(9242));
            await catalog.LoadAsync();
        }

        var magicShortbow = catalog.FindWeaponCompatibility(861);
        Assert.IsNotNull(magicShortbow);
        Assert.IsTrue(magicShortbow.IsCompatibleWith(catalog.FindAmmoDefinition(19152)!));
        Assert.IsFalse(magicShortbow.IsCompatibleWith(catalog.FindAmmoDefinition(11212)!));

        var crystalBow = catalog.FindWeaponCompatibility(4214);
        Assert.IsNotNull(crystalBow);
        Assert.IsTrue(crystalBow.UsesSelfAmmunition);
        Assert.AreEqual(RangedAmmoFamily.CrystalBowInfinite, crystalBow.SelfAmmoFamily);

        Assert.AreEqual(0.15, catalog.FindAmmoDefinition(9242)!.ActivationChance);
        Assert.HasCount(56, catalog.FindAmmoByKind(RangedAmmoKind.Arrow));
        Assert.HasCount(79, catalog.FindAmmoByKind(RangedAmmoKind.Bolt));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_RejectsInvalidPersistedData()
    {
        await using (var context = CreateContext())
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
            await using var context = CreateContext();
            await context.CombatRangedAmmoDefinitions
                .Where(a => a.ItemId == 9242)
                .ExecuteUpdateAsync(update => update.SetProperty(a => a.ActivationChance, 0.1500m));
        }
    }

    private static ServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddDbContext<HagalazDbContext>(options => options.UseMySQL(_database!.GetConnectionString()));
        services.AddScoped<IRangedEquipmentDefinitionRepository, RangedEquipmentDefinitionRepository>();
        return services.BuildServiceProvider();
    }

    private static HagalazDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<HagalazDbContext>().UseMySQL(_database!.GetConnectionString()).Options);
}

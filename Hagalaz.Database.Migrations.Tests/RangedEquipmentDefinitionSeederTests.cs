using Hagalaz.Data;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MySql;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
[DoNotParallelize]
public sealed class RangedEquipmentDefinitionSeederTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) =>
        _database = await SeedTestDatabase.StartAsync("hagalaz-ranged-seed-test");

    [ClassCleanup]
    public static Task CleanupAsync() => SeedTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await context.CombatRangedCompatibilityProfileWeapons.ExecuteDeleteAsync();
        await context.CombatRangedCompatibilityProfileExceptions.ExecuteDeleteAsync();
        await context.CombatRangedCompatibilityProfiles.ExecuteDeleteAsync();
        await context.CombatRangedAmmoDefinitions.ExecuteDeleteAsync();
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_CreatesEveryProfileWeaponExceptionAndAmmoOnlyOnce()
    {
        await SeedAsync();
        await SeedAsync();

        await using var context = CreateContext();
        Assert.HasCount(24, await context.CombatRangedCompatibilityProfiles.AsNoTracking().ToListAsync());
        Assert.HasCount(104, await context.CombatRangedCompatibilityProfileWeapons.AsNoTracking().ToListAsync());
        Assert.HasCount(23, await context.CombatRangedCompatibilityProfileExceptions.AsNoTracking().ToListAsync());
        Assert.HasCount(135, await context.CombatRangedAmmoDefinitions.AsNoTracking().ToListAsync());
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_PreservesRepresentativeCompatibilityAndProcValues()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var opal = await context.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 9236);
        var jade = await context.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 9237);
        var ruby = await context.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 9242);
        var onyx = await context.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 9245);
        var boltRack = await context.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 4740);

        Assert.AreEqual(0.0900m, opal.ActivationChance);
        Assert.AreEqual(0.0000m, jade.ActivationChance);
        Assert.AreEqual(0.1500m, ruby.ActivationChance);
        Assert.AreEqual(0.7000m, onyx.ActivationChance);
        Assert.AreEqual(0.2000m, boltRack.ActivationChance);

        var crystal = await context.CombatRangedCompatibilityProfiles.AsNoTracking()
            .Include(p => p.Weapons)
            .SingleAsync(p => p.Name == "bow_crystal_self_ammo");
        Assert.AreEqual((ushort)RangedAmmoFamily.CrystalBowInfinite, crystal.SelfAmmoFamily);
        Assert.HasCount(11, crystal.Weapons);
    }

    [TestMethod]
    [Timeout(180000)]
    public async Task Seed_DoesNotOverwriteExistingRows()
    {
        await SeedAsync();
        await using (var context = CreateContext())
        {
            await context.CombatRangedAmmoDefinitions
                .Where(a => a.ItemId == 9242)
                .ExecuteUpdateAsync(update => update.SetProperty(a => a.ActivationChance, 0.5000m));
        }

        await SeedAsync();

        await using var verify = CreateContext();
        var ruby = await verify.CombatRangedAmmoDefinitions.AsNoTracking().SingleAsync(a => a.ItemId == 9242);
        Assert.AreEqual(0.5000m, ruby.ActivationChance);
    }

    private static async Task SeedAsync()
    {
        await using var context = CreateContext();
        await new RangedEquipmentDefinitionSeeder(context, NullLogger<RangedEquipmentDefinitionSeeder>.Instance).SeedAsync();
    }

    private static HagalazDbContext CreateContext() => SeedTestDatabase.CreateContext(_database!);
}

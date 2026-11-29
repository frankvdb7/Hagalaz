using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MySql;

namespace Hagalaz.Services.GameWorld.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class SmithingServiceIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _database = new MySqlBuilder("mysql:8.4")
            .WithDatabase("hagalaz-gameworld-smithing-test")
            .WithUsername("root")
            .WithPassword("hagalaz-gameworld-smithing-test")
            .WithCommand("--character-set-server=utf8mb4", "--collation-server=utf8mb4_0900_ai_ci")
            .Build();
        await _database.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        context.SkillsSmithingBarDefinitions.Add(new SkillsSmithingBarDefinition
        {
            BarId = 60001,
            DisplayOrder = 2,
            RequiredSmithingLevel = 30,
            SmeltingExperience = 17.5m,
            ForgingExperience = 37m,
            OreRequirements =
            [
                new SkillsSmithingOreRequirement { BarId = 60001, Position = 1, OreId = 453, OreCount = 2 },
                new SkillsSmithingOreRequirement { BarId = 60001, Position = 0, OreId = 440, OreCount = 1 }
            ],
            ForgingOptions =
            [
                new SkillsSmithingForgingOption { BarId = 60001, Position = 1, ProductId = null, ProductCount = 0 },
                new SkillsSmithingForgingOption { BarId = 60001, Position = 0, ProductId = 1207, ProductCount = 1, RequiredSmithingLevel = 30, RequiredBarCount = 1 }
            ]
        });
        context.SkillsSmithingBarDefinitions.Add(new SkillsSmithingBarDefinition
        {
            BarId = 60002,
            DisplayOrder = 1,
            RequiredSmithingLevel = 1,
            SmeltingExperience = 8m,
            ForgingExperience = 17m,
            OreRequirements = [new SkillsSmithingOreRequirement { BarId = 60002, Position = 0, OreId = 668, OreCount = 1 }],
            ForgingOptions = []
        });
        await context.SaveChangesAsync();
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
    public void LookupsBeforeLoadAreEmpty()
    {
        using var provider = CreateServiceProvider();
        var service = new SmithingService(provider);

        Assert.IsNull(service.FindByBarId(60001));
        Assert.IsEmpty(service.FindAll());
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsyncServesOrderedDefinitionsFromMemoryAfterTheProviderIsDisposed()
    {
        SmithingService service;
        using (var provider = CreateServiceProvider())
        {
            service = new SmithingService(provider);
            await service.LoadAsync();
        }

        var definition = service.FindByBarId(60001);
        Assert.IsNotNull(definition);
        Assert.AreEqual(30, definition.RequiredSmithingLevel);
        Assert.AreEqual(17.5, definition.SmeltingExperience);
        Assert.AreEqual(37.0, definition.ForgingExperience);
        Assert.AreEqual(2, definition.RequiredOres.Count);
        Assert.AreEqual(440, definition.RequiredOres[0].Id);
        Assert.AreEqual(1, definition.RequiredOres[0].Count);
        Assert.AreEqual(453, definition.RequiredOres[1].Id);
        Assert.AreEqual(2, definition.RequiredOres[1].Count);
        Assert.AreEqual(2, definition.ForgingOptions.Count);
        Assert.AreEqual(0, definition.ForgingOptions[0].Position);
        Assert.AreEqual(1207, definition.ForgingOptions[0].Product.Id);
        Assert.AreEqual(30, definition.ForgingOptions[0].RequiredSmithingLevel);
        Assert.AreEqual(1, definition.ForgingOptions[0].RequiredBarCount);
        Assert.AreEqual(1, definition.ForgingOptions[1].Position);
        Assert.AreEqual(0, definition.ForgingOptions[1].Product.Id);
        Assert.AreEqual(0, definition.ForgingOptions[1].Product.Count);
        Assert.AreEqual(2, service.FindAll().Count);
        Assert.AreEqual(60002, service.FindAll()[0].BarId);
        Assert.AreEqual(60001, service.FindAll()[1].BarId);
        Assert.IsNull(service.FindByBarId(60003));
        Assert.AreSame(definition, service.FindAll()[1]);
    }

    private static ServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddDbContext<HagalazDbContext>(options => options.UseMySQL(_database!.GetConnectionString()));
        services.AddScoped<ISmithingDefinitionRepository, SmithingDefinitionRepository>();
        return services.BuildServiceProvider();
    }

    private static HagalazDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<HagalazDbContext>().UseMySQL(_database!.GetConnectionString()).Options);
}

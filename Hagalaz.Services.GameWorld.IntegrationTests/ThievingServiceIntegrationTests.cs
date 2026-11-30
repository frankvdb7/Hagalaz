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
public sealed class ThievingServiceIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _)
    {
        _database = new MySqlBuilder("mysql:8.4")
            .WithDatabase("hagalaz-gameworld-thieving-test")
            .WithUsername("root")
            .WithPassword("hagalaz-gameworld-thieving-test")
            .WithCommand("--character-set-server=utf8mb4", "--collation-server=utf8mb4_0900_ai_ci")
            .Build();
        await _database.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        context.SkillsThievingPickpocketDefinitions.Add(new SkillsThievingPickpocketDefinition
        {
            DefinitionId = 1,
            RequiredLevel = 1,
            Experience = 8m,
            FailureDamage = 10,
            ExtraLootThievingLevel = 11,
            ExtraLootAgilityLevel = 1,
            Npcs =
            [
                new SkillsThievingPickpocketNpc { DefinitionId = 1, NpcId = 1 },
                new SkillsThievingPickpocketNpc { DefinitionId = 1, NpcId = 170 }
            ]
        });
        context.SkillsThievingPickpocketDefinitions.Add(new SkillsThievingPickpocketDefinition
        {
            DefinitionId = 18,
            RequiredLevel = 90,
            Experience = 556.5m,
            FailureDamage = 10,
            ExtraLootThievingLevel = byte.MaxValue,
            ExtraLootAgilityLevel = byte.MaxValue,
            Npcs = [new SkillsThievingPickpocketNpc { DefinitionId = 18, NpcId = 2126 }]
        });
        context.SkillsThievingStallDefinitions.Add(new SkillsThievingStallDefinition
        {
            DefinitionId = 1,
            RequiredLevel = 2,
            Experience = 10m,
            RespawnTicks = 2,
            NpcOwnerId = -1,
            EmptyGameObjectId = 634,
            GameObjects =
            [
                new SkillsThievingStallGameObject { DefinitionId = 1, GameObjectId = 4706 },
                new SkillsThievingStallGameObject { DefinitionId = 1, GameObjectId = 4708 }
            ]
        });
        context.SkillsThievingStallDefinitions.Add(new SkillsThievingStallDefinition
        {
            DefinitionId = 23,
            RequiredLevel = 80,
            Experience = 130m,
            RespawnTicks = 5,
            NpcOwnerId = -1,
            EmptyGameObjectId = -1,
            GameObjects = [new SkillsThievingStallGameObject { DefinitionId = 23, GameObjectId = 59731 }]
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
    public async Task LoadAsyncServesPickpocketAndStallDefinitionsByEveryMappedIdFromMemory()
    {
        ThievingService service;
        await using (var provider = CreateServiceProvider())
        {
            service = new ThievingService(provider);
            Assert.IsNull(service.FindPickpocketByNpcId(1));
            Assert.IsNull(service.FindStallByGameObjectId(4706));
            await service.LoadAsync();
        }

        var man = service.FindPickpocketByNpcId(1);
        Assert.IsNotNull(man);
        Assert.AreEqual(1, man.RequiredLevel);
        Assert.AreEqual(8.0, man.Experience);
        Assert.AreEqual(10, man.FailureDamage);
        Assert.AreEqual(11, man.ExtraLootThievingLevel);
        Assert.AreEqual(1, man.ExtraLootAgilityLevel);
        Assert.AreEqual(man with { NpcId = 170 }, service.FindPickpocketByNpcId(170));

        var dwarfTrader = service.FindPickpocketByNpcId(2126);
        Assert.IsNotNull(dwarfTrader);
        Assert.AreEqual(90, dwarfTrader.RequiredLevel);
        Assert.AreEqual(556.5, dwarfTrader.Experience);
        Assert.AreEqual(byte.MaxValue, dwarfTrader.ExtraLootThievingLevel);
        Assert.IsNull(service.FindPickpocketByNpcId(99999));

        var vegetableStall = service.FindStallByGameObjectId(4706);
        Assert.IsNotNull(vegetableStall);
        Assert.AreEqual(2, vegetableStall.RequiredLevel);
        Assert.AreEqual(10.0, vegetableStall.Experience);
        Assert.AreEqual(2, vegetableStall.RespawnTicks);
        Assert.AreEqual(634, vegetableStall.EmptyGameObjectId);
        Assert.AreEqual(vegetableStall with { GameObjectId = 4708 }, service.FindStallByGameObjectId(4708));

        var goldChest = service.FindStallByGameObjectId(59731);
        Assert.IsNotNull(goldChest);
        Assert.AreEqual(80, goldChest.RequiredLevel);
        Assert.AreEqual(130.0, goldChest.Experience);
        Assert.AreEqual(-1, goldChest.EmptyGameObjectId);
        Assert.IsNull(service.FindStallByGameObjectId(99999));
    }

    private static ServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddDbContext<HagalazDbContext>(options => options.UseMySQL(_database!.GetConnectionString()));
        services.AddScoped<IThievingDefinitionRepository, ThievingDefinitionRepository>();
        return services.BuildServiceProvider();
    }

    private static HagalazDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<HagalazDbContext>().UseMySQL(_database!.GetConnectionString()).Options);
}

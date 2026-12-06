using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Services.GameWorld.Logic.Characters;
using Hagalaz.Services.GameWorld.Logic.Dehydrators;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class TaskSchedulingTopologyTests
{
    [TestMethod]
    public void Startup_UsesOneSharedSchedulerForCreatureAndGameWorkerWork()
    {
        using var provider = CreateServices().BuildServiceProvider();
        var workerScheduler = provider.GetRequiredService<IRsTaskService>();
        var creatureScheduler = provider.GetRequiredService<ICreatureTaskService>();

        Assert.AreSame(creatureScheduler, provider.GetRequiredService<ICreatureTaskService>());

        var executed = false;
        creatureScheduler.Queue(new RsTask(() => executed = true, executeDelay: 1), CancellationToken.None);
        workerScheduler.Tick();

        Assert.IsTrue(executed);
    }

    [TestMethod]
    public void Startup_CapturesCharacterDetailsBeforeTheHouseSnapshot()
    {
        var dehydrators = CreateServices().Where(service => service.ServiceType == typeof(ICharacterDehydrator))
            .Select(service => service.ImplementationType).ToArray();
        var details = Array.IndexOf(dehydrators, typeof(DetailsDehydrator));

        Assert.IsGreaterThanOrEqualTo(0, details);
        Assert.IsGreaterThan(details, Array.IndexOf(dehydrators, typeof(PlayerOwnedHouseSnapshot)));
    }

    private static IServiceCollection CreateServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:cache"] = "localhost:6379"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        new Startup(configuration).ConfigureServices(services);
        return services;
    }
}

using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Services.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Providers
{
    public class ItemScriptProvider : IItemScriptProvider, IStartupService
    {
        private readonly IDefaultItemScriptProvider _defaultItemScriptProvider;
        private readonly ILogger<ItemScriptProvider> _logger;
        private readonly Dictionary<int, Type> _scripts;
        private readonly ConcurrentDictionary<int, IItemScript> _scriptInstances;
        private IItemScript? _defaultScript;
        private readonly IServiceScope _serviceScope;

        public ItemScriptProvider(IServiceProvider serviceProvider, IDefaultItemScriptProvider defaultItemScriptProvider, ILogger<ItemScriptProvider> logger)
        {
            ArgumentNullException.ThrowIfNull(defaultItemScriptProvider);
            _defaultItemScriptProvider = defaultItemScriptProvider;
            _logger = logger;
            _scripts = new Dictionary<int, Type>();
            _scriptInstances = new ConcurrentDictionary<int, IItemScript>();
            _serviceScope = serviceProvider.CreateScope();
        }

        public IItemScript FindItemScriptById(int itemId)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(itemId);
            _defaultScript ??= (IItemScript)_serviceScope.ServiceProvider.GetRequiredService(_defaultItemScriptProvider.GetScriptType());
            return _scripts.TryGetValue(itemId, out var scriptType)
                ? _scriptInstances.GetOrAdd(itemId, _ => (IItemScript)_serviceScope.ServiceProvider.GetRequiredService(scriptType))
                : _defaultScript;
        }

        public Task LoadAsync(CancellationToken cancellationToken = default) =>
            ScriptProviderLoader.LoadAsync(
                _scripts,
                _serviceScope.ServiceProvider.GetRequiredService<IEnumerable<IItemScriptFactory>>(),
                static (factory, ct) => factory.GetScripts(ct),
                _logger,
                "item",
                cancellationToken);
    }
}
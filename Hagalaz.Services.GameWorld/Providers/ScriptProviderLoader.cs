using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Providers;

internal static class ScriptProviderLoader
{
    public static async Task LoadAsync<TFactory>(
        Dictionary<int, Type> scripts,
        IEnumerable<TFactory> factories,
        Func<TFactory, CancellationToken, IAsyncEnumerable<(int Id, Type ScriptType)>> getScripts,
        ILogger logger,
        string kind,
        CancellationToken cancellationToken)
    {
        foreach (var factory in factories)
        {
            await foreach (var (id, type) in getScripts(factory, cancellationToken))
            {
                if (scripts.TryAdd(id, type))
                {
                    logger.LogTrace("Added {Kind} script '{Id}' '{Type}'", kind, id, type.FullName);
                }
                else
                {
                    logger.LogWarning("Duplicate {Kind} script '{Id}' '{Type}'", kind, id, type.FullName);
                }
            }
        }

        logger.LogInformation("Loaded {Count} {Kind} scripts", scripts.Count, kind);
    }
}

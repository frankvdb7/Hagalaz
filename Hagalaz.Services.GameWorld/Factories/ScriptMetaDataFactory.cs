using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Services.GameWorld.Providers;

namespace Hagalaz.Services.GameWorld.Factories;

internal static class ScriptMetaDataFactory
{
    public static async IAsyncEnumerable<(int id, Type scriptType)> GetScriptsAsync<TScript, TAttribute>(
        IServiceDescriptorProvider serviceDescriptorProvider,
        Func<TAttribute, IEnumerable<int>> idSelector,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
        where TAttribute : Attribute
    {
        await Task.CompletedTask;
        var type = typeof(TScript);
        var scriptTypes = serviceDescriptorProvider.GetServiceDescriptors()
            .Where(x => x.ServiceType.IsAssignableTo(type))
            .Select(x => (ScriptType: x.ImplementationType, MetaData: x.ImplementationType?.GetCustomAttribute<TAttribute>()));

        foreach (var (scriptType, metaData) in scriptTypes)
        {
            if (scriptType is null || metaData is null)
            {
                continue;
            }

            foreach (var id in idSelector(metaData))
            {
                yield return (id, scriptType);
            }
        }
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hagalaz.Services.Cache.Features.Rendering;

internal static class RenderingServiceCollectionExtensions
{
    public static IServiceCollection AddCacheRendering(this IServiceCollection services)
    {
        services.TryAddTransient<ItemIconComposer>();
        return services;
    }
}

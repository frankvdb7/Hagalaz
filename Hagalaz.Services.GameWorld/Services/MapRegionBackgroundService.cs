using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services
{
    /// <summary>
    /// Services the map regions. This helps keep the server free of some
    /// space, by idling and killing regions that have been inactive.
    /// </summary>
    public sealed class MapRegionBackgroundService : BackgroundService
    {
        private static readonly TimeSpan ProcessingInterval = TimeSpan.FromMinutes(5);
        private readonly IMapRegionService _regionService;
        private readonly ILogger<MapRegionBackgroundService> _logger;
        private readonly Channel<IMapRegion> _detachedRegions = Channel.CreateUnbounded<IMapRegion>();
        private readonly HashSet<IDimension> _vacatedDimensions = new(ReferenceEqualityComparer.Instance);
        private DateTime _lastProcessedAt = DateTime.MinValue;

        public MapRegionBackgroundService(IMapRegionService regionService, ILogger<MapRegionBackgroundService> logger)
        {
            _regionService = regionService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var region in _detachedRegions.Reader.ReadAllAsync(stoppingToken))
                {
                    DestroyDetachedRegion(region);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        internal async Task ProcessRegionsIfDueAsync(IReadOnlyDictionary<int, ICharacter> characters)
        {
            var now = DateTime.UtcNow;
            var runIdleSweep = now - _lastProcessedAt >= ProcessingInterval;
            await ProcessRegionsAsync(characters, runIdleSweep);

            if (runIdleSweep)
                _lastProcessedAt = now;
        }

        internal void ReclaimWhenVacant(IDimension dimension) => _vacatedDimensions.Add(dimension);

        internal Task ProcessRegionsOnceAsync(IReadOnlyDictionary<int, ICharacter> characters)
            => ProcessRegionsAsync(characters, runIdleSweep: true);

        private Task ProcessRegionsAsync(IReadOnlyDictionary<int, ICharacter> characters, bool runIdleSweep)
        {
            if (!runIdleSweep && _vacatedDimensions.Count == 0)
                return Task.CompletedTask;

            var visibleRegions = new HashSet<IMapRegion>(ReferenceEqualityComparer.Instance);
            var occupiedDimensions = new HashSet<int>();
            var viewedDimensions = new HashSet<int>();
            foreach (var character in characters.Values)
            {
                visibleRegions.UnionWith(character.Viewport.VisibleRegions);
                occupiedDimensions.Add(character.Location.Dimension);
                viewedDimensions.Add(character.Location.Dimension);
                foreach (var region in character.Viewport.VisibleRegions)
                    viewedDimensions.Add(region.BaseLocation.Dimension);
            }

            var dimensions = _regionService.FindAllDimensions().ToArray();
            var liveDimensions = dimensions.ToHashSet(ReferenceEqualityComparer.Instance);
            _vacatedDimensions.RemoveWhere(dimension => !liveDimensions.Contains(dimension));
            foreach (var dimension in dimensions)
            {
                var vacated = _vacatedDimensions.Contains(dimension);
                if (vacated && viewedDimensions.Contains(dimension.Id))
                    continue;
                if (!vacated && !runIdleSweep)
                    continue;

                foreach (var region in _regionService.FindRegionsByDimension(dimension.Id)
                             .Where(region => region.State == MapRegionState.Ready))
                {
                    if (visibleRegions.Contains(region))
                    {
                        continue;
                    }

                    if (_regionService.TrySuspendMapRegion(region))
                    {
                        _logger.LogDebug("Region[{id}] was suspended.", region.Id);
                    }
                }

                var idle = _regionService.FindIdleRegionsByDimension(dimension.Id).ToArray();
                if (dimension.Id != 0 && !occupiedDimensions.Contains(dimension.Id) && idle.Any(region => region.IsDynamic) &&
                    idle.All(region => !visibleRegions.Contains(region)) &&
                    _regionService.TryRemoveIdleDimension(dimension, idle, skipIdleDelay: vacated))
                {
                    _vacatedDimensions.Remove(dimension);
                    foreach (var region in idle)
                        EnqueueDetachedRegion(region);
                    _logger.LogDebug("Dimension[{id}] was destroyed.", dimension.Id);
                    continue;
                }

                if (runIdleSweep)
                {
                    foreach (var region in idle)
                    {
                        if (region.IsDynamic || visibleRegions.Contains(region) || !region.CanDestroy())
                        {
                            continue;
                        }

                        if (!_regionService.TryRemoveIdleMapRegion(region.Id, dimension.Id, region))
                        {
                            continue;
                        }

                        EnqueueDetachedRegion(region);
                    }
                }

                if (runIdleSweep && !occupiedDimensions.Contains(dimension.Id) && _regionService.TryRemoveEmptyDimension(dimension))
                {
                    _vacatedDimensions.Remove(dimension);
                    _logger.LogDebug("Dimension[{id}] was destroyed.", dimension.Id);
                }
            }

            return Task.CompletedTask;
        }

        private void DestroyDetachedRegion(IMapRegion region)
        {
            try
            {
                region.Destroy();
                _logger.LogDebug("Region[{id}] was destroyed.", region.Id);
            }
            catch (Exception ex)
            {
                // Destruction is terminal and is not replayed: resource teardown
                // can already have removed entities and disposed their scopes.
                _logger.LogError(ex, "Failed to destroy detached region[{id}].", region.Id);
            }
        }

        private void EnqueueDetachedRegion(IMapRegion region)
        {
            _detachedRegions.Writer.TryWrite(region);
        }
    }
}

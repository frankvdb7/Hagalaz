using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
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
            ReclaimVacatedDimensions(characters);
            var now = DateTime.UtcNow;
            if (now - _lastProcessedAt < ProcessingInterval)
            {
                return;
            }

            await ProcessRegionsOnceAsync(characters);
            _lastProcessedAt = now;
        }

        internal void ReclaimWhenVacant(IDimension dimension) => _vacatedDimensions.Add(dimension);

        private void ReclaimVacatedDimensions(IReadOnlyDictionary<int, ICharacter> characters)
        {
            if (_vacatedDimensions.Count == 0)
                return;

            var liveDimensions = _regionService.FindAllDimensions().ToHashSet(ReferenceEqualityComparer.Instance);
            var viewedDimensions = characters.Values.SelectMany(character => character.Viewport.VisibleRegions
                .Select(region => region.BaseLocation.Dimension).Append(character.Location.Dimension)).ToHashSet();
            foreach (var dimension in _vacatedDimensions.ToArray())
            {
                if (!liveDimensions.Contains(dimension))
                {
                    _vacatedDimensions.Remove(dimension);
                    continue;
                }

                if (viewedDimensions.Contains(dimension.Id))
                    continue;

                foreach (var region in _regionService.FindRegionsByDimension(dimension.Id).Where(region => region.State == MapRegionState.Ready))
                    _regionService.TrySuspendMapRegion(region);

                var idle = _regionService.FindIdleRegionsByDimension(dimension.Id);
                if (idle.Any(region => region is not MapRegion worldRegion || !worldRegion.CanDestroyContents()) ||
                    !_regionService.TryRemoveIdleDimension(dimension, idle))
                    continue;

                _vacatedDimensions.Remove(dimension);
                foreach (var region in idle)
                    EnqueueDetachedRegion(region);
            }
        }

        internal Task ProcessRegionsOnceAsync(IReadOnlyDictionary<int, ICharacter> characters)
        {
            var visibleRegions = new HashSet<IMapRegion>(ReferenceEqualityComparer.Instance);
            var occupiedDimensions = new HashSet<int>();
            foreach (var character in characters.Values)
            {
                visibleRegions.UnionWith(character.Viewport.VisibleRegions);
                occupiedDimensions.Add(character.Location.Dimension);
            }

            foreach (var dimension in _regionService.FindAllDimensions())
            {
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

                var idle = _regionService.FindIdleRegionsByDimension(dimension.Id);
                if (dimension.Id != 0 && !occupiedDimensions.Contains(dimension.Id) && idle.Any(region => region.IsDynamic) &&
                    idle.All(region => !visibleRegions.Contains(region) && region.CanDestroy()) &&
                    _regionService.TryRemoveIdleDimension(dimension, idle))
                {
                    foreach (var region in idle)
                        EnqueueDetachedRegion(region);
                    _logger.LogDebug("Dimension[{id}] was destroyed.", dimension.Id);
                    continue;
                }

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

                if (!occupiedDimensions.Contains(dimension.Id) && _regionService.TryRemoveEmptyDimension(dimension))
                {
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

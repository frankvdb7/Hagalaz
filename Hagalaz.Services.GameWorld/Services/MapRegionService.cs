using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Builders.Location;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Maps.Updates;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
using Hagalaz.Services.GameWorld.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Regions_MapRegion = Hagalaz.Services.GameWorld.Model.Maps.Regions.MapRegion;

namespace Hagalaz.Services.GameWorld.Services
{
    /// <summary>
    /// Manages the regions within the game world.
    /// </summary>
    public class MapRegionService : IMapRegionService
    {
        private static readonly int[] _defaultXtea =
        [
            0, 0, 0, 0
        ];

        public const int MaxDimensions = byte.MaxValue;
        private readonly Dictionary<int, int[]> _xteaKeys = new();
        private readonly Dimension?[] _dimensions = new Dimension?[MaxDimensions];
        private readonly object _residencyGate = new();


        private readonly IServiceScope _serviceScope;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILocationBuilder _locationBuilder;
        private readonly IGameObjectBuilder _gameObjectBuilder;
        private readonly IGroundItemBuilder _groundItemBuilder;
        private readonly ILogger<MapRegionService> _logger;
        private readonly IMapper _mapper;
        private readonly IMapRegionLoadScheduler _loadScheduler;
        private readonly IRsTaskService _taskScheduler;
        private readonly IEntityStore _entityStore;
        private readonly TimeProvider _timeProvider;
        public MapRegionService(
            IServiceProvider serviceProvider,
            ILocationBuilder locationBuilder,
            IGameObjectBuilder gameObjectBuilder,
            IGroundItemBuilder groundItemBuilder,
            ILogger<MapRegionService> logger,
            IMapper mapper,
            IMapRegionLoadScheduler loadScheduler,
            IRsTaskService taskScheduler,
            IEntityStore entityStore,
            TimeProvider? timeProvider = null)
        {
            CreateDimension(0); // create global world dimension.
            _serviceScope = serviceProvider.CreateScope();
            _serviceProvider = serviceProvider;
            _locationBuilder = locationBuilder;
            _gameObjectBuilder = gameObjectBuilder;
            _groundItemBuilder = groundItemBuilder;
            _logger = logger;
            _mapper = mapper;
            _loadScheduler = loadScheduler;
            _taskScheduler = taskScheduler;
            _entityStore = entityStore;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public bool IsAccessible(ILocation location) => ((int)GetClippingFlag(location.X, location.Y, location.Z, location.Dimension) & 0x7fe40000) == 0;

        /// <summary>
        /// Gets the clipping flag of the global world.
        /// </summary>
        public CollisionFlag GetClippingFlag(int absX, int absY, int z) => GetClippingFlag(absX, absY, z, 0);

        /// <summary>
        /// Gets the clipping flag of the world that owns the tile. Never creates or resumes a region;
        /// a missing or not ready region blocks the tile.
        /// </summary>
        public CollisionFlag GetClippingFlag(int absX, int absY, int z, int dimension)
        {
            var regionId = absX >> 6 << 8 | absY >> 6;
            var mapRegion = FindMapRegion(regionId, dimension);
            if (mapRegion is null || mapRegion.State != MapRegionState.Ready)
            {
                return UnavailableRegionFlag;
            }

            return mapRegion.GetCollision(absX & 0x3F, absY & 0x3F, z);
        }

        /// <summary>
        /// Blocks movement (<see cref="CollisionFlag.FloorBlock"/>) and projectile line of sight
        /// (<see cref="CollisionFlag.ObjectBlock"/>) on tiles whose region is missing or not ready.
        /// </summary>
        private const CollisionFlag UnavailableRegionFlag = CollisionFlag.FloorBlock | CollisionFlag.ObjectBlock;

        /// <summary>
        /// Finds a map region by its Id without creating or resuming it.
        /// </summary>
        /// <param name="id">Region Id.</param>
        /// <param name="dimension">Dimension Id, 0 for global world.</param>
        /// <returns>Returns the active or idle map region, or <c>null</c> when it is not known.</returns>
        public IMapRegion? FindMapRegion(int id, int dimension)
        {
            if ((uint)dimension >= MaxDimensions)
            {
                return null;
            }

            lock (_residencyGate)
            {
                var dim = _dimensions[dimension];
                if (dim is null)
                {
                    return null;
                }

                if (dim.ActiveRegions.TryGetValue(id, out var activeRegion))
                {
                    return activeRegion;
                }

                return dim.IdleRegionStore.TryGetValue(id, out var idleRegion) ? idleRegion : null;
            }
        }

        public IMapRegion GetOrCreateMapRegion(int id, int dimension)
        {
            Dimension dim;
            lock (_residencyGate)
            {
                dim = _dimensions[dimension] ?? throw new Exception("'" + dimension + "' is not an existing dimension!");
                if (dim.ActiveRegions.TryGetValue(id, out var activeRegion))
                {
                    return activeRegion;
                }

                if (dim.IdleRegionStore.TryGetValue(id, out var idleRegion))
                {
                    return ResumeIdleRegion(dim, id, idleRegion);
                }
            }

            var newRegion = CreateMapRegion(id, dimension);
            lock (_residencyGate)
            {
                if (!ReferenceEquals(_dimensions[dimension], dim))
                {
                    throw new InvalidOperationException($"Dimension[{dimension}] was removed while region[{id}] was being created.");
                }

                if (dim.ActiveRegions.TryGetValue(id, out var activeRegion))
                {
                    return activeRegion;
                }

                if (dim.IdleRegionStore.TryGetValue(id, out var idleRegion))
                {
                    return ResumeIdleRegion(dim, id, idleRegion);
                }

                dim.ActiveRegions.Add(id, newRegion);
            }

            _loadScheduler.RequestLoad(newRegion);
            return newRegion;
        }

        public IMapRegion AttachCharacter(ICharacter character)
        {
            ArgumentNullException.ThrowIfNull(character);
            var location = character.Location;
            var requestedRegion = GetOrCreateMapRegion(location.RegionId, location.Dimension);

            lock (_residencyGate)
            {
                var dimension = _dimensions[location.Dimension] ?? throw new InvalidOperationException($"Dimension[{location.Dimension}] no longer exists.");
                var region = ResolveActiveRegionForMutation(dimension, requestedRegion.Id);
                region.Add(character);
                return region;
            }
        }

        public void DetachCharacter(ICharacter character, IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(character);
            ArgumentNullException.ThrowIfNull(expectedRegion);

            lock (_residencyGate)
            {
                if (IsCanonicalRegion(expectedRegion))
                {
                    expectedRegion.Remove(character);
                }
            }
        }

        public IMapRegion AttachNpc(INpc npc)
        {
            ArgumentNullException.ThrowIfNull(npc);
            var canSuspend = npc.CanSuspend();
            var location = npc.Location;
            var requestedRegion = GetOrCreateMapRegion(location.RegionId, location.Dimension);

            lock (_residencyGate)
            {
                var dimension = _dimensions[location.Dimension] ?? throw new InvalidOperationException($"Dimension[{location.Dimension}] no longer exists.");
                var region = ResolveActiveRegionForMutation(dimension, requestedRegion.Id);
                region.Add(npc, canSuspend);
                return region;
            }
        }

        public void DetachNpc(INpc npc, IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(npc);
            ArgumentNullException.ThrowIfNull(expectedRegion);

            lock (_residencyGate)
            {
                if (IsCanonicalRegion(expectedRegion))
                {
                    expectedRegion.Remove(npc);
                }
            }
        }

        public void AddGroundItem(IGroundItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            // Item lifecycle callbacks belong to the GameWorker boundary and
            // must not run while the residency gate is held.
            var region = GetOrCreateMapRegion(item.Location.RegionId, item.Location.Dimension);
            region.Add(item);
        }

        public bool RemoveGroundItem(IGroundItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            // Stale removal must not resume or recreate a region. The current
            // region owns the retained item state and performs the callback on
            // the serialized GameWorker boundary.
            var region = FindMapRegion(item.Location.RegionId, item.Location.Dimension);
            return region is not null && region.State != MapRegionState.Discarded && region.Remove(item);
        }

        public void AddGameObject(IGameObject gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            // Object lifecycle callbacks belong to the GameWorker boundary
            // and must not run while the residency gate is held.
            var region = GetOrCreateMapRegion(gameObject.Location.RegionId, gameObject.Location.Dimension);
            region.Add(gameObject);
        }

        public void RemoveGameObject(IGameObject gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            // Stale removal must not resume or recreate a region. Object
            // lifecycle callbacks remain on the serialized GameWorker boundary.
            var region = FindMapRegion(gameObject.Location.RegionId, gameObject.Location.Dimension);
            if (region is not null && region.State != MapRegionState.Discarded)
            {
                region.Remove(gameObject);
            }
        }

        public void FlagCollision(IGameObject gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            var region = FindMapRegion(gameObject.Location.RegionId, gameObject.Location.Dimension);
            if (region is not null
                && region.State != MapRegionState.Discarded
                && OwnsGameObject(region, gameObject))
            {
                region.FlagCollision(gameObject);
            }
        }

        public void UnFlagCollision(IGameObject gameObject)
        {
            ArgumentNullException.ThrowIfNull(gameObject);
            var region = FindMapRegion(gameObject.Location.RegionId, gameObject.Location.Dimension);
            if (region is not null
                && region.State != MapRegionState.Discarded
                && OwnsGameObject(region, gameObject))
            {
                region.UnFlagCollision(gameObject);
            }
        }

        private static bool OwnsGameObject(IMapRegion region, IGameObject gameObject) =>
            region.FindAllGameObjects().Any(existing => ReferenceEquals(existing, gameObject));

        public void QueueUpdate(IRegionPartUpdate update)
        {
            ArgumentNullException.ThrowIfNull(update);
            // Region effects and existing-object updates must not resurrect a
            // region merely because delayed work arrived after teardown.
            var region = FindMapRegion(update.Location.RegionId, update.Location.Dimension);
            if (region is not null && region.State != MapRegionState.Discarded)
            {
                region.QueueUpdate(update);
            }
        }

        private IMapRegion ResolveActiveRegionForMutation(Dimension dimension, int id)
        {
            if (dimension.ActiveRegions.TryGetValue(id, out var activeRegion))
            {
                return activeRegion;
            }

            if (dimension.IdleRegionStore.TryGetValue(id, out var idleRegion))
            {
                return ResumeIdleRegion(dimension, id, idleRegion);
            }

            throw new InvalidOperationException($"Region[{id}] is no longer resident.");
        }

        private bool IsCanonicalRegion(IMapRegion expectedRegion)
        {
            var dimension = _dimensions[expectedRegion.BaseLocation.Dimension];
            return dimension is not null
                && ((dimension.ActiveRegions.TryGetValue(expectedRegion.Id, out var activeRegion) && ReferenceEquals(activeRegion, expectedRegion))
                    || (dimension.IdleRegionStore.TryGetValue(expectedRegion.Id, out var idleRegion) && ReferenceEquals(idleRegion, expectedRegion)));
        }

        private IMapRegion CreateMapRegion(int id, int dimension)
        {
            var baseLocation = _locationBuilder.Create().FromRegionId(id).WithDimension(dimension).Build();
            return new Regions_MapRegion(
                baseLocation,
                GetXtea(id),
                _serviceScope.ServiceProvider.GetRequiredService<INpcService>(),
                this,
                _gameObjectBuilder,
                _groundItemBuilder,
                _mapper,
                _entityStore,
                _timeProvider);
        }

        private IMapRegion ResumeIdleRegion(Dimension dimension, int id, IMapRegion idleRegion)
        {
            if (!dimension.IdleRegionStore.TryGetValue(id, out var currentIdleRegion)
                || !ReferenceEquals(currentIdleRegion, idleRegion)
                || !dimension.IdleRegionStore.Remove(id))
            {
                if (dimension.ActiveRegions.TryGetValue(id, out var currentRegion))
                {
                    return currentRegion;
                }

                throw new InvalidOperationException($"Idle region[{id}] lost canonical ownership before it could be resumed.");
            }

            GameWorldMetrics.IdleRegionLeft();
            idleRegion.Resume();
            dimension.ActiveRegions[id] = idleRegion;
            _logger.LogDebug("Region[{id}] was resumed.", id);
            return idleRegion;
        }

        public bool TryRemoveMapRegion(int id, int dimension, IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(expectedRegion);

            lock (_residencyGate)
            {
                var mapDimension = _dimensions[dimension];
                if (mapDimension is null)
                {
                    return false;
                }

                return ((ICollection<KeyValuePair<int, IMapRegion>>)mapDimension.ActiveRegions)
                    .Remove(new KeyValuePair<int, IMapRegion>(id, expectedRegion));
            }
        }

        public bool TrySuspendMapRegion(IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(expectedRegion);

            // Script-backed eligibility is evaluated at the GameWorker
            // boundary, before taking the residency gate. Membership changes
            // are committed by the same owner and are checked structurally
            // below before the active-to-idle transfer.
            if (!expectedRegion.CanSuspend())
            {
                return false;
            }

            lock (_residencyGate)
            {
                var dimension = _dimensions[expectedRegion.BaseLocation.Dimension];
                if (dimension is null)
                {
                    return false;
                }

                if (!dimension.ActiveRegions.TryGetValue(expectedRegion.Id, out var currentRegion)
                    || !ReferenceEquals(currentRegion, expectedRegion)
                    || dimension.IdleRegionStore.ContainsKey(expectedRegion.Id)
                    || expectedRegion.FindAllCharacters().Any()
                    || expectedRegion.HasNonSuspendableNpcs)
                {
                    return false;
                }

                if (!dimension.ActiveRegions.Remove(expectedRegion.Id))
                {
                    return false;
                }

                expectedRegion.Suspend();
                dimension.IdleRegionStore[expectedRegion.Id] = expectedRegion;
                GameWorldMetrics.RegionSuspended();
                return true;
            }
        }

        public bool TryRemoveIdleMapRegion(int id, int dimension, IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(expectedRegion);

            lock (_residencyGate)
            {
                var mapDimension = _dimensions[dimension];
                if (mapDimension is null)
                {
                    return false;
                }

                if (!mapDimension.IdleRegionStore.TryGetValue(id, out var currentRegion)
                    || !ReferenceEquals(currentRegion, expectedRegion)
                    || !mapDimension.IdleRegionStore.Remove(id))
                {
                    return false;
                }

                GameWorldMetrics.IdleRegionLeft();
                return true;
            }
        }

        public bool IsCurrentMapRegion(int id, int dimension, IMapRegion expectedRegion)
        {
            ArgumentNullException.ThrowIfNull(expectedRegion);

            lock (_residencyGate)
            {
                var mapDimension = _dimensions[dimension];
                if (mapDimension is null)
                {
                    return false;
                }

                return mapDimension.ActiveRegions.TryGetValue(id, out var currentRegion)
                    && ReferenceEquals(currentRegion, expectedRegion);
            }
        }

        /// <summary>
        /// Creates the dynamic region.
        /// </summary>
        /// <remarks>
        /// The destination only exists as a pending entry while its source mappings and templates load, so no incomplete
        /// region is ever visible. It is then registered and populated within one game task without an await, taking the residency
        /// gate only to register it.
        /// </remarks>
        /// <param name="source">The source.</param>
        /// <param name="destination">The destination.</param>
        /// <returns></returns>
        public IRsTaskHandle CreateDynamicRegion(ILocation source, ILocation destination)
        {
            var task = new RsAsyncTask(async cancellationToken =>
            {
                var destinationDimension = AddPendingDynamicDestination(source, destination);
                try
                {
                    // Only a dynamic source has part mappings worth reading. A standard source maps every part to
                    // itself, so it is neither created nor loaded here: only its template is read, once.
                    var dynamicSource = FindMapRegion(source.RegionId, source.Dimension) is { IsDynamic: true } resident ? resident : null;
                    var sourceParts = dynamicSource is not null ? ReadSourceParts(dynamicSource) : CreateIdentityParts(source);
                    // WaitAsync lets cancellation end the wait, and release the pending entry, even if a loader hangs
                    // or ignores the token.
                    var templates = await LoadSourceTemplatesAsync(sourceParts, cancellationToken).WaitAsync(cancellationToken);

                    // A loader may finish without observing cancellation; nothing is published for a canceled creation.
                    cancellationToken.ThrowIfCancellationRequested();
                    PublishPopulatedDynamicRegion(destination, destinationDimension, dynamicSource, sourceParts, templates);
                }
                finally
                {
                    lock (_residencyGate)
                    {
                        destinationDimension.PendingDynamicRegions.Remove(destination.RegionId);
                    }
                }
            });
            _taskScheduler.Schedule(task);
            return new RsTaskHandle(task);
        }

        /// <summary>
        /// Records the pending destination. A dynamic source that is itself still pending is rejected: it has no
        /// part mappings yet and must never be mistaken for a standard source.
        /// </summary>
        private Dimension AddPendingDynamicDestination(ILocation? source, ILocation destination, IDimension? expectedDimension = null)
        {
            lock (_residencyGate)
            {
                if (source is not null)
                {
                    var sourceDimension = _dimensions[source.Dimension] ?? throw new InvalidOperationException($"Dimension[{source.Dimension}] no longer exists.");
                    if (sourceDimension.PendingDynamicRegions.Contains(source.RegionId))
                        throw new InvalidOperationException($"Source region {source.RegionId} is a dynamic region that is still being prepared.");
                }

                var dimension = _dimensions[destination.Dimension] ?? throw new InvalidOperationException($"Dimension[{destination.Dimension}] no longer exists.");
                if (expectedDimension is not null && !ReferenceEquals(dimension, expectedDimension))
                    throw new InvalidOperationException($"Dimension[{destination.Dimension}] was replaced.");
                if (dimension.ActiveRegions.ContainsKey(destination.RegionId)
                    || dimension.IdleRegionStore.ContainsKey(destination.RegionId)
                    || !dimension.PendingDynamicRegions.Add(destination.RegionId))
                {
                    throw new InvalidOperationException($"Region {destination.RegionId} already exists and cannot be used as a dynamic destination.");
                }

                return dimension;
            }
        }

        internal async Task<(IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates)> CreateMappedRegionAsync(
            IDimension dimension, ILocation destination, IReadOnlyList<MapRegionPartMapping> mappings, CancellationToken cancellationToken)
        {
            var destinationDimension = AddPendingDynamicDestination(null, destination, dimension);
            try
            {
                var parts = GetMappedSourceParts(mappings).ToArray();
                var templates = await LoadSourceTemplatesAsync(parts, cancellationToken).WaitAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                return (PublishPopulatedDynamicRegion(destination, destinationDimension, null, parts, templates), templates);
            }
            finally
            {
                lock (_residencyGate)
                {
                    destinationDimension.PendingDynamicRegions.Remove(destination.RegionId);
                }
            }
        }

        internal Task<(IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates)> CreateMappedRegionAsync(
            IDimension dimension, ILocation destination, IReadOnlyList<MapRegionPartMapping> mappings,
            IReadOnlyDictionary<int, MapRegionTemplate> templates, CancellationToken cancellationToken)
        {
            var destinationDimension = AddPendingDynamicDestination(null, destination, dimension);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var parts = GetMappedSourceParts(mappings).ToArray();
                var region = PublishPopulatedDynamicRegion(destination, destinationDimension, null, parts, templates);
                return Task.FromResult<(IMapRegion Region, IReadOnlyDictionary<int, MapRegionTemplate> Templates)>((region, templates));
            }
            finally
            {
                lock (_residencyGate)
                {
                    destinationDimension.PendingDynamicRegions.Remove(destination.RegionId);
                }
            }
        }

        internal Task<Dictionary<int, MapRegionTemplate>> LoadMappedRegionTemplatesAsync(
            IReadOnlyList<MapRegionPartMapping> mappings, CancellationToken cancellationToken) =>
            LoadSourceTemplatesAsync(GetMappedSourceParts(mappings), cancellationToken);

        private static IEnumerable<SourcePart> GetMappedSourceParts(IReadOnlyList<MapRegionPartMapping> mappings) =>
            mappings.Select(part => new SourcePart(part.LocalPartX, part.LocalPartY, part.Z,
                part.SourcePartX, part.SourcePartY, part.SourceZ, part.Rotation, true));

        /// <summary>
        /// Registers the destination while holding the residency gate, after re-checking that its dimension, an
        /// ordinary region under its id and a dynamic source are still as expected, then populates and readies it
        /// without the gate, so object spawn scripts never run under the world-wide lock. Population is one game task
        /// without an await, so no game tick observes the region before it is ready; any other thread that looks it up
        /// meanwhile sees an ordinary <see cref="MapRegionState.Initializing"/> region, which every consumer treats as
        /// not yet usable.
        /// </summary>
        private IMapRegion PublishPopulatedDynamicRegion(
            ILocation destination,
            Dimension destinationDimension,
            IMapRegion? dynamicSource,
            IReadOnlyList<SourcePart> sourceParts,
            IReadOnlyDictionary<int, MapRegionTemplate> templates)
        {
            IMapRegion dynamicRegion;
            lock (_residencyGate)
            {
                if (!ReferenceEquals(_dimensions[destination.Dimension], destinationDimension))
                {
                    throw new InvalidOperationException($"Dimension[{destination.Dimension}] no longer exists.");
                }

                if (destinationDimension.ActiveRegions.ContainsKey(destination.RegionId)
                    || destinationDimension.IdleRegionStore.ContainsKey(destination.RegionId))
                {
                    throw new InvalidOperationException($"Region {destination.RegionId} was created while the dynamic region was being prepared; the existing region is left untouched.");
                }

                if (dynamicSource is not null)
                {
                    var sourceDimensionId = dynamicSource.BaseLocation.Dimension;
                    var sourceDimension = _dimensions[sourceDimensionId] ?? throw new InvalidOperationException($"Dimension[{sourceDimensionId}] no longer exists.");
                    var currentSource = ResumeDynamicSource(sourceDimension, dynamicSource);
                    if (currentSource.State != MapRegionState.Ready)
                    {
                        throw new InvalidOperationException($"Source region {dynamicSource.Id} is no longer ready and canonical.");
                    }
                }

                dynamicRegion = CreateMapRegion(destination.RegionId, destination.Dimension);
                dynamicRegion.MakeDynamic();
                destinationDimension.ActiveRegions.Add(destination.RegionId, dynamicRegion);
                destinationDimension.PendingDynamicRegions.Remove(destination.RegionId);
                // Anything that finds the region (for example sign-in) waits for this population instead of loading it.
                _loadScheduler.BeginDynamicPopulation(dynamicRegion);
            }

            var populated = false;
            try
            {
                // Dynamic block population can invoke object scripts while loading copied objects.
                // All mappings are applied first and each column is built once, so object
                // spawn hooks only run for the final content.
                dynamicRegion.WriteBlocksByIndex(
                    sourceParts
                        .Where(part => part.IsPresent)
                        .Select(part => new MapRegionPartMapping(part.LocalPartX, part.LocalPartY, part.Z, part.SourcePartX, part.SourcePartY, part.SourceZ, part.Rotation))
                        .ToList(),
                    templates);
                dynamicRegion.MarkReady();
                populated = true;
            }
            catch
            {
                DiscardDynamicRegion(destination, dynamicRegion);
                throw;
            }
            finally
            {
                _loadScheduler.CompleteDynamicPopulation(dynamicRegion, populated);
            }
            return dynamicRegion;
        }

        /// <summary>
        /// Makes the known dynamic source the exact active canonical region again, resuming it when it
        /// was suspended, without creating or loading anything.
        /// </summary>
        private IMapRegion ResumeDynamicSource(Dimension dimension, IMapRegion dynamicSource)
        {
            if (dimension.ActiveRegions.TryGetValue(dynamicSource.Id, out var active) && ReferenceEquals(active, dynamicSource))
            {
                return active;
            }

            if (dimension.IdleRegionStore.TryGetValue(dynamicSource.Id, out var idle) && ReferenceEquals(idle, dynamicSource))
            {
                return ResumeIdleRegion(dimension, dynamicSource.Id, idle);
            }

            throw new InvalidOperationException($"Source region {dynamicSource.Id} was replaced.");
        }

        /// <summary>
        /// The mappings of a standard source region: every part draws itself, unrotated.
        /// </summary>
        private static List<SourcePart> CreateIdentityParts(ILocation source)
        {
            var parts = new List<SourcePart>(4 * 8 * 8);
            for (var z = 0; z < 4; z++)
            {
                for (var localPartX = 0; localPartX < 8; localPartX++)
                {
                    for (var localPartY = 0; localPartY < 8; localPartY++)
                    {
                        parts.Add(new SourcePart(localPartX, localPartY, z, source.RegionX * 8 + localPartX, source.RegionY * 8 + localPartY, z, 0, true));
                    }
                }
            }

            return parts;
        }

        private static List<SourcePart> ReadSourceParts(IMapRegion sourceRegion)
        {
            var parts = new List<SourcePart>(4 * 8 * 8);
            for (var z = 0; z < 4; z++)
            {
                for (var localPartX = 0; localPartX < 8; localPartX++)
                {
                    for (var localPartY = 0; localPartY < 8; localPartY++)
                    {
                        var part = sourceRegion.GetRegionPartByLocalPart(localPartX, localPartY, z);
                        parts.Add(new SourcePart(localPartX, localPartY, z, part.DrawRegionPartX, part.DrawRegionPartY, part.DrawRegionZ, part.Rotation, part.HasDrawSource));
                    }
                }
            }

            return parts;
        }

        private async Task<Dictionary<int, MapRegionTemplate>> LoadSourceTemplatesAsync(IEnumerable<SourcePart> sourceParts, CancellationToken cancellationToken)
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var templateLoader = scope.ServiceProvider.GetRequiredService<IMapRegionTemplateLoader>();
            var templates = new Dictionary<int, MapRegionTemplate>();
            foreach (var regionId in sourceParts.Where(part => part.IsPresent).Select(part => part.SourceRegionId).Distinct())
            {
                templates.Add(regionId, await templateLoader.LoadAsync(regionId, GetXtea(regionId), cancellationToken));
            }

            return templates;
        }

        private readonly record struct SourcePart(int LocalPartX, int LocalPartY, int Z, int SourcePartX, int SourcePartY, int SourceZ, int Rotation, bool IsPresent)
        {
            public int SourceRegionId => Regions_MapRegion.GetSourceRegionId(SourcePartX, SourcePartY);
        }

        internal void DiscardDynamicRegion(ILocation destination, IMapRegion dynamicRegion)
        {
            if (dynamicRegion.State == MapRegionState.Initializing)
            {
                dynamicRegion.MarkDiscarded();
            }

            TryRemoveMapRegion(destination.RegionId, destination.Dimension, dynamicRegion);
            try
            {
                dynamicRegion.Destroy();
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to destroy discarded dynamic region {RegionId} in dimension {Dimension}.",
                    destination.RegionId,
                    destination.Dimension);
            }
        }

        private static IMapRegion GetActiveRegion(Dimension dimension, int id) =>
            dimension.ActiveRegions.TryGetValue(id, out var region)
                ? region
                : throw new InvalidOperationException($"Region {id} is no longer active.");

        /// <summary>
        /// Get's xtea of given region.
        /// </summary>
        /// <param name="regionID">The region's Id.</param>
        /// <returns>Returns the xtea keys.</returns>
        public int[] GetXtea(int regionID) => _xteaKeys.TryGetValue(regionID, out var value) ? value : _defaultXtea;

        /// <summary>
        /// Flag's specific clip to specific location,
        /// creates regions if needed.
        /// </summary>
        /// <param name="location">Location where clip should be flaged.</param>
        /// <param name="flag">The flag.</param>
        public void FlagCollision(ILocation location, CollisionFlag flag)
        {
            var region = GetOrCreateMapRegion(location.RegionId, location.Dimension);
            lock (_residencyGate)
            {
                var dimension = _dimensions[location.Dimension] ?? throw new InvalidOperationException($"Dimension[{location.Dimension}] no longer exists.");
                ResolveActiveRegionForMutation(dimension, region.Id)
                    .FlagCollision(location.RegionLocalX, location.RegionLocalY, location.Z, flag);
            }
        }

        /// <summary>
        /// UnFlag's specific clip to specific location,
        /// creates regions if needed.
        /// </summary>
        /// <param name="location">Location where clip should be unflaged.</param>
        /// <param name="flag">The flag.</param>
        public void UnFlagCollision(ILocation location, CollisionFlag flag)
        {
            // Unflagging is teardown of existing collision state. It must not
            // create or resume a region when the owning region is gone or idle.
            var region = FindMapRegion(location.RegionId, location.Dimension);
            if (region is not null && region.State != MapRegionState.Discarded)
            {
                region.UnFlagCollision(location.RegionLocalX, location.RegionLocalY, location.Z, flag);
            }
        }

        public void CreateDimension(int id)
        {
            lock (_residencyGate)
            {
                if (_dimensions[id] != null) throw new Exception("Dimension already exists!");
                _dimensions[id] = new Dimension(id);
            }
        }

        public bool TryCreateDimension([NotNullWhen(true)] out IDimension? dimension)
        {
            lock (_residencyGate)
            {
                for (var i = 0; i < _dimensions.Length; i++)
                {
                    if (_dimensions[i] != null)
                    {
                        continue;
                    }

                    dimension = _dimensions[i] = new Dimension(i);
                    return true;
                }

                dimension = default;
                return false;
            }
        }

        public IReadOnlyList<IMapRegion> FindRegionsByDimension(int dimensionId)
        {
            lock (_residencyGate)
            {
                var dimension = _dimensions[dimensionId];
                return dimension is null ? [] : dimension.ActiveRegions.Values.ToArray();
            }
        }

        public IReadOnlyList<IMapRegion> FindIdleRegionsByDimension(int dimensionId)
        {
            lock (_residencyGate)
            {
                var dimension = _dimensions[dimensionId];
                return dimension is null ? [] : dimension.IdleRegionStore.Values.ToArray();
            }
        }

        public IReadOnlyList<IMapRegion> FindAllRegions()
        {
            lock (_residencyGate)
            {
                var regions = new List<IMapRegion>();
                foreach (var dimension in _dimensions)
                {
                    if (dimension is not null)
                    {
                        regions.AddRange(dimension.ActiveRegions.Values);
                    }
                }

                return regions;
            }
        }

        public IReadOnlyList<IMapRegion> FindReadyRegions()
        {
            lock (_residencyGate)
            {
                var regions = new List<IMapRegion>();
                foreach (var dimension in _dimensions)
                {
                    if (dimension is null)
                    {
                        continue;
                    }

                    regions.AddRange(dimension.ActiveRegions.Values.Where(region => region.State == MapRegionState.Ready));
                }

                return regions;
            }
        }

        public IReadOnlyList<IDimension> FindAllDimensions()
        {
            lock (_residencyGate)
            {
                return _dimensions.Where(dimension => dimension != null).Cast<IDimension>().ToArray();
            }
        }

        public bool TryRemoveEmptyDimension(IDimension expectedDimension)
            => TryRemoveIdleDimension(expectedDimension, []);

        public bool TryRemoveIdleDimension(IDimension expectedDimension, IReadOnlyList<IMapRegion> expectedRegions, bool skipIdleDelay = false)
        {
            ArgumentNullException.ThrowIfNull(expectedDimension);

            if (expectedDimension is not Dimension dimension)
            {
                return false;
            }

            if (dimension.Id == 0 || dimension.Id < 0 || dimension.Id >= _dimensions.Length)
            {
                return false;
            }

            // Region eligibility may invoke entity scripts. Check residency under the lock below.
            if (expectedRegions.Any(region => !region.CanDestroy(skipIdleDelay)))
            {
                return false;
            }

            lock (_residencyGate)
            {
                if (!ReferenceEquals(_dimensions[dimension.Id], dimension)
                    || dimension.ActiveRegions.Count != 0
                    || dimension.PendingDynamicRegions.Count != 0
                    || dimension.IdleRegionStore.Count != expectedRegions.Count)
                {
                    return false;
                }

                var ids = new HashSet<int>();
                foreach (var region in expectedRegions)
                {
                    if (!ids.Add(region.Id) || !dimension.IdleRegionStore.TryGetValue(region.Id, out var current) ||
                        !ReferenceEquals(current, region) || region.FindAllCharacters().Any())
                        return false;
                }

                foreach (var region in expectedRegions)
                {
                    // This dimension has no surviving neighbours. Delayed destruction must
                    // never repair collision in a replacement dimension that reused its ID.
                    ((Regions_MapRegion)region).MarkDimensionRetired();
                    GameWorldMetrics.IdleRegionLeft();
                }

                dimension.IdleRegionStore.Clear();
                _dimensions[dimension.Id] = null;
                return true;
            }
        }

        public IEnumerable<IMapRegion> GetMapRegionsWithinRange(ILocation location, IMapSize mapSize)
        {
            var boundsSize = mapSize.Size >> 4;
            // The client derives its regions from the view's own part coordinates, so must the server.
            var partX = location.RegionPartX;
            var partY = location.RegionPartY;

            for (var regionX = (partX - boundsSize) / 8; regionX <= (partX + boundsSize) / 8; regionX++)
            {
                for (var regionY = (partY - boundsSize) / 8; regionY <= (partY + boundsSize) / 8; regionY++)
                {
                    var regionID = regionY + (regionX << 8);
                    yield return GetOrCreateMapRegion(regionID, location.Dimension);
                }
            }
        }
    }
}

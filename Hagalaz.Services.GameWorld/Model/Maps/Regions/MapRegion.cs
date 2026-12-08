using System.Linq;
using System.Threading;
using AutoMapper;
using Hagalaz.Collections;
using Hagalaz.Game.Abstractions.Builders.GameObject;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Maps.Updates;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Extensions;
using Hagalaz.Services.GameWorld.Model.Maps.Regions.Updates;
using Microsoft.AspNetCore.Connections;

namespace Hagalaz.Services.GameWorld.Model.Maps.Regions
{
    /// <summary>
    /// Represents a single region.
    /// </summary>
    public partial class MapRegion : IMapRegion
    {
        private readonly ConcurrentStore<int, ICharacter> _characters = new();
        private readonly ConcurrentStore<int, INpc> _npcs = new();
        private readonly HashSet<int> _nonSuspendableNpcIndexes = [];
        private readonly ConcurrentStore<int, IMapRegionPart> _parts = new();
        private readonly HashSet<IGameObject> _objectsWithoutCollision = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Objects a script has explicitly unclipped (a cut web). This runtime override is kept apart
        /// from <see cref="_objectsWithoutCollision"/>, which is derived from bridges, so neither
        /// collision restoration nor a bridge going away re-closes them.
        /// </summary>
        private readonly HashSet<IGameObject> _unclippedObjects = new(ReferenceEqualityComparer.Instance);
        private readonly CollisionFlag[,,] _collision;
        private readonly TimeProvider _timeProvider;
        private long? _idleSince;
        private bool _dimensionRetired;
        private readonly INpcService _npcService;
        private readonly IMapRegionService _regionService;
        private readonly IGameObjectBuilder _gameObjectBuilder;
        private readonly IGroundItemBuilder _groundItemBuilder;
        private readonly IMapper _mapper;
        private readonly IEntityStore _entityStore;
        public int Id => BaseLocation.RegionId;
        public ILocation BaseLocation { get; }
        public IVector3 Size { get; }
        public bool IsDynamic { get; private set; }
        private int _state = (int)MapRegionState.Initializing;
        public MapRegionState State => (MapRegionState)Volatile.Read(ref _state);
        public bool HasNonSuspendableNpcs => _nonSuspendableNpcIndexes.Count > 0;
        public int[] XteaKeys { get; }

        public MapRegion(
            ILocation baseLocation,
            int[] xtea,
            INpcService npcService,
            IMapRegionService regionService,
            IGameObjectBuilder gameObjectBuilder,
            IGroundItemBuilder groundItemBuilder,
            IMapper mapper,
            IEntityStore entityStore,
            TimeProvider? timeProvider = null)
        {
            BaseLocation = baseLocation;
            Size = Location.Create(64, 64, 4);
            _collision = new CollisionFlag[Size.Z, Size.X, Size.Y];
            XteaKeys = xtea;

            _npcService = npcService;
            _regionService = regionService;
            _gameObjectBuilder = gameObjectBuilder;
            _groundItemBuilder = groundItemBuilder;
            _mapper = mapper;
            _entityStore = entityStore;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public void Add(INpc npc) => Add(npc, npc.CanSuspend());

        public void Add(INpc npc, bool canSuspend)
        {
            EnsureAcceptsMutation();
            var index = npc.Index;
            if (!_npcs.TryAdd(index, npc))
            {
                throw new InvalidOperationException($"Npc {npc} is already added to this region");
            }

            if (!canSuspend)
            {
                _nonSuspendableNpcIndexes.Add(index);
            }
        }

        public void Add(ICharacter character)
        {
            EnsureAcceptsMutation();
            if (!_characters.TryAdd(character.Index, character))
            {
                throw new InvalidOperationException($"Character {character} is already added to this region");
            }
        }

        public void Remove(ICharacter character)
        {
            _characters.TryRemove(character.Index);
        }

        public void Remove(INpc npc)
        {
            var index = npc.Index;
            if (_npcs.TryRemove(index, npc))
            {
                _nonSuspendableNpcIndexes.Remove(index);
            }
        }

        public IEnumerable<ICharacter> FindAllCharacters() => _characters;

        public IEnumerable<INpc> FindAllNpcs() => _npcs;

        private void ForEachCreature(Action<ICreature> action)
        {
            foreach (var character in _characters)
            {
                action(character);
            }

            foreach (var npc in _npcs)
            {
                action(npc);
            }
        }

        private void ForEachCreature(Action<ICharacter> characterAction, Action<INpc> npcAction)
        {
            foreach (var character in _characters)
            {
                characterAction(character);
            }

            foreach (var npc in _npcs)
            {
                npcAction(npc);
            }
        }

        private bool AnyCreature(Func<ICreature, bool> predicate)
        {
            return _characters.Any(predicate) || _npcs.Any(predicate);
        }

        public void SendFullPartUpdates(ICharacter character)
        {
            foreach (var part in _parts)
            {
                part.SendFullUpdate(character);
            }
        }

        /// <summary>
        /// Tick 1.
        /// </summary>
        public void MajorUpdateTick()
        {
            ForEachCreature(c => c.MajorUpdateTick());
        }

        /// <summary>
        /// Tick 2.
        /// </summary>
        public void MajorClientPrepareUpdateTick()
        {
            TickGroundItems();
            ForEachCreature(c => c.MajorClientPrepareUpdateTick());
            foreach (var part in _parts)
            {
                part.PrepareUpdatesForTick();
            }
        }

        /// <summary>
        /// Tick 3.
        /// </summary>
        public void MajorClientUpdateTick(IReadOnlyDictionary<int, ICharacter> characters)
        {
            foreach (var character in _characters)
            {
                try
                {
                    foreach (var part in _parts)
                    {
                        part.SendUpdates(character);
                    }
                    character.MajorClientUpdateTick(characters);
                }
                catch (ConnectionAbortedException)
                {
                    // The connection lifecycle owns this failure. Continue updating other characters.
                }
            }

            foreach (var npc in _npcs)
            {
                npc.MajorClientUpdateTick();
            }
        }

        /// <summary>
        /// Tick 4.
        /// </summary>
        public void MajorClientUpdateResetTick()
        {
            // clear update things like projectiles & etc
            foreach (var part in _parts)
            {
                part.CompleteUpdateTick();
            }

            ForEachCreature(c => c.MajorClientUpdateResetTick());
        }

        public bool CanSuspend()
        {
            if (_characters.Any())
            {
                return false;
            }

            if (_npcs.Any(npc => !npc.CanSuspend()))
            {
                return false;
            }

            if (FindAllGroundItems().Any(item => !item.CanSuspend()))
            {
                return false;
            }

            if (Enumerable.Any(FindAllGameObjects(), obj => !obj.CanSuspend()))
            {
                return false;
            }

            return true;
        }

        public bool CanDestroy(bool skipIdleDelay = false)
        {
            if (IsDynamic && BaseLocation.Dimension == 0)
            {
                return false;
            }

            if (_idleSince is not { } idleSince)
            {
                return false;
            }

            var vacatedPrivateRegion = skipIdleDelay && BaseLocation.Dimension != 0;
            if (!vacatedPrivateRegion && _timeProvider.GetElapsedTime(idleSince) <= TimeSpan.FromMinutes(5))
            {
                return false;
            }

            if (AnyCreature(c => !c.CanDestroy()))
            {
                return false;
            }

            if (FindAllGroundItems().Any(item => !item.CanDestroy()))
            {
                return false;
            }

            if (Enumerable.Any(FindAllGameObjects(), obj => !obj.CanDestroy()))
            {
                return false;
            }

            return true;
        }

        public void MarkReady()
        {
            if (State != MapRegionState.Initializing)
            {
                throw new InvalidOperationException($"Region {this} cannot transition to ready from state {State}.");
            }

            Volatile.Write(ref _state, (int)MapRegionState.Ready);
        }

        public void MarkDiscarded()
        {
            if (State == MapRegionState.Discarded)
            {
                return;
            }

            if (State != MapRegionState.Initializing)
            {
                throw new InvalidOperationException($"Region {this} cannot transition to discarded from state {State}.");
            }

            Volatile.Write(ref _state, (int)MapRegionState.Discarded);
        }

        public void Resume() => _idleSince = null;

        public void Suspend() => _idleSince = _timeProvider.GetTimestamp();

        internal void MarkDimensionRetired() => _dimensionRetired = true;

        public void Destroy()
        {
            List<Exception>? exceptions = null;
            var npcs = _npcs.ToArray();
            var items = FindAllGroundItems().ToArray();
            var objects = FindAllGameObjects().ToArray();
            var disabledStaticObjects = _parts.SelectMany(part => part.FindAllDisabledStaticGameObjects()).ToArray();

            if (IsDynamic && !_dimensionRetired)
            {
                try
                {
                    ReleaseCollisionInNeighbours(objects);
                }
                catch (Exception ex)
                {
                    (exceptions ??= []).Add(ex);
                }
            }

            foreach (var npc in npcs)
            {
                try
                {
                    _npcService.Unregister(npc);
                }
                catch (Exception ex)
                {
                    (exceptions ??= []).Add(ex);
                }
            }

            foreach (var item in items)
            {
                try
                {
                    item.Destroy();
                }
                catch (Exception ex)
                {
                    (exceptions ??= []).Add(ex);
                }
                finally
                {
                    _entityStore.Remove(item);
                }
            }

            foreach (var obj in objects.Concat(disabledStaticObjects))
            {
                try
                {
                    obj.Destroy();
                }
                catch (Exception ex)
                {
                    (exceptions ??= []).Add(ex);
                }
                finally
                {
                    _entityStore.Remove(obj);
                }
            }

            if (exceptions is { Count: > 0 })
            {
                throw new AggregateException("One or more map region resources failed to be destroyed.", exceptions).Flatten();
            }
        }

        /// <summary>
        /// A dynamic region's objects can flag collision in neighbouring regions (edge-of-region or large
        /// objects). Those flags have no owner once the region is gone, so clear them and re-flag the
        /// neighbours' own objects that overlap. The region's own collision disappears with it.
        /// </summary>
        private void ReleaseCollisionInNeighbours(IEnumerable<IGameObject> objects)
        {
            var minX = BaseLocation.X;
            var minY = BaseLocation.Y;
            foreach (var plane in objects
                         .Where(obj =>
                         {
                             var bounds = GetCollisionBounds(obj);
                             return bounds.MinX < minX || bounds.MinY < minY || bounds.MaxX >= minX + Cache.Abstractions.Types.Providers.MapTerrain.MapDimension || bounds.MaxY >= minY + Cache.Abstractions.Types.Providers.MapTerrain.MapDimension;
                         })
                         .GroupBy(obj => obj.Location.Z))
            {
                var crossing = plane.ToList();
                crossing.ForEach(UnFlagCollisionCore);
                ReflagOverlappingObjects(crossing, plane.Key, includeThisRegion: false);
            }
        }

        private void EnsureAcceptsMutation()
        {
            if (State == MapRegionState.Discarded)
            {
                throw new InvalidOperationException($"Region {this} no longer accepts mutations because it was discarded.");
            }
        }

        public void QueueUpdate(IRegionPartUpdate update)
        {
            EnsureAcceptsMutation();
            if ((update is AddGameObjectUpdate addGameObjectUpdate
                    && !OwnsGameObject(addGameObjectUpdate.GameObject))
                || (update is SetGameObjectAnimationUpdate animationUpdate
                    && !OwnsGameObject(animationUpdate.GameObject)))
            {
                return;
            }

            var partHash = update.Location.GetRegionPartHash();
            _parts.GetOrAdd(partHash, CreateRegionPart).QueueUpdate(update);
        }

        public IMapRegionPart CreateRegionPart(int partHash)
        {
            EnsureAcceptsMutation();
            return CreateRegionPartCore(partHash);
        }

        private MapRegionPart CreateRegionPartCore(int partHash)
        {
            var partX = partHash & 0x3ff;
            var partY = (partHash >> 10) & 0x7ff;
            var z = (partHash >> 21) & 0x3;
            return new MapRegionPart(_mapper, _groundItemBuilder, _entityStore, partX, partY, z)
            {
                DrawRegionPartX = partX,
                DrawRegionPartY = partY,
                DrawRegionZ = z,
                HasDrawSource = !IsDynamic,
            };
        }

    }
}

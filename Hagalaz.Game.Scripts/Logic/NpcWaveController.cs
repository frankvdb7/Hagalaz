using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Logic;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Common;

namespace Hagalaz.Game.Scripts.Logic
{
    public class NpcWaveController : IWaveController
    {
        private readonly List<INpcHandle> _spawnedNpcs = [];
        private readonly Dictionary<int, WaveDto> _definitions;
        private readonly INpcBuilder _npcBuilder;
        private readonly ILocation[] _spawnLocations;

        public int CurrentWaveId { get; set; }
        public int FinalWaveId { get; }
        public bool IsRunning { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool IsStopped { get; private set; }
        public int SpawnedCount => _spawnedNpcs.Count;

        public NpcWaveController(INpcBuilder npcBuilder, IEnumerable<WaveDto> definitions, ILocation[] spawnLocations)
        {
            ArgumentNullException.ThrowIfNull(npcBuilder);
            ArgumentNullException.ThrowIfNull(definitions);
            ArgumentNullException.ThrowIfNull(spawnLocations);

            _definitions = [];
            foreach (var definition in definitions)
            {
                if (definition.WaveId <= 0)
                {
                    throw new ArgumentException($"Wave definition has invalid wave id {definition.WaveId}.", nameof(definitions));
                }

                if (!_definitions.TryAdd(definition.WaveId, definition))
                {
                    throw new ArgumentException($"Duplicate wave definition for wave id {definition.WaveId}.", nameof(definitions));
                }

                foreach (var npc in definition.Npcs)
                {
                    if (npc.Count <= 0)
                    {
                        throw new ArgumentException($"Wave {definition.WaveId} NPC {npc.NpcId} has invalid count {npc.Count}.", nameof(definitions));
                    }
                }
            }

            if (_definitions.Count == 0)
            {
                throw new ArgumentException("At least one wave definition is required.", nameof(definitions));
            }

            _npcBuilder = npcBuilder;
            _spawnLocations = spawnLocations;
            FinalWaveId = _definitions.Keys.Max();
        }

        public virtual void SpawnNextWave()
        {
            if (IsStopped || IsCompleted)
            {
                return;
            }

            if (IsRunning && CurrentWaveId >= FinalWaveId)
            {
                IsCompleted = true;
                StopWaves();
                return;
            }

            CurrentWaveId++;
            if (!_definitions.TryGetValue(CurrentWaveId, out var definition))
            {
                IsCompleted = CurrentWaveId > FinalWaveId;
                CurrentWaveId = Math.Min(CurrentWaveId, FinalWaveId);
                StopWaves();
                return;
            }

            IsRunning = true;
            SpawnWaveDefinition(definition);
        }

        public virtual void RestartCurrentWave()
        {
            if (IsStopped || IsCompleted)
            {
                return;
            }

            if (!_definitions.TryGetValue(CurrentWaveId, out var definition))
            {
                return;
            }

            IsRunning = true;
            SpawnWaveDefinition(definition);
        }

        public virtual void StopWaves()
        {
            if (IsStopped)
            {
                return;
            }

            IsRunning = false;
            IsStopped = true;
            ClearSpawns();
        }

        public void AbortSpawns()
        {
            IsRunning = false;
            ClearSpawns();
        }

        public bool ContainsSpawn(INpc npc) => _spawnedNpcs.Any(e => ReferenceEquals(e.Npc, npc));

        public void AddSpawn(INpcHandle npc)
        {
            if (!_spawnedNpcs.Contains(npc))
            {
                _spawnedNpcs.Add(npc);
            }
        }

        public void RemoveSpawn(INpcHandle npc)
        {
            if (_spawnedNpcs.Remove(npc) && IsRunning && !IsStopped && !IsCompleted)
            {
                CheckNextWave();
            }
        }

        public void RemoveSpawn(INpc npc)
        {
            var handle = _spawnedNpcs.FirstOrDefault(e => ReferenceEquals(e.Npc, npc));
            if (handle != null)
            {
                RemoveSpawn(handle);
            }
        }

        private void SpawnWaveDefinition(WaveDto definition)
        {
            ClearSpawns();
            if (definition.Npcs.Count > 0 && _spawnLocations.Length == 0)
            {
                throw new InvalidOperationException($"Cannot spawn wave {definition.WaveId} without spawn locations.");
            }

            foreach (var npcWave in definition.Npcs)
            {
                for (var spawn = 0; spawn < npcWave.Count; spawn++)
                {
                    var spawnLocation = _spawnLocations[RandomStatic.Generator.Next(0, _spawnLocations.Length)];
                    var npc = _npcBuilder
                        .Create()
                        .WithId(npcWave.NpcId)
                        .WithLocation(spawnLocation)
                        .Spawn();
                    _spawnedNpcs.Add(npc);
                }
            }
        }

        private void CheckNextWave()
        {
            if (_spawnedNpcs.Count <= 0)
            {
                SpawnNextWave();
            }
        }

        private void ClearSpawns()
        {
            foreach (var npc in _spawnedNpcs)
            {
                npc.Unregister();
            }

            _spawnedNpcs.Clear();
        }
    }
}

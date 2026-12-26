using System;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Common.Tasks;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.Dialogues;
using Hagalaz.Game.Scripts.Model.Creatures.Characters;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave
{
    public class TzHaarCaveScript : CharacterScriptBase
    {
        private TzHaarWaveController? _waveController;
        private EventHappened? _caveKillHandler;
        private EventHappened? _walkBlockHandler;
        private IRsTaskHandle? _pendingWaveTask;
        private int _dimensionId;
        private bool _runEnded;

        private readonly IMapRegionService _regionManager;
        private readonly ITzHaarCaveService _tzHaarRepository;
        private readonly IGameMessageService _gameMessaging;
        private readonly INpcBuilder _npcBuilder;

        public TzHaarCaveScript(
            ICharacterContextAccessor contextAccessor, IMapRegionService regionManager, ITzHaarCaveService tzHaarRepository,
            IGameMessageService gameMessaging, INpcBuilder npcBuilder) : base(contextAccessor)
        {
            _regionManager = regionManager;
            _tzHaarRepository = tzHaarRepository;
            _gameMessaging = gameMessaging;
            _npcBuilder = npcBuilder;
            InitializeCave();
        }

        // CharacterScriptBase invokes Initialize() before derived fields are assigned.
        protected override void Initialize()
        {
        }

        private void InitializeCave()
        {
            var waves = _tzHaarRepository.FindAllWaves().GetAwaiter().GetResult();
            if (waves.Count == 0 || !_regionManager.TryCreateDimension(out var dimension))
            {
                Character.SendChatMessage("The Fight Cave is currently unavailable. Please try again shortly.");
                // Defer past the current tick's Movement.Reset() when entered via the entrance teleport.
                _pendingWaveTask = Character.QueueTask(new RsTask(() =>
                    Character.Movement.Teleport(Teleport.Create(TzHaarConstants.CaveEntrance)), 1));
                return;
            }

            _dimensionId = dimension.Id;

            _waveController = new TzHaarWaveController(
                Character,
                _gameMessaging,
                _npcBuilder,
                waves,
                TzHaarConstants.CreateSpawnLocations(_dimensionId));

            var dto = Character.Profile.GetObject(TzHaarConstants.ProfileMinigamesTzhaarCaves, new TzHaarCaveDto());
            var savedWaveId = dto.CurrentWaveId;
            if (savedWaveId < 0 || savedWaveId > _waveController.FinalWaveId)
            {
                savedWaveId = 0;
                ResetTzhaarCaveProfile();
            }

            _caveKillHandler = Character.RegisterEventHandler(new EventHappened<CreatureKillEvent>(OnCreatureKill));

            if (savedWaveId == 0)
            {
                StartNewGame();
                return;
            }

            _waveController.CurrentWaveId = savedWaveId;
            Character.SendChatMessage($"Resuming Fight Cave at wave {savedWaveId}.");
            ScheduleDimensionEntry(ResumeSavedWave);
        }

        public void StartNewGame()
        {
            var dialog = Character.ServiceProvider.GetRequiredService<StartDialogue>();
            Character.Widgets.OpenDialogue(dialog, false);
            _walkBlockHandler = Character.RegisterEventHandler(new EventHappened<WalkAllowEvent>(_ => true));
            ScheduleDimensionEntry(BeginCenterWalk);
        }

        private void ScheduleDimensionEntry(Action afterTeleport)
        {
            _pendingWaveTask = Character.QueueTask(new RsTask(() =>
            {
                if (_runEnded || Character.Combat.IsDead || _waveController == null)
                {
                    UnregisterWalkBlock();
                    return;
                }

                Character.Movement.Teleport(Teleport.Create(Location.Create(Character.Location.X, Character.Location.Y, Character.Location.Z, _dimensionId)));
                _pendingWaveTask = Character.QueueTask(new RsTask(afterTeleport, 1));
            }, 1));
        }

        public override bool CanBeLootedBy(ICreature killer) => false;

        public override void OnDeath()
        {
            _runEnded = true;
            CleanupRuntimeHandles();
            _waveController?.AbortSpawns();
            ResetTzhaarCaveProfile();
        }

        public override void OnDetach()
        {
            CancelPendingWaveAndWalk();
            if (_runEnded || _waveController == null || _waveController.IsCompleted || _waveController.IsStopped)
            {
                ResetTzhaarCaveProfile();
                return;
            }

            UpdateTzhaarCaveProfile();
        }

        public override void OnRemove()
        {
            _runEnded = true;
            CleanupRuntimeHandles();
            _waveController?.StopWaves();
            ResetTzhaarCaveProfile();
        }

        public override void OnDestroy()
        {
            CleanupRuntimeHandles();
            _waveController?.AbortSpawns();
        }

        private void BeginCenterWalk()
        {
            if (_runEnded || Character.Combat.IsDead || _waveController == null)
            {
                UnregisterWalkBlock();
                return;
            }

            var task = new LocationReachTask(
                Character,
                TzHaarConstants.CaveCenter.Copy(_dimensionId),
                OnCenterWalkFinished,
                typeof(ICharacter));
            _pendingWaveTask = Character.QueueTask(task);
        }

        private void OnCenterWalkFinished(bool _)
        {
            UnregisterWalkBlock();
            _pendingWaveTask = null;
            if (_runEnded || Character.Combat.IsDead || _waveController == null)
            {
                return;
            }

            _waveController.SpawnNextWave();
            UpdateTzhaarCaveProfile();
        }

        private void ResumeSavedWave()
        {
            _pendingWaveTask = null;
            if (_runEnded || Character.Combat.IsDead || _waveController == null)
            {
                return;
            }

            _waveController.RestartCurrentWave();
            UpdateTzhaarCaveProfile();
        }

        private bool OnCreatureKill(CreatureKillEvent e)
        {
            if (_runEnded || Character.Combat.IsDead || _waveController == null || e.Victim is not INpc npc || !_waveController.ContainsSpawn(npc))
            {
                return false;
            }

            if (npc.Appearance.CompositeID is TzHaarConstants.TzKekId or TzHaarConstants.TzKekVariantId)
            {
                var split1 = _npcBuilder
                    .Create()
                    .WithId(TzHaarConstants.TzKekSplitId)
                    .WithLocation(npc.Location)
                    .Spawn();
                var split2 = _npcBuilder
                    .Create()
                    .WithId(TzHaarConstants.TzKekSplitId)
                    .WithLocation(npc.Location)
                    .Spawn();

                _waveController.AddSpawn(split1);
                _waveController.AddSpawn(split2);
            }

            _waveController.RemoveSpawn(npc);
            if (_waveController.IsCompleted || _waveController.IsStopped)
            {
                ResetTzhaarCaveProfile();
            }
            else
            {
                UpdateTzhaarCaveProfile();
            }

            return false;
        }

        private void CleanupRuntimeHandles()
        {
            CancelPendingWaveAndWalk();
            if (_caveKillHandler != null)
            {
                Character.UnregisterEventHandler<CreatureKillEvent>(_caveKillHandler);
                _caveKillHandler = null;
            }
        }

        private void CancelPendingWaveAndWalk()
        {
            if (_pendingWaveTask != null)
            {
                _pendingWaveTask.Cancel();
                _pendingWaveTask = null;
            }

            UnregisterWalkBlock();
        }

        private void UnregisterWalkBlock()
        {
            if (_walkBlockHandler != null)
            {
                Character.UnregisterEventHandler<WalkAllowEvent>(_walkBlockHandler);
                _walkBlockHandler = null;
            }
        }

        private void ResetTzhaarCaveProfile() =>
            Character.Profile.SetObject(TzHaarConstants.ProfileMinigamesTzhaarCaves, new TzHaarCaveDto());

        private void UpdateTzhaarCaveProfile()
        {
            if (_waveController == null)
            {
                return;
            }

            Character.Profile.SetObject(
                TzHaarConstants.ProfileMinigamesTzhaarCaves,
                new TzHaarCaveDto
                {
                    CurrentWaveId = _waveController.CurrentWaveId
                });
        }
    }
}

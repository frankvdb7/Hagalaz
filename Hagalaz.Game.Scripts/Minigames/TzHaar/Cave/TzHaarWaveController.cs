using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Logic;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.Dialogues;
using Hagalaz.Game.Scripts.Model.Widgets;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave
{
    public class TzHaarWaveController : NpcWaveController
    {
        private readonly ICharacter _character;
        private readonly IGameMessageService _gameMessaging;
        private bool _settled;

        public TzHaarWaveController(
            ICharacter character, IGameMessageService gameMessaging, INpcBuilder npcBuilder, IEnumerable<WaveDto> definitions,
            ILocation[] spawnLocations) : base(npcBuilder, definitions, spawnLocations)
        {
            _character = character;
            _gameMessaging = gameMessaging;
        }

        public override void SpawnNextWave()
        {
            base.SpawnNextWave();
            if (IsRunning)
            {
                OnWaveSpawned();
            }
        }

        public override void RestartCurrentWave()
        {
            base.RestartCurrentWave();
            if (IsRunning)
            {
                OnWaveSpawned();
            }
        }

        public override void StopWaves()
        {
            if (_settled)
            {
                return;
            }

            _settled = true;
            var completed = IsCompleted;
            var reachedWave = CurrentWaveId;

            base.StopWaves();
            _character.Movement.Teleport(Teleport.Create(TzHaarConstants.CaveEntrance));

            if (completed)
            {
                var dialog = _character.ServiceProvider.GetRequiredService<WinDialogue>();
                _character.Widgets.OpenDialogue(dialog, false);
                GrantRewardItem(TzHaarConstants.FireCapeItemId, 1);
                GrantRewardItem(TzHaarConstants.TokkulItemId, TzHaarConstants.CalculateTokkulReward(FinalWaveId));
                _ = _gameMessaging.MessageAsync(_character.DisplayName + " has just completed the Fight Caves!", GameMessageType.WorldSpecific, _character.DisplayName);
                return;
            }

            if (reachedWave <= 1)
            {
                var dialog = _character.ServiceProvider.GetRequiredService<QuitDialogue>();
                _character.Widgets.OpenDialogue(dialog, false);
                return;
            }

            var loseDialog = _character.ServiceProvider.GetRequiredService<LoseDialogue>();
            _character.Widgets.OpenDialogue(loseDialog, false);
            GrantRewardItem(TzHaarConstants.TokkulItemId, TzHaarConstants.CalculateTokkulReward(reachedWave));
        }

        private void OnWaveSpawned()
        {
            if (CurrentWaveId == FinalWaveId)
            {
                var dialog = _character.ServiceProvider.GetRequiredService<JadDialogue>();
                _character.Widgets.OpenDialogue(dialog, false);
            }

            var script = _character.ServiceProvider.GetRequiredService<DefaultWidgetScript>();
            _character.Widgets.OpenWidget(TzHaarConstants.WaveWidgetId, _character.GameClient.IsScreenFixed ? 49 : 69, 1, script, false);
            _character.Configurations.SendStandardConfiguration(TzHaarConstants.WaveConfigId, CurrentWaveId);
        }

        private void GrantRewardItem(int itemId, int count)
        {
            if (count <= 0)
            {
                return;
            }

            var itemBuilder = _character.ServiceProvider.GetRequiredService<IItemBuilder>();
            var item = itemBuilder.Create().WithId(itemId).WithCount(count).Build();
            if (_character.Inventory.AddItem(item))
            {
                return;
            }

            var groundItemBuilder = _character.ServiceProvider.GetRequiredService<IGroundItemBuilder>();
            groundItemBuilder.Create()
                .WithItem(item)
                .WithLocation(TzHaarConstants.CaveEntrance)
                .WithOwner(_character)
                .Spawn();
            _character.SendChatMessage("Your inventory is full, so your reward has been placed on the ground outside the cave.");
        }
    }
}

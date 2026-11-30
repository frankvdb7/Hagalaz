using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Resources;
using Hagalaz.Game.Abstractions.Features.States.Effects;

namespace Hagalaz.Game.Scripts.Skills.Thieving
{
    /// <summary>
    ///     A static class for thieving.
    /// </summary>
    public static class Thieving
    {
        /// <summary>
        ///     The stun animation.
        /// </summary>
        public const short StunAnimation = 422;

        /// <summary>
        ///     The stunned animation
        /// </summary>
        public const short StunnedAnimation = 424;

        /// <summary>
        ///     The pick pocketing animation.
        /// </summary>
        public const short PickPocketingAnimation = 881;

        /// <summary>
        ///     The double loot animation.
        /// </summary>
        public const short DoubleLootAnimation = 5074;

        /// <summary>
        ///     The double loot graphic.
        /// </summary>
        public const short DoubleLootGraphic = 873;

        /// <summary>
        ///     The triple loot animation.
        /// </summary>
        public const short TripleLootAnimation = 5075;

        /// <summary>
        ///     The triple loot graphic.
        /// </summary>
        public const short TripleLootGraphic = 874;

        /// <summary>
        ///     The quadruple animation.
        /// </summary>
        public const short QuadrupleLootAnimation = 5078;

        /// <summary>
        ///     The quadruple loot graphic.
        /// </summary>
        public const short QuadrupleLootGraphic = 875;

        /// <summary>
        ///     Steals the specified clicker.
        /// </summary>
        /// <param name="clicker">The clicker.</param>
        /// <param name="obj">The obj.</param>
        /// <param name="stall">The stall.</param>
        /// <param name="cancellationToken">Cancels the action.</param>
        public static async Task Steal(
            ICharacter clicker,
            IGameObject obj,
            Stall stall,
            System.Threading.CancellationToken cancellationToken = default)
        {
            var definition = stall.Definition;
            if (definition == null)
            {
                return;
            }

            if (clicker.HasState<ThievingStallState>())
            {
                return;
            }
            // check if the object isn't empty.
            var regionService = clicker.ServiceProvider.GetRequiredService<IMapRegionService>();
            var region = regionService.FindMapRegion(obj.Location.RegionId, obj.Location.Dimension);
            var checkObj = region?.FindStandardGameObject(obj.Location.RegionLocalX, obj.Location.RegionLocalY, obj.Location.Z);
            if (checkObj == null || checkObj.Id != obj.Id)
            {
                return;
            }

            var lootTableId = obj.Definition.LootTableId;
            var lootService = clicker.ServiceProvider.GetRequiredService<ILootService>();
            var lootTable = await lootService.FindGameObjectLootTable(lootTableId);
            cancellationToken.ThrowIfCancellationRequested();
            if (lootTable == null)
            {
                return;
            }

            if (clicker.Statistics.GetSkillLevel(StatisticsConstants.Thieving) < definition.RequiredLevel)
            {
                clicker.SendChatMessage("You need a thieving level of " + definition.RequiredLevel + " in order to steal from this stall!");
                return;
            }

            var maximumLootCount = lootTable.MaxResultCount;
            if (clicker.Inventory.Items.FreeSlots < maximumLootCount)
            {
                clicker.SendChatMessage(GameStrings.InventoryFull);
                return;
            }

            clicker.AddState(new ThievingStallState());
            clicker.QueueTask(new StandardStealTask(clicker, obj, definition, 2));
        }

        /// <summary>
        ///     Picks the pocket.
        /// </summary>
        /// <param name="clicker">The clicker.</param>
        /// <param name="npc">The NPC.</param>
        /// <param name="definition">The definition.</param>
        /// <param name="cancellationToken">Cancels the action.</param>
        public static async Task PickPocket(
            ICharacter clicker,
            INpc npc,
            ThievingPickpocketDefinitionDto definition,
            System.Threading.CancellationToken cancellationToken = default)
        {
            if (clicker.HasState<ThievingNpcState>())
            {
                return;
            }

            var lootTableId = npc.Definition.PickPocketingLootTableId;
            var lootService = clicker.ServiceProvider.GetRequiredService<ILootService>();
            var lootTable = await lootService.FindGameObjectLootTable(lootTableId);
            cancellationToken.ThrowIfCancellationRequested();
            if (lootTable == null)
            {
                return;
            }

            if (clicker.Statistics.GetSkillLevel(StatisticsConstants.Thieving) < definition.RequiredLevel)
            {
                clicker.SendChatMessage("You need a thieving level of " + definition.RequiredLevel + " in order to pickpocket this npc!");
                return;
            }

            var maximumLootCount = lootTable.MaxResultCount;
            /*lock (clicker.Inventory.Items.GetLock())
			{
				if (clicker.Inventory.Items.FreeSlots < maximumLootCount)
				{
					clicker.SendMessage(GameMessages.INVENTORY_FULL);
					return;
				}
			}*/
            clicker.AddState(new ThievingNpcState());
            clicker.QueueTask(new StandardPickPocketTask(clicker, npc, definition, maximumLootCount, 2));
        }
    }
}

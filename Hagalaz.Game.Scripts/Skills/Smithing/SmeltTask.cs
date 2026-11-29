using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Logic.Random;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common;
using Hagalaz.Game.Common.Events;

namespace Hagalaz.Game.Scripts.Skills.Smithing
{
    /// <summary>
    /// 
    /// </summary>
    public class SmeltTask : RsTickTask
    {
        private readonly IItemBuilder _itemBuilder;
        private readonly IRandomProvider _randomProvider;

        public SmeltTask(ICharacterContextAccessor characterContextAccessor, IItemBuilder itemBuilder, IItemService itemService, IRandomProvider randomProvider)
        {
            _itemBuilder = itemBuilder;
            Performer = characterContextAccessor.Context.Character;
            TickActionMethod = PerformTickImpl;
            _itemService = itemService;
            _randomProvider = randomProvider;
            _interruptEvent = Performer.RegisterEventHandler<CreatureInterruptedEvent>(_ =>
            {
                Cancel();
                return false;
            });
        }

        /// <summary>
        /// 
        /// </summary>
        private readonly EventHappened? _interruptEvent;

        /// <summary>
        ///     Contains performer.
        /// </summary>
        private ICharacter Performer { get; }

        /// <summary>
        ///     The definition.
        /// </summary>
        public SmithingDto Definition { get; set; } = null!;

        /// <summary>
        ///     The times performed.
        /// </summary>
        private int SmeltCount { get; set; }

        /// <summary>
        ///     The times to perform.
        /// </summary>
        public int TotalSmeltCount { get; set; }

        /// <summary>
        ///     The item manager
        /// </summary>
        private readonly IItemService _itemService;

        /// <summary>
        ///     Contains tick implementation.
        /// </summary>
        /// <returns></returns>
        private void PerformTickImpl()
        {
            if (SmeltCount == TotalSmeltCount)
            {
                Cancel();
                return;
            }

            if (TickCount == 1 || TickCount % 6 == 0)
            {
                var ores = Definition.RequiredOres;
                foreach (var ore in ores)
                {
                    if (Performer.Inventory.Items.Contains(ore.Id, ore.Count))
                    {
                        continue;
                    }

                    Performer.SendChatMessage("You need " + _itemService.FindItemDefinitionById(ore.Id).Name.ToLower() + " to create a " +
                                              _itemService.FindItemDefinitionById(Definition.BarId).Name.ToLower() + ".");
                    Cancel();
                    return;
                }

                Performer.QueueAnimation(Animation.Create(897));
                Performer.SendChatMessage("You place the required ores and attempt to create a bar of " +
                                          _itemService.FindItemDefinitionById(Definition.BarId).Name.ToLower().Replace(" bar", "") + ".");
                return;
            }

            if (TickCount % 3 == 0)
            {
                SmeltCount++;
                if (!TryConsumeOres())
                {
                    Cancel();
                    return;
                }

                if (IsSuccess())
                {
                    Performer.SendChatMessage("You retrieve a bar of " +
                                              _itemService.FindItemDefinitionById(Definition.BarId).Name.ToLower().Replace(" bar", "") + ".");
                    Performer.Inventory.AddItem(_itemBuilder.Create().WithId(Definition.BarId).Build());
                    Performer.Statistics.AddExperience(StatisticsConstants.Smithing, Definition.SmeltingExperience);
                }
                else
                {
                    Performer.SendChatMessage("The ore is too impure and you fail to refine it.");
                }
            }
        }

        /// <summary>
        ///     Consumes the whole recipe as one commit; nothing is consumed when any ore is missing.
        /// </summary>
        private bool TryConsumeOres()
        {
            using var transaction = ItemContainerTransaction.Begin(Performer.Inventory);
            foreach (var ore in Definition.RequiredOres)
            {
                if (!Performer.Inventory.TryRemoveItemExact(_itemBuilder.Create().WithId(ore.Id).WithCount(ore.Count).Build()))
                {
                    return false;
                }
            }

            transaction.Commit();
            return true;
        }

        /// <summary>
        ///     Determines whether this instance is succes.
        /// </summary>
        /// <returns>
        ///     <c>true</c> if this instance is succes; otherwise, <c>false</c>.
        /// </returns>
        private bool IsSuccess()
        {
            // iron ore
            if (Definition.BarId == 2351)
            {
                return IsIronSmeltSuccessful(Performer.Statistics.GetSkillLevel(StatisticsConstants.Smithing), _randomProvider.Next(100));
            }

            return true;
        }

        /// <summary>
        ///     Iron smelting success percentage: 50% at level 15, +1% per level, capped at 80% from level 45.
        /// </summary>
        internal static int GetIronSmeltChancePercent(int smithingLevel) => System.Math.Clamp(smithingLevel + 35, 50, 80);

        /// <summary>
        ///     Succeeds when <paramref name="roll" /> (uniform in 0-99) is strictly below the chance percentage.
        /// </summary>
        internal static bool IsIronSmeltSuccessful(int smithingLevel, int roll) => roll < GetIronSmeltChancePercent(smithingLevel);

        /// <summary>
        /// 
        /// </summary>
        public override void Cancel()
        {
            base.Cancel();
            Performer.UnregisterEventHandler<CreatureInterruptedEvent>(_interruptEvent!);
        }
    }
}

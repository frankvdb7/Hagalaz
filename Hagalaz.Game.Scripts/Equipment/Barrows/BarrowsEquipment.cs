using System;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;

namespace Hagalaz.Game.Scripts.Equipment.Barrows
{
    /// <summary>
    ///     Owns the rules shared by every Barrows set: complete-set detection and degradation.
    ///     A concrete set supplies its ordered item IDs and applies its own effect state.
    /// </summary>
    public abstract class BarrowsEquipment : DegradingEquipment
    {
        private const int StagesPerPart = 5;
        private const int DegradedTicks = 22500; // 1/4 of 90.000
        private static ReadOnlySpan<int> FullRepairCosts => [60000, 100000, 90000, 80000];

        /// <summary>
        ///     The set's 20 item IDs, ordered hat, weapon, chest, legs. Each part lists its original
        ///     (undegraded) ID followed by its four degraded IDs.
        /// </summary>
        protected abstract ReadOnlySpan<int> ItemIds { get; }

        /// <summary>
        ///     Determines whether hat, weapon, chest and legs are all pieces of this set, at any degradation stage.
        /// </summary>
        protected bool HasCompleteSet(ICharacter character) =>
            IsSetPiece(character.Equipment[EquipmentSlot.Hat])
            && IsSetPiece(character.Equipment[EquipmentSlot.Weapon])
            && IsSetPiece(character.Equipment[EquipmentSlot.Chest])
            && IsSetPiece(character.Equipment[EquipmentSlot.Legs]);

        /// <summary>
        ///     Gets the degration ticks for one degradable item.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns></returns>
        public sealed override int GetDegrationTicks(IItem item) => IsOriginalPiece(item.Id) ? 0 : DegradedTicks;

        /// <summary>
        ///     Gets the degration on death factor.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns></returns>
        public sealed override double GetDegrationOnDeathFactor(IItem item) => 0.80;

        /// <summary>
        ///     Gets the degraded item identifier. An original piece degrades to the next ID declared for its part;
        ///     every later stage degrades to <c>id + 1</c>.
        /// </summary>
        /// <param name="item">The current.</param>
        /// <returns></returns>
        public sealed override int GetDegradedItemID(IItem item) => IsOriginalPiece(item.Id) ? ItemIds[ItemIds.IndexOf(item.Id) + 1] : item.Id + 1;

        internal (int ItemId, int Cost)? QuoteRepair(IItem item, int smithingLevel)
        {
            var index = ItemIds.IndexOf(item.Id);
            var broken = index < 0;
            if (broken)
                index = ItemIds.IndexOf(item.Id - 1);

            var stage = index % StagesPerPart;
            if (index < 0 || stage == 0 || (broken && stage != StagesPerPart - 1))
                return null;

            var ticks = broken ? 0 : item.ExtraData is [var first, ..] ? first : -1;
            var remainingInStage = ticks == -1 ? DegradedTicks : Math.Clamp(ticks, 0, DegradedTicks);
            var remaining = (StagesPerPart - stage - 1) * DegradedTicks + remainingInStage;
            var wear = 1 - remaining / ((StagesPerPart - 1m) * DegradedTicks);
            var discount = 1 - Math.Clamp(smithingLevel, 1, 99) / 200m;
            var cost = (int)(FullRepairCosts[index / StagesPerPart] * wear * discount);
            return (ItemIds[index - stage], Math.Max(cost, 1));
        }

        private bool IsSetPiece(IItem? item) => item != null && ItemIds.Contains(item.Id);

        private bool IsOriginalPiece(int itemId)
        {
            var index = ItemIds.IndexOf(itemId);
            return index >= 0 && index % StagesPerPart == 0;
        }
    }
}

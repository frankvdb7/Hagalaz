using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Items;

namespace Hagalaz.Game.Abstractions.Collections
{
    /// <summary>
    /// Owns fixed-capacity item slots and the shared item mutation algorithms.
    /// </summary>
    internal sealed class ItemContainerStorage : IReadOnlyItemContainer
    {
        /// <summary>
        /// The internal array storing the item objects.
        /// </summary>
        private IItem?[] Items;

        /// <summary>
        /// When an item's count is reduced to zero, if this value is not -1, the item's count
        /// is reset to this value instead of being removed from the container.
        /// </summary>
        private readonly int _countToResetTo;

        private int _version;


        /// <summary>The current storage mutation revision.</summary>
        internal int MutationRevision => _version;

        /// <summary>
        /// Advances the storage revision after an item-state mutation.
        /// </summary>
        private void AdvanceRevision() => _version++;

        /// <summary>
        /// Gets the item at the specified index in the container.
        /// </summary>
        /// <param name="index">The zero-based index of the item to retrieve.</param>
        /// <returns>The <see cref="IItem"/> at the specified index, or <c>null</c> if the slot is empty.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown if the index is out of the valid range for the container.</exception>
        public IItem? this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Items.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return Items[index];
            }
        }

        /// <summary>
        /// Gets the total number of slots this container can hold.
        /// </summary>
        public int Capacity { get; }

        /// <summary>
        /// Gets the storage behavior of this container, such as how it handles item stacking.
        /// </summary>
        public StorageType Type { get; }

        /// <summary>Count assigned to an item when it is depleted, or -1 to remove the slot.</summary>
        public int CountToResetTo => _countToResetTo;

        /// <summary>
        /// Gets the number of empty slots in the container.
        /// </summary>
        public int FreeSlots => Items.Count(t => t == null);

        /// <summary>
        /// Gets the number of occupied slots in the container.
        /// </summary>
        public int TakenSlots => Items.Count(t => t != null);

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemContainerStorage"/> class with a specified storage type and capacity.
        /// </summary>
        /// <param name="type">The storage behavior type for the container.</param>
        /// <param name="capacity">The maximum number of slots the container can hold.</param>
        /// <param name="countToResetTo">The count to restore when removing an entire stack, or -1 to clear the slot.</param>
        public ItemContainerStorage(StorageType type, int capacity, int countToResetTo = -1)
        {
            Type = type;
            Capacity = capacity;
            _countToResetTo = countToResetTo;
            Items = new IItem[capacity];
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemContainerStorage"/> class with a specified storage type, capacity, and an initial set of items.
        /// </summary>
        /// <param name="type">The storage behavior type for the container.</param>
        /// <param name="items">The initial collection of items to populate the container with.</param>
        /// <param name="capacity">The maximum number of slots the container can hold.</param>
        /// <param name="countToResetTo">The count to restore when removing an entire stack, or -1 to clear the slot.</param>
        public ItemContainerStorage(StorageType type, IEnumerable<IItem> items, int capacity, int countToResetTo = -1)
            : this(type, capacity, countToResetTo)
        {
            ArgumentNullException.ThrowIfNull(items);

            if (items is ICollection<IItem?> c)
            {
                c.CopyTo(Items, 0);
            }
            else
            {
                using (var en = items.GetEnumerator())
                {
                    while (en.MoveNext())
                    {
                        AddInitialItem(en.Current);
                    }
                }
            }
        }

        /// <summary>Applies the exact item-transfer algorithm; the owning boundaries validate synchronization.</summary>
        internal bool TryTransferTo(
            ItemContainerStorage destination,
            IItem item,
            int count,
            int preferredSourceSlot,
            int destinationSlot,
            IItem? destinationItem,
            out HashSet<int> sourceSlots,
            out HashSet<int> destinationSlots)
        {
            ArgumentNullException.ThrowIfNull(destination);
            ArgumentNullException.ThrowIfNull(item);

            var changedSourceSlots = new HashSet<int>();
            var changedDestinationSlots = new HashSet<int>();
            sourceSlots = changedSourceSlots;
            destinationSlots = changedDestinationSlots;

            if (count <= 0 || ReferenceEquals(this, destination))
            {
                return false;
            }

            if (destinationSlot < -1)
            {
                return false;
            }

            var removals = new List<(int Slot, int Count, IItem Item)>();
            if (!TryCreateRemovalPlan(item, count, preferredSourceSlot, removals))
            {
                return false;
            }

            var destinationTemplate = destinationItem ?? item;
            var isTransformed = destinationItem != null;
            if (destination.CannotAcceptExpandedNonStackableTransfer(destinationTemplate, isTransformed, count, destinationSlot, removals))
            {
                return false;
            }

            var incomingItems = CreateIncomingItems(destination, destinationTemplate, isTransformed, removals);
            var simulatedItems = new IItem?[destination.Items.Length];
            for (var i = 0; i < destination.Items.Length; i++)
            {
                simulatedItems[i] = destination.Items[i]?.Clone(destination.Items[i]!.Count);
            }

            var simulatedIncoming = incomingItems.Select(incoming => incoming.Item.Clone(incoming.Item.Count)).ToArray();
            var slotOrigins = new int[simulatedItems.Length];
            Array.Fill(slotOrigins, -1);

            if (destinationSlot >= 0)
            {
                if ((uint)destinationSlot >= (uint)simulatedItems.Length)
                {
                    return false;
                }

                foreach (var incoming in simulatedIncoming)
                {
                    if (incoming == null || !ApplyAddAt(simulatedItems, destinationSlot, incoming, destination.Type == StorageType.AlwaysStack))
                    {
                        return false;
                    }
                }

                if (simulatedItems[destinationSlot] != null)
                {
                    destinationSlots.Add(destinationSlot);
                    if (destination.Items[destinationSlot] == null)
                    {
                        slotOrigins[destinationSlot] = 0;
                    }
                }
            }
            else if (!destination.ApplyAddRange(simulatedItems, simulatedIncoming, destinationSlots, slotOrigins))
            {
                return false;
            }

            for (var slot = 0; slot < simulatedItems.Length; slot++)
            {
                if (simulatedItems[slot] != null && destination.Items[slot] == null &&
                    (uint)slotOrigins[slot] >= (uint)incomingItems.Count)
                {
                    return false;
                }
            }

            var committedDestination = (IItem?[])destination.Items.Clone();
            ApplyRemovalPlan(removals, changedSourceSlots);

            for (var slot = 0; slot < simulatedItems.Length; slot++)
            {
                if (simulatedItems[slot] is not { } simulatedItem)
                {
                    continue;
                }

                if (destination.Items[slot] is { } existingItem)
                {
                    existingItem.Count = simulatedItem.Count;
                    continue;
                }

                var incoming = incomingItems[slotOrigins[slot]];
                var newItem = incoming.Original ?? incoming.Item;
                newItem.Count = simulatedItem.Count;
                committedDestination[slot] = newItem;
            }

            destination.Items = committedDestination;
            AdvanceRevision();
            destination.AdvanceRevision();
            return true;
        }

        private bool CannotAcceptExpandedNonStackableTransfer(
            IItem destinationTemplate,
            bool isTransformed,
            int count,
            int destinationSlot,
            IReadOnlyList<(int Slot, int Count, IItem Item)> removals)
        {
            if (Type == StorageType.AlwaysStack || destinationTemplate.ItemDefinition.Stackable || destinationTemplate.ItemDefinition.Noted)
            {
                return false;
            }

            IItem IncomingTemplate((int Slot, int Count, IItem Item) removal) => isTransformed ? destinationTemplate : removal.Item;

            if (destinationSlot >= 0)
            {
                if ((uint)destinationSlot >= (uint)Items.Length)
                {
                    return true;
                }

                var incoming = IncomingTemplate(removals[0]);
                var slotItem = Items[destinationSlot];
                if (slotItem != null)
                {
                    if (slotItem.Id != incoming.Id || !slotItem.ItemScript.CanStackItem(slotItem, incoming, false))
                    {
                        return true;
                    }

                    return count > int.MaxValue - (long)slotItem.Count;
                }

                if (count == 1)
                {
                    return false;
                }

                var nextIncoming = removals[0].Count > 1 ? incoming : IncomingTemplate(removals[1]);
                return !incoming.ItemScript.CanStackItem(incoming, nextIncoming, false);
            }

            if (FreeSlots >= count)
            {
                return false;
            }

            var firstIncoming = IncomingTemplate(removals[0]);
            foreach (var slotItem in Items)
            {
                if (slotItem != null && slotItem.Id == firstIncoming.Id && slotItem.ItemScript.CanStackItem(slotItem, firstIncoming, false))
                {
                    return count > int.MaxValue - (long)slotItem.Count;
                }
            }

            foreach (var slotItem in Items)
            {
                if (slotItem == null)
                {
                    continue;
                }

                foreach (var removal in removals)
                {
                    var incoming = IncomingTemplate(removal);
                    if (slotItem.Id == incoming.Id && slotItem.ItemScript.CanStackItem(slotItem, incoming, false))
                    {
                        return false;
                    }
                }
            }

            foreach (var removal in removals)
            {
                var incoming = IncomingTemplate(removal);
                if (incoming.ItemScript.CanStackItem(incoming, incoming, false))
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryCreateRemovalPlan(
            IItem item,
            int count,
            int preferredSourceSlot,
            List<(int Slot, int Count, IItem Item)> removals)
        {
            long available = 0;
            foreach (var sourceItem in Items)
            {
                if (sourceItem != null && sourceItem.Count > 0 && sourceItem.Equals(item))
                {
                    available += sourceItem.Count;
                }
            }

            if (available < count)
            {
                return false;
            }

            var remaining = count;
            if ((uint)preferredSourceSlot < (uint)Items.Length &&
                Items[preferredSourceSlot] is { Count: > 0 } preferredItem && preferredItem.Equals(item))
            {
                AddRemoval(preferredSourceSlot, preferredItem);
            }

            for (var slot = 0; remaining > 0 && slot < Items.Length; slot++)
            {
                if (slot == preferredSourceSlot || Items[slot] is not { Count: > 0 } sourceItem || !sourceItem.Equals(item))
                {
                    continue;
                }

                AddRemoval(slot, sourceItem);
            }

            return remaining == 0;

            void AddRemoval(int slot, IItem sourceItem)
            {
                var removed = Math.Min(sourceItem.Count, remaining);
                removals.Add((slot, removed, sourceItem));
                remaining -= removed;
            }
        }

        /// <summary>
        /// Removes a complete requested quantity using the exact-removal behavior
        /// used by exact removal and cross-container transfer.
        /// </summary>
        public bool TryRemoveExact(IItem item, int preferredSlot, out HashSet<int> slotsToUpdate)
        {
            ArgumentNullException.ThrowIfNull(item);
            return TryRemoveExact(item, item.Count, preferredSlot, out slotsToUpdate);
        }

        /// <summary>
        /// Removes a complete requested quantity using the exact-removal behavior
        /// used by exact removal and cross-container transfer.
        /// </summary>
        public bool TryRemoveExact(IItem item, int count, int preferredSlot, out HashSet<int> slotsToUpdate)
        {
            ArgumentNullException.ThrowIfNull(item);
            slotsToUpdate = [];
            var removals = new List<(int Slot, int Count, IItem Item)>();
            if (count <= 0)
            {
                return false;
            }

            if (!TryCreateRemovalPlan(item, count, preferredSlot, removals))
            {
                return false;
            }

            ApplyRemovalPlan(removals, slotsToUpdate);
            AdvanceRevision();

            return true;
        }

        private void ApplyRemovalPlan(IReadOnlyList<(int Slot, int Count, IItem Item)> removals, HashSet<int> slotsToUpdate)
        {
            foreach (var removal in removals)
            {
                var sourceItem = Items[removal.Slot]!;
                if (removal.Count == sourceItem.Count)
                {
                    if (_countToResetTo == -1)
                    {
                        Items[removal.Slot] = null;
                    }
                    else
                    {
                        sourceItem.Count = _countToResetTo;
                    }
                }
                else
                {
                    sourceItem.Count -= removal.Count;
                }

                slotsToUpdate.Add(removal.Slot);
            }
        }

        private List<(IItem Item, IItem? Original)> CreateIncomingItems(
            ItemContainerStorage destination,
            IItem destinationTemplate,
            bool isTransformed,
            IReadOnlyList<(int Slot, int Count, IItem Item)> removals)
        {
            var incoming = new List<(IItem Item, IItem? Original)>();
            var splitIntoUnits = destination.Type != StorageType.AlwaysStack &&
                                 !destinationTemplate.ItemDefinition.Stackable &&
                                 !destinationTemplate.ItemDefinition.Noted;

            foreach (var removal in removals)
            {
                var canMoveInstance = !isTransformed && removal.Count == removal.Item.Count && _countToResetTo == -1;
                if (splitIntoUnits)
                {
                    for (var unit = 0; unit < removal.Count; unit++)
                    {
                        incoming.Add((
                            (isTransformed ? destinationTemplate : removal.Item).Clone(1),
                            canMoveInstance && unit == 0 ? removal.Item : null));
                    }
                }
                else
                {
                    incoming.Add(((isTransformed ? destinationTemplate : removal.Item).Clone(removal.Count),
                        canMoveInstance ? removal.Item : null));
                }
            }

            return incoming;
        }

        private static bool ApplyAddAt(IItem?[] targetItems, int slot, IItem item, bool alwaysStack)
        {
            if (!alwaysStack && !item.ItemDefinition.Stackable && !item.ItemDefinition.Noted && item.Count != 1)
            {
                return false;
            }

            var slotItem = targetItems[slot];
            if (slotItem != null)
            {
                if (slotItem.Id != item.Id || !slotItem.ItemScript.CanStackItem(slotItem, item, alwaysStack))
                {
                    return false;
                }

                var total = slotItem.Count + (long)item.Count;
                if (total > int.MaxValue)
                {
                    return false;
                }

                slotItem.Count = (int)total;
                return true;
            }

            targetItems[slot] = item;
            return true;
        }

        /// <summary>
        /// Checks if the container has enough space to add a given item, considering stacking rules.
        /// </summary>
        /// <param name="item">The item to check space for.</param>
        /// <returns><c>true</c> if the item can be added; otherwise, <c>false</c>.</returns>
        public bool HasSpaceFor(IItem item)
        {
            foreach (var localItem in Items)
            {
                if (localItem != null && localItem.Id == item.Id && localItem.ItemScript.CanStackItem(localItem, item, Type == StorageType.AlwaysStack))
                {
                    long total = localItem.Count + (long)item.Count;
                    return total <= int.MaxValue;
                }
            }

            if (Type == StorageType.AlwaysStack || item.ItemDefinition.Stackable || item.ItemDefinition.Noted)
            {
                // Not existing in container.
                var slot = GetFreeSlot();
                return slot != -1;
            }

            return FreeSlots >= item.Count;
        }

        public bool TryGetTransferableItemCount(IItem item, int requestedCount, out int transferCount,
            out bool wasLimitedByFreeSlots)
        {
            ArgumentNullException.ThrowIfNull(item);
            transferCount = 0;
            wasLimitedByFreeSlots = false;
            if (requestedCount <= 0) return false;

            var stack = Type == StorageType.AlwaysStack || item.ItemDefinition.Stackable || item.ItemDefinition.Noted;
            var requiredSlots = 0;
            if (stack)
            {
                if (GetSlotByItem(item) != -1)
                {
                    var total = GetCount(item) + (long)requestedCount;
                    if (total > int.MaxValue) return false;
                }
                else
                {
                    requiredSlots = 1;
                }
            }
            else
            {
                requiredSlots = requestedCount;
            }

            var freeSlots = FreeSlots;
            if (freeSlots < requiredSlots)
            {
                wasLimitedByFreeSlots = true;
                if (stack || freeSlots <= 0) return false;
                transferCount = freeSlots;
                return true;
            }

            transferCount = requestedCount;
            return true;
        }

        /// <summary>
        /// Checks if the container has enough space to add a collection of items.
        /// </summary>
        /// <param name="items">The collection of items to check space for.</param>
        /// <returns><c>true</c> if all items can be added; otherwise, <c>false</c>.</returns>
        public bool HasSpaceForRange(IEnumerable<IItem?> items)
        {
            ArgumentNullException.ThrowIfNull(items);

            var simulatedItems = new IItem?[Items.Length];
            for (var i = 0; i < Items.Length; i++)
            {
                simulatedItems[i] = Items[i]?.Clone(Items[i]!.Count);
            }

            var simulatedRange = items.Select(item => item is null ? null : item.Clone(item.Count)).ToArray();
            return ApplyAddRange(simulatedItems, simulatedRange, []);
        }


        /// <summary>
        /// Adds an item to a specific slot in the container. Ordinary storage accepts one non-stackable item per slot;
        /// always-stack storage may store multiple units in one slot.
        /// </summary>
        /// <param name="slot">The zero-based index of the slot to add the item to.</param>
        /// <param name="item">The item to add.</param>
        /// <param name="changedSlots">Receives the indices of slots changed by the addition.</param>
        /// <returns><c>true</c> if the item was successfully added; otherwise, <c>false</c>.</returns>
        public bool TryAdd(int slot, IItem item, out HashSet<int> changedSlots)
        {
            changedSlots = [];
            if (slot < 0 || slot >= Capacity)
            {
                return false;
            }

            if (!ApplyAddAt(Items, slot, item, Type == StorageType.AlwaysStack))
            {
                return false;
            }

            changedSlots.Add(slot);
            AdvanceRevision();

            return true;
        }

        /// <summary>
        /// Adds an item to the container. It will either stack with an existing item or be placed in the first available free slot.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <param name="changedSlots">Receives the indices of slots changed by the addition.</param>
        /// <returns><c>true</c> if the item was successfully added; otherwise, <c>false</c>.</returns>
        public bool TryAdd(IItem item, out HashSet<int> changedSlots)
        {
            changedSlots = [];
            var stacked = false;
            for (var slot = 0; slot < Items.Length; slot++)
            {
                var slotItem = Items[slot];

                // If an identical item is located in this container.
                if (slotItem != null && slotItem.Id == item.Id && slotItem.ItemScript.CanStackItem(slotItem, item, Type == StorageType.AlwaysStack))
                {
                    var total = slotItem.Count + (long)item.Count;
                    if (total > int.MaxValue) return false;
                    slotItem.Count = (int)total;
                    changedSlots.Add(slot);
                    _version++;
                    stacked = true;
                    break;
                }
            }

            if (!stacked && (Type == StorageType.AlwaysStack || item.ItemDefinition.Stackable || item.ItemDefinition.Noted))
            {
                // Not existing in container.
                var slot = GetFreeSlot();
                if (slot == -1) return false;
                Items[slot] = item;
                changedSlots.Add(slot);
                _version++;
            }
            else if (!stacked)
            {
                if (FreeSlots < item.Count)
                {
                    return false;
                }

                var addedItems = new IItem[item.Count];
                for (var i = 0; i < addedItems.Length; i++)
                {
                    addedItems[i] = item.Clone();
                    addedItems[i].Count = 1;
                }

                changedSlots = new HashSet<int>(addedItems.Length);
                for (var i = 0; i < addedItems.Length; i++)
                {
                    var freeSlot = GetFreeSlot();
                    Items[freeSlot] = addedItems[i];
                    changedSlots.Add(freeSlot);
                }

                _version++;
            }

            return true;
        }

        /// <summary>
        /// Adds a collection of items to this container.
        /// </summary>
        /// <param name="newItems">The collection of items to add.</param>
        /// <param name="slotsToUpdate">Receives the indices of slots changed by the additions.</param>
        /// <returns><c>true</c> if all items were added successfully; otherwise, <c>false</c>.</returns>
        public bool TryAddRange(IEnumerable<IItem?> newItems, out HashSet<int> slotsToUpdate)
        {
            ArgumentNullException.ThrowIfNull(newItems);
            var incomingItems = newItems.ToArray();
            slotsToUpdate = [];
            var simulatedItems = Items.Select(item => item?.Clone(item.Count)).ToArray();
            var simulatedIncoming = incomingItems.Select(item => item?.Clone(item.Count)).ToArray();
            var slotOrigins = new int[Items.Length];
            Array.Fill(slotOrigins, -1);
            if (!ApplyAddRange(simulatedItems, simulatedIncoming, slotsToUpdate, slotOrigins))
            {
                slotsToUpdate.Clear();
                return false;
            }

            if (slotsToUpdate.Count == 0)
            {
                return true;
            }

            var committedItems = (IItem?[])Items.Clone();
            for (var slot = 0; slot < simulatedItems.Length; slot++)
            {
                if (simulatedItems[slot] is not { } simulatedItem)
                {
                    continue;
                }

                if (Items[slot] is { } existingItem)
                {
                    existingItem.Count = simulatedItem.Count;
                    continue;
                }

                var incoming = incomingItems[slotOrigins[slot]]!;
                var stacks = Type == StorageType.AlwaysStack || incoming.ItemDefinition.Stackable || incoming.ItemDefinition.Noted;
                var newItem = stacks ? incoming : incoming.Clone();
                newItem.Count = simulatedItem.Count;
                committedItems[slot] = newItem;
            }

            Items = committedItems;
            AdvanceRevision();

            return true;
        }

        private void AddInitialItem(IItem item)
        {
            if (ApplyAddRange([item], new HashSet<int>()))
            {
                _version++;
            }
        }

        private bool ApplyAddRange(IEnumerable<IItem?> newItems, HashSet<int> slotsToUpdate) =>
            ApplyAddRange(Items, newItems.ToArray(), slotsToUpdate);

        private bool ApplyAddRange(IItem?[] targetItems, IReadOnlyList<IItem?> newItems, HashSet<int> slotsToUpdate, int[]? slotOrigins = null)
        {
            for (var inputIndex = 0; inputIndex < newItems.Count; inputIndex++)
            {
                var current = newItems[inputIndex];
                if (current == null)
                {
                    continue;
                }

                for (var i = 0; i < targetItems.Length; i++)
                {
                    var item = targetItems[i];
                    if (item == null || item.Id != current.Id || !item.ItemScript.CanStackItem(item, current, Type == StorageType.AlwaysStack))
                    {
                        continue;
                    }

                    var total = item.Count + (long)current.Count;
                    if (total > int.MaxValue)
                    {
                        return false;
                    }

                    item.Count = (int)total;
                    slotsToUpdate.Add(i);
                    goto end;
                }

                if (Type == StorageType.AlwaysStack || current.ItemDefinition.Stackable || current.ItemDefinition.Noted)
                {
                    var slot = GetFreeSlot(targetItems);
                    if (slot == -1)
                    {
                        return false;
                    }

                    targetItems[slot] = current;
                    slotsToUpdate.Add(slot);
                    if (slotOrigins != null)
                    {
                        slotOrigins[slot] = inputIndex;
                    }
                }
                else
                {
                    if (targetItems.Count(item => item == null) < current.Count)
                    {
                        return false;
                    }

                    for (var j = 0; j < current.Count; j++)
                    {
                        var freeSlot = GetFreeSlot(targetItems);
                        targetItems[freeSlot] = current.Clone();
                        targetItems[freeSlot]!.Count = 1;
                        slotsToUpdate.Add(freeSlot);
                        if (slotOrigins != null)
                        {
                            slotOrigins[freeSlot] = inputIndex;
                        }
                    }
                }

                end:
                {

                }
            }

            return true;
        }

        private int GetFreeSlot(IItem?[] targetItems) =>
            ReferenceEquals(targetItems, Items) ? GetFreeSlot() : Array.FindIndex(targetItems, item => item == null);

        /// <summary>
        /// Removes a specified item from the container.
        /// </summary>
        /// <param name="item">The item to remove, including the amount to be removed.</param>
        /// <param name="preferredSlot">The preferred slot to remove from. If -1, any slot will be used.</param>
        /// <param name="changedSlots">Receives the indices of slots changed by the removal.</param>
        /// <returns>The number of items actually removed.</returns>
        public int Remove(IItem item, int preferredSlot, out HashSet<int> changedSlots)
        {
            changedSlots = [];
            int removed;
            removed = ApplyRemove(item, preferredSlot, changedSlots);
            if (removed > 0)
            {
                AdvanceRevision();
            }

            return removed;
        }

        private int ApplyRemove(IItem item, int preferredSlot, HashSet<int> slotsToUpdate)
        {
            var remaining = item.Count;
            if (remaining <= 0) return 0;

            var removed = 0;
            var preferred = (uint)preferredSlot < (uint)Items.Length ? preferredSlot : -1;
            for (var index = -1; index < Items.Length && remaining > 0; index++)
            {
                var slot = index == -1 ? preferred : index;
                if (slot < 0 || index >= 0 && slot == preferred) continue;

                var slotItem = Items[slot];
                if (slotItem == null || slotItem.Count <= 0 || !slotItem.Equals(item, ignoreCount: true)) continue;

                var amount = Math.Min(remaining, slotItem.Count);
                if (slotItem.Count > amount)
                {
                    slotItem.Count -= amount;
                }
                else if (_countToResetTo != -1)
                {
                    slotItem.Count = _countToResetTo;
                }
                else
                {
                    Items[slot] = null;
                }

                removed += amount;
                remaining -= amount;
                slotsToUpdate.Add(slot);
            }

            return removed;
        }

        /// <summary>
        /// Replaces the item at a specific slot with a new item, without any stacking or count checks.
        /// </summary>
        /// <param name="slot">The zero-based index of the slot to replace.</param>
        /// <param name="item">The new item to place in the slot. This cannot be null.</param>
        public void Replace(int slot, IItem item)
        {
            Items[slot] = item;
            AdvanceRevision();
        }

        /// <summary>
        /// Moves an item from one slot to another, shifting existing items to fill the gap.
        /// </summary>
        /// <param name="fromSlot">The slot of the item to move.</param>
        /// <param name="toSlot">The destination slot.</param>
        public bool Move(int fromSlot, int toSlot)
        {
            if ((uint)fromSlot >= (uint)Items.Length || (uint)toSlot >= (uint)Items.Length)
            {
                return false;
            }

            if (fromSlot == toSlot)
            {
                return false;
            }

            var fromItem = Items[fromSlot];
            if (fromItem == null) return false;

            Items[fromSlot] = null;

            if (fromSlot > toSlot)
            {
                var shiftFrom = toSlot;
                var shiftTo = fromSlot;

                for (var i = toSlot + 1; i < fromSlot; i++)
                {
                    if (Items[i] != null)
                    {
                        continue;
                    }

                    shiftTo = i;
                    break;
                }

                var slice = new IItem[shiftTo - shiftFrom];
                Array.Copy(Items, shiftFrom, slice, 0, slice.Length);
                Array.Copy(slice, 0, Items, shiftFrom + 1, slice.Length);
            }
            else
            {
                var sliceStart = fromSlot + 1;
                var sliceEnd = toSlot;

                for (var i = sliceEnd - 1; i >= sliceStart; i--)
                {
                    if (Items[i] != null)
                    {
                        continue;
                    }

                    sliceStart = i;
                    break;
                }

                var slice = new IItem[sliceEnd - sliceStart + 1];
                Array.Copy(Items, sliceStart, slice, 0, slice.Length);
                Array.Copy(slice, 0, Items, sliceStart - 1, slice.Length);
            }

            Items[toSlot] = fromItem;
            AdvanceRevision();

            return true;
        }

        /// <summary>
        /// Swaps the items in two specified slots.
        /// </summary>
        /// <param name="fromSlot">The first slot to swap.</param>
        /// <param name="toSlot">The second slot to swap.</param>
        public bool Swap(int fromSlot, int toSlot)
        {
            var fromItem = Items[fromSlot];
            if (fromItem == null || fromSlot == toSlot) return false;

            Items[fromSlot] = Items[toSlot];
            Items[toSlot] = fromItem;
            AdvanceRevision();

            return true;
        }

        /// <summary>
        /// Finds the first available empty slot in the container.
        /// </summary>
        /// <returns>The zero-based index of the first free slot, or -1 if the container is full.</returns>
        private int GetFreeSlot() => Array.FindIndex(Items, item => item == null);

        /// <summary>
        /// Gets the first slot that contains an item matching the specified item.
        /// </summary>
        /// <param name="item">The item to find.</param>
        /// <param name="ignoreCount">If set to <c>true</c>, the item count is ignored during comparison.</param>
        /// <returns>The zero-based index of the first matching slot, or -1 if not found.</returns>
        public int GetSlotByItem(IItem item, bool ignoreCount = true) => Array.FindIndex(Items, i => i != null && i.Equals(item, ignoreCount));

        /// <summary>
        /// Gets the first item in the container that has the specified ID.
        /// </summary>
        /// <param name="id">The item ID to search for.</param>
        /// <returns>The first <see cref="IItem"/> instance with the given ID, or <c>null</c> if not found.</returns>
        public IItem? GetById(int id) => Items.FirstOrDefault(item => item?.Id == id);

        /// <summary>
        /// Gets the total count of a specified item in this container, summing up all stacks.
        /// </summary>
        /// <param name="item">The item to count.</param>
        /// <returns>The total number of the specified item, capped at <see cref="int.MaxValue"/>.</returns>
        public int GetCount(IItem item)
        {
            var count = Items.OfType<IItem>()
                .Where(tItem => tItem.Equals(item))
                .Sum(tItem => (long)tItem.Count);

            return (int)Math.Min(count, int.MaxValue);
        }

        /// <summary>
        /// Gets the total count of an item by its ID in this container, summing up all stacks.
        /// </summary>
        /// <param name="id">The ID of the item to count.</param>
        /// <returns>The total number of items with the specified ID, capped at <see cref="int.MaxValue"/>.</returns>
        public int GetCountById(int id)
        {
            var count = Items.OfType<IItem>()
                .Where(item => item.Id == id)
                .Sum(item => (long)item.Count);

            return (int)Math.Min(count, int.MaxValue);
        }

        /// <summary>
        /// Sorts the container by moving all items to the beginning, removing any empty slots between them.
        /// </summary>
        public bool Sort()
        {
            var baseWrite = 0;
            var changed = false;
            for (var i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                if (item == null) continue;

                if (baseWrite != i)
                {
                    Items[baseWrite] = item;
                    Items[i] = null;
                    changed = true;
                }
                baseWrite++;
            }

            if (changed) AdvanceRevision();
            return changed;
        }


        /// <summary>
        /// Determines whether the container holds at least one of the specified item.
        /// </summary>
        /// <param name="item">The item to check for.</param>
        /// <param name="ignoreCount">If set to <c>true</c>, the item count is ignored during comparison.</param>
        /// <returns><c>true</c> if the item is contained; otherwise, <c>false</c>.</returns>
        public bool Contains(IItem item, bool ignoreCount = true) => GetSlotByItem(item, ignoreCount) != -1;

        /// <summary>
        /// Determines whether the container holds at least one item with the specified ID.
        /// </summary>
        /// <param name="id">The ID of the item to check for.</param>
        /// <returns><c>true</c> if an item with the ID is contained; otherwise, <c>false</c>.</returns>
        public bool Contains(int id) => Items.Any(item => item?.Id == id);

        /// <summary>
        /// Determines whether the container holds at least a specified amount of an item with the given ID.
        /// </summary>
        /// <param name="id">The ID of the item to check for.</param>
        /// <param name="count">The minimum required amount.</param>
        /// <returns><c>true</c> if the container has at least the specified count of the item; otherwise, <c>false</c>.</returns>
        public bool Contains(int id, int count) =>
            count <= Items.OfType<IItem>().Where(item => item.Id == id).Aggregate<IItem, long>(0, (current, item) => current + item.Count);

        /// <summary>
        /// Gets the slot of a specific item instance.
        /// </summary>
        /// <param name="instance">The exact item instance to find.</param>
        /// <returns>The zero-based index of the slot, or -1 if the specific instance is not found.</returns>
        public int GetInstanceSlot(IItem instance) => Array.IndexOf(Items, instance);

        /// <summary>
        /// Creates a new array containing all items in the container.
        /// </summary>
        /// <returns>A new array copy of the items.</returns>
        public IItem?[] ToArray() => Enumerable.ToArray(this);

        /// <summary>
        /// Clears all items from the container.
        /// </summary>
        public bool Clear()
        {
            foreach (var item in Items)
            {
                if (item == null) continue;

                Array.Clear(Items, 0, Items.Length);
                AdvanceRevision();
                return true;
            }

            return false;
        }

        /// <summary>Validates and restores exact persisted slots before replacing the current state.</summary>
        public void RestoreItems(IEnumerable<(int Slot, IItem Item)> items, bool allowZeroCount = false)
        {
            ArgumentNullException.ThrowIfNull(items);

            var restoredItems = new IItem?[Capacity];
            foreach (var (slot, item) in items)
            {
                if ((uint)slot >= (uint)Capacity)
                    throw new ArgumentOutOfRangeException(nameof(items), $"Slot {slot} is outside the storage capacity.");
                if (restoredItems[slot] != null)
                    throw new ArgumentException($"Slot {slot} is duplicated in restored state.", nameof(items));

                ArgumentNullException.ThrowIfNull(item);
                if (allowZeroCount ? item.Count < 0 : item.Count <= 0)
                    throw new ArgumentOutOfRangeException(nameof(items), "Item count is invalid for restored storage.");

                restoredItems[slot] = item;
            }

            ReplaceState(restoredItems);
        }

        /// <summary>Replaces the complete slot state with a capacity-sized copy.</summary>
        public void ReplaceState(IItem?[] items)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (items.Length != Capacity)
            {
                throw new ArgumentException("Item storage length must equal container capacity.", nameof(items));
            }

            Items = (IItem?[])items.Clone();
            AdvanceRevision();
        }

        /// <summary>Restores item state and revision from a rollback snapshot.</summary>
        internal void RestoreSnapshotState(IItem?[] items, int[] counts, int mutationRevision)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(counts);
            if (items.Length != Capacity)
            {
                throw new ArgumentException("Item storage length must equal container capacity.", nameof(items));
            }
            if (counts.Length != Capacity)
            {
                throw new ArgumentException("Item count snapshot length must equal container capacity.", nameof(counts));
            }

            for (var slot = 0; slot < items.Length; slot++)
            {
                if (items[slot] is { } item) item.Count = counts[slot];
            }
            Items = (IItem?[])items.Clone();
            _version = mutationRevision;
        }

        /// <summary>
        /// Returns an enumerator that iterates through the collection.
        /// </summary>
        /// <returns>An enumerator that can be used to iterate through the collection.</returns>
        public IEnumerator<IItem?> GetEnumerator() => new ItemContainerEnumerator(this);

        /// <summary>
        /// Returns an enumerator that iterates through a collection.
        /// </summary>
        /// <returns>An <see cref="IEnumerator"/> object that can be used to iterate through the collection.</returns>
        IEnumerator IEnumerable.GetEnumerator() => new ItemContainerEnumerator(this);

        /// <summary>
        /// A version-aware enumerator for the item container to prevent modification during enumeration.
        /// </summary>
        [Serializable]
        private struct ItemContainerEnumerator : IEnumerator<IItem?>
        {
            private readonly ItemContainerStorage _container;

            private int _index;


            private readonly int _version;
            private IItem? _current;

            /// <summary>
            /// Initializes a new instance of the <see cref="ItemContainerEnumerator"/> struct.
            /// </summary>
            /// <param name="container">The container to enumerate.</param>
            internal ItemContainerEnumerator(ItemContainerStorage container)
            {
                _container = container;
                _index = 0;
                _version = container._version;
                _current = default;
            }

            /// <summary>
            /// Advances the enumerator to the next element of the collection.
            /// </summary>
            /// <returns><c>true</c> if the enumerator was successfully advanced; otherwise, <c>false</c>.</returns>
            public bool MoveNext()
            {
                var container = _container;
                if (_version == container._version && (uint)_index < (uint)_container.Items.Length)
                {
                    _current = container.Items[_index];
                    _index++;
                    return true;
                }

                return MoveNextRare();
            }

            /// <summary>
            /// Handles the rare case for MoveNext, primarily for checking version mismatches.
            /// </summary>
            private bool MoveNextRare()
            {
                if (_version != _container._version)
                {
                    throw new InvalidOperationException("Version mismatch");
                }

                _index = _container.Items.Length + 1;
                _current = default;
                return false;
            }

            /// <summary>
            /// Gets the element at the current position of the enumerator.
            /// </summary>
            public IItem? Current => _current;

            /// <summary>
            /// Gets the element at the current position of the enumerator.
            /// </summary>
            object? IEnumerator.Current
            {
                get
                {
                    if (_index == 0 || _index == _container.Items.Length + 1)
                    {
                        throw new InvalidOperationException("Index out of bounds.");
                    }

                    return Current;
                }
            }

            /// <summary>
            /// Sets the enumerator to its initial position, which is before the first element in the collection.
            /// </summary>
            void IEnumerator.Reset()
            {
                if (_version != _container._version)
                {
                    throw new InvalidOperationException("Version mismatch");
                }

                _index = 0;
                _current = default;
            }

            /// <summary>
            /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
            /// </summary>
            public void Dispose() { }
        }
    }
}


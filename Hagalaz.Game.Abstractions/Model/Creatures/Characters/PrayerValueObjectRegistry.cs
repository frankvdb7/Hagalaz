using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;

namespace Hagalaz.Game.Abstractions.Model.Creatures.Characters;

internal sealed class PrayerValueObjectRegistry<T>
    where T : struct
{
    public ImmutableArray<T> All { get; }
    private readonly FrozenDictionary<string, T> _byKey;

    public PrayerValueObjectRegistry(T[] orderedValues, Func<T, string> keySelector)
    {
        All = orderedValues.ToImmutableArray();
        _byKey = orderedValues.ToFrozenDictionary(keySelector, StringComparer.Ordinal);
    }

    public bool TryParse(string? value, out T prayer)
    {
        if (value is not null && _byKey.TryGetValue(value, out prayer))
        {
            return true;
        }

        prayer = default;
        return false;
    }

    public bool TryFromSlot(int slotIndex, out T prayer)
    {
        if ((uint)slotIndex < (uint)All.Length)
        {
            prayer = All[slotIndex];
            return true;
        }

        prayer = default;
        return false;
    }
}

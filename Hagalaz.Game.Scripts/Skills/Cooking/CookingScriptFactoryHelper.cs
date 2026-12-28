using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Cooking;

internal static class CookingScriptFactoryHelper
{
    public static async IAsyncEnumerable<(int itemId, Type scriptType)> GetFoodScriptsAsync(
        ICookingService cookingService,
        Type scriptType,
        bool includeCooked,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var rawFood = await cookingService.FindAllRawFood(cancellationToken);
        var cookedFood = await cookingService.FindAllFood(cancellationToken);
        if (includeCooked)
        {
            foreach (var food in cookedFood.ExceptBy(rawFood.Select(f => f.ItemId), cooked => cooked.ItemId))
            {
                yield return (food.ItemId, scriptType);
            }

            foreach (var food in rawFood.IntersectBy(cookedFood.Select(f => f.ItemId), cooked => cooked.ItemId))
            {
                yield return (food.ItemId, scriptType);
            }

            yield break;
        }

        foreach (var food in rawFood.ExceptBy(cookedFood.Select(f => f.ItemId), raw => raw.ItemId))
        {
            yield return (food.ItemId, scriptType);
        }
    }
}

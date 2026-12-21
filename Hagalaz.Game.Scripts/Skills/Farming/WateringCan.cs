namespace Hagalaz.Game.Scripts.Skills.Farming;

internal static class WateringCan
{
    internal const int Empty = 5331;
    internal const int FirstCharged = 5333;
    internal const int Full = 5340;
    internal const int Magic = 18682;

    internal static int AfterWatering(int itemId) => itemId == FirstCharged ? Empty : itemId - 1;
}

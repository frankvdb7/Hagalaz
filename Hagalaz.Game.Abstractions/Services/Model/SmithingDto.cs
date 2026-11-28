using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Items;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// A persisted Smithing bar definition used by game scripts.
/// </summary>
public sealed record SmithingDto
{
    public required int BarId { get; init; }
    public required int RequiredSmithingLevel { get; init; }
    public required double SmeltingExperience { get; init; }
    public required double ForgingExperience { get; init; }
    public required IReadOnlyList<ItemDto> RequiredOres { get; init; }
    public required IReadOnlyList<SmithingForgingOptionDto> ForgingOptions { get; init; }
}

/// <summary>
/// A forging menu option, including empty positions used to retain the current menu layout.
/// </summary>
public sealed record SmithingForgingOptionDto
{
    public required int Position { get; init; }
    public required ItemDto Product { get; init; }
    public required int RequiredSmithingLevel { get; init; }
    public required int RequiredBarCount { get; init; }
}

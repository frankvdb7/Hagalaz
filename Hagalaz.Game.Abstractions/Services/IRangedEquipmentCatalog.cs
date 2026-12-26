using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

/// <summary>
/// Provides preloaded immutable ranged weapon compatibility and ammunition metadata.
/// </summary>
public interface IRangedEquipmentCatalog
{
    RangedWeaponCompatibilityDto? FindWeaponCompatibility(int itemId);
    RangedAmmoDefinitionDto? FindAmmoDefinition(int itemId);
    IReadOnlyList<RangedAmmoDefinitionDto> FindAmmoByKind(RangedAmmoKind kind);
}

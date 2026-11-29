using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services;

public interface IMagicMiscSpellCatalog
{
    MagicMiscSpellDto GetDefinition(MagicMiscSpellId id);
}

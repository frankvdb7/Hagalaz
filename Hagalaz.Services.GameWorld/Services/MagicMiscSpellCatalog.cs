using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

public sealed class MagicMiscSpellCatalog(IServiceProvider serviceProvider) : IMagicMiscSpellCatalog, IStartupService
{
    private static readonly MagicMiscSpellId[] _supportedSpellIds = Enum.GetValues<MagicMiscSpellId>();
    private FrozenDictionary<MagicMiscSpellId, MagicMiscSpellDto> _definitions = FrozenDictionary<MagicMiscSpellId, MagicMiscSpellDto>.Empty;

    public MagicMiscSpellDto GetDefinition(MagicMiscSpellId id) =>
        _definitions.TryGetValue(id, out var definition)
            ? definition
            : throw new InvalidOperationException($"Miscellaneous Magic spell definition '{id}' is not loaded.");

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var entities = await scope.ServiceProvider.GetRequiredService<IMagicMiscSpellDefinitionRepository>()
            .FindAll().AsNoTracking().ToListAsync(cancellationToken);
        _definitions = CreateReadModel(entities);
    }

    internal static FrozenDictionary<MagicMiscSpellId, MagicMiscSpellDto> CreateReadModel(
        System.Collections.Generic.IEnumerable<SkillsMagicMiscSpellDefinition> entities)
    {
        var definitions = entities.Select(MapAndValidate).ToArray();

        var duplicate = definitions.GroupBy(definition => definition.Id).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Duplicate miscellaneous Magic spell definition '{duplicate.Key}'.");
        }

        var byId = definitions.ToFrozenDictionary(definition => definition.Id);
        var missing = _supportedSpellIds.Where(id => !byId.ContainsKey(id)).ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"Missing miscellaneous Magic spell definitions: {string.Join(", ", missing)}.");
        }

        return byId;
    }

    private static MagicMiscSpellDto MapAndValidate(SkillsMagicMiscSpellDefinition entity)
    {
        if (!Enum.TryParse<MagicMiscSpellId>(entity.SpellId, ignoreCase: false, out var id) ||
            !Enum.IsDefined(id) || !string.Equals(id.ToString(), entity.SpellId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Invalid miscellaneous Magic spell identity '{entity.SpellId}'.");
        }

        if (entity.RequiredLevel is < 1 or > 99)
        {
            throw new InvalidOperationException($"Invalid required Magic level '{entity.RequiredLevel}' for '{id}'.");
        }

        if (entity.BaseExperience <= 0)
        {
            throw new InvalidOperationException($"Invalid base Magic experience '{entity.BaseExperience}' for '{id}'.");
        }

        var runeIds = ParseValues(entity.RequiredRunes, id, "runes");
        var runeCounts = ParseValues(entity.RequiredRuneCounts, id, "rune counts");
        if (runeIds.Length == 0 || runeIds.Length != runeCounts.Length || runeCounts.Any(count => count <= 0) ||
            runeIds.Any(runeId => !Enum.IsDefined((RuneType)runeId)))
        {
            throw new InvalidOperationException($"Invalid rune requirements for miscellaneous Magic spell '{id}'.");
        }

        return new MagicMiscSpellDto
        {
            Id = id,
            RequiredLevel = entity.RequiredLevel,
            BaseExperience = (double)entity.BaseExperience,
            RequiredRunes = runeIds.Select(runeId => (RuneType)runeId).ToImmutableArray(),
            RequiredRuneCounts = runeCounts.ToImmutableArray()
        };
    }

    private static int[] ParseValues(string values, MagicMiscSpellId id, string field)
    {
        if (string.IsNullOrWhiteSpace(values))
        {
            throw new InvalidOperationException($"Missing {field} for miscellaneous Magic spell '{id}'.");
        }

        var parts = values.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Any(part => !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            throw new InvalidOperationException($"Invalid {field} for miscellaneous Magic spell '{id}'.");
        }

        return parts.Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
    }
}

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

public sealed class MagicTeleportCatalog(IServiceProvider serviceProvider) : ITeleportSpellCatalog, IStartupService
{
    private static readonly (MagicBook Book, int[] ButtonIds)[] _supportedTeleports =
    [
        (MagicBook.StandardBook, [37, 40, 43, 46, 51, 57, 62, 69]),
        (MagicBook.AncientBook, [40, 41, 42, 43, 44, 45, 46, 47]),
        (MagicBook.LunarBook, [22, 40, 41, 43, 44, 47, 51, 54, 67, 69])
    ];

    private ImmutableArray<TeleportSpellDto> _teleports = [];

    public IReadOnlyList<TeleportSpellDto> Teleports => _teleports;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var entities = await scope.ServiceProvider.GetRequiredService<IMagicTeleportDefinitionRepository>()
            .FindAll().AsNoTracking().ToListAsync(cancellationToken);
        _teleports = CreateReadModel(entities);
    }

    internal static ImmutableArray<TeleportSpellDto> CreateReadModel(System.Collections.Generic.IEnumerable<SkillsMagicTeleportDefinition> entities)
    {
        var definitions = entities.Select(MapAndValidate).ToArray();
        var duplicate = definitions.GroupBy(definition => (definition.SpellBook, definition.ButtonId)).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Duplicate teleport definition '{duplicate.Key.SpellBook}' button '{duplicate.Key.ButtonId}'.");
        }

        var byKey = definitions.ToFrozenDictionary(definition => (definition.SpellBook, definition.ButtonId));
        var missing = _supportedTeleports
            .SelectMany(teleport => teleport.ButtonIds.Select(buttonId => (teleport.Book, ButtonId: buttonId)))
            .Where(key => !byKey.ContainsKey(key))
            .ToArray();
        if (missing.Length > 0)
        {
            throw new InvalidOperationException($"Missing teleport definitions: {string.Join(", ", missing.Select(key => $"{key.Book}/{key.ButtonId}"))}.");
        }

        return definitions.ToImmutableArray();
    }

    private static TeleportSpellDto MapAndValidate(SkillsMagicTeleportDefinition entity)
    {
        var spellBook = entity.SpellBook switch
        {
            "StandartBook" => MagicBook.StandardBook,
            "AncientBook" => MagicBook.AncientBook,
            "LunarBook" => MagicBook.LunarBook,
            "DungeoneeringBook" => MagicBook.DungeoneeringBook,
            _ => throw new InvalidOperationException($"Invalid teleport spellbook '{entity.SpellBook}' for button '{entity.ButtonId}'.")
        };

        if (entity.ButtonId <= 0)
        {
            throw Invalid(entity, spellBook, "button identity");
        }

        if (entity.CoordX is 0 or > 16383 || entity.CoordY is 0 or > 16383 || entity.CoordZ > 3)
        {
            throw Invalid(entity, spellBook, "destination coordinates");
        }

        if (entity.RequiredLevel is < 1 or > 99 || entity.Experience <= 0)
        {
            throw Invalid(entity, spellBook, "distance, level, or experience");
        }

        var runeIds = ParseValues(entity.RequiredRunes, entity, spellBook, "runes");
        var runeCounts = ParseValues(entity.RequiredRunesCount, entity, spellBook, "rune counts");
        if (runeIds.Length == 0 || runeIds.Length != runeCounts.Length || runeCounts.Any(count => count <= 0) ||
            runeIds.Any(runeId => !Enum.IsDefined((RuneType)runeId)))
        {
            throw Invalid(entity, spellBook, "rune requirements");
        }

        return new TeleportSpellDto
        {
            ButtonId = entity.ButtonId,
            SpellBook = spellBook,
            CoordX = entity.CoordX,
            CoordY = entity.CoordY,
            CoordZ = entity.CoordZ,
            Distance = entity.Distance,
            RequiredLevel = entity.RequiredLevel,
            Experience = (double)entity.Experience,
            RequiredRunes = runeIds.Select(runeId => (RuneType)runeId).ToImmutableArray(),
            RequiredRuneCounts = runeCounts.ToImmutableArray()
        };
    }

    private static int[] ParseValues(string values, SkillsMagicTeleportDefinition entity, MagicBook spellBook, string field)
    {
        if (string.IsNullOrWhiteSpace(values))
        {
            throw Invalid(entity, spellBook, $"missing {field}");
        }

        var parts = values.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Any(part => !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            throw Invalid(entity, spellBook, $"invalid {field}");
        }

        return parts.Select(part => int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
    }

    private static InvalidOperationException Invalid(SkillsMagicTeleportDefinition entity, MagicBook spellBook, string reason) =>
        new($"Invalid teleport definition '{spellBook}' button '{entity.ButtonId}': {reason}.");
}

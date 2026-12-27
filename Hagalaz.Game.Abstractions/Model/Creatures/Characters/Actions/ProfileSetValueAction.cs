namespace Hagalaz.Game.Abstractions.Model.Creatures.Characters.Actions;

/// <summary>
/// Action requesting a strongly typed struct value to be stored in a character profile.
/// </summary>
public record ProfileSetValueAction<T>(string Key, T Value)
    where T : struct;

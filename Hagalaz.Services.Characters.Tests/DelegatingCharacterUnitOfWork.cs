using Hagalaz.Data.Entities;
using Hagalaz.Services.Characters.Data;

namespace Hagalaz.Services.Characters.Tests;

internal sealed class DelegatingCharacterUnitOfWork(
    ICharacterUnitOfWork inner,
    Func<CancellationToken, ValueTask> commit,
    Action? onReset = null,
    Func<uint, CancellationToken, Task<CharacterHouse?>>? findHouse = null) : ICharacterUnitOfWork
{
    public DelegatingCharacterUnitOfWork(
        ICharacterUnitOfWork inner,
        Func<ValueTask> commit,
        Action? onReset = null)
        : this(inner, _ => commit(), onReset)
    {
    }

    public ICharacterRepository CharacterRepository => inner.CharacterRepository;
    public ICharacterStatisticsRepository CharacterStatisticsRepository => inner.CharacterStatisticsRepository;
    public ICharacterItemRepository CharacterItemRepository => inner.CharacterItemRepository;
    public ICharacterLookRepository CharacterLookRepository => inner.CharacterLookRepository;
    public ICharacterItemLookRepository CharacterItemLookRepository => inner.CharacterItemLookRepository;
    public ICharacterFamiliarRepository CharacterFamiliarRepository => inner.CharacterFamiliarRepository;
    public ICharacterMusicRepository CharacterMusicRepository => inner.CharacterMusicRepository;
    public ICharacterMusicPlaylistRepository CharacterMusicPlaylistRepository => inner.CharacterMusicPlaylistRepository;
    public ICharacterFarmingRepository CharacterFarmingRepository => inner.CharacterFarmingRepository;
    public ICharacterSlayerRepository CharacterSlayerRepository => inner.CharacterSlayerRepository;
    public ICharacterNotesRepository CharacterNotesRepository => inner.CharacterNotesRepository;
    public ICharacterProfileRepository CharacterProfileRepository => inner.CharacterProfileRepository;
    public ICharacterStateRepository CharacterStateRepository => inner.CharacterStateRepository;

    public Task<CharacterHouse?> FindHouseAsync(uint masterId, CancellationToken cancellationToken = default) =>
        findHouse is null
            ? inner.FindHouseAsync(masterId, cancellationToken)
            : findHouse(masterId, cancellationToken);

    public void Add<TEntity>(TEntity entity) where TEntity : class => inner.Add(entity);
    public void Remove<TEntity>(TEntity entity) where TEntity : class => inner.Remove(entity);

    public void Reset()
    {
        inner.Reset();
        onReset?.Invoke();
    }

    public Task<TResult> ExecuteConsistentReadAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default) =>
        inner.ExecuteConsistentReadAsync(operation, cancellationToken);

    public ValueTask RollbackAsync() => inner.RollbackAsync();
    public ValueTask CommitAsync(CancellationToken cancellationToken = default) => commit(cancellationToken);
}

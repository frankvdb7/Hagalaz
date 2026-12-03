using System;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Common.Data;

namespace Hagalaz.Services.Characters.Data
{
    public interface ICharacterUnitOfWork : IUnitOfWork
    {
        void Add<TEntity>(TEntity entity) where TEntity : class;
        void Remove<TEntity>(TEntity entity) where TEntity : class;
        Task<CharacterHouse?> FindHouseAsync(uint masterId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Discards tracked changes after a failed persistence attempt so
        /// endpoint retries query fresh values from the database.
        /// </summary>
        void Reset();

        Task<TResult> ExecuteConsistentReadAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken = default);

        public ICharacterRepository CharacterRepository { get; }
        public ICharacterStatisticsRepository CharacterStatisticsRepository { get; }
        public ICharacterItemRepository CharacterItemRepository { get; }
        public ICharacterLookRepository CharacterLookRepository { get; }
        public ICharacterItemLookRepository CharacterItemLookRepository { get; }
        public ICharacterFamiliarRepository CharacterFamiliarRepository { get; }
        public ICharacterMusicRepository CharacterMusicRepository { get; }
        public ICharacterMusicPlaylistRepository CharacterMusicPlaylistRepository { get; }
        public ICharacterFarmingRepository CharacterFarmingRepository { get; }
        public ICharacterSlayerRepository CharacterSlayerRepository { get; }
        public ICharacterNotesRepository CharacterNotesRepository { get; }
        public ICharacterProfileRepository CharacterProfileRepository { get; }
        public ICharacterStateRepository CharacterStateRepository { get; }
    }
}

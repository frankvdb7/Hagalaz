using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Store
{
    /// <summary>
    /// Defines a contract for a store that manages the persistence and retrieval of character instances in the game world.
    /// </summary>
    public interface ICharacterStore
    {
        /// <summary>
        /// Captures the characters currently in the store for one synchronous game tick.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel waiting for the store read lock.</param>
        /// <returns>A read-only character view for the current game tick.</returns>
        ValueTask<IReadOnlyDictionary<int, ICharacter>> GetSnapshotAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Asynchronously gets the total number of characters in the store.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel waiting for the store read lock.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that resolves to the character count.</returns>
        ValueTask<int> CountAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Asynchronously attempts to add a new character to the store.
        /// </summary>
        /// <param name="character">The character to add.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store write lock.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that resolves to <c>true</c> if the character was added successfully; otherwise, <c>false</c>.</returns>
        ValueTask<bool> AddAsync(ICharacter character, CancellationToken cancellationToken = default);

        /// <summary>
        /// Asynchronously removes a character from the store.
        /// </summary>
        /// <param name="character">The character to remove.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store write lock.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that resolves to <c>true</c> if the character was removed successfully; otherwise, <c>false</c>.</returns>
        ValueTask<bool> RemoveAsync(ICharacter character, CancellationToken cancellationToken = default);

        /// <summary>
        /// Asynchronously finds a character by their unique identifier.
        /// </summary>
        /// <param name="id">The unique identifier of the character.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store read lock.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that resolves to the <see cref="ICharacter"/> if found; otherwise, <c>null</c>.</returns>
        ValueTask<ICharacter?> FindByIdAsync(uint id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Asynchronously finds a character by its store index.
        /// </summary>
        /// <param name="index">The store index of the character.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store read lock.</param>
        ValueTask<ICharacter?> FindByIndexAsync(int index, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds the currently owned character synchronously from the GameWorker boundary.
        /// </summary>
        ICharacter? FindByMasterId(uint id);

        /// <summary>
        /// Removes the exact character instance synchronously from the GameWorker boundary.
        /// </summary>
        bool Remove(ICharacter character);

    }
}

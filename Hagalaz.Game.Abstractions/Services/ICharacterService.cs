using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services
{
    /// <summary>
    /// Defines the contract for a service that manages player characters in the game world.
    /// </summary>
    public interface ICharacterService
    {
        /// <summary>
        /// Finds a character by their master account ID.
        /// </summary>
        /// <param name="masterId">The master account ID of the character to find.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that represents the asynchronous operation. The task result contains the <see cref="ICharacter"/> if found; otherwise, <c>null</c>.</returns>
        public ValueTask<ICharacter?> FindByMasterId(uint masterId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds a character by their server index.
        /// </summary>
        /// <param name="index">The server index of the character to find.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that represents the asynchronous operation. The task result contains the <see cref="ICharacter"/> if found; otherwise, <c>null</c>.</returns>
        public ValueTask<ICharacter?> FindByIndex(int index, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds a character to the game world.
        /// </summary>
        /// <param name="character">The character to add.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that represents the asynchronous operation. The task result contains <c>true</c> if the character was added successfully; otherwise, <c>false</c>.</returns>
        public ValueTask<bool> AddAsync(ICharacter character, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes a character from the game world.
        /// </summary>
        /// <param name="character">The character to remove.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that represents the asynchronous operation. The task result contains <c>true</c> if the character was removed successfully; otherwise, <c>false</c>.</returns>
        public ValueTask<bool> RemoveAsync(ICharacter character, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes a character synchronously from the game-worker lifecycle boundary.
        /// </summary>
        bool Remove(ICharacter character);

        /// <summary>
        /// Gets the total number of characters currently in the game world.
        /// </summary>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A <see cref="ValueTask{TResult}"/> that represents the asynchronous operation. The task result contains the total number of characters.</returns>
        public ValueTask<int> CountAsync(CancellationToken cancellationToken = default);
    }
}

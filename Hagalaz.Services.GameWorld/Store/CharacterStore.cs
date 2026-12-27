using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Nito.AsyncEx;
using System.Linq;
using System.Threading;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Services.GameWorld.Configuration.Model;
using Hagalaz.Services.GameWorld.Metrics;

namespace Hagalaz.Services.GameWorld.Store
{
    public class CharacterStore : ICharacterStore
    {
        /// <summary>
        /// The characters
        /// </summary>
        private readonly ICreatureCollection<ICharacter> _characters;
        private readonly AsyncReaderWriterLock _lock = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="CharacterStore" /> class.
        /// </summary>
        /// <param name="options">The options.</param>
        public CharacterStore(IOptions<GameServerOptions> options)
        {
            var limitsMaxConcurrentConnections = options.Value.Limits.MaxConcurrentConnections ?? throw new ArgumentNullException(nameof(options));
            _characters = new CreatureCollection<ICharacter>((int)limitsMaxConcurrentConnections);
        }

        /// <summary>
        /// Gets the characters.
        /// </summary>
        /// <returns>
        ///     The characters.
        /// </returns>
        public async ValueTask<IReadOnlyDictionary<int, ICharacter>> GetSnapshotAsync(CancellationToken cancellationToken = default)
        {
            using (await _lock.ReaderLockAsync(cancellationToken))
            {
                return _characters.ToDictionary(character => character.Index);
            }
        }

        public async ValueTask<int> CountAsync(CancellationToken cancellationToken = default)
        {
            using (await _lock.ReaderLockAsync(cancellationToken))
            {
                return _characters.Count;
            }
        }

        /// <summary>
        /// Registers the specified character.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store write lock.</param>
        public async ValueTask<bool> AddAsync(ICharacter character, CancellationToken cancellationToken = default)
        {
            using (await _lock.WriterLockAsync(cancellationToken))
            {
                if (_characters.Any(existing => existing.MasterId == character.MasterId))
                {
                    return false;
                }

                if (!_characters.Add(character))
                {
                    return false;
                }

                GameWorldMetrics.CharacterRegistered();
                return true;
            }
        }

        /// <summary>
        /// Unregisters the specified character.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="cancellationToken">Token used to cancel waiting for the store write lock.</param>
        public async ValueTask<bool> RemoveAsync(ICharacter character, CancellationToken cancellationToken = default)
        {
            using (await _lock.WriterLockAsync(cancellationToken))
            {
                if (!_characters.Remove(character))
                {
                    return false;
                }

                GameWorldMetrics.CharacterUnregistered();
                return true;
            }
        }

        public bool Remove(ICharacter character)
        {
            using (_lock.WriterLock())
            {
                if (!_characters.Remove(character))
                {
                    return false;
                }

                GameWorldMetrics.CharacterUnregistered();
                return true;
            }
        }

        public async ValueTask<ICharacter?> FindByIdAsync(uint id, CancellationToken cancellationToken = default)
        {
            using (await _lock.ReaderLockAsync(cancellationToken))
            {
                return _characters.FirstOrDefault(character => character.MasterId == id);
            }
        }

        public ICharacter? FindByMasterId(uint id)
        {
            using (_lock.ReaderLock())
            {
                return _characters.FirstOrDefault(character => character.MasterId == id);
            }
        }

        public async ValueTask<ICharacter?> FindByIndexAsync(int index, CancellationToken cancellationToken = default)
        {
            using (await _lock.ReaderLockAsync(cancellationToken))
            {
                if (index < 1 || index > _characters.Capacity)
                {
                    return null;
                }

                return _characters[index];
            }
        }
    }
}

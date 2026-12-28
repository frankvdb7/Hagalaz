using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services
{
    /// <summary>
    /// Defines the contract for a service that manages Magic skill data, such as spell definitions.
    /// </summary>
    public interface IMagicService
    {
        /// <summary>
        /// Finds all enchanting spell definitions.
        /// </summary>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of all enchanting spell data transfer objects.</returns>
        Task<IReadOnlyList<EnchantingSpellDto>> FindAllEnchantingSpells(CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds an enchanting spell product definition matching both the widget button ID and unenchanted resource item ID.
        /// </summary>
        /// <param name="buttonId">The widget button ID associated with the enchanting spell.</param>
        /// <param name="resourceId">The unenchanted resource item ID.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains the <see cref="EnchantingSpellProductDto"/> if found; otherwise, <c>null</c>.</returns>
        Task<EnchantingSpellProductDto?> FindEnchantingSpellProductByButtonId(int buttonId, int resourceId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Finds all enchanting spell product definitions for the given widget button ID.
        /// </summary>
        /// <param name="buttonId">The widget button ID associated with the enchanting spell.</param>
        /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains all matching enchanting products.</returns>
        Task<IReadOnlyList<EnchantingSpellProductDto>> FindEnchantingSpellProductsByButtonId(int buttonId, CancellationToken cancellationToken = default);
    }
}
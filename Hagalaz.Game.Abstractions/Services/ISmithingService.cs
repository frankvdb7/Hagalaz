using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Abstractions.Services
{
    /// <summary>
    /// Defines the contract for a service that manages Smithing skill data, such as bar and item definitions.
    /// </summary>
    public interface ISmithingService
    {
        /// <summary>
        /// Finds a Smithing definition by its bar item id.
        /// </summary>
        SmithingDto? FindByBarId(int barId);

        /// <summary>
        /// Gets all Smithing definitions for furnace selection and ore script registration.
        /// </summary>
        IReadOnlyList<SmithingDto> FindAll();
    }
}

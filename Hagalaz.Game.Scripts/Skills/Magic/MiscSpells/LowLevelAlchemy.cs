using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Magic.MiscSpells
{
    /// <summary>
    ///     Contains low level alchemy script.
    /// </summary>
    public class LowLevelAlchemy : ILowLevelAlchemy
    {
        private readonly IItemBuilder _itemBuilder;
        private readonly ICharacter _caster;
        private readonly MagicMiscSpellDto _definition;

        public LowLevelAlchemy(IItemBuilder itemBuilder, ICharacterContextAccessor characterContextAccessor, IMagicMiscSpellCatalog catalog)
        {
            _itemBuilder = itemBuilder;
            _caster = characterContextAccessor.Context.Character;
            _definition = catalog.GetDefinition(MagicMiscSpellId.LowLevelAlchemy);
        }

        /// <summary>
        ///     Casts the spell.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns></returns>
        public bool Cast(IItem item)
        {
            return AlchemyOperations.Cast(_caster, item, _itemBuilder, _definition, item.ItemDefinition.LowAlchemyValue, 712, 112, _definition.BaseExperience);
        }
    }
}

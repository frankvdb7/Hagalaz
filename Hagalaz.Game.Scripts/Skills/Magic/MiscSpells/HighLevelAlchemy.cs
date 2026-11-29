using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Magic.MiscSpells
{
    /// <summary>
    ///     Contains high level alchemy script.
    /// </summary>
    public class HighLevelAlchemy : IHighLevelAlchemy
    {
        private readonly IItemBuilder _itemBuilder;
        private readonly ICharacter _caster;
        private readonly MagicMiscSpellDto _definition;

        public HighLevelAlchemy(IItemBuilder itemBuilder, ICharacterContextAccessor characterContextAccessor, IMagicMiscSpellCatalog catalog)
        {
            _itemBuilder = itemBuilder;
            _caster = characterContextAccessor.Context.Character;
            _definition = catalog.GetDefinition(MagicMiscSpellId.HighLevelAlchemy);
        }

        /// <summary>
        ///     Casts the spell.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns></returns>
        public bool Cast(IItem item)
        {
            return AlchemyOperations.Cast(_caster, item, _itemBuilder, item.ItemDefinition.HighAlchemyValue, 713, 113, _definition.BaseExperience,
                () => CheckRequirements(_caster), () => RemoveRequirements(_caster));
        }

        /// <summary>
        ///     Checks the requirements.
        /// </summary>
        /// <param name="caster">The caster.</param>
        /// <returns></returns>
        private bool CheckRequirements(ICharacter caster) => caster.Magic.CheckMagicLevel(_definition.RequiredLevel) && caster.Magic.CheckRunes(_definition.RequiredRunes, _definition.RequiredRuneCounts);

        /// <summary>
        ///     Removes the requirements.
        /// </summary>
        /// <param name="caster">The caster.</param>
        private void RemoveRequirements(ICharacter caster) => caster.Magic.RemoveRunes(_definition.RequiredRunes, _definition.RequiredRuneCounts);
    }
}

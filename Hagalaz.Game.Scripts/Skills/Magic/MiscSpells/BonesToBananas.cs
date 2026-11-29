using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Magic.MiscSpells
{
    /// <summary>
    ///     Contains bones to bananas script.
    /// </summary>
    public class BonesToBananas : IBonesToBananas
    {
        private readonly IItemBuilder _itemBuilder;
        private readonly ICharacter _caster;
        private readonly MagicMiscSpellDto _definition;

        public BonesToBananas(IItemBuilder itemBuilder, ICharacterContextAccessor characterContextAccessor, IMagicMiscSpellCatalog catalog)
        {
            _itemBuilder = itemBuilder;
            _caster = characterContextAccessor.Context.Character;
            _definition = catalog.GetDefinition(MagicMiscSpellId.BonesToBananas);
        }

        /// <summary>
        ///     Casts the spell.
        /// </summary>
        /// <returns></returns>
        public bool Cast()
        {
            if (!CheckRequirements(_caster))
            {
                return false;
            }

            RemoveRequirements(_caster);
            return BonesConversion.TryConvert(_caster, _itemBuilder, 1963, _definition.BaseExperience);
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

using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.GameObjects;

namespace Hagalaz.Game.Scripts.Skills.Thieving
{
    /// <summary>
    /// </summary>
    [GameObjectScriptMetaData([4706, 4708, 34384, 34383, 14011, 34387, 34382, 34386, 4111, 4116, 4121, 4126, 59731])]
    public class Stall : GameObjectScript
    {
        private readonly IMapRegionService _mapRegionService;
        private readonly IThievingService _thievingService;

        public Stall(IMapRegionService mapRegionService, IThievingService thievingService)
        {
            _mapRegionService = mapRegionService;
            _thievingService = thievingService;
        }

        /// <summary>
        ///     Contains the steal definition.
        /// </summary>
        public ThievingStallDefinitionDto? Definition { get; private set; }

        /// <summary>
        ///     Contains the stall owner.
        /// </summary>
        public INpc? StallOwner
        {
            get
            {
                if (Definition is not { } definition)
                {
                    return null;
                }

                return _mapRegionService
                    .FindMapRegion(Owner.Location.RegionId, Owner.Location.Dimension)?
                    .FindAllNpcs()
                    .FirstOrDefault(npc => npc.Appearance.CompositeID == definition.NpcOwnerId);
            }
        }

        /// <summary>
        ///     Contains the local guards.
        /// </summary>
        public List<INpc> Guards { get; }

        /// <summary>
        ///     Happens when character click's this object and then walks to it
        ///     and reaches it.
        ///     This method is called by OnCharacterClick by default, if OnCharacterClick is overrided
        ///     than this method is not guaranteed to be called.
        /// </summary>
        /// <param name="clicker">Character which clicked on the object.</param>
        /// <param name="clickType">Type of the click that was performed.</param>
        public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
        {
            if (Definition is not null && clickType is GameObjectClickType.Option1Click or GameObjectClickType.Option2Click)
            {
                clicker.Interrupt(this);
                clicker.QueueTask(cancellationToken => Thieving.Steal(clicker, Owner, this, cancellationToken));
                return;
            }

            base.OnCharacterClickPerform(clicker, clickType);
        }

        /// <summary>
        ///     Get's called when owner is found.
        /// </summary>
        protected override void Initialize() => Definition = _thievingService.FindStallByGameObjectId(Owner.Id);
    }
}

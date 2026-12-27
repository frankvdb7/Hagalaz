using System.Linq;
using Hagalaz.Configuration;
using Hagalaz.Game.Abstractions.Builders.Animation;
using Hagalaz.Game.Abstractions.Builders.Graphic;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Common.Events;

namespace Hagalaz.Services.GameWorld.Model.Creatures.Characters
{
    /// <summary>
    /// Contains character prayers stuff.
    /// </summary>
    public class Prayers : IPrayers
    {

        /// <summary>
        /// Contains owner of this class.
        /// </summary>
        private readonly ICharacter _owner;

        /// <summary>
        /// Contains active prayer definitions indexed by slot.
        /// </summary>
        private readonly ActivePrayerDefinitionDto?[] _activePrayers;

        /// <summary>
        /// Contains prayers drain status.
        /// </summary>
        private readonly int[] _prayersDrainStatus;

        private readonly IGraphicBuilder _graphicBuilder;
        private readonly IAnimationBuilder _animationBuilder;
        private readonly IActivePrayerCatalog _prayerCatalog;

        /// <summary>
        /// Gets the quick prayer.
        /// </summary>
        public IQuickPrayer QuickPrayer { get; }

        /// <summary>
        /// Tell's if character is currently praying.
        /// </summary>
        public bool Praying => _activePrayers.Any(static active => active is not null);

        /// <summary>
        /// Construct's new prayers component.
        /// </summary>
        /// <param name="owner"></param>
        /// <param name="graphicBuilder">Builds graphics.</param>
        /// <param name="animationBuilder">Builds animations.</param>
        /// <param name="prayerCatalog">Provides preloaded active prayer definitions.</param>
        public Prayers(ICharacter owner, IAnimationBuilder animationBuilder, IGraphicBuilder graphicBuilder, IActivePrayerCatalog prayerCatalog)
        {
            _owner = owner;
            _activePrayers = new ActivePrayerDefinitionDto?[30];
            _prayersDrainStatus = new int[30];
            QuickPrayer = new QuickPrayer(owner, prayerCatalog);
            _animationBuilder = animationBuilder;
            _graphicBuilder = graphicBuilder;
            _prayerCatalog = prayerCatalog;
        }

        /// <summary>
        /// Tick's character's prayers.
        /// </summary>
        public void Tick()
        {
            for (var i = 0; i < _activePrayers.Length; i++)
            {
                var active = _activePrayers[i];
                if (active is null)
                    continue;
                var drainRate = CalculateDrainRate(active.BaseDrainIntervalMs);
                var pointsToDrain = _prayersDrainStatus[i] / drainRate;
                if (pointsToDrain > 0)
                {
                    _owner.Statistics.DrainPrayerPoints(pointsToDrain);
                    _prayersDrainStatus[i] -= pointsToDrain * drainRate;
                }

                _prayersDrainStatus[i] += 600; // 600 ms passed
            }
        }

        /// <summary>
        /// Refreshe's client configurations.
        /// </summary>
        public void RefreshConfigurations()
        {
            RefreshDynamicBonuses();
            RefreshPrayerActivation();
        }

        /// <summary>
        /// Refreshe's dynamic bonuses.
        /// </summary>
        public void RefreshDynamicBonuses()
        {
            var bonuses = _owner.Statistics.PrayerBonuses;
            var total = 0;
            total |= bonuses.GetBonus(BonusPrayerType.CurseAttack) + bonuses.GetBonus(BonusPrayerType.TurmoilAttack) + bonuses.GetBonus(BonusPrayerType.CurseInstantAttack) + 30;
            total |= bonuses.GetBonus(BonusPrayerType.CurseStrength) + bonuses.GetBonus(BonusPrayerType.TurmoilStrength) + bonuses.GetBonus(BonusPrayerType.CurseInstantStrength) + 30 << 6;
            total |= bonuses.GetBonus(BonusPrayerType.CurseDefence) + bonuses.GetBonus(BonusPrayerType.TurmoilDefence) + bonuses.GetBonus(BonusPrayerType.CurseInstantDefence) + 30 << 12;
            total |= _owner.Statistics.PrayerBonuses.GetBonus(BonusPrayerType.CurseRanged) + bonuses.GetBonus(BonusPrayerType.CurseInstantRanged) + 30 << 18;
            total |= _owner.Statistics.PrayerBonuses.GetBonus(BonusPrayerType.CurseMagic) + bonuses.GetBonus(BonusPrayerType.CurseInstantMagic) + 30 << 24;
            _owner.Configurations.SendStandardConfiguration(1583, total);
        }

        /// <summary>
        /// Refreshe's static bonuses.
        /// </summary>
        private void RefreshPrayerActivation()
        {
            var value = 0;
            var book = _owner.Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook);
            for (var i = 0; i < _activePrayers.Length; i++)
            {
                var active = _activePrayers[i];
                if (active is not null && active.Book == book)
                    value |= 1 << active.ActivationBit;
            }

            _owner.Configurations.SendStandardConfiguration(book.ActivationConfigId, value);
        }

        /// <summary>
        /// Get's if character is praying specific prayer.
        /// </summary>
        /// <returns></returns>
        public bool IsPraying(NormalPrayer prayer) => !prayer.IsNone && _activePrayers[prayer.SlotIndex]?.StandardPrayer == prayer;

        /// <summary>
        /// Get's if character is praying specific prayer.
        /// </summary>
        /// <returns></returns>
        public bool IsPraying(AncientCurses prayer) => !prayer.IsNone && _activePrayers[prayer.SlotIndex]?.AncientCurse == prayer;

        private int CalculateDrainRate(int baseDrainIntervalMs)
        {
            double baseRate = baseDrainIntervalMs;
            // adjust the base rate for specific items here ( such as castlewars halo )
            // ------------------------------------------------------------------------
            baseRate *= 1.0 + _owner.Statistics.Bonuses.GetBonus(BonusType.Prayer) / 30.0;
            return (int)baseRate;
        }

        /// <summary>
        /// Activate's specific prayer.
        /// This method does nothing if prayer is already activated or book is not
        /// standart book.
        /// </summary>
        public void ActivatePrayer(NormalPrayer prayer)
        {
            if (prayer.IsNone)
                return;
            var book = _owner.Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook);
            if (!_owner.EventManager.SendEvent(new PrayerAllowEvent(_owner, prayer)) || book != PrayerBook.StandardBook || IsPraying(prayer))
                return;
            var definition = _prayerCatalog.GetDefinition(prayer);
            if (_owner.Statistics.LevelForExperience(StatisticsConstants.Prayer) < definition.RequiredLevel)
            {
                _owner.SendChatMessage("You need prayer level of " + definition.RequiredLevel + " to use this prayer.");
                return;
            }

            if (_owner.Statistics.PrayerPoints <= 0)
            {
                _owner.SendChatMessage("You need to recharge your Prayer at an altar.");
                return;
            }

            foreach (var deactivate in definition.DeactivatesSlots)
            {
                if (_prayerCatalog.TryGetStandardPrayer(deactivate, out var conflicting))
                    DeactivatePrayer(conflicting);
            }

            switch (prayer.Value)
            {
                case nameof(NormalPrayer.ThickSkin):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.BurstOfStrength):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ClarityOfThought):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SharpEye):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticRanged, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticWill):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticMagic, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.RockSkin):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SuperhumanStrength):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ImprovedReflexes):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.HawkEye):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticRanged, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticLore):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticMagic, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SteelSkin):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.UltimateStrength):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.IncredibleReflexes):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.EagleEye):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticRanged, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticMight):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticMagic, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Chivalry):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 18);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 20);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Piety):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 20);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 23);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Rigour):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticRanged, 20);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Augury):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticMagic, 20);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ProtectFromSummoning) when _owner.Appearance.PrayerIcon == PrayerIcon.None:
                    _owner.Appearance.PrayerIcon = PrayerIcon.Summoning;
                    break;
                case nameof(NormalPrayer.ProtectFromSummoning):
                    {
                        var icon = _owner.Appearance.PrayerIcon;
                        if (icon == PrayerIcon.ProtectFromMelee)
                            icon = PrayerIcon.MeleeSummoning;
                        else if (icon == PrayerIcon.ProtectFromRange)
                            icon = PrayerIcon.RangeSummoning;
                        else if (icon == PrayerIcon.ProtectFromMagic)
                            icon = PrayerIcon.MageSummoning;
                        _owner.Appearance.PrayerIcon = icon;
                        break;
                    }
                case nameof(NormalPrayer.ProtectFromMagic) when _owner.Appearance.PrayerIcon == PrayerIcon.Summoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.MageSummoning;
                    break;
                case nameof(NormalPrayer.ProtectFromMagic):
                    _owner.Appearance.PrayerIcon = PrayerIcon.ProtectFromMagic;
                    break;
                case nameof(NormalPrayer.ProtectFromRanged) when _owner.Appearance.PrayerIcon == PrayerIcon.Summoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.RangeSummoning;
                    break;
                case nameof(NormalPrayer.ProtectFromRanged):
                    _owner.Appearance.PrayerIcon = PrayerIcon.ProtectFromRange;
                    break;
                case nameof(NormalPrayer.ProtectFromMelee) when _owner.Appearance.PrayerIcon == PrayerIcon.Summoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.MeleeSummoning;
                    break;
                case nameof(NormalPrayer.ProtectFromMelee):
                    _owner.Appearance.PrayerIcon = PrayerIcon.ProtectFromMelee;
                    break;
                case nameof(NormalPrayer.Redemption):
                    _owner.Appearance.PrayerIcon = PrayerIcon.Redemption;
                    _owner.AddState(new RedemptionState());
                    break;
                case nameof(NormalPrayer.Retribution):
                    _owner.Appearance.PrayerIcon = PrayerIcon.Retribution;
                    _owner.AddState(new RetributionState());
                    break;
                case nameof(NormalPrayer.Smite):
                    _owner.Appearance.PrayerIcon = PrayerIcon.Smite;
                    break;
                case nameof(NormalPrayer.RapidRestore):
                    _owner.AddState(new RapidRestoreState());
                    break;
                case nameof(NormalPrayer.RapidHeal):
                    _owner.AddState(new RapidHealState());
                    break;
                case nameof(NormalPrayer.RapidRenewal):
                    _owner.AddState(new RapidRenewalState());
                    break;
                case nameof(NormalPrayer.ProtectItem):
                    _owner.AddState(new ProtectOneItemState());
                    break;
                default:
                    _owner.SendChatMessage("Prayer " + prayer + " is not implemented yet.");
                    break;
            }

            _activePrayers[prayer.SlotIndex] = definition;
            _prayersDrainStatus[prayer.SlotIndex] = 0;
            RefreshPrayerActivation();
        }

        /// <summary>
        /// Activate's specific curse;
        /// This method does nothing if prayer is already activated or book is not
        /// standart book.
        /// </summary>
        public void ActivatePrayer(AncientCurses prayer)
        {
            if (prayer.IsNone)
                return;
            var book = _owner.Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook);
            if (!_owner.EventManager.SendEvent(new PrayerAllowEvent(_owner, prayer)) || book != PrayerBook.CursesBook || IsPraying(prayer))
                return;
            var definition = _prayerCatalog.GetDefinition(prayer);
            if (_owner.Statistics.LevelForExperience(StatisticsConstants.Prayer) < definition.RequiredLevel)
            {
                _owner.SendChatMessage("You need prayer level of " + definition.RequiredLevel + " to use this curse.");
                return;
            }

            if (_owner.Statistics.PrayerPoints <= 0)
            {
                _owner.SendChatMessage("You need to recharge your Prayer at an altar.");
                return;
            }

            foreach (var deactivate in definition.DeactivatesSlots)
            {
                if (_prayerCatalog.TryGetAncientCurse(deactivate, out var conflicting))
                    DeactivatePrayer(conflicting);
            }

            switch (prayer.Value)
            {
                case nameof(AncientCurses.ProtectItem):
                    _owner.AddState(new ProtectOneItemState());
                    _owner.QueueAnimation(_animationBuilder.Create().WithId(12567).Build());
                    _owner.QueueGraphic(_graphicBuilder.Create().WithId(2213).Build());
                    break;
                case nameof(AncientCurses.DeflectSummoning) when _owner.Appearance.PrayerIcon == PrayerIcon.None:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectSummoning;
                    break;
                case nameof(AncientCurses.DeflectSummoning):
                    {
                        var icon = _owner.Appearance.PrayerIcon;
                        if (icon == PrayerIcon.DeflectMelee)
                            icon = PrayerIcon.DeflectMeleeSummoning;
                        else if (icon == PrayerIcon.DeflectRange)
                            icon = PrayerIcon.DeflectRangeSummoning;
                        else if (icon == PrayerIcon.DeflectMage)
                            icon = PrayerIcon.DeflectMageSummoning;
                        _owner.Appearance.PrayerIcon = icon;
                        break;
                    }
                case nameof(AncientCurses.DeflectMelee) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectMeleeSummoning;
                    break;
                case nameof(AncientCurses.DeflectMelee):
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectMelee;
                    break;
                case nameof(AncientCurses.DeflectMissiles) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectRangeSummoning;
                    break;
                case nameof(AncientCurses.DeflectMissiles):
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectRange;
                    break;
                case nameof(AncientCurses.DeflectMagic) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectMageSummoning;
                    break;
                case nameof(AncientCurses.DeflectMagic):
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectMage;
                    break;
                case nameof(AncientCurses.SoulSplit):
                    _owner.Appearance.PrayerIcon = PrayerIcon.SoulSplit;
                    break;
                case nameof(AncientCurses.Turmoil):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 15);
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 23);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    _owner.AddState(new TurmoilState());
                    _owner.QueueAnimation(_animationBuilder.Create().WithId(12565).Build());
                    _owner.QueueGraphic(_graphicBuilder.Create().WithId(2256).Build());
                    break;
                case nameof(AncientCurses.Berserker):
                    _owner.AddState(new BerserkerState());
                    _owner.QueueAnimation(_animationBuilder.Create().WithId(12589).Build());
                    _owner.QueueGraphic(_graphicBuilder.Create().WithId(2266).Build());
                    break;
                case nameof(AncientCurses.SapWarrior):
                    _owner.AddState(new SapWarriorState());
                    break;
                case nameof(AncientCurses.SapRanger):
                    _owner.AddState(new SapRangerState());
                    break;
                case nameof(AncientCurses.SapMage):
                    _owner.AddState(new SapMagerState());
                    break;
                case nameof(AncientCurses.SapSpirit):
                    _owner.AddState(new SapSpiritState());
                    break;
                case nameof(AncientCurses.LeechAttack):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticAttack, 5);
                    _owner.AddState(new LeechAttackState());
                    break;
                case nameof(AncientCurses.LeechStrength):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticStrength, 5);
                    _owner.AddState(new LeechStrengthState());
                    break;
                case nameof(AncientCurses.LeechDefence):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticDefence, 5);
                    _owner.AddState(new LeechDefenceState());
                    break;
                case nameof(AncientCurses.LeechRanged):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticRanged, 5);
                    _owner.AddState(new LeechRangedState());
                    break;
                case nameof(AncientCurses.LeechMagic):
                    _owner.Statistics.PrayerBonuses.AddToBonus(BonusPrayerType.StaticMagic, 5);
                    _owner.AddState(new LeechMagicState());
                    break;
                case nameof(AncientCurses.LeechEnergy):
                    _owner.AddState(new LeechEnergyState());
                    break;
                case nameof(AncientCurses.LeechSpecialAttack):
                    _owner.AddState(new LeechSpecialState());
                    break;
                default:
                    _owner.SendChatMessage("Curse " + prayer + " is not implemented yet.");
                    break;
            }

            _activePrayers[prayer.SlotIndex] = definition;
            _prayersDrainStatus[prayer.SlotIndex] = 0;
            RefreshPrayerActivation();
        }

        /// <summary>
        /// Deactivate's specific prayer.
        /// This method does nothing if prayer is not activated.
        /// </summary>
        /// <param name="prayer"></param>
        public void DeactivatePrayer(NormalPrayer prayer)
        {
            if (!IsPraying(prayer))
                return;
            switch (prayer.Value)
            {
                case nameof(NormalPrayer.ThickSkin):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.BurstOfStrength):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ClarityOfThought):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SharpEye):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticRanged, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticWill):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticMagic, 5);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.RockSkin):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SuperhumanStrength):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ImprovedReflexes):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.HawkEye):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticRanged, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticLore):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticMagic, 10);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.SteelSkin):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.UltimateStrength):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.IncredibleReflexes):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.EagleEye):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticRanged, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.MysticMight):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticMagic, 15);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Chivalry):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 18);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 20);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Piety):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 20);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 23);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Rigour):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticRanged, 20);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.Augury):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticMagic, 20);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 25);
                    _owner.EventManager.SendEvent(new CreaturePrayerBonusChangedEvent(_owner));
                    break;
                case nameof(NormalPrayer.ProtectFromSummoning) when _owner.Appearance.PrayerIcon == PrayerIcon.Summoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(NormalPrayer.ProtectFromSummoning):
                    {
                        var icon = _owner.Appearance.PrayerIcon;
                        if (icon == PrayerIcon.MeleeSummoning)
                            icon = PrayerIcon.ProtectFromMelee;
                        else if (icon == PrayerIcon.RangeSummoning)
                            icon = PrayerIcon.ProtectFromRange;
                        else if (icon == PrayerIcon.MageSummoning)
                            icon = PrayerIcon.ProtectFromMagic;
                        _owner.Appearance.PrayerIcon = icon;
                        break;
                    }
                case nameof(NormalPrayer.ProtectFromMagic) when _owner.Appearance.PrayerIcon == PrayerIcon.MageSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.Summoning;
                    break;
                case nameof(NormalPrayer.ProtectFromMagic):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(NormalPrayer.ProtectFromRanged) when _owner.Appearance.PrayerIcon == PrayerIcon.RangeSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.Summoning;
                    break;
                case nameof(NormalPrayer.ProtectFromRanged):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(NormalPrayer.ProtectFromMelee) when _owner.Appearance.PrayerIcon == PrayerIcon.MeleeSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.Summoning;
                    break;
                case nameof(NormalPrayer.ProtectFromMelee):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(NormalPrayer.Redemption):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    _owner.RemoveState<RedemptionState>();
                    break;
                case nameof(NormalPrayer.Retribution):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    _owner.RemoveState<RetributionState>();
                    break;
                case nameof(NormalPrayer.Smite):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(NormalPrayer.RapidRestore):
                    _owner.RemoveState<RapidRestoreState>();
                    break;
                case nameof(NormalPrayer.RapidHeal):
                    _owner.RemoveState<RapidHealState>();
                    break;
                case nameof(NormalPrayer.RapidRenewal):
                    _owner.RemoveState<RapidRenewalState>();
                    break;
                case nameof(NormalPrayer.ProtectItem):
                    _owner.RemoveState<ProtectOneItemState>();
                    break;
                default:
                    _owner.SendChatMessage("Prayer " + prayer + " is not implemented yet.");
                    break;
            }

            _activePrayers[prayer.SlotIndex] = null;
            _prayersDrainStatus[prayer.SlotIndex] = 0;
            RefreshPrayerActivation();
        }


        /// <summary>
        /// Deactivate's specific prayer.
        /// This method does nothing if prayer is not activated.
        /// </summary>
        /// <param name="prayer"></param>
        public void DeactivatePrayer(AncientCurses prayer)
        {
            if (!IsPraying(prayer))
                return;
            switch (prayer.Value)
            {
                case nameof(AncientCurses.ProtectItem):
                    _owner.RemoveState<ProtectOneItemState>();
                    break;
                case nameof(AncientCurses.DeflectSummoning) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(AncientCurses.DeflectSummoning):
                    {
                        var icon = _owner.Appearance.PrayerIcon;
                        if (icon == PrayerIcon.DeflectMeleeSummoning)
                            icon = PrayerIcon.DeflectMelee;
                        else if (icon == PrayerIcon.DeflectRangeSummoning)
                            icon = PrayerIcon.DeflectRange;
                        else if (icon == PrayerIcon.DeflectMageSummoning)
                            icon = PrayerIcon.DeflectMage;
                        _owner.Appearance.PrayerIcon = icon;
                        break;
                    }
                case nameof(AncientCurses.DeflectMelee) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectMeleeSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectSummoning;
                    break;
                case nameof(AncientCurses.DeflectMelee):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(AncientCurses.DeflectMissiles) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectRangeSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectSummoning;
                    break;
                case nameof(AncientCurses.DeflectMissiles):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(AncientCurses.DeflectMagic) when _owner.Appearance.PrayerIcon == PrayerIcon.DeflectMageSummoning:
                    _owner.Appearance.PrayerIcon = PrayerIcon.DeflectSummoning;
                    break;
                case nameof(AncientCurses.DeflectMagic):
                case nameof(AncientCurses.SoulSplit):
                    _owner.Appearance.PrayerIcon = PrayerIcon.None;
                    break;
                case nameof(AncientCurses.Turmoil):
                    _owner.RemoveState<TurmoilState>();
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 15);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 15);
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 23);
                    _owner.Statistics.ResetTurmoilBonuses();
                    break;
                case nameof(AncientCurses.Berserker):
                    _owner.RemoveState<BerserkerState>();
                    break;
                case nameof(AncientCurses.SapWarrior):
                    _owner.RemoveState<SapWarriorState>();
                    break;
                case nameof(AncientCurses.SapRanger):
                    _owner.RemoveState<SapRangerState>();
                    break;
                case nameof(AncientCurses.SapMage):
                    _owner.RemoveState<SapMagerState>();
                    break;
                case nameof(AncientCurses.SapSpirit):
                    _owner.RemoveState<SapSpiritState>();
                    break;
                case nameof(AncientCurses.LeechAttack):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticAttack, 5);
                    _owner.RemoveState<LeechAttackState>();
                    break;
                case nameof(AncientCurses.LeechStrength):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticStrength, 5);
                    _owner.RemoveState<LeechStrengthState>();
                    break;
                case nameof(AncientCurses.LeechDefence):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticDefence, 5);
                    _owner.RemoveState<LeechDefenceState>();
                    break;
                case nameof(AncientCurses.LeechRanged):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticRanged, 5);
                    _owner.RemoveState<LeechRangedState>();
                    break;
                case nameof(AncientCurses.LeechMagic):
                    _owner.Statistics.PrayerBonuses.RemoveFromBonus(BonusPrayerType.StaticMagic, 5);
                    _owner.RemoveState<LeechMagicState>();
                    break;
                case nameof(AncientCurses.LeechEnergy):
                    _owner.RemoveState<LeechEnergyState>();
                    break;
                case nameof(AncientCurses.LeechSpecialAttack):
                    _owner.RemoveState<LeechSpecialState>();
                    break;
                default:
                    _owner.SendChatMessage("Curse " + prayer + " is not implemented yet.");
                    break;
            }

            _activePrayers[prayer.SlotIndex] = null;
            _prayersDrainStatus[prayer.SlotIndex] = 0;
            RefreshPrayerActivation();
        }

        /// <summary>
        /// Toggles a standard prayer between active and inactive.
        /// </summary>
        /// <param name="prayer">The prayer to toggle.</param>
        public void TogglePrayer(NormalPrayer prayer)
        {
            if (IsPraying(prayer))
                DeactivatePrayer(prayer);
            else
                ActivatePrayer(prayer);
        }

        /// <summary>
        /// Toggles an ancient curse between active and inactive.
        /// </summary>
        /// <param name="prayer">The curse to toggle.</param>
        public void TogglePrayer(AncientCurses prayer)
        {
            if (IsPraying(prayer))
                DeactivatePrayer(prayer);
            else
                ActivatePrayer(prayer);
        }

        /// <summary>
        /// Deactivate's all prayers and curses.
        /// </summary>
        public void DeactivateAllPrayers()
        {
            foreach (var active in _activePrayers)
            {
                if (active?.StandardPrayer is { } standard)
                    DeactivatePrayer(standard);
                else if (active?.AncientCurse is { } curse)
                    DeactivatePrayer(curse);
            }
        }
    }
}

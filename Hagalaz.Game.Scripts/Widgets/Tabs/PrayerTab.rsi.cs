using Hagalaz.Configuration;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters.Events;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Scripts.Model.Widgets;

namespace Hagalaz.Game.Scripts.Widgets.Tabs
{
    /// <summary>
    ///     Represents prayer tab.
    /// </summary>
    public class PrayerTab : WidgetScript
    {
        private IGameConnectHandle _bookChanged = default!;
        private readonly IScopedGameMediator _gameMediator;
        private readonly IActivePrayerCatalog _prayerCatalog;

        public PrayerTab(
            ICharacterContextAccessor characterContextAccessor,
            IScopedGameMediator gameMediator,
            IActivePrayerCatalog prayerCatalog) : base(characterContextAccessor)
        {
            _gameMediator = gameMediator;
            _prayerCatalog = prayerCatalog;
        }

        /// <summary>
        ///     Happens when interface is opened for character.
        /// </summary>
        public override void OnOpen()
        {
            _bookChanged = _gameMediator.ConnectHandler<ProfileValueChanged<PrayerBook>>(async (context) =>
            {
                if (context.Message.Key == ProfileConstants.PrayerSettingsBook)
                {
                    Owner.Prayers.DeactivateAllPrayers();
                    RefreshBook();
                }
            });

            Owner.Configurations.SendGlobalCs2Int(181, 0); // 0 = prayer / 1 = quick prayer
            InterfaceInstance.SetOptions(8, 0, 30, 0x2); // allow first right click option
            InterfaceInstance.SetOptions(42, 0, 30, 2); // allow quick prayer selecting

            InterfaceInstance.AttachClickHandler(8, (_, clickType, _, prayerID) =>
                HandlePrayerClick(clickType, prayerID, quickPrayer: false));

            InterfaceInstance.AttachClickHandler(42, (_, clickType, _, prayerID) =>
                HandlePrayerClick(clickType, prayerID, quickPrayer: true));

            InterfaceInstance.AttachClickHandler(43, (_, clickType, _, _) =>
            {
                if (clickType == ComponentClickType.LeftClick)
                {
                    Owner.Prayers.QuickPrayer.SelectingQuickPrayers = false;
                    return true;
                }

                return false;
            });

            Refresh();
        }

        private bool HandlePrayerClick(ComponentClickType clickType, int prayerID, bool quickPrayer)
        {
            if (clickType != ComponentClickType.LeftClick)
            {
                return false;
            }

            var book = Owner.Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook);
            if (book == PrayerBook.StandardBook && _prayerCatalog.TryGetStandardPrayer(prayerID, out var prayer))
            {
                if (quickPrayer)
                    Owner.Prayers.QuickPrayer.ToggleQuickPrayer(prayer);
                else
                    Owner.Prayers.TogglePrayer(prayer);
            }
            else if (book == PrayerBook.CursesBook && _prayerCatalog.TryGetAncientCurse(prayerID, out var curse))
            {
                if (quickPrayer)
                    Owner.Prayers.QuickPrayer.ToggleQuickPrayer(curse);
                else
                    Owner.Prayers.TogglePrayer(curse);
            }

            return true;
        }

        /// <summary>
        ///     Happens when interface is closed for character.
        /// </summary>
        public override void OnClose() => _bookChanged?.Disconnect();

        private void Refresh()
        {
            RefreshBook();
            Owner.Prayers.RefreshConfigurations();
        }

        private void RefreshBook()
        {
            var book = Owner.Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook);
            Owner.Configurations.SendStandardConfiguration(1584, book.ClientConfigValue);
        }
    }
}

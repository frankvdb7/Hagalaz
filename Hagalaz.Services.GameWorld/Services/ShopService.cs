using System.Linq;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Data;
using Hagalaz.Game.Abstractions.Features.Shops;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Data.Model;
using Hagalaz.Services.GameWorld.Services.Model;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class ShopService : IShopService
    {
        private readonly IShopRepository _repository;
        private readonly IRsTaskService _taskScheduler;
        private readonly IItemService _itemService;
        private readonly IItemBuilder _itemBuilder;
        private readonly ShopStore _shops;
        private readonly IEventManager _eventManager;

        public ShopService(
            IShopRepository repository, IRsTaskService taskScheduler, IItemService itemService, IItemBuilder itemBuilder, ShopStore shops, IEventManager eventManager)
        {
            _repository = repository;
            _taskScheduler = taskScheduler;
            _itemService = itemService;
            _itemBuilder = itemBuilder;
            _shops = shops;
            _eventManager = eventManager;
        }

        public async ValueTask<IShop?> GetShopByIdAsync(int shopId)
        {
            if (_shops.TryGetValue(shopId, out var shop))
            {
                return shop;
            }

            var rawShop = await _repository.FindById(shopId)
                .AsNoTracking()
                .Select(src => new
                {
                    src.Name,
                    src.GeneralStore,
                    src.Capacity,
                    src.CurrencyId,
                    src.MainStockItems,
                    src.SampleStockItems
                })
                .FirstOrDefaultAsync();
            if (rawShop == null)
            {
                return null;
            }

            var mainStock = SelectItems(rawShop.MainStockItems).Select(item => _itemBuilder.Create().WithId(item.Id).WithCount(item.Count).Build());
            var sampleStock = SelectItems(rawShop.SampleStockItems).Select(item => _itemBuilder.Create().WithId(item.Id).WithCount(item.Count).Build());

            var shopInst = new Shop(rawShop.Name, rawShop.Capacity, rawShop.CurrencyId, rawShop.GeneralStore == 1, mainStock, sampleStock, _itemService, _itemBuilder, _eventManager);
            _shops.TryAdd(shopId, shopInst);
            _taskScheduler.Schedule(shopInst);
            return shopInst;
        }

        private static IEnumerable<ItemDto> SelectItems(string? data)
        {
            if (string.IsNullOrEmpty(data))
            {
                yield break;
            }

            string[] spl = data.Split(';');
            foreach (var itemData in spl)
            {
                string[] idata = itemData.Split(',');
                short itemId = short.Parse(idata[0]);
                int count = int.Parse(idata[1]);
                yield return new ItemDto
                {
                    Id = itemId,
                    Count = count
                };
            }
        }
    }
}
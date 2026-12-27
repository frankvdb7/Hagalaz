using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Utilities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class MagicService : IMagicService
    {
        private static readonly Expression<Func<SkillsMagicEnchantProduct, EnchantingSpellProductDto>> ProjectProduct = src => new EnchantingSpellProductDto
        {
            ProductId = src.ProductId,
            ButtonId = src.ButtonId,
            ResourceId = src.ResourceId
        };

        private readonly IMagicEnchantingSpellsRepository _enchantingSpellsRepository;
        private readonly IMagicEnchantingSpellsProductRepository _enchantingSpellsProductRepository;

        public MagicService(
            IMagicEnchantingSpellsRepository enchantingSpellsRepository,
            IMagicEnchantingSpellsProductRepository enchantingSpellsProductRepository)
        {
            _enchantingSpellsRepository = enchantingSpellsRepository;
            _enchantingSpellsProductRepository = enchantingSpellsProductRepository;
        }

        public async Task<IReadOnlyList<EnchantingSpellDto>> FindAllEnchantingSpells(CancellationToken cancellationToken = default)
        {
            var rows = await _enchantingSpellsRepository.FindAll()
                .AsNoTracking()
                .Select(src => new
                {
                    src.RequiredRunes,
                    src.RequiredRunesCounts,
                    src.Experience,
                    src.RequiredLevel,
                    src.ButtonId,
                    src.GraphicId
                })
                .ToListAsync(cancellationToken);
            return rows.Select(src => new EnchantingSpellDto
            {
                RequiredRunes = StringUtilities.SelectIntFromString(src.RequiredRunes).Cast<RuneType>().ToArray(),
                RequiredRunesCounts = StringUtilities.SelectIntFromString(src.RequiredRunesCounts).ToArray(),
                Experience = (double)src.Experience,
                RequiredLevel = src.RequiredLevel,
                ButtonId = src.ButtonId,
                GraphicId = src.GraphicId
            }).ToList();
        }

        public async Task<EnchantingSpellProductDto?> FindEnchantingSpellProductByButtonId(int buttonId, int resourceId, CancellationToken cancellationToken = default) =>
            await _enchantingSpellsProductRepository.FindAll()
                .AsNoTracking()
                .Where(s => s.ButtonId == buttonId && s.ResourceId == resourceId)
                .Select(ProjectProduct)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<EnchantingSpellProductDto>> FindEnchantingSpellProductsByButtonId(int buttonId, CancellationToken cancellationToken = default) =>
            await _enchantingSpellsProductRepository.FindAll()
                .AsNoTracking()
                .Where(s => s.ButtonId == buttonId)
                .Select(ProjectProduct)
                .ToListAsync(cancellationToken);
    }
}
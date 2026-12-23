using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class MagicService : IMagicService
    {
        private readonly IMagicEnchantingSpellsRepository _enchantingSpellsRepository;
        private readonly IMagicEnchantingSpellsProductRepository _enchantingSpellsProductRepository;
        private readonly IMapper _mapper;

        public MagicService(
            IMagicEnchantingSpellsRepository enchantingSpellsRepository,
            IMagicEnchantingSpellsProductRepository enchantingSpellsProductRepository, IMapper mapper)
        {
            _enchantingSpellsRepository = enchantingSpellsRepository;
            _enchantingSpellsProductRepository = enchantingSpellsProductRepository;
            _mapper = mapper;
        }

        public async Task<IReadOnlyList<EnchantingSpellDto>> FindAllEnchantingSpells() =>
            await _mapper.ProjectTo<EnchantingSpellDto>(_enchantingSpellsRepository.FindAll().AsNoTracking()).ToListAsync();

        public async Task<EnchantingSpellProductDto?> FindEnchantingSpellProductByButtonId(int buttonId, int resourceId) =>
            await _mapper.ProjectTo<EnchantingSpellProductDto>(
                    _enchantingSpellsProductRepository.FindAll().AsNoTracking()
                        .Where(s => s.ButtonId == buttonId && s.ResourceId == resourceId))
                .FirstOrDefaultAsync();

        public async Task<IReadOnlyList<EnchantingSpellProductDto>> FindEnchantingSpellProductsByButtonId(int buttonId) =>
            await _mapper.ProjectTo<EnchantingSpellProductDto>(_enchantingSpellsProductRepository.FindAll().AsNoTracking().Where(s => s.ButtonId == buttonId))
                .ToListAsync();
    }
}
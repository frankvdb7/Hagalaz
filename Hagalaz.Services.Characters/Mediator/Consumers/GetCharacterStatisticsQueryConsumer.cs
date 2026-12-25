using System.Linq;
using System.Threading.Tasks;
using Hagalaz.Services.Characters.Data;
using Hagalaz.Services.Characters.Mediator.Queries;
using Hagalaz.Services.Characters.Model;
using Microsoft.EntityFrameworkCore;
using MassTransit;

namespace Hagalaz.Services.Characters.Mediator.Consumers
{
    public class GetCharacterStatisticsQueryConsumer : IConsumer<GetCharacterStatisticsQuery>
    {
        private readonly ICharacterUnitOfWork _characterUnitOfWork;

        public GetCharacterStatisticsQueryConsumer(ICharacterUnitOfWork characterUnitOfWork)
        {
            _characterUnitOfWork = characterUnitOfWork;
        }

        public async Task Consume(ConsumeContext<GetCharacterStatisticsQuery> context)
        {
            var message = context.Message;
            var dto = await _characterUnitOfWork.CharacterStatisticsRepository.FindById(message.MasterId)
                .AsNoTracking()
                .Select(CharacterMappings.ProjectStatisticCollection)
                .FirstOrDefaultAsync(context.CancellationToken);

            await context.RespondAsync(new GetCharacterStatisticsResult
            {
                Result = dto
            });
        }
    }
}
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentResults;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Services.Characters.Data;
using Hagalaz.Services.Characters.Services;
using Hagalaz.Services.Characters.Services.Model;
using MassTransit;
using State = Hagalaz.Services.Characters.Services.Model.State;

namespace Hagalaz.Services.Characters.Consumers
{
    public class GetCharacterRequestConsumer : IConsumer<GetCharacterRequest>
    {
        private readonly ICharacterService _characterService;
        private readonly ICharacterUnitOfWork _characterUnitOfWork;

        public GetCharacterRequestConsumer(
            ICharacterService characterService,
            ICharacterUnitOfWork characterUnitOfWork)
        {
            _characterService = characterService;
            _characterUnitOfWork = characterUnitOfWork;
        }

        public async Task Consume(ConsumeContext<GetCharacterRequest> context)
        {
            var message = context.Message;
            if (!(await _characterService.GetExistsAsync(message.MasterId, context.CancellationToken)).IsSuccess)
            {
                await context.RespondAsync(new CharacterNotFound(message.CorrelationId, message.MasterId));
                return;
            }
            var hydration = await _characterUnitOfWork.ExecuteConsistentReadAsync(async cancellationToken =>
            {
                var snapshotRevision = (await _characterService.GetSnapshotRevisionAsync(message.MasterId, cancellationToken)).Value;
                var result = await GetCharacterAsync(message.MasterId, cancellationToken);
                var house = await _characterUnitOfWork.FindHouseAsync(message.MasterId, cancellationToken);
                var plan = house is null ? PlayerOwnedHousePlan.Unowned :
                    JsonSerializer.Deserialize<PlayerOwnedHousePlan>(house.PlotData) ?? throw new JsonException("Missing saved house plan.");
                return (snapshotRevision, result, HousePlan: plan);
            }, context.CancellationToken);
            var snapshotRevision = hydration.snapshotRevision;
            var result = hydration.result;
            var appearance = CharacterMappings.ToDto(result.appearance.ValueOrDefault);
            var statistics = CharacterMappings.ToDto(result.statistics.ValueOrDefault);
            var details = CharacterMappings.ToDto(result.details.ValueOrDefault);
            var itemCollection = CharacterMappings.ToItemCollectionDto(result.items.ValueOrDefault);
            var familiar = CharacterMappings.ToDto(result.familiar.ValueOrDefault);
            var farming = CharacterMappings.ToDto(result.farming.ValueOrDefault);
            var slayer = CharacterMappings.ToDto(result.slayer.ValueOrDefault);
            var music = CharacterMappings.ToDto(result.music.ValueOrDefault);
            var notes = CharacterMappings.ToDto(result.notes.ValueOrDefault);
            var profile = CharacterMappings.ToDto(result.profile.ValueOrDefault) ?? new ProfileDto();
            var itemAppearanceCollection = CharacterMappings.ToItemAppearanceCollectionDto(result.itemAppearances.ValueOrDefault);
            var state = CharacterMappings.ToDto(result.state.ValueOrDefault);

            await context.RespondAsync(new GetCharacterResponse(message.CorrelationId, message.MasterId, appearance!, details!, statistics!, itemCollection!, familiar, music!, farming!, slayer!, notes!, profile, itemAppearanceCollection!, state!, snapshotRevision)
            {
                HousePlan = hydration.HousePlan
            });
        }

        private async Task<(Result<Appearance> appearance,
            Result<Statistics> statistics,
            Result<Details> details,
            Result<IReadOnlyList<Item>> items,
            Result<Familiar> familiar,
            Result<Music> music,
            Result<Farming> farming,
            Result<Slayer> slayer,
            Result<Notes> notes,
            Result<ProfileModel> profile,
            Result<IReadOnlyList<ItemAppearance>> itemAppearances,
            Result<State> state)> GetCharacterAsync(uint masterId, CancellationToken cancellationToken)
        {
            var appearanceResult = await _characterService.GetAppearanceAsync(masterId, cancellationToken);
            var statisticsResult = await _characterService.GetStatisticsAsync(masterId, cancellationToken);
            var detailsResult = await _characterService.GetDetailsAsync(masterId, cancellationToken);
            var itemsResult = await _characterService.GetItemsAsync(masterId, cancellationToken);
            var familiarResult = await _characterService.GetFamiliarAsync(masterId, cancellationToken);
            var musicResult = await _characterService.GetMusicAsync(masterId, cancellationToken);
            var farmingResult = await _characterService.GetFarmingAsync(masterId, cancellationToken);
            var slayerResult = await _characterService.GetSlayerAsync(masterId, cancellationToken);
            var notesResult = await _characterService.GetNotesAsync(masterId, cancellationToken);
            var profileResult = await _characterService.GetProfileAsync(masterId, cancellationToken);
            var itemAppearanceResult = await _characterService.GetItemAppearancesAsync(masterId, cancellationToken);
            var stateResult = await _characterService.GetStateAsync(masterId, cancellationToken);

            return (appearanceResult, statisticsResult, detailsResult, itemsResult, familiarResult, musicResult, farmingResult, slayerResult, notesResult, profileResult, itemAppearanceResult, stateResult);
        }
    }
}

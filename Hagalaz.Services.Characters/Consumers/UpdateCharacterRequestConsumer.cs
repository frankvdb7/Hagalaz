using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Services.Characters.Data;
using Hagalaz.Services.Characters.Metrics;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.Characters.Consumers
{
    public class UpdateCharacterRequestConsumer : IConsumer<UpdateCharacterRequest>, IConsumer<PersistCharacterCommand>
    {
        private readonly ICharacterUnitOfWork _unitOfWork;
        private readonly CharacterPersistenceMetrics _metrics;
        private readonly IPublishEndpoint? _publishEndpoint;

        public UpdateCharacterRequestConsumer(
            ICharacterUnitOfWork unitOfWork,
            CharacterPersistenceMetrics? metrics = null,
            IPublishEndpoint? publishEndpoint = null)
        {
            _unitOfWork = unitOfWork;
            _metrics = metrics ?? new CharacterPersistenceMetrics();
            _publishEndpoint = publishEndpoint;
        }

        public async Task Consume(ConsumeContext<UpdateCharacterRequest> context)
        {
            try
            {
                var message = context.Message;
                Validate(message);

                var cancellationToken = context.CancellationToken;
                var character = await _unitOfWork.CharacterRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
                if (character == null)
                {
                    _metrics.RecordUnknownCharacter();
                    await context.RespondAsync(new CharacterNotFound(message.CorrelationId, message.MasterId));
                    return;
                }

                var snapshotFingerprint = CharacterSnapshotFingerprint.Compute(message);
                var outcome = Classify(message, character, snapshotFingerprint);
                if (outcome != CharacterPersistenceOutcome.Committed)
                {
                    _metrics.RecordDuplicateOrStale();
                    if (outcome == CharacterPersistenceOutcome.Conflict)
                    {
                        _metrics.RecordConflict();
                    }

                    await context.RespondAsync(new UpdateCharacterResponse(message.CorrelationId, message.MasterId, outcome));
                    return;
                }

                await ApplySnapshotAsync(message, character, snapshotFingerprint, cancellationToken);
                await _unitOfWork.CommitAsync(cancellationToken);
                _metrics.RecordApplied();
                await context.RespondAsync(new UpdateCharacterResponse(message.CorrelationId, message.MasterId, CharacterPersistenceOutcome.Committed));
            }
            catch
            {
                // Every failed persistence attempt must reset the scoped unit of work before retry.
                _unitOfWork.Reset();
                _metrics.RecordFailure();
                throw;
            }
        }

        public async Task Consume(ConsumeContext<PersistCharacterCommand> context)
        {
            try
            {
                var message = context.Message;
                Validate(message);

                var cancellationToken = context.CancellationToken;
                var character = await _unitOfWork.CharacterRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
                if (character == null)
                {
                    _metrics.RecordUnknownCharacter();
                    throw new InvalidOperationException($"Character '{message.MasterId}' was not found while applying a persistence command.");
                }

                var snapshotFingerprint = CharacterSnapshotFingerprint.Compute(message);
                var outcome = Classify(message, character, snapshotFingerprint);
                if (outcome != CharacterPersistenceOutcome.Committed)
                {
                    _metrics.RecordDuplicateOrStale();
                    if (outcome == CharacterPersistenceOutcome.Conflict)
                    {
                        _metrics.RecordConflict();
                    }

                    await PublishAcknowledgementAsync(context, message, outcome, cancellationToken);
                    await _unitOfWork.CommitAsync(cancellationToken);
                    return;
                }

                // SnapshotRevision is configured as an EF concurrency token. The
                // acknowledgement is added to the EF bus outbox before this commit,
                // making the state change and durable acknowledgement one transaction.
                await ApplySnapshotAsync(message, character, snapshotFingerprint, cancellationToken);
                await PublishAcknowledgementAsync(context, message, CharacterPersistenceOutcome.Committed, cancellationToken);
                await _unitOfWork.CommitAsync(cancellationToken);
                _metrics.RecordApplied();
            }
            catch
            {
                // Every failed persistence attempt must reset the scoped unit of work before retry.
                _unitOfWork.Reset();
                _metrics.RecordFailure();
                throw;
            }
        }

        private Task PublishAcknowledgementAsync(
            ConsumeContext<PersistCharacterCommand> context,
            PersistCharacterCommand message,
            CharacterPersistenceOutcome outcome,
            CancellationToken cancellationToken)
        {
            var acknowledgement = new PersistCharacterAcknowledged(
                message.CorrelationId,
                message.MasterId,
                message.SnapshotRevision,
                outcome);

            // The scoped publish endpoint is backed by the EF bus outbox in the
            // running service. Keep the consume-context fallback for isolated
            // unit tests and callers that construct the consumer directly.
            return _publishEndpoint == null
                ? context.Publish(acknowledgement, cancellationToken)
                : _publishEndpoint.Publish(acknowledgement, cancellationToken);
        }

        private static CharacterPersistenceOutcome Classify(
            ICharacterPersistenceMessage message,
            Character character,
            string snapshotFingerprint)
        {
            if (message.SnapshotRevision > character.SnapshotRevision)
            {
                return CharacterPersistenceOutcome.Committed;
            }

            return message.SnapshotRevision == character.SnapshotRevision &&
                   !string.IsNullOrEmpty(character.SnapshotFingerprint) &&
                   character.SnapshotFingerprint == snapshotFingerprint
                ? CharacterPersistenceOutcome.Duplicate
                : CharacterPersistenceOutcome.Conflict;
        }

        private async Task ApplySnapshotAsync(
            ICharacterPersistenceMessage message,
            Character character,
            string snapshotFingerprint,
            CancellationToken cancellationToken)
        {
            character.SnapshotRevision = message.SnapshotRevision;
            character.SnapshotFingerprint = snapshotFingerprint;

            character.CoordX = checked((short)message.Details.CoordX);
            character.CoordY = checked((short)message.Details.CoordY);
            character.CoordZ = checked((byte)message.Details.CoordZ);

            var appearance = await _unitOfWork.CharacterLookRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            if (appearance == null)
            {
                appearance = new CharactersLook { MasterId = message.MasterId };
                _unitOfWork.Add(appearance);
            }
            CharacterMappings.ApplyAppearance(message.Appearance, appearance);

            var statistics = await _unitOfWork.CharacterStatisticsRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            if (statistics == null)
            {
                statistics = new CharactersStatistic { MasterId = message.MasterId };
                _unitOfWork.Add(statistics);
            }
            CharacterMappings.ApplyStatistics(message.Statistics, statistics);

            await ReplaceItemsAsync(message, cancellationToken);
            await ReplaceFarmingAsync(message, cancellationToken);
            await ReplaceNotesAsync(message, cancellationToken);
            await ReplaceItemAppearancesAsync(message, cancellationToken);
            await ReplaceStatesAsync(message, cancellationToken);

            await UpdateFamiliarAsync(message, cancellationToken);
            await UpdateMusicAsync(message, cancellationToken);
            await UpdateProfileAsync(message, cancellationToken);
            await UpdateHouseAsync(message, cancellationToken);
            await UpdateSlayerAsync(message, cancellationToken);
        }

        private async Task UpdateHouseAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var plan = message.HousePlan;
            if (plan is null)
                return;

            var house = await _unitOfWork.FindHouseAsync(message.MasterId, cancellationToken);
            if (plan.Entrance is null)
            {
                if (house is not null)
                    _unitOfWork.Remove(house);
                return;
            }

            var plotData = JsonSerializer.Serialize(plan);
            if (house is null)
                _unitOfWork.Add(new CharacterHouse { MasterId = message.MasterId, PlotData = plotData });
            else
                house.PlotData = plotData;
        }

        private async Task UpdateFamiliarAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var familiar = await _unitOfWork.CharacterFamiliarRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            // Game-world dehydration returns the default DTO (FamiliarId = 0) when no familiar script is active.
            if (message.Familiar == null || message.Familiar.FamiliarId <= 0)
            {
                if (familiar != null)
                {
                    _unitOfWork.Remove(familiar);
                }
                return;
            }

            if (familiar == null)
            {
                familiar = new CharactersFamiliar { MasterId = message.MasterId };
                _unitOfWork.Add(familiar);
            }
            CharacterMappings.ApplyFamiliar(message.Familiar, familiar);
        }

        private async Task UpdateMusicAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var music = await _unitOfWork.CharacterMusicRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            if (music == null)
            {
                music = new CharactersMusic { MasterId = message.MasterId };
                _unitOfWork.Add(music);
            }
            CharacterMappings.ApplyMusic(message.Music, music);

            var playlist = await _unitOfWork.CharacterMusicPlaylistRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            if (playlist == null)
            {
                playlist = new CharactersMusicPlaylist { MasterId = message.MasterId };
                _unitOfWork.Add(playlist);
            }
            CharacterMappings.ApplyMusicPlaylist(message.Music, playlist);
        }

        private async Task UpdateProfileAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var profile = await _unitOfWork.CharacterProfileRepository.FindProfileById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            if (profile == null)
            {
                profile = new CharactersProfile { MasterId = message.MasterId };
                _unitOfWork.Add(profile);
            }
            CharacterMappings.ApplyProfile(message.Profile, profile);
        }

        private async Task UpdateSlayerAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var slayer = await _unitOfWork.CharacterSlayerRepository.FindById(message.MasterId).SingleOrDefaultAsync(cancellationToken);
            // Game-world dehydration represents an inactive Slayer task as a task with Id = -1.
            if (message.Slayer.Task == null || message.Slayer.Task.Id < 0)
            {
                if (slayer != null)
                {
                    _unitOfWork.Remove(slayer);
                }
                return;
            }

            if (slayer == null)
            {
                slayer = new CharactersSlayerTask { MasterId = message.MasterId };
                _unitOfWork.Add(slayer);
            }
            CharacterMappings.ApplySlayerTask(message.Slayer.Task, slayer);
        }

        private async Task ReplaceItemsAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken)
        {
            var existing = await _unitOfWork.CharacterItemRepository.FindByMasterId(message.MasterId).ToListAsync(cancellationToken);
            foreach (var item in existing)
            {
                _unitOfWork.Remove(item);
            }

            AddItems(message.MasterId, message.ItemCollection.Bank, ItemContainerType.Bank);
            AddItems(message.MasterId, message.ItemCollection.Inventory, ItemContainerType.Inventory);
            AddItems(message.MasterId, message.ItemCollection.FamiliarInventory, ItemContainerType.FamiliarInventory);
            AddItems(message.MasterId, message.ItemCollection.Equipment, ItemContainerType.Equipment);
            AddItems(message.MasterId, message.ItemCollection.Rewards, ItemContainerType.Reward);
            AddItems(message.MasterId, message.ItemCollection.MoneyPouch, ItemContainerType.MoneyPouch);
        }

        private void AddItems(uint masterId, IEnumerable<ItemDto> items, ItemContainerType containerType)
        {
            foreach (var itemDto in items)
            {
                _unitOfWork.Add(CharacterMappings.ToCharactersItem(itemDto, masterId, containerType));
            }
        }

        private async Task ReconcileCollectionAsync<TEntity, TDto, TKey>(
            IQueryable<TEntity> existingQuery,
            IEnumerable<TDto> incomingItems,
            Func<TEntity, TKey> entityKeySelector,
            Func<TDto, TKey> dtoKeySelector,
            Func<TEntity> createEntity,
            Action<TDto, TEntity> apply,
            CancellationToken cancellationToken)
            where TEntity : class
            where TKey : notnull
        {
            var existing = await existingQuery.ToListAsync(cancellationToken);
            var incoming = incomingItems.ToDictionary(dtoKeySelector);
            foreach (var entity in existing)
            {
                var key = entityKeySelector(entity);
                if (!incoming.TryGetValue(key, out var dto))
                {
                    _unitOfWork.Remove(entity);
                    continue;
                }

                apply(dto, entity);
                incoming.Remove(key);
            }

            foreach (var dto in incoming.Values)
            {
                var entity = createEntity();
                apply(dto, entity);
                _unitOfWork.Add(entity);
            }
        }

        private Task ReplaceFarmingAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken) =>
            ReconcileCollectionAsync(
                _unitOfWork.CharacterFarmingRepository.FindById(message.MasterId),
                message.Farming.Patches,
                patch => patch.PatchId,
                patch => checked((uint)patch.Id),
                () => new CharactersFarmingPatch { MasterId = message.MasterId },
                CharacterMappings.ApplyFarmingPatch,
                cancellationToken);

        private Task ReplaceNotesAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken) =>
            ReconcileCollectionAsync(
                _unitOfWork.CharacterNotesRepository.FindById(message.MasterId),
                message.Notes.Notes,
                note => note.NoteId,
                note => checked((byte)note.Id),
                () => new CharactersNote { MasterId = message.MasterId },
                CharacterMappings.ApplyNote,
                cancellationToken);

        private Task ReplaceItemAppearancesAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken) =>
            ReconcileCollectionAsync(
                _unitOfWork.CharacterItemLookRepository.FindById(message.MasterId),
                message.ItemAppearanceCollection.Appearances,
                appearance => appearance.ItemId,
                appearance => checked((ushort)appearance.Id),
                () => new CharactersItemsLook { MasterId = message.MasterId },
                CharacterMappings.ApplyItemAppearance,
                cancellationToken);

        private Task ReplaceStatesAsync(ICharacterPersistenceMessage message, CancellationToken cancellationToken) =>
            ReconcileCollectionAsync(
                _unitOfWork.CharacterStateRepository.FindAll().Where(s => s.MasterId == message.MasterId),
                message.State.StatesEx,
                state => state.StateId,
                state => state.Id,
                () => new CharactersState { MasterId = message.MasterId },
                CharacterMappings.ApplyState,
                cancellationToken);

        private static void Validate(ICharacterPersistenceMessage message)
        {
            ArgumentNullException.ThrowIfNull(message.Appearance);
            ArgumentNullException.ThrowIfNull(message.Details);
            ArgumentNullException.ThrowIfNull(message.Statistics);
            ArgumentNullException.ThrowIfNull(message.ItemCollection);
            ArgumentNullException.ThrowIfNull(message.Music);
            ArgumentNullException.ThrowIfNull(message.Farming);
            ArgumentNullException.ThrowIfNull(message.Slayer);
            ArgumentNullException.ThrowIfNull(message.Notes);
            ArgumentNullException.ThrowIfNull(message.Profile);
            ArgumentNullException.ThrowIfNull(message.ItemAppearanceCollection);
            ArgumentNullException.ThrowIfNull(message.State);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(message.SnapshotRevision);
            if (message.HousePlan is { } plan && !IsValidHousePlan(plan))
                throw new ArgumentException("Invalid player-owned house plan.", nameof(message));

            ArgumentNullException.ThrowIfNull(message.ItemCollection.Bank);
            ArgumentNullException.ThrowIfNull(message.ItemCollection.Inventory);
            ArgumentNullException.ThrowIfNull(message.ItemCollection.FamiliarInventory);
            ArgumentNullException.ThrowIfNull(message.ItemCollection.Equipment);
            ArgumentNullException.ThrowIfNull(message.ItemCollection.Rewards);
            ArgumentNullException.ThrowIfNull(message.ItemCollection.MoneyPouch);
            ArgumentNullException.ThrowIfNull(message.Farming.Patches);
            ArgumentNullException.ThrowIfNull(message.Notes.Notes);
            ArgumentNullException.ThrowIfNull(message.ItemAppearanceCollection.Appearances);
            ArgumentNullException.ThrowIfNull(message.State.StatesEx);
        }

        private static bool IsValidHousePlan(PlayerOwnedHousePlan plan)
        {
            if (plan.Version != PlayerOwnedHousePlan.CurrentVersion || plan.Rooms.IsDefault ||
                plan.Rooms.Length > PlayerOwnedHousePlan.MaximumRoomCount)
                return false;
            if (plan.Entrance is not { } entrance)
                return plan.Rooms.IsEmpty;

            var positions = new HashSet<HouseRoomPosition>();
            foreach (var room in plan.Rooms)
            {
                if (room is null || !room.Position.IsWithinPlot() || !positions.Add(room.Position) || room.Rotation > 3 ||
                    string.IsNullOrWhiteSpace(room.RoomKey) || room.Furnishings.IsDefault)
                    return false;

                var hotspots = new HashSet<string>(StringComparer.Ordinal);
                foreach (var furnishing in room.Furnishings)
                {
                    if (furnishing is null || string.IsNullOrWhiteSpace(furnishing.HotspotKey) ||
                        (furnishing.RecipeKey is null ? furnishing.Portal is null || furnishing.Descends || furnishing.StoredItemIds is not null : string.IsNullOrWhiteSpace(furnishing.RecipeKey)) ||
                        !hotspots.Add(furnishing.HotspotKey) || furnishing.Portal is { } portal && string.IsNullOrWhiteSpace(portal.DestinationKey) ||
                        furnishing.StoredItemIds is { } stored && (stored.IsDefaultOrEmpty || stored.Any(id => id <= 0) || stored.Distinct().Count() != stored.Length))
                        return false;
                }
            }

            return entrance.Floor == 0 && positions.Contains(entrance);
        }

    }
}

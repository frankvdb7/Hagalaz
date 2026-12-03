using System.Data.Common;
using System.Text.Json;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Characters.Consumers;
using Hagalaz.Services.Characters.Data;
using Hagalaz.Services.Characters.Metrics;
using Hagalaz.Services.Characters.Services;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.Characters.Tests;

[TestClass]
[DoNotParallelize]
public sealed class CharacterPersistenceIntegrationTests
{
    private static string? _connectionString;
    private static int _nextMasterId = 1000;

    [ClassInitialize]
    public static async Task Initialize(TestContext _)
    {
        _connectionString = await SharedMySqlServer.CreateDatabaseAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    [TestMethod]
    [Timeout(30000)]
    public async Task ProductionEfBusOutbox_PersistsCommandSnapshotAndAcknowledgement()
    {
        var masterId = await SeedCharacterAsync();
        await using var provider = CreateProvider();
        var harness = provider.GetTestHarness();
        var acknowledgementCapture = provider.GetRequiredService<AcknowledgementCapture>();
        var plan = PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.Garden);
        var command = CreateCommand(masterId, 1) with { HousePlan = plan };
        await harness.Start();

        try
        {
            using (var scope = provider.CreateScope())
            {
                var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
                await publishEndpoint.Publish(command);
                await scope.ServiceProvider.GetRequiredService<HagalazDbContext>().SaveChangesAsync();
            }

            using var deliveryTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var acknowledgement = await acknowledgementCapture.Received.Task.WaitAsync(deliveryTimeout.Token);
            Assert.AreEqual(masterId, acknowledgement.MasterId);
            Assert.AreEqual(1L, acknowledgement.SnapshotRevision);
            Assert.AreEqual(CharacterPersistenceOutcome.Committed, acknowledgement.Outcome);
        }
        finally
        {
            await harness.Stop();
        }

        await using var verificationContext = CreateContext();
        var character = await verificationContext.Characters.SingleAsync(x => x.Id == masterId);
        Assert.AreEqual(1L, character.SnapshotRevision);
        Assert.AreEqual(CharacterSnapshotFingerprint.Compute(command), character.SnapshotFingerprint);
        Assert.AreEqual(3200, character.CoordX);
        var house = await verificationContext.CharacterHouses.SingleAsync(x => x.MasterId == masterId);
        Assert.IsNotNull(house.PlotData);
        Assert.AreEqual(JsonSerializer.Serialize(plan), JsonSerializer.Serialize(JsonSerializer.Deserialize<PlayerOwnedHousePlan>(house.PlotData)));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task HouseSnapshot_HydratesLayoutInventoryExperienceAndReturnTileAfterDuplicateAndStaleWrites()
    {
        var masterId = await SeedCharacterAsync();
        var original = CreateCommand(masterId, 1);
        var baseline = PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.FurnishedParlour);
        var furnishedPlan = baseline with
        {
            Rooms = baseline.Rooms.AddRange(new[]
            {
                baseline.Rooms[1] with { Tile = new HouseRoomTile(3, 4, 0), Rotation = 1 },
                new HouseRoomPlacement(new HouseRoomTile(4, 4, 0), "PortalChamber", 2,
                    [new HouseFurnishing("PortalEast", "TeakPortal", new HousePortalConfiguration("Varrock"))])
            })
        };
        var originalSnapshot = new UpdateCharacterRequest(original.CorrelationId, masterId, original.Appearance, original.Details,
            original.Statistics with { ConstructionLevel = 1, ConstructionExp = 0 },
            original.ItemCollection with { Inventory = [new(995, 2000, 0, null), new(960, 1, 1, null), new(960, 1, 2, null), new(1539, 2, 3, null)] },
            original.Familiar, original.Music, original.Farming, original.Slayer, original.Notes, new ProfileDto { JsonData = "{}" },
            original.ItemAppearanceCollection, original.State, 1) { HousePlan = PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.Unowned) };
        var furnishedSnapshot = originalSnapshot with
        {
            CorrelationId = Guid.NewGuid(), SnapshotRevision = 2,
            Details = new DetailsDto(2953, 3224, 0),
            Statistics = originalSnapshot.Statistics with { ConstructionExp = 66 },
            ItemCollection = originalSnapshot.ItemCollection with { Inventory = [] },
            HousePlan = furnishedPlan
        };

        await using (var provider = CreateProvider())
        {
            var harness = provider.GetTestHarness();
            await harness.Start();
            try
            {
                var client = harness.GetRequestClient<UpdateCharacterRequest>();
                Assert.AreEqual(CharacterPersistenceOutcome.Committed,
                    (await client.GetResponse<UpdateCharacterResponse>(originalSnapshot)).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Committed,
                    (await client.GetResponse<UpdateCharacterResponse>(furnishedSnapshot)).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Duplicate,
                    (await client.GetResponse<UpdateCharacterResponse>(furnishedSnapshot with { CorrelationId = Guid.NewGuid() })).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Conflict,
                    (await client.GetResponse<UpdateCharacterResponse>(originalSnapshot with { CorrelationId = Guid.NewGuid() })).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Conflict, (await client.GetResponse<UpdateCharacterResponse>(furnishedSnapshot with
                {
                    CorrelationId = Guid.NewGuid(), HousePlan = baseline
                })).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Committed, (await client.GetResponse<UpdateCharacterResponse>(furnishedSnapshot with
                {
                    CorrelationId = Guid.NewGuid(), SnapshotRevision = 3, HousePlan = null, HouseLayout = PlayerOwnedHouseLayout.Garden
                })).Message.Outcome);
                Assert.AreEqual(CharacterPersistenceOutcome.Committed, (await client.GetResponse<UpdateCharacterResponse>(furnishedSnapshot with
                {
                    CorrelationId = Guid.NewGuid(), SnapshotRevision = 4, HousePlan = null
                })).Message.Outcome);
            }
            finally
            {
                await harness.Stop();
            }
        }

        var gate = new HydrationReadGate();
        gate.Release();
        await using var hydrationProvider = CreateHydrationProvider(gate);
        var hydrationHarness = hydrationProvider.GetTestHarness();
        await hydrationHarness.Start();
        try
        {
            var response = await hydrationHarness.GetRequestClient<GetCharacterRequest>()
                .GetResponse<GetCharacterResponse>(new GetCharacterRequest(Guid.NewGuid(), masterId));
            Assert.AreEqual(4L, response.Message.SnapshotRevision);
            Assert.AreEqual(new DetailsDto(2953, 3224, 0), response.Message.Details);
            Assert.AreEqual(66, response.Message.Statistics.ConstructionExp);
            Assert.AreEqual(0, response.Message.ItemCollection.Inventory.Count);
            using var profile = JsonDocument.Parse(response.Message.Profile.JsonData);
            Assert.IsFalse(profile.RootElement.TryGetProperty("construction", out _));
            Assert.IsNull(response.Message.HouseLayout);
            Assert.AreEqual(JsonSerializer.Serialize(furnishedPlan), JsonSerializer.Serialize(response.Message.HousePlan));
        }
        finally
        {
            await hydrationHarness.Stop();
        }
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task GetCharacterRequest_UpgradesEveryCompactPlotAndPreservesUnownedCharacters()
    {
        var states = Enum.GetValues<PlayerOwnedHouseLayout>();
        var characters = new Dictionary<PlayerOwnedHouseLayout, uint>();
        await using (var context = CreateContext())
        {
            foreach (var state in states)
            {
                var masterId = await SeedCharacterAsync();
                characters.Add(state, masterId);
                if (state != PlayerOwnedHouseLayout.Unowned)
                    context.CharacterHouses.Add(new CharacterHouse { MasterId = masterId, Layout = (byte)state });
            }
            await context.SaveChangesAsync();
        }

        var gate = new HydrationReadGate();
        gate.Release();
        await using var provider = CreateHydrationProvider(gate);
        var harness = provider.GetTestHarness();
        await harness.Start();
        try
        {
            var client = harness.GetRequestClient<GetCharacterRequest>();
            foreach (var (state, masterId) in characters)
            {
                var response = await client.GetResponse<GetCharacterResponse>(new GetCharacterRequest(Guid.NewGuid(), masterId));
                Assert.AreEqual(state, response.Message.HouseLayout);
                Assert.AreEqual(state, response.Message.HousePlan?.GetCompactLayout());
            }
        }
        finally
        {
            await harness.Stop();
        }

        await using var persisted = CreateContext();
        var unownedId = characters[PlayerOwnedHouseLayout.Unowned];
        Assert.IsFalse(await persisted.CharacterHouses.AnyAsync(house => house.MasterId == unownedId));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task ConcurrentCommands_RetryAgainstFreshEfStateAndApplyHighestRevision()
    {
        var masterId = await SeedCharacterAsync();
        var barrier = new CommitBarrier(2);
        await using var provider = CreateProvider(barrier);
        var harness = provider.GetTestHarness();
        var retryCompletion = provider.GetRequiredService<RetryCompletionCapture>();
        await harness.Start();

        try
        {
            var olderCommand = CreateCommand(masterId, 2, 3202);
            var newerCommand = CreateCommand(masterId, 3, 3203);
            await Task.WhenAll(harness.Bus.Publish(olderCommand), harness.Bus.Publish(newerCommand));

            using var retryTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var acknowledgements = await retryCompletion.Completed.Task.WaitAsync(retryTimeout.Token);
            Assert.IsTrue(acknowledgements.Any(x =>
                x.SnapshotRevision == 3L &&
                x.Outcome == CharacterPersistenceOutcome.Committed));
            Assert.IsTrue(acknowledgements.Any(x =>
                x.SnapshotRevision == 2L &&
                x.Outcome is CharacterPersistenceOutcome.Committed or CharacterPersistenceOutcome.Conflict));
        }
        finally
        {
            await harness.Stop();
        }

        await using var verificationContext = CreateContext();
        var character = await verificationContext.Characters.SingleAsync(x => x.Id == masterId);
        Assert.AreEqual(3L, character.SnapshotRevision);
        Assert.AreEqual(3203, character.CoordX);
    }

    [TestMethod]
    [Timeout(150000)]
    public async Task FailedDatabaseCommit_RollsBackAcknowledgementAndReachesErrorAndFaultPaths()
    {
        var masterId = await SeedCharacterAsync();
        // Keep the production transport topology while making the commit failure
        // deterministic; the production backoff is covered separately and made this
        // routing test timing-sensitive.
        await using var provider = CreateProvider(
            immediateRetry: true,
            decorateUnitOfWork: static unitOfWork => new DelegatingCharacterUnitOfWork(
                unitOfWork,
                static () => ValueTask.FromException(
                    new DbUpdateException("Could not save changes."))));
        var harness = provider.GetTestHarness();
        var faultCapture = provider.GetRequiredService<FaultCapture>();
        var errorQueueCapture = provider.GetRequiredService<ErrorQueueCapture>();
        var acknowledgementCapture = provider.GetRequiredService<AcknowledgementCapture>();
        await harness.Start();

        try
        {
            var command = CreateCommand(masterId, 1) with { HousePlan = PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.Garden) };
            await harness.Bus.Publish(command);

            using var faultTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            var faultMessage = await faultCapture.Received.Task.WaitAsync(faultTimeout.Token);
            Assert.AreEqual(masterId, faultMessage.Message.MasterId);
            var exception = faultMessage.Exceptions.FirstOrDefault();
            Assert.IsNotNull(exception);
            StringAssert.Contains(exception.ExceptionType, nameof(DbUpdateException));
            StringAssert.Contains(exception.Message, "Could not save changes");

            using var errorQueueTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var errorCommand = await errorQueueCapture.Received.Task.WaitAsync(errorQueueTimeout.Token);
            Assert.AreEqual(masterId, errorCommand.MasterId);
            Assert.IsFalse(acknowledgementCapture.Received.Task.IsCompleted);
        }
        finally
        {
            await harness.Stop();
        }

        await using var verificationContext = CreateContext();
        var character = await verificationContext.Characters.SingleAsync(x => x.Id == masterId);
        var note = await verificationContext.CharactersNotes.SingleAsync(x => x.MasterId == masterId);
        Assert.AreEqual(0L, character.SnapshotRevision);
        Assert.AreEqual("old note", note.Text);
        Assert.IsFalse(await verificationContext.CharacterHouses.AnyAsync(x => x.MasterId == masterId));
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task GetCharacterRequest_ReturnsOneRepeatableReadSnapshot_WhenWritesCommitDuringHydration()
    {
        var masterId = await SeedHydrationCharacterAsync();
        var gate = new HydrationReadGate();
        await using var provider = CreateHydrationProvider(gate);
        var harness = provider.GetTestHarness();
        await harness.Start();

        try
        {
            var hydrationTask = harness.GetRequestClient<GetCharacterRequest>()
                .GetResponse<GetCharacterResponse>(new GetCharacterRequest(Guid.NewGuid(), masterId));

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await gate.AppearanceReadReached.WaitAsync(timeout.Token);

            await CommitPersistenceUpdateAsync(masterId).WaitAsync(timeout.Token);
            await CommitContactProfileUpdateAsync(masterId).WaitAsync(timeout.Token);

            gate.Release();
            var response = await hydrationTask.WaitAsync(timeout.Token);

            Assert.AreEqual(100L, response.Message.SnapshotRevision);
            Assert.AreEqual(3200, response.Message.Details.CoordX);
            Assert.AreEqual(111, response.Message.Appearance.HairLook);
            Assert.IsNull(response.Message.HouseLayout);
            Assert.AreEqual(PlayerOwnedHouseLayout.Garden, response.Message.HousePlan?.GetCompactLayout());
            using (var responseProfile = JsonDocument.Parse(response.Message.Profile.JsonData))
            {
                Assert.AreEqual("old", responseProfile.RootElement.GetProperty("marker").GetString());
            }
        }
        finally
        {
            gate.Release();
            await harness.Stop();
        }

        await using var verificationContext = CreateContext();
        var character = await verificationContext.Characters.SingleAsync(x => x.Id == masterId);
        var appearance = await verificationContext.CharactersLooks.SingleAsync(x => x.MasterId == masterId);
        var profile = await verificationContext.CharacterProfiles.SingleAsync(x => x.MasterId == masterId);
        var house = await verificationContext.CharacterHouses.SingleAsync(x => x.MasterId == masterId);
        Assert.AreEqual(101L, character.SnapshotRevision);
        Assert.AreEqual(3300, character.CoordX);
        Assert.AreEqual(222, appearance.HairLook);
        Assert.AreEqual((byte)PlayerOwnedHouseLayout.EmptyParlour, house.Layout);
        Assert.IsNotNull(house.PlotData);
        Assert.AreEqual(PlayerOwnedHouseLayout.EmptyParlour, JsonSerializer.Deserialize<PlayerOwnedHousePlan>(house.PlotData)?.GetCompactLayout());
        using var persistedProfile = JsonDocument.Parse(profile.Data);
        Assert.AreEqual("new", persistedProfile.RootElement.GetProperty("marker").GetString());
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task PersistCharacterCommand_ReplacesLegacyMatureFarmingTicksWithNormalizedZero()
    {
        var masterId = await SeedCharacterAsync();
        await using (var seedContext = CreateContext())
        {
            seedContext.SkillsFarmingPatchDefinitions.Add(
                new SkillsFarmingPatchDefinition { ObjectId = 8390, Type = "Tree" });
            seedContext.SkillsFarmingSeedDefinitions.Add(new SkillsFarmingSeedDefinition
            {
                ItemId = 5374,
                ProductId = 6051,
                MinimumProductCount = 1,
                MaximumProductCount = 1,
                RequiredLevel = 75,
                PlantingExperience = 145.5m,
                HarvestExperience = 13768.3m,
                VarpbitIndex = 41,
                MaxCycles = 12,
                CycleTicks = 3500,
                Type = "Tree"
            });
            seedContext.CharactersFarmingPatches.Add(new CharactersFarmingPatch
            {
                MasterId = masterId,
                PatchId = 8390,
                SeedId = 5374,
                ConditionFlag = 928,
                CurrentCycle = 12,
                CurrentCycleTicks = 1_860_765_382,
                ProductCount = 1
            });
            await seedContext.SaveChangesAsync();
        }

        await using var provider = CreateProvider();
        var harness = provider.GetTestHarness();
        var acknowledgementCapture = provider.GetRequiredService<AcknowledgementCapture>();
        await harness.Start();

        try
        {
            var command = CreateCommand(masterId, 1) with
            {
                Farming = new FarmingDto
                {
                    Patches =
                    [
                        new FarmingDto.PatchDto
                        {
                            Id = 8390,
                            SeedId = 5374,
                            Condition = 928,
                            CurrentCycle = 12,
                            CurrentCycleTicks = 0,
                            ProductCount = 1
                        }
                    ]
                }
            };
            await harness.Bus.Publish(command);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var acknowledgement = await acknowledgementCapture.Received.Task.WaitAsync(timeout.Token);
            Assert.AreEqual(CharacterPersistenceOutcome.Committed, acknowledgement.Outcome);
        }
        finally
        {
            await harness.Stop();
        }

        await using var verificationContext = CreateContext();
        var persistedPatch = await verificationContext.CharactersFarmingPatches
            .SingleAsync(patch => patch.MasterId == masterId && patch.PatchId == 8390);
        Assert.AreEqual(12, persistedPatch.CurrentCycle);
        Assert.AreEqual(928u, persistedPatch.ConditionFlag);
        Assert.AreEqual(0u, persistedPatch.CurrentCycleTicks);
        Assert.AreEqual(1u, persistedPatch.ProductCount);
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task GetFarmingAsync_RejectsUnsignedProgressAboveSignedDtoRange()
    {
        var masterId = await SeedCharacterAsync();
        await using (var seedContext = CreateContext())
        {
            seedContext.SkillsFarmingPatchDefinitions.Add(
                new SkillsFarmingPatchDefinition { ObjectId = 8391, Type = "Tree" });
            seedContext.SkillsFarmingSeedDefinitions.Add(new SkillsFarmingSeedDefinition
            {
                ItemId = 5373,
                ProductId = 6051,
                MinimumProductCount = 1,
                MaximumProductCount = 1,
                RequiredLevel = 75,
                PlantingExperience = 145.5m,
                HarvestExperience = 13768.3m,
                VarpbitIndex = 41,
                MaxCycles = 12,
                CycleTicks = 3500,
                Type = "Tree"
            });
            seedContext.CharactersFarmingPatches.Add(new CharactersFarmingPatch
            {
                MasterId = masterId,
                PatchId = 8391,
                SeedId = 5373,
                CurrentCycleTicks = (uint)int.MaxValue + 1
            });
            await seedContext.SaveChangesAsync();
        }

        await using var provider = CreateProvider();
        await using var context = CreateContext();
        var mapper = provider.GetRequiredService<global::AutoMapper.IMapper>();
        var service = new CharacterService(new CharacterUnitOfWork(context), mapper);

        await Assert.ThrowsAsync<OverflowException>(
            () => service.GetFarmingAsync(masterId));
    }

    private static ServiceProvider CreateProvider(
        CommitBarrier? barrier = null,
        bool immediateRetry = false,
        Func<ICharacterUnitOfWork, ICharacterUnitOfWork>? decorateUnitOfWork = null)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<CharacterPersistenceMetrics>()
            .AddSingleton<AcknowledgementCapture>()
            .AddSingleton<RetryCompletionCapture>()
            .AddSingleton<FaultCapture>()
            .AddSingleton<ErrorQueueCapture>()
            .AddDbContext<HagalazDbContext>(options => options.UseMySQL(_connectionString!))
            .AddScoped<ICharacterUnitOfWork>(serviceProvider =>
            {
                ICharacterUnitOfWork unitOfWork = new CharacterUnitOfWork(
                    serviceProvider.GetRequiredService<HagalazDbContext>());
                if (barrier != null)
                {
                    var barrierUnitOfWork = unitOfWork;
                    unitOfWork = new DelegatingCharacterUnitOfWork(
                        barrierUnitOfWork,
                        () => CommitAfterBarrierAsync(barrierUnitOfWork, barrier));
                }

                return decorateUnitOfWork?.Invoke(unitOfWork) ?? unitOfWork;
            })
            .AddAutoMapper(_ => { }, typeof(Program));

        services.AddMassTransitTestHarness(x =>
        {
            x.AddEntityFrameworkOutbox<HagalazDbContext>(options =>
            {
                options.UseMySql();
                options.UseBusOutbox();

                options.DisableInboxCleanupService();
            });
            if (immediateRetry)
            {
                x.AddConsumer<UpdateCharacterRequestConsumer, ImmediateRetryCharacterPersistenceConsumerDefinition>();
            }
            else
            {
                x.AddConsumer<UpdateCharacterRequestConsumer, CharacterPersistenceConsumerDefinition>();
            }
            x.AddConsumer<CharacterPersistenceFaultConsumer>();
            x.AddConsumer<AcknowledgementProbe>();
            x.AddConsumer<FaultProbe, FaultProbeDefinition>();
            x.AddConsumer<ErrorQueueProbe, ErrorQueueProbeDefinition>();
            x.AddConfigureEndpointsCallback((name, endpoint) =>
            {
                if (name == "UpdateCharacterRequest")
                {
                    endpoint.ConcurrentMessageLimit = 2;
                }
            });
        });

        return services.BuildServiceProvider(true);
    }

    private static ServiceProvider CreateHydrationProvider(HydrationReadGate gate) => new ServiceCollection()
        .AddLogging()
        .AddDbContext<HagalazDbContext>(options => options
            .UseMySQL(_connectionString!, mysqlOptions => mysqlOptions.EnableRetryOnFailure(6))
            .AddInterceptors(gate))
        .AddScoped<ICharacterUnitOfWork, CharacterUnitOfWork>()
        .AddScoped<ICharacterService, CharacterService>()
        .AddAutoMapper(_ => { }, typeof(Program))
        .AddMassTransitTestHarness(x => x.AddConsumer<GetCharacterRequestConsumer>())
        .BuildServiceProvider(true);

    private static async Task<uint> SeedCharacterAsync()
    {
        var masterId = (uint)Interlocked.Increment(ref _nextMasterId);
        await using var context = CreateContext();
        context.Characters.Add(new Character
        {
            Id = masterId,
            UserName = $"integration-{masterId}",
            NormalizedUserName = $"INTEGRATION-{masterId}",
            DisplayName = $"Test{masterId}",
            RegisterIp = "127.0.0.1"
        });
        context.CharactersLooks.Add(new CharactersLook { MasterId = masterId });
        context.CharactersStatistics.Add(new CharactersStatistic { MasterId = masterId });
        context.CharactersMusics.Add(new CharactersMusic { MasterId = masterId, UnlockedMusic = "" });
        context.CharactersMusicPlaylists.Add(new CharactersMusicPlaylist { MasterId = masterId, Playlist = "" });
        context.CharacterProfiles.Add(new CharactersProfile { MasterId = masterId, Data = "{}" });
        context.CharactersNotes.Add(new CharactersNote { MasterId = masterId, NoteId = 32, Text = "old note" });
        context.CharactersItemsLooks.Add(new CharactersItemsLook { MasterId = masterId, ItemId = 40 });
        context.CharactersStates.Add(new CharactersState { MasterId = masterId, StateId = "50", TicksLeft = 1 });
        await context.SaveChangesAsync();
        return masterId;
    }

    private static async Task<uint> SeedHydrationCharacterAsync()
    {
        var masterId = await SeedCharacterAsync();
        await using var context = CreateContext();
        var character = await context.Characters.SingleAsync(x => x.Id == masterId);
        var appearance = await context.CharactersLooks.SingleAsync(x => x.MasterId == masterId);
        var profile = await context.CharacterProfiles.SingleAsync(x => x.MasterId == masterId);
        character.SnapshotRevision = 100;
        character.CoordX = 3200;
        appearance.HairLook = 111;
        profile.Data = "{\"marker\":\"old\"}";
        context.CharacterHouses.Add(new CharacterHouse
        {
            MasterId = masterId, Layout = (byte)PlayerOwnedHouseLayout.Garden,
            PlotData = JsonSerializer.Serialize(PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.Garden))
        });
        await context.SaveChangesAsync();
        return masterId;
    }

    private static async Task CommitPersistenceUpdateAsync(uint masterId)
    {
        await using var context = CreateContext();
        var character = await context.Characters.SingleAsync(x => x.Id == masterId);
        var appearance = await context.CharactersLooks.SingleAsync(x => x.MasterId == masterId);
        var house = await context.CharacterHouses.SingleAsync(x => x.MasterId == masterId);
        character.SnapshotRevision = 101;
        character.CoordX = 3300;
        appearance.HairLook = 222;
        house.Layout = (byte)PlayerOwnedHouseLayout.EmptyParlour;
        house.PlotData = JsonSerializer.Serialize(PlayerOwnedHousePlan.FromCompactLayout(PlayerOwnedHouseLayout.EmptyParlour));
        await context.SaveChangesAsync();
    }

    private static async Task CommitContactProfileUpdateAsync(uint masterId)
    {
        await using var context = CreateContext();
        var profile = await context.CharacterProfiles.SingleAsync(x => x.MasterId == masterId);
        profile.Data = "{\"marker\":\"new\"}";
        await context.SaveChangesAsync();
    }

    private static HagalazDbContext CreateContext() => new(
        new DbContextOptionsBuilder<HagalazDbContext>()
            .UseMySQL(_connectionString!)
            .Options);

    private static PersistCharacterCommand CreateCommand(uint masterId, long revision, int coordX = 3200, string noteText = "note") =>
        new(
            Guid.NewGuid(),
            masterId,
            new AppearanceDto(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14),
            new DetailsDto(coordX, 3201, 2),
            new StatisticsDto(
                AttackLevel: 42, AttackExp: 12345, DefenceLevel: 3, DefenceExp: 4, StrengthLevel: 5, StrengthExp: 6,
                ConstitutionLevel: 7, ConstitutionExp: 8, RangeLevel: 9, RangeExp: 10, PrayerLevel: 11, PrayerExp: 12,
                MagicLevel: 13, MagicExp: 14, CookingLevel: 15, CookingExp: 16, WoodcuttingLevel: 17, WoodcuttingExp: 18,
                FletchingLevel: 19, FletchingExp: 20, FishingLevel: 21, FishingExp: 22, FiremakingLevel: 23, FiremakingExp: 24,
                CraftingLevel: 25, CraftingExp: 26, SmithingLevel: 27, SmithingExp: 28, MiningLevel: 29, MiningExp: 30,
                HerbloreLevel: 31, HerbloreExp: 32, AgilityLevel: 33, AgilityExp: 34, ThievingLevel: 35, ThievingExp: 36,
                SlayerLevel: 37, SlayerExp: 38, FarmingLevel: 39, FarmingExp: 40, RunecraftingLevel: 41, RunecraftingExp: 42,
                ConstructionLevel: 43, ConstructionExp: 44, HunterLevel: 45, HunterExp: 46, SummoningLevel: 47, SummoningExp: 48,
                DungeoneeringLevel: 49, DungeoneeringExp: 50, LifePoints: 51, PrayerPoints: 52, RunEnergy: 53,
                SpecialEnergy: 54, PoisonAmount: 55, PlayTime: 56, XpCounters: [1, 2], TrackedXpCounters: [3, 4],
                EnabledXpCounters: [true, false], TargetSkillLevels: [5, 6], TargetSkillExperiences: [7.5, 8.5]),
            new ItemCollectionDto
            {
                Bank = [], Inventory = [], FamiliarInventory = [], Equipment = [], Rewards = [], MoneyPouch = []
            },
            new FamiliarDto(0, 0, false, 0),
            new MusicDto([10, 11], [12], true, false),
            new FarmingDto { Patches = [] },
            new SlayerDto { Task = new SlayerDto.SlayerTaskDto { Id = -1, KillCount = 0 } },
            new NotesDto { Notes = [new NotesDto.NoteDto { Id = 32, Color = 33, Text = noteText }] },
            new ProfileDto { JsonData = "{\"changed\":true}" },
            new ItemAppearanceCollectionDto { Appearances = [new ItemAppearanceDto { Id = 40, MaleModels = [1, 2, 3], FemaleModels = [4, 5, 6], ModelColors = [7, 8], TextureColors = [9, 10] }] },
            new StateDto { StatesEx = [new StateDto.StateExDto { Id = "50", TicksLeft = 51 }] },
            revision);

    private sealed class HydrationReadGate : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _appearanceReadReached =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _paused;

        public Task AppearanceReadReached => _appearanceReadReached.Task;

        public void Release() => _released.TrySetResult();

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("characters_look", StringComparison.OrdinalIgnoreCase) &&
                Interlocked.Exchange(ref _paused, 1) == 0)
            {
                _appearanceReadReached.TrySetResult();
                await _released.Task.WaitAsync(cancellationToken);
            }

            return result;
        }
    }

    private sealed class AcknowledgementCapture
    {
        public TaskCompletionSource<PersistCharacterAcknowledged> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class RetryCompletionCapture
    {
        private readonly object _sync = new();
        private readonly List<PersistCharacterAcknowledged> _acknowledgements = [];

        public TaskCompletionSource<IReadOnlyList<PersistCharacterAcknowledged>> Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Record(PersistCharacterAcknowledged acknowledgement)
        {
            lock (_sync)
            {
                _acknowledgements.Add(acknowledgement);
                if (_acknowledgements.Select(x => x.SnapshotRevision).Distinct().Count() >= 2)
                {
                    Completed.TrySetResult(_acknowledgements.ToArray());
                }
            }
        }
    }

    private sealed class FaultCapture
    {
        public TaskCompletionSource<Fault<PersistCharacterCommand>> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class ErrorQueueCapture
    {
        public TaskCompletionSource<PersistCharacterCommand> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class AcknowledgementProbe : IConsumer<PersistCharacterAcknowledged>
    {
        private readonly AcknowledgementCapture _capture;
        private readonly RetryCompletionCapture _retryCompletion;

        public AcknowledgementProbe(
            AcknowledgementCapture capture,
            RetryCompletionCapture retryCompletion)
        {
            _capture = capture;
            _retryCompletion = retryCompletion;
        }

        public Task Consume(ConsumeContext<PersistCharacterAcknowledged> context)
        {
            _capture.Received.TrySetResult(context.Message);
            _retryCompletion.Record(context.Message);
            return Task.CompletedTask;
        }
    }

    private sealed class FaultProbe : IConsumer<Fault<PersistCharacterCommand>>
    {
        private readonly FaultCapture _capture;

        public FaultProbe(FaultCapture capture) => _capture = capture;

        public Task Consume(ConsumeContext<Fault<PersistCharacterCommand>> context)
        {
            _capture.Received.TrySetResult(context.Message);
            return Task.CompletedTask;
        }
    }

    private sealed class FaultProbeDefinition : ConsumerDefinition<FaultProbe>
    {
        public FaultProbeDefinition() => EndpointName = "FaultProbe";
    }

    private sealed class ErrorQueueProbe : IConsumer<PersistCharacterCommand>
    {
        private readonly ErrorQueueCapture _capture;

        public ErrorQueueProbe(ErrorQueueCapture capture) => _capture = capture;

        public Task Consume(ConsumeContext<PersistCharacterCommand> context)
        {
            _capture.Received.TrySetResult(context.Message);
            return Task.CompletedTask;
        }
    }

    private sealed class ErrorQueueProbeDefinition : ConsumerDefinition<ErrorQueueProbe>
    {
        public ErrorQueueProbeDefinition() => EndpointName = "UpdateCharacterRequest_error";

        protected override void ConfigureConsumer(
            IReceiveEndpointConfigurator endpointConfigurator,
            IConsumerConfigurator<ErrorQueueProbe> consumerConfigurator,
            IRegistrationContext context)
        {
            endpointConfigurator.ConfigureConsumeTopology = false;
        }
    }

    private sealed class CommitBarrier
    {
        private readonly int _requiredArrivals;
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public CommitBarrier(int requiredArrivals) => _requiredArrivals = requiredArrivals;

        public async ValueTask WaitAsync()
        {
            if (Interlocked.Increment(ref _arrivals) >= _requiredArrivals)
            {
                _released.TrySetResult();
            }

            await _released.Task.WaitAsync(TimeSpan.FromSeconds(60));
        }
    }

    private static async ValueTask CommitAfterBarrierAsync(
        ICharacterUnitOfWork unitOfWork,
        CommitBarrier barrier)
    {
        await barrier.WaitAsync();
        await unitOfWork.CommitAsync();
    }

    private sealed class ImmediateRetryCharacterPersistenceConsumerDefinition
        : ConsumerDefinition<UpdateCharacterRequestConsumer>
    {
        public ImmediateRetryCharacterPersistenceConsumerDefinition()
        {
            EndpointName = "UpdateCharacterRequest";
        }

        protected override void ConfigureConsumer(
            IReceiveEndpointConfigurator endpointConfigurator,
            IConsumerConfigurator<UpdateCharacterRequestConsumer> consumerConfigurator,
            IRegistrationContext context)
        {
            endpointConfigurator.ConfigureDefaultErrorTransport();
            endpointConfigurator.ConfigureDefaultDeadLetterTransport();
            endpointConfigurator.PublishFaults = true;
            endpointConfigurator.UseEntityFrameworkOutbox<HagalazDbContext>(context);
            endpointConfigurator.UseMessageRetry(retry => retry.Immediate(5));
        }
    }

    private sealed class DelegatingCharacterUnitOfWork : ICharacterUnitOfWork
    {
        private readonly ICharacterUnitOfWork _inner;
        private readonly Func<ValueTask> _commit;

        public DelegatingCharacterUnitOfWork(ICharacterUnitOfWork inner, Func<ValueTask> commit)
        {
            _inner = inner;
            _commit = commit;
        }

        public ICharacterRepository CharacterRepository => _inner.CharacterRepository;
        public ICharacterStatisticsRepository CharacterStatisticsRepository => _inner.CharacterStatisticsRepository;
        public ICharacterItemRepository CharacterItemRepository => _inner.CharacterItemRepository;
        public ICharacterLookRepository CharacterLookRepository => _inner.CharacterLookRepository;
        public ICharacterItemLookRepository CharacterItemLookRepository => _inner.CharacterItemLookRepository;
        public ICharacterFamiliarRepository CharacterFamiliarRepository => _inner.CharacterFamiliarRepository;
        public ICharacterMusicRepository CharacterMusicRepository => _inner.CharacterMusicRepository;
        public ICharacterMusicPlaylistRepository CharacterMusicPlaylistRepository => _inner.CharacterMusicPlaylistRepository;
        public ICharacterFarmingRepository CharacterFarmingRepository => _inner.CharacterFarmingRepository;
        public ICharacterSlayerRepository CharacterSlayerRepository => _inner.CharacterSlayerRepository;
        public ICharacterNotesRepository CharacterNotesRepository => _inner.CharacterNotesRepository;
        public ICharacterProfileRepository CharacterProfileRepository => _inner.CharacterProfileRepository;
        public Task<CharacterHouse?> FindHouseAsync(uint masterId, CancellationToken cancellationToken = default) =>
            _inner.FindHouseAsync(masterId, cancellationToken);
        public ICharacterStateRepository CharacterStateRepository => _inner.CharacterStateRepository;

        public void Add<TEntity>(TEntity entity) where TEntity : class => _inner.Add(entity);
        public void Remove<TEntity>(TEntity entity) where TEntity : class => _inner.Remove(entity);
        public void Reset() => _inner.Reset();
        public Task<TResult> ExecuteConsistentReadAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken = default) =>
            _inner.ExecuteConsistentReadAsync(operation, cancellationToken);
        public ValueTask RollbackAsync() => _inner.RollbackAsync();

        public ValueTask CommitAsync() => _commit();
    }

}

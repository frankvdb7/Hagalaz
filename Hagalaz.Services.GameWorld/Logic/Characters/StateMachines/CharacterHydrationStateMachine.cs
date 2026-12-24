using Hagalaz.Characters.Messages;
using Hagalaz.Services.GameWorld.Logic.Characters.Messages;
using Hagalaz.Services.GameWorld.Logic.Characters.States;
using MassTransit;

namespace Hagalaz.Services.GameWorld.Logic.Characters.StateMachines
{
    public class CharacterHydrationStateMachine : MassTransitStateMachine<CharacterHydrationState>
    {
        public CharacterHydrationStateMachine()
        {
            InstanceState(x => x.CurrentState);

            Event(() => HydrateCharacter, x => x.CorrelateById(context => context.Message.CorrelationId));
            Request(() => RequestCharacter, state => state.GetCharacterRequestId, x => x.Timeout = TimeSpan.FromSeconds(10));

            Initially(
                When(HydrateCharacter)
                    .Then(context =>
                    {
                        context.Saga.MasterId = context.Message.MasterId;
                        context.Saga.CorrelationId = context.Message.CorrelationId;
                        context.Saga.GetCharacterRequestId = Guid.NewGuid();
                        context.Saga.RequestId = context.RequestId;
                        context.Saga.ResponseAddress = context.ResponseAddress;
                    })
                    .Request(RequestCharacter, context => new GetCharacterRequest(context.Saga.CorrelationId, context.Saga.MasterId))
                    .TransitionTo(Requested));

            During(Requested,
                When(RequestCharacter.Completed)
                    .ThenAsync(async context =>
                    {
                        var message = context.Message;
                        context.Saga.SnapshotRevision = message.SnapshotRevision;
                        context.Saga.Appearance = CharacterModelMappings.ToHydrated(message.Appearance);
                        context.Saga.Details = CharacterModelMappings.ToHydrated(message.Details);
                        context.Saga.Statistics = CharacterModelMappings.ToHydrated(message.Statistics);
                        context.Saga.ItemCollection = CharacterModelMappings.ToHydrated(message.ItemCollection);
                        context.Saga.Familiar = CharacterModelMappings.ToHydrated(message.Familiar);
                        context.Saga.Music = CharacterModelMappings.ToHydrated(message.Music);
                        context.Saga.Farming = CharacterModelMappings.ToHydrated(message.Farming);
                        context.Saga.Slayer = CharacterModelMappings.ToHydrated(message.Slayer);
                        context.Saga.Notes = CharacterModelMappings.ToHydrated(message.Notes);
                        context.Saga.Profile = CharacterModelMappings.ToHydrated(message.Profile);
                        context.Saga.ItemAppearanceCollection = CharacterModelMappings.ToHydrated(message.ItemAppearanceCollection);
                        context.Saga.State = CharacterModelMappings.ToHydrated(message.State);

                        var endpoint = await context.GetSendEndpoint(context.Saga.ResponseAddress!);
                        await endpoint.Send(
                            new CharacterHydrated
                            {
                                MasterId = context.Saga.MasterId,
                                CorrelationId = context.Saga.CorrelationId,
                                Appearance = context.Saga.Appearance,
                                Details = context.Saga.Details,
                                ItemCollection = context.Saga.ItemCollection,
                                Statistics = context.Saga.Statistics,
                                Familiar = context.Saga.Familiar,
                                Music = context.Saga.Music,
                                Farming = context.Saga.Farming,
                                Slayer = context.Saga.Slayer,
                                Notes = context.Saga.Notes,
                                Profile = context.Saga.Profile,
                                ItemAppearanceCollection = context.Saga.ItemAppearanceCollection,
                                State = context.Saga.State,
                                HousePlan = message.HousePlan,
                                SnapshotRevision = context.Saga.SnapshotRevision
                            },
                            r => r.RequestId = context.Saga.RequestId);
                    })
                    .Finalize(),
                When(RequestCharacter.Completed2)
                    .ThenAsync(async context =>
                    {
                        var endpoint = await context.GetSendEndpoint(context.Saga.ResponseAddress!);
                        await endpoint.Send(
                            context.Message,
                            r => r.RequestId = context.Saga.RequestId);
                    }),
                When(RequestCharacter.Faulted)
                    .TransitionTo(Failed),
                When(RequestCharacter.TimeoutExpired)
                    .TransitionTo(Failed));

            SetCompletedWhenFinalized();
        }

        public Event<HydrateCharacter> HydrateCharacter { get; private set; } = default!;
        public Request<CharacterHydrationState, GetCharacterRequest, GetCharacterResponse, CharacterNotFound> RequestCharacter { get; private set; } = default!;

        public State Requested { get; private set; } = default!;
        public State Failed { get; private set; } = default!;
    }
}

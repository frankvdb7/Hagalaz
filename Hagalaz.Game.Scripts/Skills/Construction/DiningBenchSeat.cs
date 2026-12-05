using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;

namespace Hagalaz.Game.Scripts.Skills.Construction;

internal sealed class DiningBenchSeat(IGameObject bench) : IStateLifecycle
{
    private const int SeatedRender = 1489;

    private EventHappened _interrupted = null!;
    private EventHappened _moved = null!;
    private EventHappened _detaching = null!;
    private bool _seated;

    public void Sit(ICharacter character)
    {
        character.RemoveState<DiningBenchSeat>();
        character.AddState(this);
        _interrupted = character.RegisterEventHandler(new EventHappened<CreatureInterruptedEvent>(_ => Stand(character)));
        _detaching = character.RegisterEventHandler(new EventHappened<CharacterDetachingEvent>(_ => Stand(character)));
        _moved = character.RegisterEventHandler(new EventHappened<CreatureLocationChangedEvent>(_ =>
        {
            if (!bench.Location.Equals(character.Location) || bench.IsDisabled)
                return Stand(character);

            ApplyPose(character);
            return false;
        }));

        if (bench.Location.Equals(character.Location))
            ApplyPose(character);
        else
            character.Movement.Teleport(Teleport.Create(bench.Location));
    }

    private void ApplyPose(ICharacter character)
    {
        if (_seated)
            return;

        var (x, y) = bench.Rotation switch
        {
            0 => (0, -1),
            1 => (-1, 0),
            2 => (0, 1),
            _ => (1, 0)
        };
        character.FaceLocation(bench.Location.Translate(x, y, 0));
        character.Appearance.RenderId = SeatedRender;
        _seated = true;
    }

    private static bool Stand(ICharacter character)
    {
        character.RemoveState<DiningBenchSeat>();
        return false;
    }

    public void OnRemoved(ICreature creature)
    {
        creature.UnregisterEventHandler<CreatureInterruptedEvent>(_interrupted);
        creature.UnregisterEventHandler<CreatureLocationChangedEvent>(_moved);
        creature.UnregisterEventHandler<CharacterDetachingEvent>(_detaching);
        if (_seated && creature is ICharacter character && character.Appearance.RenderId == SeatedRender)
            character.Appearance.ResetRenderID();
    }
}

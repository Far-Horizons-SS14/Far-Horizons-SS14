using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;

namespace Content.Shared.Movement.Systems;

public abstract partial class SharedMoverController
{
    // Fix issues when replacing AI eyes (e.g. if the previous one got deleted) where we change the mover.
    [SubscribeLocalEvent]
    private void OnRelayEffectiveMoverChanged(Entity<InputMoverComponent> entity, ref EffectiveMoverChangedEvent args)
    {
        if (!TerminatingOrDeleted(entity.Owner))
            TryUpdateRelative(entity.Owner, entity.Comp, Transform(entity.Owner));
    }

    // Fixes the operator's frame of reference when they're no longer controlling a relay (e.g. when viewing a planet grid that gets deleted)
    [SubscribeLocalEvent]
    private void OnRelayRemoved(Entity<RelayInputMoverComponent> entity, ref ComponentRemove args)
    {
        if (!TerminatingOrDeleted(entity.Owner) && MoverQuery.TryComp(entity.Owner, out var mover))
            TryUpdateRelative(entity.Owner, mover, Transform(entity.Owner));
    }

    // When a relay target changes between maps, we need to update the frame of reference for inputs.
    [SubscribeLocalEvent]
    private void OnTargetRelayParentChanged(Entity<MovementRelayTargetComponent> entity, ref EntParentChangedMessage args)
    {
        if (MoverQuery.TryComp(entity.Comp.Source, out var mover))
            OnInputParentChange((entity.Comp.Source, mover), ref args);
    }
}

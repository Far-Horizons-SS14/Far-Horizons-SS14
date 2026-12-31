using Content.Server._FarHorizons.Silicons.StationAi;
using Content.Shared.Silicons.StationAi;

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiSystem
{
    [Dependency] private SharedEyeSystem _eye = default!;

    [SubscribeLocalEvent]
    private void OnAiEyeTerminating(Entity<StationAiEyeComponent> ent, ref EntityTerminatingEvent args)
    {
        if (TerminatingOrDeleted(ent.Comp.Core) ||
            !TryComp<StationAiCoreComponent>(ent.Comp.Core, out var core) ||
            core.RemoteEntity != ent.Owner)
        {
            return;
        }

        // Clear camera references immediately, but do not queue deletion of an eye already terminating.
        core.RemoteEntity = null;
        ClearEye((ent.Comp.Core, core));

        // Add an event to the end of the current queue so that any positional updates finish processing;
        // if we don't do this, the AI Eye being deleted by cleaning up an exped can get processed before
        // the AI core's position is properly update for the FTL from that exped.
        QueueLocalEvent(new RecoverStationAiEyeEvent(ent.Comp.Core));
    }

    [SubscribeLocalEvent]
    private void OnRecoverStationAiEye(RecoverStationAiEyeEvent args)
    {
        // Get the associated core entity and from that its AICoreComponent
        if (TerminatingOrDeleted(args.Core) ||
            EntityManager.IsQueuedForDeletion(args.Core) ||
            !TryComp<StationAiCoreComponent>(args.Core, out var core))
        {
            return;
        }

        // Avoid leaking extra eyes
        if (core.RemoteEntity != null)
        {
            return;
        }

        // Ensure that the AI core is actually live.
        if (!TryGetHeld((args.Core, core), out var held) ||
            TerminatingOrDeleted(held.Value) ||
            EntityManager.IsQueuedForDeletion(held.Value) ||
            _mobState.IsDead(held.Value))
        {
            return;
        }

        if (SetupEye((args.Core, core)))
        {
            AttachEye((args.Core, core));
            _eye.SetDrawFov(held.Value, !core.Remote);
        }
    }

    private sealed class RecoverStationAiEyeEvent(EntityUid core) : EntityEventArgs
    {
        public readonly EntityUid Core = core;
    }
}

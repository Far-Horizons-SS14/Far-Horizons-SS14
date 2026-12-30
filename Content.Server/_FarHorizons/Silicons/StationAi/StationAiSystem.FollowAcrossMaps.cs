using Content.Server._FarHorizons.FollowEntityAcrossMaps;
using Content.Server._FarHorizons.Silicons.StationAi;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Map;

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiSystem
{
    [Dependency] private FollowEntityAcrossMapsSystem _followAcrossMaps = default!;

    protected override bool SetupEye(Entity<StationAiCoreComponent> ent, EntityCoordinates? coords = null)
    {
        if (!base.SetupEye(ent, coords))
            return false;

        if (ent.Comp.RemoteEntity is {} eye)
        {
            EnsureComp<StationAiEyeComponent>(eye).Core = ent.Owner;
            if (ent.Comp.Remote)
                _followAcrossMaps.SetTarget(eye, ent.Owner);
        }

        return true;
    }
}

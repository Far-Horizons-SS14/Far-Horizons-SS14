using Content.Shared.IdentityManagement;

namespace Content.Shared.Lube;

public sealed partial class LubedSystem : EntitySystem
{
    [Dependency] private IdentitySystem _identity = default!;

    /// <summary>
    /// Removes the lubed condition from the target.
    /// </summary>
    public void RemoveLubed(EntityUid uid)
    {
        if (RemComp<LubedComponent>(uid))
        {
            _nameMod.RefreshNameModifiers(uid);
            _identity.QueueIdentityUpdate(uid);
        }
    }
}

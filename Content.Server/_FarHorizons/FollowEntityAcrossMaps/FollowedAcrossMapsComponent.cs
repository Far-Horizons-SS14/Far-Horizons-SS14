namespace Content.Server._FarHorizons.FollowEntityAcrossMaps;

/// <summary>
/// Tracks entities following this entity between maps.
/// Managed by <see cref="FollowEntityAcrossMapsSystem"/>.
/// </summary>
[RegisterComponent, Access(typeof(FollowEntityAcrossMapsSystem))]
public sealed partial class FollowedAcrossMapsComponent : Component
{
    [ViewVariables]
    public readonly HashSet<EntityUid> Followers = new();
}

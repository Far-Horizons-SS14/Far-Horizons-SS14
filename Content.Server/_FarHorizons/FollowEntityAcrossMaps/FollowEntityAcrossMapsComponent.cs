using System.Numerics;

namespace Content.Server._FarHorizons.FollowEntityAcrossMaps;

/// <summary>
/// The entity with this component follows the target entity across map transitions.
/// </summary>
[RegisterComponent, Access(typeof(FollowEntityAcrossMapsSystem))]
public sealed partial class FollowEntityAcrossMapsComponent : Component
{
    /// <summary>
    /// The entity to follow between maps.
    /// </summary>
    [DataField]
    public EntityUid? Target;

    /// <summary>
    /// Position relative to the target to return to if the target changes maps, in relative coordinates.
    /// Used when we're targeting a grid, but want to return to e.g. the location on that grid we first started observing.
    /// </summary>
    [DataField]
    public Vector2 TargetOffset;
}

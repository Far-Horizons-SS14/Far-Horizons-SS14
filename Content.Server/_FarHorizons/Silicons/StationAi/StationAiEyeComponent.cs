using Content.Server.Silicons.StationAi;

namespace Content.Server._FarHorizons.Silicons.StationAi;

/// <summary>
/// Tracks the core whose camera and movement relay must be repaired if this eye is deleted.
/// </summary>
[RegisterComponent, Access(typeof(StationAiSystem))]
public sealed partial class StationAiEyeComponent : Component
{
    [DataField]
    public EntityUid Core;
}

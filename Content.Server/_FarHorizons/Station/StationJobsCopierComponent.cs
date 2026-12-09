using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._FarHorizons.Station;

[RegisterComponent]
public sealed partial class StationJobsCopierComponent : Component
{
    [DataField] public bool RemoveSource = true;
    [DataField] public List<ProtoId<JobPrototype>> CopyJobs = new();
}
using Content.Server.Salvage.JobBoard;
using Robust.Shared.Prototypes;

namespace Content.Server._FarHorizons.Cargo;

[Prototype]
public sealed partial class SalvageBountiesConfigPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField] public SortedDictionary<int, SalvageRankDatum> RankThresholds = [];
    [DataField] public SalvageRankDatum MaxRank;
}
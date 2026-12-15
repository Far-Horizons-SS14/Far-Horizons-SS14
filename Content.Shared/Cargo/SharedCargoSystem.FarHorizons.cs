using System.Linq;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Cargo;

public abstract partial class SharedCargoSystem
{
    public void SetAccountDistribution(
        Entity<StationBankAccountComponent?> ent,
        ProtoId<CargoAccountPrototype> account,
        double distribution)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;
        
        ent.Comp.RevenueDistribution[account] = distribution;
    }

    public void SetAccountBalance(
        Entity<StationBankAccountComponent?> ent,
        ProtoId<CargoAccountPrototype> account,
        int balance)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;
        
        ent.Comp.Accounts[account] = balance;
    }

    public MapId GetStationMap(Entity<StationDataComponent> station) =>
        station.Comp.Grids.FirstOrNull() is { } grid ?
            Transform(grid).MapID :
            default;

    public EntityUid? GetStationMapEnt(Entity<StationDataComponent?>? stationEnt)
    {
        if (stationEnt is not {} station ||
            !Resolve(station, ref station.Comp) ||
            station.Comp.Grids.FirstOrNull() is not { } grid)
            return null;

        return Transform(grid).ParentUid;
    }
}
using System.Linq;
using System.Numerics;
using Content.Server._FarHorizons.Cargo;
using Content.Server._FarHorizons.StarSystem;
using Content.Server._FarHorizons.Station;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Server.Salvage.JobBoard;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    [Dependency] private StarSystemMapSystem _starSystem = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private SalvageJobBoardSystem _salvBounties = default!;

    private const string SALV_JOBS_GLOBAL_PROTO = "SalvageBountiesGlobal";

    private void ConstructSpace(GameMapPrototype mainMap)
    {
        if (_starSystem.InitStarSystem(DefaultMap, RoundId) is not {} starSystemEnt)
            return;
        
        LoadEconomy();

        // TODO: populate space

        if (!mainMap.MultiStationSupport) // Small enough maps don't have GSL spawn alongside them
            return;
        
        var secondaryLocations = _starSystem.GetSecondaryLocations(starSystemEnt);

        if (!secondaryLocations.Any())
            return;

        LoadGSL(secondaryLocations.First());
    }

    private void LoadEconomy()
    {
        if (!_map.TryGetMap(DefaultMap, out var mapUid))
            return;
        
        var dbComp = EnsureComp<StationCargoOrderDatabaseComponent>(mapUid.Value);
        var accountComp = EnsureComp<StationBankAccountComponent>(mapUid.Value);
        EnsureComp<StationCargoBountyDatabaseComponent>(mapUid.Value);

        if (ProtoMan.TryIndex<SalvageBountiesConfigPrototype>(SALV_JOBS_GLOBAL_PROTO, out var bountiesCfg))
        {
            var salvJobs = EnsureComp<SalvageJobsDataComponent>(mapUid.Value);
            _salvBounties.InitComponent((mapUid.Value, salvJobs), bountiesCfg.RankThresholds, bountiesCfg.MaxRank);
        }

        Entity<StationBankAccountComponent?> accountEnt = (mapUid.Value, accountComp);
        
        var spawnableFactions = _factions.ListSpawnableFactionIDs();

        foreach (var account in ProtoMan.EnumeratePrototypes<CargoAccountPrototype>())
        {
            if (!spawnableFactions.Contains(account.Faction)) continue;

            dbComp.Orders[account] = [];
            _cargo.SetAccountBalance(accountEnt, account, account.StartingFunds);
            _cargo.SetAccountDistribution(accountEnt, account, account.StartingDistribution);
        }

        Dirty(accountEnt);
    }

    private void LoadGSL(Vector2 pos)
    {
        const string gsl = "FHGSL";

        if (!ProtoMan.TryIndex<GameMapPrototype>(gsl, out var gslProto))
            return;

        var rot = gslProto.RandomRotation
                ? _robustRandom.NextAngle()
                : Angle.Zero;

        MergeGameMap(gslProto, DefaultMap, offset: pos, rot: rot);
        CopyJobSlots();
    }

    private void CopyJobSlots()
    {
        List<Entity<StationJobsCopierComponent>> targets = new();

        var targetQuery = AllEntityQuery<StationJobsCopierComponent>();
        while (targetQuery.MoveNext(out var ent, out var comp))
        {
            if (comp.CopyJobs.Count == 0)
                continue;
            
            targets.Add((ent, comp));
        }

        if (targets.Count == 0)
            return;
        
        List<Entity<StationJobsComponent>> sources = new();

        var sourceQuery = AllEntityQuery<StationJobsComponent>();
        while (sourceQuery.MoveNext(out var ent, out var comp))
        {
            if (comp.SetupAvailableJobs.Count == 0)
                continue;
            
            sources.Add((ent, comp));
        }

        if (sources.Count != 1) // TODO: something different for dual station
            return;
        
        var source = sources.First();

        foreach(var target in targets)
        {
            var copiedJobs = EnsureComp<StationJobsComponent>(target.Owner);
            _stationJobs.AddAvailableJobs((target.Owner, copiedJobs), source.AsNullable(), target.Comp.CopyJobs);

            if (target.Comp.RemoveSource)
                _stationJobs.RemoveAvailableJobs(source.AsNullable(), target.Comp.CopyJobs);
            
            RemCompDeferred<StationJobsCopierComponent>(target);
        }
    }
}
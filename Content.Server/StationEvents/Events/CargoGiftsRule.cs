using System.Linq;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Server.GameTicking;
using Content.Server.StationEvents.Components;
using Content.Shared._FarHorizons.Factions;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.StationEvents.Events;

public sealed partial class CargoGiftsRule : StationEventSystem<CargoGiftsRuleComponent>
{
    [Dependency] private CargoSystem _cargoSystem = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private ISharedFactionManager _factions = default!; // Far Horizons

    protected override void Added(EntityUid uid, CargoGiftsRuleComponent component, GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        if (!TryComp<StationEventComponent>(uid, out var stationEvent))
            return;

        // Far Horizons start
        var faction = _factions.GetCurrentFaction() ?? _factions.GetDefaultFaction();
        var sender = faction.Name;

        var str = Loc.GetString(component.Announce,
            ("sender", sender), ("description", Loc.GetString(component.Description)));
        // Far Horizons end

        stationEvent.StartAnnouncement = str;

        base.Added(uid, component, gameRule, args);
    }

    /// <summary>
    /// Called on an active gamerule entity in the Update function
    /// </summary>
    protected override void ActiveTick(EntityUid uid, CargoGiftsRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        if (component.Gifts.Count == 0)
            return;

        if (component.TimeUntilNextGifts > 0)
        {
            component.TimeUntilNextGifts -= frameTime;
            return;
        }

        component.TimeUntilNextGifts += 30f;

        if (!TryGetRandomStation(out var station) || // Far Horizons
                !TryComp<StationDataComponent>(station, out var stationData))
            return;

        if (station == null || // Far Horizons
            _cargoSystem.GetStationMapEnt(station.Value) is not {} map || // Far Horizons
            !TryComp<StationCargoOrderDatabaseComponent>(map, out var cargoDb)) // Far Horizons
        {
            return;
        }

        // Far Horizons start
        var faction = _factions.GetCurrentFaction() ?? _factions.GetDefaultFaction();
        var sender = faction.Name;
        // Far Horizons end

        // Add some presents
        var outstanding = _cargoSystem.GetOutstandingOrderCount((map, cargoDb), component.Account); // Far Horizons
        while (outstanding < cargoDb.Capacity - component.OrderSpaceToLeave && component.Gifts.Count > 0)
        {
            // I wish there was a nice way to pop this
            var (productId, qty) = component.Gifts.First();
            component.Gifts.Remove(productId);

            var product = _prototypeManager.Index(productId);

            if (!_cargoSystem.AddAndApproveOrder(
                    map, // Far Horizons
                    product,
                    qty,
                    Loc.GetString(sender),
                    Loc.GetString(component.Description),
                    "",
                    cargoDb,
                    component.Account,
                    (station.Value, stationData)
            ))
            {
                break;
            }
        }

        if (component.Gifts.Count == 0)
        {
            // We're done here!
            _ticker.EndGameRule(uid, gameRule);
        }
    }

}

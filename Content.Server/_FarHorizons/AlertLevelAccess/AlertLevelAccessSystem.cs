using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.AlertLevel;
using Content.Server.Doors.Electronics;
using Content.Server.Popups;
using Content.Shared._FarHorizons.AlertLevelAccess;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Electronics;
using Content.Shared.Doors.Systems;
using Content.Shared.Interaction;
using Robust.Shared.Containers;
using static Content.Shared._FarHorizons.AlertLevelAccess.AlertLevelAccessComponent;

namespace Content.Server._FarHorizons.AlertLevelAccess;

public sealed partial class AlertLevelAccessSystem : EntitySystem
{
    [Dependency] private SharedAirlockSystem _airlocks = default!;
    [Dependency] private SharedContainerSystem _containerSystem = default!;
    [Dependency] private DoorElectronicsSystem _doorElectronicsSystem = default!;
    [Dependency] private SharedInteractionSystem _interactionSystem = default!;
    [Dependency] private PopupSystem _popupSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AlertLevelChangedEvent>(OnAlertChanged);

        Subs.BuiEvents<DoorElectronicsComponent>(DoorElectronicsConfigurationUiKey.Key, subs => subs.Event<WriteToTargetAlertLevelAccessIdMessage>(OnWriteToTargetAlertLevelAccessIdMessage));
    }


    private void OnAlertChanged(AlertLevelChangedEvent args)
    {
        if (args.AlertLevel == args.OldAlertLevel) // Alert level was not actually changed
            return;

        var query = EntityQueryEnumerator<AlertLevelAccessComponent>();
        while (query.MoveNext(out var uid, out var alertaccesscomp))
        {
            if (!TryComp<AirlockComponent>(uid, out var airlockcomp)) // This isnt an airlock.
                continue;

            var alertlevels = GetAlertLevelsProvider(uid, alertaccesscomp).Comp.AlertLevels; // Get the correct list of alerts we should be EAed for

            if (alertlevels == null) // we shouldnt be EAed during any alerts
                continue;

            var desiredstate = alertlevels.Any(p => p == args.AlertLevel); // What state do we want to set it to?

            // dont disable EA if the previous alert level was not an alert level we would have enabled it on.
            // prevents constantly disabling EA when switching between unrelated alert levels.
            if (!desiredstate && alertlevels.All(p => p != args.OldAlertLevel))
                continue;

            _airlocks.SetEmergencyAccess((uid, airlockcomp), desiredstate);
        }
    }

    /// <summary>
    /// Returns the primary AlertLevelAccess, only checks one layer deep
    /// </summary>
    /// <param name="uid"></param>
    /// <param name="comp"></param>
    /// <returns></returns>
    public Entity<AlertLevelAccessComponent> GetAlertLevelsProvider(EntityUid uid, AlertLevelAccessComponent comp)
    {
        if (comp.ContainerAlertLevelsProvider == null)
            return (uid, comp); // we have no provider

        if (!_containerSystem.TryGetContainer(uid, comp.ContainerAlertLevelsProvider, out var container))
            return (uid, comp); // there is no container matching that id

        foreach (var entity in container.ContainedEntities)
            if (TryComp<AlertLevelAccessComponent>(entity, out var containedProvider)) return (entity, containedProvider);

        return (uid, comp); // no valid providers in container
    }

    private void OnWriteToTargetAlertLevelAccessIdMessage(EntityUid uid, DoorElectronicsComponent component, WriteToTargetAlertLevelAccessIdMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        TryWriteToTargetAlertLevelAccessId(uid, args.AlertList, player);

        _doorElectronicsSystem.UpdateUserInterface(uid, component);
    }

    private void TryWriteToTargetAlertLevelAccessId(EntityUid uid,
        List<string> newAlertList,
        EntityUid player)
    {
        if (!_interactionSystem.InRangeUnobstructed(player, uid))
        {
            _popupSystem.PopupEntity(Loc.GetString("access-overrider-out-of-range"), player, player);

            return;
        }

        if (!TryComp<AlertLevelAccessComponent>(uid, out var alertaccesscomp))
            return;

        var primaryalert = GetAlertLevelsProvider(uid, alertaccesscomp);
        var oldAlerts = primaryalert.Comp.AlertLevels;

        if (oldAlerts.SequenceEqual(newAlertList))
            return;

        //no need to be fancy, just set the component
        primaryalert.Comp.AlertLevels = newAlertList;
    }
}
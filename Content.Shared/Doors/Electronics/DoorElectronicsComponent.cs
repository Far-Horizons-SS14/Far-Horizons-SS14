using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Prototypes;
using Content.Shared.Access;

namespace Content.Shared.Doors.Electronics;

/// <summary>
/// Allows an entity's AccessReader to be configured via UI.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // Starlight edit
public sealed partial class DoorElectronicsComponent : Component
{
    // Starlight Start
    [DataField, AutoNetworkedField]
    public List<ProtoId<AccessGroupPrototype>> AccessGroups = new();
    // Starlight End
}

[Serializable, NetSerializable]
public sealed class DoorElectronicsUpdateConfigurationMessage : BoundUserInterfaceMessage
{
    public List<ProtoId<AccessLevelPrototype>> AccessList;

    public DoorElectronicsUpdateConfigurationMessage(List<ProtoId<AccessLevelPrototype>> accessList)
    {
        AccessList = accessList;
    }
}

[Serializable, NetSerializable]
public sealed class DoorElectronicsConfigurationState : BoundUserInterfaceState
{
    public List<ProtoId<AccessLevelPrototype>> AccessList;
    // Starlight Start
    public List<ProtoId<AccessGroupPrototype>> AccessGroups;
    public List<ProtoId<AccessLevelPrototype>> PressedAccessList;
    // Starlight End

    //FH start
    public readonly List<string>? CurrentAlertAccess;
    public readonly List<string> Alertlevels;
    //FH end
    public DoorElectronicsConfigurationState(
        List<ProtoId<AccessLevelPrototype>> accessList, 
        List<ProtoId<AccessGroupPrototype>> accessGroups, 
        List<ProtoId<AccessLevelPrototype>> pressedAccessList,
        List<string> alertLevels,
        List<string> currentAlertAccess
        ) // Starlight edit - FH, split into multiple lines for readability, also added AlertLevelAccess
    {
        AccessList = accessList;
        // Starlight Start
        AccessGroups = accessGroups;
        PressedAccessList = pressedAccessList;
        // Starlight End
        //FH start
        Alertlevels = alertLevels;
        CurrentAlertAccess = currentAlertAccess;
        //FH end
    }
}

[Serializable, NetSerializable]
public enum DoorElectronicsConfigurationUiKey : byte
{
    Key
}

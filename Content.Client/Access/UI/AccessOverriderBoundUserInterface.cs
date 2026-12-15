using Content.Shared._FarHorizons.AlertLevelAccess;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using static Content.Shared._FarHorizons.AlertLevelAccess.AlertLevelAccessComponent;
using static Content.Shared.Access.Components.AccessOverriderComponent;

namespace Content.Client.Access.UI
{
    public sealed partial class AccessOverriderBoundUserInterface : BoundUserInterface
    {
        [Dependency] private IPrototypeManager _prototypeManager = default!;
        private readonly SharedAccessOverriderSystem _accessOverriderSystem = default!;

        private AccessOverriderWindow? _window;

        public AccessOverriderBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
            _accessOverriderSystem = EntMan.System<SharedAccessOverriderSystem>();
        }

        protected override void Open()
        {
            base.Open();

            _window = this.CreateWindow<AccessOverriderWindow>();
            RefreshAccess();
            _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
            _window.OnSubmit += SubmitData;
            _window.OnSubmitAlert += SubmitAlertData; //FH
            _window.OnGroupSelected += group => SendMessage(new AccessGroupSelectedMessage(group)); // Starlight-edit

            _window.PrivilegedIdButton.OnPressed += _ => SendMessage(new ItemSlotButtonPressedEvent(PrivilegedIdCardSlotId));
        }

        public override void OnProtoReload(PrototypesReloadedEventArgs args)
        {
            base.OnProtoReload(args);
            if (!args.WasModified<AccessLevelPrototype>() && !args.WasModified<AccessGroupPrototype>()) // Starlight-edit
                return;

            RefreshAccess();

            if (State != null)
                _window?.UpdateState(_prototypeManager, (AccessOverriderBoundUserInterfaceState) State);
        }

        private void RefreshAccess()
        {
            List<ProtoId<AccessLevelPrototype>> accessLevels;
            // Starlight-edit: Start
            List<ProtoId<AccessGroupPrototype>> accessGroups; 
            ProtoId<AccessGroupPrototype>? currentGroup = null; 
            // Starlight-edit: End

            if (EntMan.TryGetComponent<AccessOverriderComponent>(Owner, out var accessOverrider))
            {
                accessLevels = accessOverrider.AccessLevels;
                accessLevels.Sort();

                // Starlight-edit: Start
                accessGroups = accessOverrider.AccessGroups;
                accessGroups.Sort();
                // Starlight-edit: End

                currentGroup = accessOverrider.CurrentAccessGroup;
            }
            else
            {
                accessLevels = new List<ProtoId<AccessLevelPrototype>>();
                accessGroups = new List<ProtoId<AccessGroupPrototype>>(); // Starlight-edit
                _accessOverriderSystem.Log.Error($"No AccessOverrider component found for {EntMan.ToPrettyString(Owner)}!");
            }

            //FH start
            var alertlevels = new List<string> //Its not possible to check the server side to get an accurate list here, has to be hardcoded :/
            {
                "green",
                "blue",
                "violet",
                "yellow",
                "red",
                "gamma",
                "delta",
                "epsilon",
                "omega",
                "psi",
                "orange"
            };
            //FH end

            _window?.SetAccess(_prototypeManager, accessGroups, currentGroup, accessLevels, alertlevels); // Starlight-edit
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);
            var castState = (AccessOverriderBoundUserInterfaceState) state;
            _window?.UpdateState(_prototypeManager, castState);
        }

        public void SubmitData(List<ProtoId<AccessLevelPrototype>> newAccessList)
        {
            SendMessage(new WriteToTargetAccessReaderIdMessage(newAccessList));
        }
        
        public void SubmitAlertData(List<string> newAlertList) => SendMessage(new WriteToTargetAlertLevelAccessIdMessage(newAlertList)); //FH
    }
}

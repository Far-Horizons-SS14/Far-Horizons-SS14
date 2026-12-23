using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.DisplayItemSlot;

[RegisterComponent, NetworkedComponent]
public sealed partial class DisplayItemSlotComponent : Component
{
    /// <summary>
    /// The entity proto that we'll spawn to display what's behind the contained item.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Background;

    /// <summary>
    /// Used as scratch space to record the client-side entity that we're using to display the background sprite.
    /// </summary>
    public EntityUid? BackgroundEntity;

    /// <summary>
    /// Which item slot we're interested in displaying.
    /// <summary>
    [DataField(required: true)]
    public string Slot;

    /// <summary>
    /// The positional offset at which to display the item in the slot - use this to center where you want to display the item.
    /// </summary>
    [DataField(required: true)]
    public Vector2 ItemOffset;

    /// <summary>
    /// The maximum scale of an item in this slot - used to keep things from appearing to stick out of the container
    /// </summary>
    [DataField(required: true)]
    public float ItemMaxSize;
}

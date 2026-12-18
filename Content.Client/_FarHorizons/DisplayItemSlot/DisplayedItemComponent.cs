using System.Numerics;

namespace Content.Client._FarHorizons.DisplayItemSlot;

/// <summary>
/// Stores the sprite state to restore when an item leaves a display slot.
/// </summary>
[RegisterComponent]
public sealed partial class DisplayedItemComponent : Component
{
    public Vector2 OriginalScale;
    public Vector2 OriginalOffset;
    public int OriginalDrawDepth;
}

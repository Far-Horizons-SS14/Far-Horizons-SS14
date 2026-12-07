using Robust.Shared.Serialization;

namespace Content.Shared.Inventory;

/// <summary>
///     Defines what slot types an item can fit into.
/// </summary>
[Serializable, NetSerializable]
[Flags]
public enum SlotFlags
{
    NONE = 0,
    PREVENTEQUIP = 1 << 0,
    HEAD = 1 << 1,
    EYES = 1 << 2,
    EARS = 1 << 3,
    MASK = 1 << 4,
    OUTERCLOTHING = 1 << 5,
    INNERCLOTHING = 1 << 6,
    NECK = 1 << 7,
    BACK = 1 << 8,
    BELT = 1 << 9,
    RIG = 1 << 10, // FarHorizons
    GLOVES = 1 << 11,
    IDCARD = 1 << 12,
    POCKET = 1 << 13,
    LEGS = 1 << 14,
    FEET = 1 << 15,
    SUITSTORAGE = 1 << 16,
    SUITSTORAGE2 = 1 << 17, // FarHorizons
    PIN = 1 << 18, // FarHorizons
    OUTERCLOTHING2 = 1 << 19, // Starlight
    All = ~NONE,

    WITHOUT_POCKET = All & ~POCKET
}

namespace Content.Shared._FarHorizons.Store.Events;

/// <summary>
/// Raised on a purchased product before it is handed to the purchaser.
/// </summary>
[ByRefEvent]
public readonly record struct StoreProductPurchasedEvent(EntityUid Store, EntityUid Purchaser, EntityUid? AccountOwner);

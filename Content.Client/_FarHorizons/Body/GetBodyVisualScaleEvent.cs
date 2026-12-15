using System.Numerics;

namespace Content.Client._FarHorizons.Body;

/// <summary>
/// Raised on a body before applying its visual scale, allowing visual modifiers to adjust it.
/// </summary>
[ByRefEvent]
public record struct GetBodyVisualScaleEvent(Vector2 Scale);

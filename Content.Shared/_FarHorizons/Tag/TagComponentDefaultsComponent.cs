using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.Tag;

/// <summary>
/// At component startup this selects a list of components based on the tags on
/// the entity, and adds those components if they are missing.
/// Generally avoid using this, it's evil and exists to work around weird proto
/// structures.
/// </summary>
[RegisterComponent]
public sealed partial class TagComponentDefaultsComponent : Component
{
    /// <summary>
    /// Maps each tag to the components to add if that tag is set and those components are missing.
    /// Exactly one listed tag must be present (or the tests will fail).
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<TagPrototype>, ComponentRegistry> Defaults = new();
}

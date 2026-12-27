using Content.Shared.Tag;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.Tag;

public sealed partial class TagComponentDefaultsSystem : EntitySystem
{
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private INetManager _net = default!;

    // Wait until Startup rather than Init so that if other things want to mess with the tags, they can do that during Init.
    [SubscribeLocalEvent]
    private void OnStartup(Entity<TagComponentDefaultsComponent> ent, ref ComponentStartup args)
    {
        if (!TrySelectDefaults(ent, out var defaults))
        {
            Log.Error($"Cannot select tag component defaults for {ToPrettyString(ent.Owner)}: expected exactly one matching configured tag.");
            return;
        }

        if (_net.IsClient && !IsClientSide(ent.Owner))
        {
            var localDefaults = new ComponentRegistry();
            foreach (var (name, entry) in defaults)
            {
                if (EntityManager.ComponentFactory.GetRegistration(name).NetID == null || !entry.Component.NetSyncEnabled)
                    localDefaults.Add(name, entry);
            }

            EntityManager.AddComponents(ent.Owner, localDefaults, removeExisting: false);
        }
        else
        {
            EntityManager.AddComponents(ent.Owner, defaults, removeExisting: false);
        }
    }

    private bool TrySelectDefaults(Entity<TagComponentDefaultsComponent> ent, out ComponentRegistry defaults)
    {
        defaults = default!;
        var matched = false;
        foreach (var (tag, registry) in ent.Comp.Defaults)
        {
            if (!_tags.HasTag(ent.Owner, tag))
                continue;

            if (matched)
                return false;

            matched = true;
            defaults = registry;
        }

        return matched;
    }
}

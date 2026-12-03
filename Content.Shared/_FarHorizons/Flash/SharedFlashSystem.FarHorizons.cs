using Content.Shared.Flash.Components;

namespace Content.Shared.Flash;

public abstract partial class SharedFlashSystem : EntitySystem
{
    public void SetFlashImmunityExamine(Entity<FlashImmunityComponent?> ent, bool value)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.ShowInExamine = value;
        Dirty(ent);
    }
}
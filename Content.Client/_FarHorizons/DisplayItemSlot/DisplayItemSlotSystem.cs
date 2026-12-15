using System.Numerics;
using Content.Client._FarHorizons.Body;
using Content.Shared._FarHorizons.DisplayItemSlot;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._FarHorizons.DisplayItemSlot;

public sealed partial class DisplayItemSlotSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<DisplayItemSlotComponent> ent, ref ComponentStartup args)
    {
        // Separate sprites let the normal container renderer draw the item between the background and foreground.
        ent.Comp.BackgroundEntity = Spawn(ent.Comp.Background, new EntityCoordinates(ent, Vector2.Zero));
        if (_containers.TryGetContainer(ent, ent.Comp.Slot, out var slot))
        {
            foreach (var item in slot.ContainedEntities)
                ShowExhibit(ent, item);
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<DisplayItemSlotComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.BackgroundEntity is { } background && !Deleted(background))
            Del(background);
        ent.Comp.BackgroundEntity = null;
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<DisplayItemSlotComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.Slot)
            ShowExhibit(ent, args.Entity);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<DisplayItemSlotComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.Slot ||
            !TryComp<DisplayedItemComponent>(args.Entity, out var displayed))
            return;

        RemComp<DisplayedItemComponent>(args.Entity);
        if (!TryComp<SpriteComponent>(args.Entity, out var sprite))
            return;

        _sprites.SetScale((args.Entity, sprite), displayed.OriginalScale);
        _sprites.SetOffset((args.Entity, sprite), displayed.OriginalOffset);
        _sprites.SetDrawDepth((args.Entity, sprite), displayed.OriginalDrawDepth);
    }

    /// <summary>
    /// Handle the scale for bodies
    /// </summary>
    /// <remarks>
    /// This one is a bit special - in FH there's a separate set of code for handling the scale of the body
    /// which gets run when a body enters PVS range. For that to work properly here we need to have it query
    /// for the scale override that we're applying here, or else the body scale will override the scale that
    /// gets set by this system normally.
    /// </remarks>
    [SubscribeLocalEvent]
    private void OnGetBodyVisualScale(Entity<DisplayedItemComponent> ent, ref GetBodyVisualScaleEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite) ||
            !_containers.TryGetContainingContainer(ent.Owner, out var slot) ||
            !TryComp<DisplayItemSlotComponent>(slot.Owner, out var display) ||
            slot.ID != display.Slot)
            return;

        args.Scale = GetFittedScale((ent.Owner, sprite), display.ItemMaxSize, args.Scale);
    }

    private void ShowExhibit(Entity<DisplayItemSlotComponent> ent, EntityUid item)
    {
        if (!TryComp<SpriteComponent>(item, out var sprite))
            return;

        if (!TryComp<DisplayedItemComponent>(item, out var displayed))
        {
            displayed = AddComp<DisplayedItemComponent>(item);
            displayed.OriginalScale = sprite.Scale;
            displayed.OriginalOffset = sprite.Offset;
            displayed.OriginalDrawDepth = sprite.DrawDepth;
        }

        FitExhibit(ent, (item, sprite));
    }

    private void FitExhibit(Entity<DisplayItemSlotComponent> ent, Entity<SpriteComponent> item)
    {
        var scale = GetFittedScale(item, ent.Comp.ItemMaxSize, item.Comp.Scale);
        if (item.Comp.Scale != scale)
            _sprites.SetScale((item.Owner, item.Comp), scale);

        if (item.Comp.Offset != ent.Comp.ItemOffset)
            _sprites.SetOffset((item.Owner, item.Comp), ent.Comp.ItemOffset);
        if (item.Comp.DrawDepth != (int) DrawDepth.SmallObjects)
            _sprites.SetDrawDepth((item.Owner, item.Comp), (int) DrawDepth.SmallObjects);
    }

    private Vector2 GetFittedScale(Entity<SpriteComponent> item, float maxSize, Vector2 scale)
    {
        var bounds = _sprites.GetLocalBounds(item);
        // Bounds include the current sprite scale; measure them at the proposed scale instead.
        var ratio = Vector2.Abs(scale / item.Comp.Scale);
        var size = MathF.Max(bounds.Width * ratio.X, bounds.Height * ratio.Y);
        return size > maxSize ? scale * (maxSize / size) : scale;
    }
}

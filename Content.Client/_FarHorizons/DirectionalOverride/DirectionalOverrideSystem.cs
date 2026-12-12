using Content.Shared._FarHorizons.DirectionalOverride;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;

namespace Content.Client._FarHorizons.DirectionalOverride;

public sealed partial class DirectionalOverrideSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IPlacementManager _placement = default!;

    [SubscribeLocalEvent]

    private void OnStartup(Entity<DirectionalOverrideComponent> ent, ref ComponentStartup args) 
        => ent.Comp.CurrDirection = null;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        
        var eyeRot = _eye.CurrentEye.Rotation;
        var placement = _placement as PlacementManager;
        var overlay = placement?.CurrentPlacementOverlayEntity;

        var query = EntityQueryEnumerator<DirectionalOverrideComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var comp, out var sprite))
        {
            var rotation = uid == overlay
                ? placement!.Direction.ToAngle()
                : _transform.GetWorldRotation(uid);

            var dir = (rotation + eyeRot).GetCardinalDir();
            if (dir == comp.CurrDirection)
                continue;

            comp.CurrDirection = dir;

            if (comp.Offsets.TryGetValue(dir, out var offset))
                _sprite.SetOffset((uid, sprite), offset);

            if (comp.DrawDepths.TryGetValue(dir, out var depth))
                _sprite.SetDrawDepth((uid, sprite), (int) depth);
        }
    }
}
using Content.Shared._FarHorizons.DirectionalOverride;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.Player;

namespace Content.Client._FarHorizons.DirectionalOverride;

public sealed partial class DirectionalOverrideSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IPlacementManager _placement = default!;
    [Dependency] private IPlayerManager _player = default!;

    [SubscribeLocalEvent]

    private void OnStartup(Entity<DirectionalOverrideComponent> ent, ref ComponentStartup args) 
        => ent.Comp.CurrDirection = null;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var player = _player.LocalEntity;
        if(player == null)
            return;
        
        var renderZone = _eye.GetWorldViewbounds().Enlarged(1);
        var mapId = Transform(player.Value).MapID;
        var eyeRot = _eye.CurrentEye.Rotation;
        var placement = _placement as PlacementManager;
        var overlay = placement?.CurrentPlacementOverlayEntity;

        var query = EntityQueryEnumerator<DirectionalOverrideComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var comp, out var sprite))
        {         
            Angle worldRot;

            if (uid == overlay)
            {
                // Need to do basically what PlacementMode.Render to fix the placement ghosts
                if (placement!.CurrentMode is not { } mode || !mode.MouseCoords.IsValid(EntityManager))
                    continue;

                worldRot = _transform.GetWorldRotation(mode.MouseCoords.EntityId)
                        + placement.Direction.ToAngle();
            }
            else
            {
                if (Transform(uid).MapID != mapId
                    || !renderZone.Contains(_transform.GetMapCoordinates(uid).Position))
                    continue;

                worldRot = _transform.GetWorldRotation(uid);
            }

            var dir = (worldRot + eyeRot).GetCardinalDir();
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
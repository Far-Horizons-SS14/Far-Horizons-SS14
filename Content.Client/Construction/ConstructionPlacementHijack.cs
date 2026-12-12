using System.Linq;
using System.Numerics;
using Content.Shared._FarHorizons.DirectionalOverride;
using Content.Shared.Construction.Prototypes;
using Robust.Client.GameObjects;
using Robust.Client.Placement;
using Robust.Client.ResourceManagement;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client.Construction
{
    public sealed partial class ConstructionPlacementHijack : PlacementHijack
    {
        [Dependency] private IEntityManager _entityManager = default!; // Starlight
        private readonly SpriteSystem _spriteSystem; // Starlight
        private readonly ConstructionSystem _constructionSystem;
        private readonly ConstructionPrototype? _prototype;

        public ConstructionSystem? CurrentConstructionSystem { get { return _constructionSystem; } }
        public ConstructionPrototype? CurrentPrototype { get { return _prototype; } }

        public override bool CanRotate { get; }

        public ConstructionPlacementHijack(ConstructionSystem constructionSystem, ConstructionPrototype? prototype)
        {
            IoCManager.InjectDependencies(this); // Starlight
            _spriteSystem = _entityManager.System<SpriteSystem>(); // Starlight
            _constructionSystem = constructionSystem;
            _prototype = prototype;
            CanRotate = prototype?.CanRotate ?? true;
        }

        /// <inheritdoc />
        public override bool HijackPlacementRequest(EntityCoordinates coordinates)
        {
            if (_prototype != null)
            {
                var dir = Manager.Direction;
                _constructionSystem.SpawnGhost(_prototype, coordinates, dir);
            }
            return true;
        }

        /// <inheritdoc />
        public override bool HijackDeletion(EntityUid entity)
        {
            if (_entityManager.HasComponent<ConstructionGhostComponent>(entity)) // Starlight
            {
                _constructionSystem.ClearGhost(entity.GetHashCode());
            }
            return true;
        }

        /// <inheritdoc />
        public override void StartHijack(PlacementManager manager)
        {
            base.StartHijack(manager);

            if (_prototype is null || !_constructionSystem.TryGetRecipePrototype(_prototype.ID, out var targetProtoId))
                return;

            if (!IoCManager.Resolve<IPrototypeManager>().TryIndex(targetProtoId, out EntityPrototype? proto))
                return;

            manager.CurrentTextures = SpriteComponent.GetPrototypeTextures(proto, IoCManager.Resolve<IResourceCache>()).ToList();

            // Starlight START

            // Make the whole thing transparent just like a placed ghost. It's impossible to see e.g. pipes if they're
            // obscured by the main sprite body.
            if (manager.CurrentMode is { } mode)
            {
                mode.ValidPlaceColor = mode.ValidPlaceColor.WithAlpha(0.5f);
                mode.InvalidPlaceColor = mode.InvalidPlaceColor.WithAlpha(0.5f);
            }

            // Fix per-layer/sprite Offset being lost by manually applying it to the ghost layers directly.
            if (proto.TryGetComponent<SpriteComponent>(out var sprite, _entityManager.ComponentFactory)
                && manager.CurrentPlacementOverlayEntity is { } overlay
                && _entityManager.TryGetComponent<SpriteComponent>(overlay, out var overlaySprite))
            {
                //FH Start: Ignore the directional override component offsets and fixes a bug where the loop broke
                var overlayLayerCount = overlaySprite.AllLayers.Count();
                var i = 0;

                foreach (var layer in sprite.AllLayers)
                {
                    if (i >= overlayLayerCount)
                        break;

                    if (!layer.Visible)
                        continue;

                    var hasTexture = layer.Texture != null;
                    var hasRsiState = layer.ActualRsi?.Path != null && layer.RsiState.Name != null;
                    if (!hasTexture && !hasRsiState)
                        continue;

                    var hasOverride = proto.HasComp<DirectionalOverrideComponent>(_entityManager.ComponentFactory);
                    var baseOffset = hasOverride ? Vector2.Zero : sprite.Offset;
                    _spriteSystem.SetOffset((overlay, overlaySprite), hasOverride ? sprite.Offset : Vector2.Zero);

                    _spriteSystem.LayerSetOffset((overlay, overlaySprite), i, baseOffset + ((SpriteComponent.Layer)layer).Offset);
                    i++;
                }
                //FH End

                // Fix NoRotation also being ignored.
                overlaySprite.NoRotation = sprite.NoRotation;
                //FH Start: DirectionalOverride now applies to the placement ghost
                if (proto.TryComp<DirectionalOverrideComponent>(out var direction, _entityManager.ComponentFactory))
                {
                    var directionComp = _entityManager.ComponentFactory.GetComponent<DirectionalOverrideComponent>();
                    directionComp.DrawDepths = new(direction.DrawDepths);
                    directionComp.Offsets = new(direction.Offsets);

                    // overwrite: the overlay entity can be reused and still hold the previous prototype's component
                    _entityManager.AddComponent(overlay, directionComp, overwrite: true);
                }
                else
                {
                    // Switching to a prototype without overrides: clear any leftovers
                    _entityManager.RemoveComponent<DirectionalOverrideComponent>(overlay);
                }
                //FH End
            }
            // Starlight END
        }
    }
}

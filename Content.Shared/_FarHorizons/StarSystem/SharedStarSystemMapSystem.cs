using System.Linq;
using Content.Shared._FarHorizons.StarSystem.Helpers;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.StarSystem;

public abstract partial class SharedStarSystemMapSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _protoMan = default!;

    public List<Planet> GetPrettyPlanets(PlanetarySystem? starSystem) => 
        starSystem == null ?
            [] :
            [.. starSystem.Planets.OrderByDescending(p => p.GetPettiness())];

    public List<Planet> GetPrettyPlanets(Entity<StarSystemMapComponent?> ent) => 
        !Resolve(ent, ref ent.Comp) ?
            [] :
            GetPrettyPlanets(ent.Comp.StarSystem);
}
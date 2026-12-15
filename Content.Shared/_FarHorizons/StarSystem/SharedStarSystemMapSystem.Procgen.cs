using System.Linq;
using System.Numerics;
using Content.Shared._FarHorizons.StarSystem.Helpers;
using Content.Shared._FarHorizons.StarSystem.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._FarHorizons.StarSystem;

public abstract partial class SharedStarSystemMapSystem
{
    public const float MIN_STAR_PADDING = 500f;
    public const float BASE_ORBIT_DISTANCE = 1000f;
    public const float ORBIT_SPACING_FACTOR = 1.4f;
    public const float ORBIT_SECTOR_ARC = MathF.PI / 6f; // 30 degrees
    public const float ORBIT_JITTER_PERCENT = 0.5f;
    private const float MAX_ORBIT_GAP = BASE_ORBIT_DISTANCE * 2f; // Cap gap between planets at 2000 for more reasonable travel gameplay (note: this is the best case scenario when 2 planets are aligned, actual distances will be larger in most cases)

    public PlanetarySystem? MakePlanetarySystem(Entity<StarSystemMapComponent> ent)
    {
        if (ent.Comp.Seed == null) return null;
        var rand = new System.Random(ent.Comp.Seed.Value);

        var stars = _protoMan.EnumeratePrototypes<StarTypePrototype>().OrderBy(p => p.ID).ToList();
        var pickedStar = rand.Pick(stars);

        var solarMass = rand.NextFloat(pickedStar.SolarMass.Min, pickedStar.SolarMass.Max);
        var star = new Star(solarMass, pickedStar.Color, pickedStar.Shader);
        star.GenerateName(rand);

        var orbitOffset = new Vector2(rand.NextFloat(), rand.NextFloat());

        AsteroidBelt? asteroidBelt = null;

        var planets = ResolvePlanets(rand, star, pickedStar, orbitOffset, ref asteroidBelt);

        return new PlanetarySystem(star, planets, asteroidBelt);
    }

    private List<Planet> ResolvePlanets(System.Random rand, Star star, StarTypePrototype starProto, Vector2 orbitOffset, ref AsteroidBelt? belt)
    {
        var output = new List<Planet>();

        var sectorAngle = rand.NextFloat(0f, MathF.Tau);

        var systemCenterOffset = orbitOffset * star.Radius * Star.NAV_PIXEL_SIZE * 0.5f;

        var slotId = 0;
        var nameId = 0;
        foreach (var orbit in starProto.Orbits)
        {
            if (orbit.Prob < 1f && rand.NextFloat() >= orbit.Prob)
                continue;

            slotId++;
            
            if (orbit.Type == OrbitType.Belt &&
                starProto.AsteroidBelts.Any())
            {
                var currentDist = SlotDistance(slotId, star, 50f);
                var prevDist = SlotDistance(slotId - 1, star, 50f);
                var nextDist = SlotDistance(slotId + 1, star, 50f);

                var innerHalf = (currentDist - prevDist) * 0.5f * 0.75f;
                var outerHalf = (nextDist - currentDist) * 0.5f * 0.75f;

                var innerRadius = currentDist - innerHalf;
                var outerRadius = currentDist + outerHalf;

                var radialSize = new Vector2(innerRadius, outerRadius);

                if (belt == null)
                {
                    var beltProto = _protoMan.Index(rand.Pick(starProto.AsteroidBelts));
                    var beltPalette = rand.Pick(beltProto.Palettes);
                    belt = new AsteroidBelt(systemCenterOffset, radialSize, beltProto.Shader, beltPalette);
                }
                else
                    belt.Expand(radialSize);
            }

            var planets = _protoMan.EnumeratePrototypes<PlanetTypePrototype>()
                .Where(p => p.Orbit.Contains(orbit.Type))
                .OrderBy(p => p.ID)
                .ToList();

            if (!planets.Any()) continue;

            var planet = rand.Pick(planets);

            var palettes = planet.Palettes;
            if (!palettes.Any()) continue;

            var palette = rand.Pick(palettes);

            var earthMass = planet.EarthMass.RollValue(rand);
            var rotation = rand.NextFloat(0f, MathF.Tau);

            var hasAtmosphere = rand.NextFloat() < planet.AtmosphereProbability;
            PlanetaryAtmosphere? atmosphere = null;
            if (hasAtmosphere && planet.Atmospheres.Any())
            {
                var atmosProto = rand.Pick(planet.Atmospheres);
                atmosphere = new PlanetaryAtmosphere(rand, _protoMan, atmosProto);
            }

            var hasLiquid = rand.NextFloat() < planet.LiquidProbability;
            PlanetaryLiquid? liquid = null;
            if (hasLiquid && planet.Liquids.Any())
            {
                var liquidProto = rand.Pick(planet.Liquids);
                liquid = new PlanetaryLiquid(rand, _protoMan, liquidProto);
            }

            PlanetaryRings? rings = null;
            if (planet.Rings.Any() && planet.RingProbability > 0f && rand.NextFloat() < planet.RingProbability)
            {
                var ringType = rand.Pick(planet.Rings);
                rings = new PlanetaryRings(rand, _protoMan, ringType);
            }

            var position = ResolvePlanetPosition(rand, slotId, star, earthMass, sectorAngle, systemCenterOffset);
            
            var hueShift = rand.NextFloat();
            var saturationShift = rand.NextFloat();

            var customData = new PlanetCustomValues(rand, planet);

            var planetName = star.GetPlanetName(nameId);

            List<Planet>? moons = null;
            if (planet.MaxMoons > 0 && planet.MoonTypes.Any())
                moons = GenerateMoons(rand, planet, planetName, Planet.GetRadius(earthMass), rings != null, rotation);

            var planetInstance = new Planet(
                position,
                planetName,
                earthMass,
                rotation,
                atmosphere,
                liquid,
                palette,
                planet.Shader,
                hueShift,
                saturationShift,
                customData,
                rings,
                planet.BasePrettiness,
                planet.ParallaxFactor,
                planet.VisualRadiusFactor,
                moons
            );

            output.Add(planetInstance);

            nameId++;
        }

        return output;
    }

    private static float SlotDistance(int slotId, Star star, float mass)
    {
        var starRadiusPx = star.Radius * Star.NAV_PIXEL_SIZE;
        var planetRadiusPx = Planet.GetRadius(mass) * Planet.NAV_PIXEL_SIZE;

        var minClearance = starRadiusPx + planetRadiusPx + MIN_STAR_PADDING;

        return minClearance + OrbitOffset(slotId);
    }

    private static float OrbitOffset(int slotId)
    {
        var offset = BASE_ORBIT_DISTANCE;
        var previous = BASE_ORBIT_DISTANCE;

        for (var i = 1; i <= slotId; i++)
        {
            var current = BASE_ORBIT_DISTANCE * MathF.Pow(ORBIT_SPACING_FACTOR, i);
            offset += MathF.Min(current - previous, MAX_ORBIT_GAP);
            previous = current;
        }

        return offset;
    }

    private List<Planet> GenerateMoons(System.Random rand,
                                       PlanetTypePrototype planetProto,
                                       string parentName,
                                       float parentRadius,
                                       bool parentHasRings,
                                       float parentAxisTilt)
    {
        const float ParallaxStep = 0.01f;

        var res = new List<Planet>();

        var moonCount = rand.Next(0, planetProto.MaxMoons + 1);
        
        if (moonCount <= 0) 
            return res;

        var availableMoonTypes = planetProto.MoonTypes.Concat(planetProto.MoonTypes).ToList(); // Take the list twice. This gives enough variety, but avoids all moons being the same

        moonCount = Math.Min(moonCount, availableMoonTypes.Count);
        
        for (var i = 0; i < moonCount; i++)
        {
            if (availableMoonTypes.Count == 0)
                break;
            
            var moonType = rand.Pick(availableMoonTypes);
            availableMoonTypes.Remove(moonType);
            
            var moonProto = _protoMan.Index(moonType);
            
            var earthMass = moonProto.EarthMass.RollValue(rand);
            var rotation = rand.NextFloat(0f, MathF.Tau);

            var parallaxOffset = ParallaxStep * (moonCount - i);
            var parallaxFactor = moonProto.ParallaxFactor - parallaxOffset;

            var radiusOffset = moonCount - i;
            var radiusFactor = MathF.Max(1f, moonProto.VisualRadiusFactor - radiusOffset);
            
            var palette = rand.Pick(moonProto.Palettes);
            
            var hasAtmosphere = rand.NextFloat() < moonProto.AtmosphereProbability;
            PlanetaryAtmosphere? atmosphere = null;
            if (hasAtmosphere && moonProto.Atmospheres.Any())
            {
                var atmosProto = rand.Pick(moonProto.Atmospheres);
                atmosphere = new PlanetaryAtmosphere(rand, _protoMan, atmosProto);
            }
            
            var hasLiquid = rand.NextFloat() < moonProto.LiquidProbability;
            PlanetaryLiquid? liquid = null;
            if (hasLiquid && moonProto.Liquids.Any())
            {
                var liquidProto = rand.Pick(moonProto.Liquids);
                liquid = new PlanetaryLiquid(rand, _protoMan, liquidProto);
            }
            
            var moonPosition = GenerateMoonPosition(rand, parentRadius, earthMass, res, parentHasRings, parentAxisTilt);
            
            var hueShift = rand.NextFloat();
            var saturationShift = rand.NextFloat();
            
            var customData = new PlanetCustomValues(rand, moonProto);
            
            var moon = new Planet(
                moonPosition,
                $"{parentName}-{i + 1}",
                earthMass,
                rotation,
                atmosphere,
                liquid,
                palette,
                moonProto.Shader,
                hueShift,
                saturationShift,
                customData,
                null, // intentional lack of rings
                moonProto.BasePrettiness,
                parallaxFactor,
                radiusFactor,
                null // Moons don't have moons
            );
            
            res.Add(moon);
        }

        return res;
    }

    private Vector2 GenerateMoonPosition(System.Random rand,
                                         float parentRadius,
                                         float moonMass,
                                         List<Planet> existingMoons,
                                         bool parentHasRings,
                                         float parentAxisTilt)
    {
        const float MoonPadding = 100f;
        const int MaxAttempts = 100;
        const float RingExclusionAngle = 35f * MathF.PI / 180f;

        var parentRadiusPx = parentRadius * Planet.NAV_PIXEL_SIZE;
        var moonRadiusPx = Planet.GetRadius(moonMass) * Planet.NAV_PIXEL_SIZE;

        var minOrbitalDistance = parentRadiusPx + moonRadiusPx + 50f;
        var maxOrbitalDistance = parentRadiusPx + moonRadiusPx + 300f;

        float NextAngle()
        {
            if (!parentHasRings)
                return rand.NextFloat(0f, MathF.Tau);

            var pole = parentAxisTilt + MathF.PI / 2f;
            if (rand.Next(2) == 0)
                pole += MathF.PI;

            var spread = MathF.PI / 2f - RingExclusionAngle;
            return pole + rand.NextFloat(-spread, spread);
        }

        Vector2 ToPosition(float angle, float distance) =>
            new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var candidate = ToPosition(NextAngle(), rand.NextFloat(minOrbitalDistance, maxOrbitalDistance));

            var overlaps = existingMoons.Any(other =>
            {
                var minSeparation = moonRadiusPx + other.Radius * Planet.NAV_PIXEL_SIZE + MoonPadding;
                return Vector2.DistanceSquared(candidate, other.Position) < minSeparation * minSeparation;
            });

            if (!overlaps)
                return candidate;
        }

        // Fallback: go outside every existing moon, still avoiding the rings
        var safeDistance = minOrbitalDistance;
        foreach (var other in existingMoons)
        {
            var outerEdge = other.Position.Length() + other.Radius * Planet.NAV_PIXEL_SIZE;
            safeDistance = MathF.Max(safeDistance, outerEdge + moonRadiusPx + MoonPadding);
        }

        return ToPosition(NextAngle(), safeDistance);
    }

    private static Vector2 ResolvePlanetPosition(System.Random rand, int slotId, Star star, float mass, float sectorAngle, Vector2 systemOffset)
    {
        var baseDistance = SlotDistance(slotId, star, mass);

        var planetRadiusPx = Planet.GetRadius(mass) * Planet.NAV_PIXEL_SIZE;
        var maxJitter = planetRadiusPx * ORBIT_JITTER_PERCENT;
        var distanceVariation = rand.NextFloat(-maxJitter, maxJitter);

        var starRadiusPx = star.Radius * Star.NAV_PIXEL_SIZE;
        var minSafeDistance = starRadiusPx + planetRadiusPx + MIN_STAR_PADDING;
        var actualDistance = MathF.Max(minSafeDistance, baseDistance + distanceVariation);

        var minAngle = sectorAngle - (ORBIT_SECTOR_ARC / 2f);
        var maxAngle = sectorAngle + (ORBIT_SECTOR_ARC / 2f);
        var angle = rand.NextFloat(minAngle, maxAngle);

        var x = actualDistance * MathF.Cos(angle);
        var y = actualDistance * MathF.Sin(angle);

        return new Vector2(x, y) + systemOffset;
    }
}
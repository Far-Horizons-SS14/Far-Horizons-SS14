using System.Numerics;
using Content.Shared._FarHorizons.StarSystem.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._FarHorizons.StarSystem.Helpers;

[DataDefinition]
public sealed partial class AsteroidBelt
{
    [ViewVariables] public Vector2 Position;
    [ViewVariables] public Vector2 RadialSize;
    [ViewVariables] public string Shader;
    [ViewVariables] public ProtoId<PlanetPalettePrototype> Palette;

    public AsteroidBelt(Vector2 position, Vector2 radialSize, string shader, ProtoId<PlanetPalettePrototype> palette)
    {
        Position = position;
        RadialSize = radialSize;
        Shader = shader;
        Palette = palette;
    }

    public void Expand(Vector2 size) => 
        RadialSize = new Vector2(MathF.Min(RadialSize.X, size.X), MathF.Max(RadialSize.Y, size.Y));
    
    public Vector2 GetPointInBelt(IRobustRandom rand, Vector2 starOffset)
    {
        var center = Position + starOffset;

        Vector2 dir;
        var dist = center.Length();
        if (dist > 0.0001f)
            dir = -center / dist;
        else
            dir = new Vector2(MathF.Cos(rand.NextFloat() * MathF.Tau), MathF.Sin(rand.NextFloat() * MathF.Tau));

        var inner = RadialSize.X;
        var outer = RadialSize.Y;
        var mid = (inner + outer) / 2f;

        var (min, max) = dist < mid ?
                            (inner, mid) :
                            (mid, outer);

        var radius = rand.NextFloat(min, max);
        return center + (dir * radius);
    }

}
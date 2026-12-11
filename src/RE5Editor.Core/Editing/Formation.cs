using System.Numerics;

namespace RE5Editor.Core.Editing;

public enum FormationKind { Line, Circle, Grid }

/// <summary>
/// Pure layout maths for arranging a selection. Positions are on the XZ plane around <c>center</c> (Y kept from the
/// centre; callers drop each result to the ground). Units are game units (≈ cm). Order follows the input order.
/// </summary>
public static class Formation
{
    public static IReadOnlyList<Vector3> Arrange(FormationKind kind, int count, Vector3 center, float spacing, Vector3 lineDirection)
    {
        if (count <= 0) return [];
        if (!(spacing > 0) || !float.IsFinite(spacing)) throw new ArgumentOutOfRangeException(nameof(spacing));
        var dir = new Vector3(lineDirection.X, 0, lineDirection.Z);
        dir = dir.LengthSquared() > 1e-6f ? Vector3.Normalize(dir) : Vector3.UnitX;
        var side = new Vector3(-dir.Z, 0, dir.X);
        var result = new Vector3[count];
        switch (kind)
        {
            case FormationKind.Line:
                for (int i = 0; i < count; i++) result[i] = center + dir * ((i - (count - 1) / 2f) * spacing);
                break;
            case FormationKind.Circle:
                if (count == 1) { result[0] = center; break; }
                // Radius so neighbours are `spacing` apart along the chord.
                float r = spacing / (2 * MathF.Sin(MathF.PI / count));
                for (int i = 0; i < count; i++)
                {
                    float a = 2 * MathF.PI * i / count;
                    result[i] = center + dir * (MathF.Cos(a) * r) + side * (MathF.Sin(a) * r);
                }
                break;
            case FormationKind.Grid:
                int cols = (int)MathF.Ceiling(MathF.Sqrt(count));
                int rows = (count + cols - 1) / cols;
                for (int i = 0; i < count; i++)
                {
                    int c = i % cols, rw = i / cols;
                    result[i] = center + dir * ((c - (cols - 1) / 2f) * spacing) + side * ((rw - (rows - 1) / 2f) * spacing);
                }
                break;
        }
        return result;
    }
}

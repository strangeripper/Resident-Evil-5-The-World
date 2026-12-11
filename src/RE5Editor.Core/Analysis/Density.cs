using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Enemy density over the navigation mesh: for every navmesh triangle, a Gaussian-weighted count of enemy placements
/// around its centre (σ = radius / 2, cut off at the radius, horizontal distance only, 3 m vertical window).
/// A display aid built from placement data only; it does not predict where the game spawns at any moment.
/// </summary>
public static class Density
{
    public static float[] PerTriangle(OverlayMesh nav, IEnumerable<Vector3> enemies, float radius = 600)
    {
        var pts = enemies.ToArray();
        var v = nav.Vertices; var idx = nav.Indices;
        var result = new float[nav.TriangleCount];
        float s2 = 2 * (radius / 2) * (radius / 2), r2 = radius * radius;
        for (int t = 0; t < result.Length; t++)
        {
            var c = (v[idx[t * 3]] + v[idx[t * 3 + 1]] + v[idx[t * 3 + 2]]) / 3;
            float sum = 0;
            foreach (var p in pts)
            {
                float dx = p.X - c.X, dz = p.Z - c.Z, d2 = dx * dx + dz * dz;
                if (d2 > r2 || MathF.Abs(p.Y - c.Y) > 300) continue;
                sum += MathF.Exp(-d2 / s2);
            }
            result[t] = sum;
        }
        return result;
    }

    /// <summary>
    /// Buckets values into <paramref name="levels"/> bands (0 = empty) on a square-root scale of the maximum, because
    /// wave enemies are stacked on a few spawn points and a linear scale would leave everything else in the lowest band.
    /// </summary>
    public static int[] Bands(float[] values, int levels)
    {
        float max = values.Length == 0 ? 0 : values.Max();
        return values.Select(x => x <= 0.05f || max <= 0 ? 0 : Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(x / max) * (levels - 1)), 1, levels - 1)).ToArray();
    }
}

using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class WalkableTests
{
    // Two floors: a ground square at y 0 and a balcony square at y 500 over x 0..100.
    private static NavMeshQuery TwoFloors() => new(new OverlayMesh
    {
        EntryPath = "test", Kind = OverlayKind.Navigation, FaceAttributes = [0, 0, 0, 0],
        Vertices = [new(0, 0, 0), new(1000, 0, 0), new(1000, 0, 1000), new(0, 0, 1000), new(0, 500, 0), new(100, 500, 0), new(100, 500, 100), new(0, 500, 100)],
        Indices = [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7],
    });

    [Fact]
    public void NearestPointPrefersTheSameLevel()
    {
        var nav = TwoFloors();
        Assert.Equal(new Vector3(500, 0, 500), nav.NearestPoint(new Vector3(500, 40, 500)));
        Assert.Equal(new Vector3(100, 500, 50), nav.NearestPoint(new Vector3(160, 520, 50)));   // just off the balcony: back onto it, not down
        var off = nav.NearestPoint(new Vector3(1300, 0, 500))!.Value;                            // beside the map: its edge
        Assert.Equal(1000, off.X, 3);
    }

    [Fact]
    public void ClosestOnTriangleCorners()
    {
        Vector3 a = new(0, 0, 0), b = new(10, 0, 0), c = new(0, 0, 10);
        Assert.Equal(a, NavMeshQuery.ClosestOnTriangle(new(-5, 0, -5), a, b, c));
        Assert.True(Vector3.Distance(new Vector3(2, 0, 2), NavMeshQuery.ClosestOnTriangle(new(2, 7, 2), a, b, c)) < 1e-4f);
    }
}

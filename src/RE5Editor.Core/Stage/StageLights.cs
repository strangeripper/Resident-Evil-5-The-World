using System.Numerics;

namespace RE5Editor.Core.Stage;

/// <summary>Kinds of light in a stage's light links (group names in the scheduler, see docs/FILE_FORMATS.md).</summary>
public enum StageLightKind { Point, Spot, Sun, Sky }

/// <summary>
/// One light read from a light link: point and spot lights have a world position (mPos) and a reach (mStart = full
/// strength until, mEnd = gone at); suns (InfiniteLight) and sky lights (HemiSphereLight) have a direction (mDir).
/// Colours are the game's own (above 1 = brighter than white).
/// </summary>
public sealed record StageLight(StageLightKind Kind, string Name, Vector3 Position, Vector3 Direction, Vector3 Color, Vector3 GroundColor,
                                float Start, float End, float Cone, int Set, string Link)
{
    public string Describe() => Kind switch
    {
        StageLightKind.Point => $"Lamp ({Name}) at {Position.X:0}, {Position.Y:0}, {Position.Z:0}, reach {End:0}",
        StageLightKind.Spot => $"Spotlight ({Name}) at {Position.X:0}, {Position.Y:0}, {Position.Z:0}, reach {End:0}, cone {Cone:0}°",
        StageLightKind.Sun => $"Sun light, direction {Direction.X:0.##}, {Direction.Y:0.##}, {Direction.Z:0.##}",
        _ => "Sky light",
    };
}

/// <summary>Everything the viewport needs to light a map the way its light links describe it (approximation).</summary>
public sealed record StageLightRig(IReadOnlyList<StageLight> Lights, float FogStart, float FogEnd, Vector4 FogColor, Vector3 Ambient)
{
    /// <summary>Lights with a place in the world (lamps and spotlights), one per position.</summary>
    public IEnumerable<StageLight> Placed => Lights.Where(l => l.Kind is StageLightKind.Point or StageLightKind.Spot);

    /// <summary>
    /// Suns and sky light of the first light set that has a sun (the light links hold several sets; which set lights
    /// what in the game is not confirmed, so the first one is used for models without a lightmap).
    /// </summary>
    public IEnumerable<StageLight> MainSet
    {
        get
        {
            var first = Lights.FirstOrDefault(l => l.Kind == StageLightKind.Sun);
            if (first is null) return [];
            return Lights.Where(l => l.Set == first.Set && l.Link == first.Link && l.Kind is StageLightKind.Sun or StageLightKind.Sky);
        }
    }

    /// <summary>
    /// Reads the lights of every light link. A light is a group track (type 02) named PointLight, PointShadowLight,
    /// SpotLight…, InfiniteLight or HemiSphereLight; its values are the one-key tracks that follow it until the next group.
    /// "Root" (type 04) starts a new light set. Lights repeated in several links (same kind and place) are kept once.
    /// </summary>
    public static StageLightRig? From(StageLighting? lighting)
    {
        if (lighting is null) return null;
        var lights = new List<StageLight>();
        var seen = new HashSet<(StageLightKind, int, int, int, int)>();
        Vector3 ambient = Vector3.Zero;
        foreach (var link in lighting.Links)
        {
            var sdl = link.Current;
            var tracks = sdl.Tracks;
            int set = -1;
            for (int i = 0; i < tracks.Count; i++)
            {
                var t = tracks[i];
                if (t.Type == 0x04 && t.Name == "Root") { set++; continue; }
                if (t.Name == StageLighting.AmbientColor && t.Keys == 1 && t.FloatCount == 4 && ambient == Vector3.Zero)
                {
                    var a = sdl.Get(t); ambient = new Vector3(a[0], a[1], a[2]);
                }
                if (t.Type != 0x02) continue;
                StageLightKind? kind = t.Name switch
                {
                    "PointLight" or "PointShadowLight" => StageLightKind.Point,
                    "InfiniteLight" => StageLightKind.Sun,
                    "HemiSphereLight" => StageLightKind.Sky,
                    _ when t.Name.StartsWith("SpotLight", StringComparison.Ordinal) => StageLightKind.Spot,
                    _ => null,
                };
                if (kind is null) continue;
                var v = new Dictionary<string, float[]>();
                for (int j = i + 1; j < tracks.Count && tracks[j].Type is not (0x02 or 0x04 or 0x05); j++)
                    if (tracks[j].Keys == 1 && tracks[j].FloatCount > 0 && tracks[j].ValueOffset > 0 && !v.ContainsKey(tracks[j].Name))
                        v[tracks[j].Name] = sdl.Get(tracks[j]);
                Vector3 V(string n) => v.TryGetValue(n, out var f) && f.Length >= 3 ? new Vector3(f[0], f[1], f[2]) : Vector3.Zero;
                float F(string n, float d) => v.TryGetValue(n, out var f) && f.Length >= 1 ? f[0] : d;
                var color = v.ContainsKey("mColor") ? V("mColor") : new Vector3(F("mIntensity", 1));
                var pos = V("mPos");
                if (kind is StageLightKind.Point or StageLightKind.Spot)
                {
                    if (pos == Vector3.Zero) continue;
                    if (!seen.Add((kind.Value, (int)pos.X, (int)pos.Y, (int)pos.Z, 0))) continue;
                }
                lights.Add(new StageLight(kind.Value, t.Name, pos, V("mDir"), color, V("mRevColor"), F("mStart", 0), F("mEnd", 0), F("mCone", 0),
                                          Math.Max(set, 0), link.Entry?.Path ?? ""));
            }
        }
        var s = lighting.Settings;
        return new StageLightRig(lights, s.FogStart, s.FogEnd, s.FogColor, ambient);
    }
}

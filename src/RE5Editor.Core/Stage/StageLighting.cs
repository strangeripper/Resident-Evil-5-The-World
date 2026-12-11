using System.Numerics;
using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Stage;

/// <summary>
/// What the Lighting &amp; Fog panel edits. Fog values are absolute (applied only when they differ from the map's own);
/// the three brightness values are factors on the map's own colours (1 = unchanged).
/// </summary>
public sealed record LightingSettings(float FogStart, float FogEnd, Vector4 FogColor, float LightScale, float BloomScale, float AmbientScale)
{
    public static readonly LightingSettings Default = new(0, 0, Vector4.Zero, 1, 1, 1);
}

/// <summary>
/// The light link schedulers of a stage (stage\sNNN\light\LightLnk\aNN\*, rScheduler SDL v17, docs/FILE_FORMATS.md).
/// In-game: M18 (fog colour/distance), M18b (thick fog), M18c (light colours scaled) all visible on s400.
/// Each edit is recomputed from the original bytes, so repeated changes never compound.
/// </summary>
public sealed class StageLighting
{
    public sealed class Link
    {
        public required ArcEntry Entry { get; init; }
        public required byte[] Original { get; init; }
        public SchedulerFile Current { get; set; } = null!;
        public bool IsDirty => !Current.Data.AsSpan().SequenceEqual(Original);
    }

    public const string FogStart = "mFogStart", FogEnd = "mFogEnd", FogColor = "mFogColor";
    /// <summary>Light colours: sun (InfiniteLight), sky/ground (HemiSphereLight) and point lights (PLActor) share the name.</summary>
    public const string LightColor = "mColor", BloomColor = "mBloomColor", AmbientColor = "mAmbientColor";

    public List<Link> Links { get; } = [];
    public LightingSettings Original { get; private set; } = LightingSettings.Default;
    public LightingSettings Settings { get; private set; } = LightingSettings.Default;
    public bool IsModified => Links.Any(l => l.IsDirty);

    public static StageLighting? Load(ArcArchive arc, string stageId, List<string> warnings)
    {
        string prefix = $@"stage\{stageId}\light\LightLnk\";
        var sl = new StageLighting();
        foreach (var e in arc.Entries.Where(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                byte[] d = arc.Extract(e);
                sl.Links.Add(new Link { Entry = e, Original = d, Current = new SchedulerFile(d) });
            }
            catch (InvalidDataException ex) { warnings.Add($"{e.Path}: lighting not loaded ({ex.Message})"); }
        }
        if (sl.Links.Count == 0) return null;
        // *_ANIM links (s403, s407) hold animated lights only; read the fog from the first link that has it.
        var first = (sl.Links.FirstOrDefault(l => l.Current.Editable(FogEnd).Any()) ?? sl.Links[0]).Current;
        float F(string n) => first.Editable(n).Select(t => first.Get(t)[0]).FirstOrDefault();
        var fc = first.Editable(FogColor).Select(t => first.Get(t)).FirstOrDefault() ?? [0, 0, 0, 0];
        sl.Original = sl.Settings = new LightingSettings(F(FogStart), F(FogEnd), new Vector4(fc[0], fc[1], fc[2], fc[3]), 1, 1, 1);
        return sl;
    }

    public void Apply(LightingSettings s)
    {
        if (s.FogEnd < s.FogStart) throw new ArgumentException("Fog must end further away than it starts.");
        if (s.LightScale < 0 || s.BloomScale < 0 || s.AmbientScale < 0) throw new ArgumentException("Brightness can't be negative.");
        foreach (var l in Links)
        {
            var sdl = new SchedulerFile(l.Original);
            if (s.FogStart != Original.FogStart) foreach (var t in sdl.Editable(FogStart)) sdl.Set(t, [s.FogStart]);
            if (s.FogEnd != Original.FogEnd) foreach (var t in sdl.Editable(FogEnd)) sdl.Set(t, [s.FogEnd]);
            if (s.FogColor != Original.FogColor)
                foreach (var t in sdl.Editable(FogColor)) sdl.Set(t, [s.FogColor.X, s.FogColor.Y, s.FogColor.Z, s.FogColor.W]);
            Scale(sdl, LightColor, s.LightScale);
            Scale(sdl, BloomColor, s.BloomScale);
            Scale(sdl, AmbientColor, s.AmbientScale);
            l.Current = sdl;
        }
        Settings = s;
    }

    private static void Scale(SchedulerFile sdl, string name, float f)
    {
        if (f == 1) return;
        foreach (var t in sdl.Editable(name).Where(t => t.FloatCount == 4))
        {
            var v = sdl.Get(t);
            for (int k = 0; k < 3; k++) v[k] *= f;
            sdl.Set(t, v);
        }
    }
}

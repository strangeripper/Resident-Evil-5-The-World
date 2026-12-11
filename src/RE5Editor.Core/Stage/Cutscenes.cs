using System.Numerics;
using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Stage;

/// <summary>One camera shot of a cutscene: where the camera is and what it looks at, first and last frame (world units).</summary>
public sealed record CutsceneShot(int Frames, Vector3 EyeStart, Vector3 TargetStart, Vector3 EyeEnd, Vector3 TargetEnd);

/// <summary>
/// A story cutscene (event archive Image\Archive\event\evNNN_XX.arc, played on stage sNNN). Read from the event camera
/// ("event\sNNN\evXX\cam\cam", type 0x39C52040, magic "LCM"): u16 1, u16 256, then 256 u32 offsets of shot records
/// (0 = unused); each record is u32 frames, u32 0, f32 (2.35, likely aspect), u32 eye offset, u32 target offset, two more
/// u32 offsets; eye and target are one vec3 per frame. Coordinates are the stage's own (they land on the stage's start
/// points and scenery). Verified on ev114_00 (37 shots). The rest of the record is not used.
/// </summary>
public sealed class Cutscene
{
    public const uint CameraType = 0x39C52040;
    public required string Name { get; init; }          // ev114_00
    public required string ArchivePath { get; init; }
    public required IReadOnlyList<CutsceneShot> Shots { get; init; }
    public int Frames => Shots.Sum(s => s.Frames);
    /// <summary>Where the cutscene starts: what the first shot looks at.</summary>
    public Vector3 Start => Shots[0].TargetStart;
    /// <summary>Where it ends: what the last shot looks at on its last frame.</summary>
    public Vector3 End => Shots[^1].TargetEnd;

    public static IReadOnlyList<CutsceneShot> ParseCamera(byte[] d)
    {
        if (d.Length < 8 + 1024 || d[0] != 'L' || d[1] != 'C' || d[2] != 'M') throw new InvalidDataException("Not an LCM event camera.");
        int slots = BitConverter.ToUInt16(d, 6);
        var shots = new List<CutsceneShot>();
        Vector3 V(int o) => new(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4), BitConverter.ToSingle(d, o + 8));
        for (int i = 0; i < slots && 8 + i * 4 + 4 <= d.Length; i++)
        {
            int rec = BitConverter.ToInt32(d, 8 + i * 4);
            if (rec == 0) continue;
            if (rec < 0 || rec + 28 > d.Length) throw new InvalidDataException($"LCM shot {i} outside the file.");
            int n = BitConverter.ToInt32(d, rec), eye = BitConverter.ToInt32(d, rec + 12), tgt = BitConverter.ToInt32(d, rec + 16);
            if (n <= 0 || eye < 0 || tgt < 0 || eye + n * 12 > d.Length || tgt + n * 12 > d.Length) throw new InvalidDataException($"LCM shot {i} data out of range.");
            shots.Add(new CutsceneShot(n, V(eye), V(tgt), V(eye + (n - 1) * 12), V(tgt + (n - 1) * 12)));
        }
        if (shots.Count == 0) throw new InvalidDataException("LCM camera has no shots.");
        return shots;
    }

    /// <summary>Every cutscene of a stage, from the game's event folder (next to the stage archives). Unreadable ones are skipped.</summary>
    public static List<Cutscene> ForStage(string archiveDir, string stageId, List<string>? problems = null)
    {
        var list = new List<Cutscene>();
        string dir = Path.Combine(archiveDir, "event");
        if (!Directory.Exists(dir)) return list;
        foreach (var f in Directory.GetFiles(dir, $"ev{stageId[1..]}_*.arc").Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var arc = ArcArchive.Open(f);
                var cam = arc.Entries.FirstOrDefault(e => e.TypeHash == CameraType && e.Path.EndsWith(@"\cam\cam", StringComparison.OrdinalIgnoreCase));
                if (cam is null) { problems?.Add($"{Path.GetFileName(f)}: no camera"); continue; }
                list.Add(new Cutscene { Name = Path.GetFileNameWithoutExtension(f), ArchivePath = f, Shots = ParseCamera(arc.Extract(cam)) });
            }
            catch (Exception ex) when (ex is InvalidDataException or ArcFormatException or IOException) { problems?.Add($"{Path.GetFileName(f)}: {ex.Message}"); }
        }
        return list;
    }
}

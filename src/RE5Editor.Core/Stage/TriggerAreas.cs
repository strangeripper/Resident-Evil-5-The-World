using System.Buffers.Binary;
using System.Numerics;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

/// <summary>
/// A scenario trigger area from a stage's area tables (resource type 0x65B275E5: s4xx_fsm, s4xx_sce, s4xx_noitem):
/// a four-corner box with a floor height and a height, a task type, and the FSM names it starts.
/// Layout read from the XFS schema (field names Param/Shape/Arg, Box.mSetPos0..3, Box.mPosY, Box.mHeight, mTaskType,
/// mFSMName). Meaning, inferred: in every Mercenaries stage the *_fsm table holds task type 6 boxes naming the
/// EmSetArea FSMs, i.e. the area in which each spawn group set runs. Confirmed in game (M7, 2026-12-09).
/// The box is live: <see cref="Shape"/> is the object inside <see cref="Resource"/>, so edits are written on build.
/// Id = "{entry path}#{index}", stable across sessions.
/// </summary>
public sealed class TriggerArea
{
    public const int TaskStartFsm = 6;
    internal static readonly string[] BoxFields = ["Box.mSetPos0", "Box.mSetPos1", "Box.mSetPos2", "Box.mSetPos3", "Box.mPosY", "Box.mHeight"];
    public static IReadOnlyList<string> BoxFieldNames => BoxFields;

    public required string Id { get; init; }
    public required string EntryPath { get; init; }
    public required string Variant { get; init; }
    public required string Table { get; init; }
    public required int Index { get; init; }
    public required int TaskType { get; init; }
    public required IReadOnlyList<string> Fsms { get; init; }
    public LayoutResource? Resource { get; init; }
    public required XfsObject Shape { get; init; }
    public required IReadOnlyDictionary<string, byte[]> OriginalValues { get; init; }

    public string Label => Fsms.Count > 0 ? string.Join(", ", Fsms) : $"{Table} #{Index} (task {TaskType})";

    /// <summary>Editable only when the box is complete and the area belongs to a stage document (not a scan).</summary>
    public bool IsEditable => Resource is not null && BoxFields.All(f => Shape.Field(f) is { Values: [byte[]] });

    public Vector3[] Corners => Enumerable.Range(0, 4).Select(i => Vec(Shape, BoxFields[i]) ?? Vector3.Zero).ToArray();
    public float FloorY => Shape.GetFloat("Box.mPosY") ?? Corners[0].Y;
    public float Height => Shape.GetFloat("Box.mHeight") ?? 0;

    public Vector2 Min => new(Corners.Min(c => c.X), Corners.Min(c => c.Z));
    public Vector2 Max => new(Corners.Max(c => c.X), Corners.Max(c => c.Z));
    public Vector2 Center => (Min + Max) / 2;
    public Vector2 Size => Max - Min;

    public IEnumerable<string> ChangedFields => OriginalValues
        .Where(kv => Shape.Field(kv.Key)?.Values is not [byte[] b] || !b.AsSpan().SequenceEqual(kv.Value)).Select(kv => kv.Key);
    public bool IsModified => ChangedFields.Any();

    /// <summary>True when the point is inside the box (corners as a convex quad in x/z, plus the height range).</summary>
    public bool Contains(Vector3 p) => Inside(p, Corners, FloorY, Height);

    /// <summary><see cref="Contains"/> against the box as it was in the game data.</summary>
    public bool ContainsOriginal(Vector3 p)
    {
        Vector3 V(string f) => OriginalValues.TryGetValue(f, out var b) && b.Length >= 12
            ? new(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8)) : Vector3.Zero;
        float F(string f) => OriginalValues.TryGetValue(f, out var b) && b.Length >= 4 ? BitConverter.ToSingle(b, 0) : 0;
        return Inside(p, [V(BoxFields[0]), V(BoxFields[1]), V(BoxFields[2]), V(BoxFields[3])], F("Box.mPosY"), F("Box.mHeight"));
    }

    private static bool Inside(Vector3 p, Vector3[] c, float floorY, float height)
    {
        if (p.Y < floorY || p.Y > floorY + height) return false;
        float sign = 0;
        for (int i = 0; i < 4; i++)
        {
            var a = c[i]; var b = c[(i + 1) % 4];
            float cross = (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);
            if (cross == 0) continue;
            if (sign == 0) sign = MathF.Sign(cross);
            else if (MathF.Sign(cross) != sign) return false;
        }
        return true;
    }

    internal static Vector3? Vec(XfsObject o, string name)
    {
        if (o.GetVector3(name) is { } v) return v;
        if (o.Field(name) is { Values: [byte[] b] } && b.Length >= 12)
            return new Vector3(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8));
        return null;
    }

    public byte[] Raw(string field) => ((byte[])Shape.Require(field).Values[0]!).ToArray();
    internal void SetRaw(string field, byte[] v) { var f = Shape.Require(field); f.Values.Clear(); f.Values.Add(v.ToArray()); }
}

public static class TriggerAreas
{
    public const uint AreaTableType = 0x65B275E5;

    /// <summary>Read-only scan of an archive (CLI / analysis). Use <see cref="StageDocument.TriggerAreas"/> for editing.</summary>
    public static List<TriggerArea> FromArchive(ArcArchive arc)
    {
        var result = new List<TriggerArea>();
        foreach (var e in arc.Entries.Where(e => e.TypeHash == AreaTableType))
        {
            byte[] data;
            try { data = arc.Extract(e); } catch (InvalidDataException) { continue; }
            if (!XfsDocument.IsXfs(data)) continue;
            try { result.AddRange(Read(e.Path, XfsDocument.Parse(data), null)); } catch (XfsFormatException) { }
        }
        return result;
    }

    /// <summary>Areas of one area-table resource; <paramref name="res"/> makes them editable.</summary>
    internal static IEnumerable<TriggerArea> Read(string path, XfsDocument doc, LayoutResource? res)
    {
        var parts = path.Split('\\');
        if (parts.Length < 5 || !parts[2].Equals("soft", StringComparison.OrdinalIgnoreCase)) yield break;
        int i = 0;
        foreach (var o in doc.Root.Descendants().Where(o => o.Field("Param") is not null && o.Field("Shape") is not null))
        {
            int index = i++;
            var p = o.Children("Param").FirstOrDefault();
            var s = o.Children("Shape").FirstOrDefault();
            if (p is null || s is null || Enumerable.Range(0, 4).Any(c => TriggerArea.Vec(s, $"Box.mSetPos{c}") is null)) continue;
            var fsms = o.Children("Arg").SelectMany(a => a.Descendants()).Select(d => d.GetString("mFSMName"))
                        .Where(n => !string.IsNullOrEmpty(n)).Select(n => n!).Distinct().ToList();
            var orig = TriggerArea.BoxFields.Select(f => s.Field(f)).Where(f => f is { Values: [byte[]] })
                                            .ToDictionary(f => f!.Def.Name, f => ((byte[])f!.Values[0]!).ToArray());
            yield return new TriggerArea
            {
                Id = $"{path}#{index}", EntryPath = path, Variant = parts[3], Table = parts[^1], Index = index,
                TaskType = (int)(p.GetInteger("mTaskType") ?? -1), Fsms = fsms, Resource = res, Shape = s, OriginalValues = orig,
            };
        }
    }
}

/// <summary>
/// Moves / resizes one trigger area: new centre (x, z), size (x, z), floor and height. The four corners are mapped from
/// the old bounding rectangle to the new one, so the box keeps its shape; corner w and every other field are preserved.
/// </summary>
public sealed class SetAreaBoxCommand : IEditCommand
{
    private readonly TriggerArea _area;
    private readonly Dictionary<string, byte[]> _before, _after;

    public SetAreaBoxCommand(TriggerArea area, Vector2 center, Vector2 size, float floorY, float height)
    {
        if (!area.IsEditable) throw new ArgumentException("This area cannot be edited.");
        if (size.X < 50 || size.Y < 50 || size.X > 100000 || size.Y > 100000) throw new ArgumentException("Width and depth must be between 50 and 100000 units.");
        if (height < 10 || height > 100000) throw new ArgumentException("Height must be between 10 and 100000 units.");
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(floorY)) throw new ArgumentException("Invalid number.");
        _area = area;
        _before = TriggerArea.BoxFields.ToDictionary(f => f, area.Raw);
        _after = _before.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        Vector2 min = area.Min, oldSize = area.Size, newMin = center - size / 2;
        for (int i = 0; i < 4; i++)
        {
            var c = area.Corners[i];
            float tx = oldSize.X == 0 ? 0.5f : (c.X - min.X) / oldSize.X, tz = oldSize.Y == 0 ? 0.5f : (c.Z - min.Y) / oldSize.Y;
            var b = _after[TriggerArea.BoxFields[i]];
            BinaryPrimitives.WriteSingleLittleEndian(b, newMin.X + tx * size.X);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4), floorY);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(8), newMin.Y + tz * size.Y);
        }
        BinaryPrimitives.WriteSingleLittleEndian(_after["Box.mPosY"], floorY);
        BinaryPrimitives.WriteSingleLittleEndian(_after["Box.mHeight"], height);
        Description = $"Change area {area.Label}";
    }

    public string Description { get; }
    public void Do() { foreach (var kv in _after) _area.SetRaw(kv.Key, kv.Value); }
    public void Undo() { foreach (var kv in _before) _area.SetRaw(kv.Key, kv.Value); }
}

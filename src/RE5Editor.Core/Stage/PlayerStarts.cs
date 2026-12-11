using System.Numerics;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

/// <summary>
/// Player start positions of one stage. They live outside the stage archive, in CoreResource.arc (same folder):
/// resource type 0x671F21DA, path "stage\sNNN\soft\sNNN"; root → InfoList → mpArray of entries {Pos (vec4), Ang
/// (f32, radians), OfsPos (vec4, partner offset), OfsAng}. Mercenaries maps have 8 entries, campaign stages 2.
/// Confirmed in game (M11, 2026-12-09): moving the s400 entries moved where the player starts. Which entry is used
/// for which start is unknown.
/// </summary>
public sealed class PlayerStartSet
{
    public const uint TypeHash = 0x671F21DA;
    public const string ArchiveName = "CoreResource.arc";

    public required string ArchivePath { get; init; }
    public required string ArchiveSha256 { get; init; }
    public required ArcArchive Archive { get; init; }
    public required ArcEntry Entry { get; init; }
    public required XfsDocument Document { get; init; }
    public required byte[] OriginalBytes { get; init; }
    public List<PlayerStart> Starts { get; } = [];

    public bool IsModified => Starts.Any(s => s.IsModified);
    public byte[] Serialize() => Document.Serialize();

    public static string EntryPath(string stageId) => $@"stage\{stageId}\soft\{stageId}";

    /// <summary>Loads the start set for a stage, or null when the archive has none for it.</summary>
    public static PlayerStartSet? Load(string coreArchivePath, string stageId)
    {
        byte[] bytes = File.ReadAllBytes(coreArchivePath);
        var arc = ArcArchive.Parse(bytes);
        var entry = arc.Entries.FirstOrDefault(e => e.TypeHash == TypeHash && e.Path.Equals(EntryPath(stageId), StringComparison.OrdinalIgnoreCase));
        if (entry is null) return null;
        var data = arc.Extract(entry);
        var doc = XfsDocument.Parse(data);
        if (!doc.Serialize().AsSpan().SequenceEqual(data))
            throw new InvalidDataException($"{entry.Path} in {ArchiveName} does not re-serialize byte-identically; start positions are read-only.");
        var set = new PlayerStartSet
        {
            ArchivePath = coreArchivePath, ArchiveSha256 = Integrity.ArcIntegrity.Sha256Hex(bytes),
            Archive = arc, Entry = entry, Document = doc, OriginalBytes = data,
        };
        int i = 0;
        foreach (var o in doc.Root.Descendants().Where(o => o.Field("Pos") is { Values: [byte[] { Length: >= 12 }] } && o.Field("Ang") is not null))
            set.Starts.Add(new PlayerStart(set, i++, o));
        return set;
    }
}

public sealed class PlayerStart
{
    internal PlayerStart(PlayerStartSet set, int index, XfsObject node)
    {
        Set = set; Index = index; Node = node;
        OriginalPosition = Position; OriginalAngle = Angle;
    }

    public PlayerStartSet Set { get; }
    public int Index { get; }
    public XfsObject Node { get; }
    public string Id => $"{PlayerStartSet.ArchiveName}:{Set.Entry.Path}#{Index}";
    public string Label => $"Start {Index + 1}";
    public Vector3 OriginalPosition { get; }
    public float OriginalAngle { get; }
    public bool IsModified => Position != OriginalPosition || Angle != OriginalAngle;

    public Vector3 Position
    {
        get { var b = (byte[])Node.Require("Pos").Values[0]!; return new(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8)); }
        internal set
        {
            var f = Node.Require("Pos");
            var b = ((byte[])f.Values[0]!).ToArray();
            BitConverter.GetBytes(value.X).CopyTo(b, 0); BitConverter.GetBytes(value.Y).CopyTo(b, 4); BitConverter.GetBytes(value.Z).CopyTo(b, 8);
            f.Values[0] = b;
        }
    }

    /// <summary>Facing, radians (same convention as entity yaw: 0 faces +Z).</summary>
    public float Angle
    {
        get => Node.GetFloat("Ang") ?? 0;
        internal set { var f = Node.Require("Ang"); f.Values[0] = BitConverter.GetBytes(value); }
    }

    /// <summary>Partner position relative to the player (read-only).</summary>
    public Vector3 PartnerOffset =>
        Node.Field("OfsPos") is { Values: [byte[] { Length: >= 12 } b] } ? new(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8)) : Vector3.Zero;
}

/// <summary>Moves/turns one player start. Undoable.</summary>
public sealed class SetPlayerStartCommand : IEditCommand
{
    private readonly PlayerStart _start;
    private readonly Vector3 _pos, _oldPos;
    private readonly float _ang, _oldAng;

    public SetPlayerStartCommand(PlayerStart start, Vector3 position, float angle)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) || !float.IsFinite(angle))
            throw new ArgumentException("Position or angle is not a number.");
        if (Math.Abs(position.X) > 1e6 || Math.Abs(position.Y) > 1e6 || Math.Abs(position.Z) > 1e6)
            throw new ArgumentException("Position is far outside any map.");
        _start = start; _pos = position; _ang = angle; _oldPos = start.Position; _oldAng = start.Angle;
        Description = $"Move player {start.Label}";
    }

    public string Description { get; }
    public void Do() { _start.Position = _pos; _start.Angle = _ang; }
    public void Undo() { _start.Position = _oldPos; _start.Angle = _oldAng; }
}

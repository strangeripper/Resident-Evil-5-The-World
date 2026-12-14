using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace RE5Editor.Core.Xfs;

public sealed class XfsFormatException(string message) : Exception(message);

/// <summary>MT Framework property type codes, as observed in RE5 XFS schemas.</summary>
public enum XfsType : byte
{
    Class = 0x01, ClassRef = 0x02, Bool = 0x03, U8 = 0x04, U16 = 0x05, U32 = 0x06, U64 = 0x07,
    S8 = 0x08, S16 = 0x09, S32 = 0x0A, S64 = 0x0B, F32 = 0x0C, F64 = 0x0D, String = 0x0E,
    Color = 0x0F, Point = 0x10, Size = 0x11, Rect = 0x12, Matrix = 0x13, Vector3 = 0x14,
    Vector4 = 0x15, Quaternion = 0x16, Resource = 0x3A,
}

public sealed record XfsPropertyDef(string Name, XfsType Type, byte Attr, ushort Size);

public sealed record XfsClassDef(uint Hash, uint RawCount, IReadOnlyList<XfsPropertyDef> Properties)
{
    public int IndexOf(string name)
    {
        for (int i = 0; i < Properties.Count; i++)
            if (Properties[i].Name == name) return i;
        return -1;
    }
}

/// <summary>Value of a <see cref="XfsType.Resource"/> property: a presence byte and, when present, class and path strings.</summary>
public sealed record XfsResourceRef(byte Flag, byte[]? ClassName, byte[]? Path)
{
    public override string ToString() => Flag == 0 ? "(none)" :
        $"{Encoding.Latin1.GetString(ClassName!)}:{Encoding.Latin1.GetString(Path!)}";
}

/// <summary>
/// A reference to an object serialized earlier in the same document (tag with low bit clear:
/// (classIndex &lt;&lt; 1), instance number). Observed in sprite-layout resources (mpParent).
/// </summary>
public sealed class XfsBackReference(int classIndex, int sourceInstance)
{
    public int ClassIndex { get; } = classIndex;
    public int SourceInstance { get; } = sourceInstance;
    public XfsObject? Target { get; internal set; }
}

/// <summary>One serialized property: always an element count followed by that many values.</summary>
public sealed class XfsField
{
    public XfsPropertyDef Def { get; }
    /// <summary>Values: byte[] for fixed-size scalars/vectors/strings, <see cref="XfsObject"/>? for class references, <see cref="XfsResourceRef"/>.</summary>
    public List<object?> Values { get; }

    public XfsField(XfsPropertyDef def, List<object?> values) { Def = def; Values = values; }

    public XfsField Clone() => new(Def, Values.Select(CloneValue).ToList());

    public static object? CloneValue(object? v) => v switch
    {
        byte[] b => b.ToArray(),
        XfsObject o => o.DeepClone(),
        _ => v,
    };
}

public sealed class XfsObject
{
    public int ClassIndex { get; }
    public XfsClassDef Class { get; }
    public List<XfsField> Fields { get; }
    /// <summary>Byte offset of this object in the file it was read from (-1 for new objects).</summary>
    public int SourceOffset { get; internal set; } = -1;
    /// <summary>Instance number as stored in the file (pre-order index). Recomputed on write.</summary>
    public int SourceInstance { get; internal set; } = -1;

    public XfsObject(int classIndex, XfsClassDef cls, List<XfsField> fields)
    {
        ClassIndex = classIndex; Class = cls; Fields = fields;
    }

    public XfsObject DeepClone() => new(ClassIndex, Class, Fields.Select(f => f.Clone()).ToList());

    public XfsField? Field(string name)
    {
        foreach (var f in Fields) if (f.Def.Name == name) return f;
        return null;
    }

    public XfsField Require(string name) =>
        Field(name) ?? throw new XfsFormatException($"Property {name} not present on class 0x{Class.Hash:X8}.");

    public string? GetString(string name) =>
        Field(name) is { Values: [byte[] b] } f && f.Def.Type == XfsType.String ? Encoding.Latin1.GetString(b) : null;

    public void SetString(string name, string value)
    {
        var f = Require(name);
        if (f.Def.Type != XfsType.String) throw new XfsFormatException($"{name} is not a string.");
        f.Values.Clear(); f.Values.Add(Encoding.Latin1.GetBytes(value));
    }

    public Vector3? GetVector3(string name)
    {
        if (Field(name) is not { Values: [byte[] b] } f || f.Def.Type != XfsType.Vector3) return null;
        return new Vector3(BinaryPrimitives.ReadSingleLittleEndian(b),
                           BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(4)),
                           BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(8)));
    }

    /// <summary>Sets x,y,z; the fourth (padding) float is preserved.</summary>
    public void SetVector3(string name, Vector3 v)
    {
        var f = Require(name);
        if (f.Def.Type != XfsType.Vector3 || f.Values is not [byte[] b])
            throw new XfsFormatException($"{name} is not a single vector3.");
        BinaryPrimitives.WriteSingleLittleEndian(b, v.X);
        BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4), v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(8), v.Z);
    }

    public long? GetInteger(string name)
    {
        if (Field(name) is not { Values: [byte[] b] } f) return null;
        return f.Def.Type switch
        {
            XfsType.Bool or XfsType.U8 => b[0],
            XfsType.S8 => (sbyte)b[0],
            XfsType.U16 => BinaryPrimitives.ReadUInt16LittleEndian(b),
            XfsType.S16 => BinaryPrimitives.ReadInt16LittleEndian(b),
            XfsType.U32 => BinaryPrimitives.ReadUInt32LittleEndian(b),
            XfsType.S32 => BinaryPrimitives.ReadInt32LittleEndian(b),
            XfsType.U64 => (long)BinaryPrimitives.ReadUInt64LittleEndian(b),
            XfsType.S64 => BinaryPrimitives.ReadInt64LittleEndian(b),
            _ => null,
        };
    }

    public void SetInteger(string name, long value)
    {
        var f = Require(name);
        if (f.Values is not [byte[] b]) throw new XfsFormatException($"{name} is not a scalar.");
        switch (f.Def.Type)
        {
            case XfsType.Bool: case XfsType.U8: case XfsType.S8: b[0] = (byte)value; break;
            case XfsType.U16: case XfsType.S16: BinaryPrimitives.WriteInt16LittleEndian(b, (short)value); break;
            case XfsType.U32: case XfsType.S32: BinaryPrimitives.WriteInt32LittleEndian(b, (int)value); break;
            case XfsType.U64: case XfsType.S64: BinaryPrimitives.WriteInt64LittleEndian(b, value); break;
            default: throw new XfsFormatException($"{name} is not an integer.");
        }
    }

    public float? GetFloat(string name) =>
        Field(name) is { Values: [byte[] b] } f && f.Def.Type == XfsType.F32 ? BinaryPrimitives.ReadSingleLittleEndian(b) : null;

    public IEnumerable<XfsObject> Children(string name) =>
        Field(name)?.Values.OfType<XfsObject>() ?? [];

    /// <summary>Pre-order traversal of this object and all non-null descendants.</summary>
    public IEnumerable<XfsObject> Descendants()
    {
        yield return this;
        foreach (var f in Fields)
            if (f.Def.Type is XfsType.Class or XfsType.ClassRef)
                foreach (var v in f.Values)
                    if (v is XfsObject o)
                        foreach (var d in o.Descendants()) yield return d;
    }
}

/// <summary>
/// A decoded XFS document. The schema block (header, class table and string pool) is kept verbatim;
/// the object tree is fully decoded and re-serialized. Verified byte-identical round trip on RE5 data.
/// </summary>
public sealed class XfsDocument
{
    public ushort Version { get; }
    public ushort Kind { get; }
    public IReadOnlyList<XfsClassDef> Classes => _classes;
    public XfsObject Root { get; set; }
    private readonly byte[] _schemaBlock;
    private readonly List<XfsClassDef> _classes;
    private readonly int _fileClassCount;

    private XfsDocument(ushort version, ushort kind, List<XfsClassDef> classes, byte[] schema, XfsObject root)
    {
        Version = version; Kind = kind; _classes = classes; _fileClassCount = classes.Count; _schemaBlock = schema; Root = root;
    }

    /// <summary>
    /// Index of a class in this file's class table, appending <paramref name="def"/> when the file does not have it (a new
    /// kind of record). Appended classes are written after the file's own; the schema block is then generated by
    /// <see cref="BuildSchema"/>, whose layout matches all 5,111 XFS files of the game (xfs-schema-check). Appended classes no
    /// object uses (e.g. after undo) are left out when writing.
    /// </summary>
    public int AddClass(XfsClassDef def)
    {
        int i = _classes.FindIndex(c => c.Hash == def.Hash);
        if (i >= 0) return i;
        // Classes holding objects are fine (2026-12-14): a property definition names no class (BuildSchema writes name, type,
        // attribute and size, matching every game file), and each nested object stores its own class index in the data, which
        // the caller sets to this file's index (StageDocument.Rehome adds the nested classes too).
        _classes.Add(def);
        return _classes.Count - 1;
    }

    public static bool IsXfs(ReadOnlySpan<byte> data) => data.Length >= 4 && data[..4].SequenceEqual("XFS\0"u8);

    public XfsClassDef? FindClass(uint hash) => Classes.FirstOrDefault(c => c.Hash == hash);

    public static XfsDocument Parse(byte[] data)
    {
        if (!IsXfs(data) || data.Length < 0x10) throw new XfsFormatException("Missing XFS\\0 signature.");
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4));
        ushort kind = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6));
        if (version != 6) throw new XfsFormatException($"Unsupported XFS version {version}.");
        uint classCount = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8));
        uint defSize = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(12));
        long dataStart = 0x10L + defSize;
        if (dataStart > data.Length || 0x10L + classCount * 4 > dataStart)
            throw new XfsFormatException("Schema block size is out of range.");

        var classes = new List<XfsClassDef>((int)classCount);
        for (int c = 0; c < classCount; c++)
        {
            int co = 0x10 + (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x10 + c * 4));
            Check(co + 8 <= dataStart, "class definition offset");
            uint hash = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(co));
            uint raw = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(co + 4));
            int n = (int)(raw & 0x7FFF);
            Check(co + 8 + n * 24 <= dataStart, "property table");
            var props = new List<XfsPropertyDef>(n);
            for (int i = 0; i < n; i++)
            {
                int p = co + 8 + i * 24;
                int nameOff = 0x10 + (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(p));
                Check(nameOff < dataStart, "property name offset");
                int end = data.AsSpan(nameOff, (int)dataStart - nameOff).IndexOf((byte)0);
                Check(end >= 0, "property name terminator");
                props.Add(new XfsPropertyDef(Encoding.ASCII.GetString(data, nameOff, end), (XfsType)data[p + 4],
                    data[p + 5], BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p + 6))));
            }
            classes.Add(new XfsClassDef(hash, raw, props));
        }

        var reader = new Reader(data, classes);
        int pos = (int)dataStart;
        var root = reader.ReadObject(ref pos) as XfsObject ?? throw new XfsFormatException("Root object is null.");
        if (pos != data.Length) throw new XfsFormatException($"{data.Length - pos} trailing bytes after root object.");
        reader.ResolveBackReferences();
        return new XfsDocument(version, kind, classes, data[..(int)dataStart], root);
    }

    /// <summary>The schema block as stored in the file (header, class offsets, class table, string pool).</summary>
    public ReadOnlySpan<byte> SchemaBlock => _schemaBlock;

    /// <summary>
    /// Writes a schema block from class definitions: header, offsets, classes in order, then property names, each name once in
    /// order of first use. Research (2026-12-11): used to check whether the game's schema layout can be regenerated exactly,
    /// the first step towards adding a class (a new kind of record) to a file.
    /// </summary>
    public static byte[] BuildSchema(ushort version, ushort kind, IReadOnlyList<XfsClassDef> classes, int align = 1)
    {
        var names = new List<string>(); var nameAt = new Dictionary<string, int>(StringComparer.Ordinal);
        int classBytes = classes.Sum(c => 8 + c.Properties.Count * 24);
        int tableStart = classes.Count * 4;
        int poolStart = tableStart + classBytes;
        int pool = 0;
        foreach (var p in classes.SelectMany(c => c.Properties))
            if (!nameAt.ContainsKey(p.Name)) { nameAt[p.Name] = poolStart + pool; names.Add(p.Name); pool += Encoding.ASCII.GetByteCount(p.Name) + 1; }
        int defSize = poolStart + pool;
        defSize = (defSize + align - 1) / align * align;
        var b = new byte[0x10 + defSize];
        "XFS\0"u8.CopyTo(b);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(4), version);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(6), kind);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(8), (uint)classes.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(12), (uint)defSize);
        int at = tableStart;
        for (int i = 0; i < classes.Count; i++)
        {
            var c = classes[i];
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(0x10 + i * 4), (uint)at);
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(0x10 + at), c.Hash);
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(0x10 + at + 4), c.RawCount);
            for (int k = 0; k < c.Properties.Count; k++)
            {
                var p = c.Properties[k]; int q = 0x10 + at + 8 + k * 24;
                BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(q), (uint)nameAt[p.Name]);
                b[q + 4] = (byte)p.Type; b[q + 5] = p.Attr;
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(q + 6), p.Size);
            }
            at += 8 + c.Properties.Count * 24;
        }
        foreach (var n in names) { Encoding.ASCII.GetBytes(n).CopyTo(b, 0x10 + nameAt[n]); }
        return b;
    }

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new XfsFormatException($"Invalid XFS {what}.");
    }

    public byte[] Serialize()
    {
        using var ms = new MemoryStream();
        int keep = _fileClassCount;
        if (_classes.Count > _fileClassCount)
        {
            var used = Root.Descendants().Select(o => o.ClassIndex).ToHashSet();
            for (int i = _classes.Count - 1; i >= _fileClassCount; i--) if (used.Contains(i)) { keep = i + 1; break; }
        }
        ms.Write(keep == _fileClassCount ? _schemaBlock : BuildSchema(Version, Kind, _classes.Take(keep).ToList()));
        var numbers = new Dictionary<XfsObject, int>(ReferenceEqualityComparer.Instance);
        foreach (var o in Root.Descendants()) numbers[o] = numbers.Count;
        if (numbers.Count > ushort.MaxValue + 1) throw new XfsFormatException("Too many objects for 16-bit instance numbers.");
        WriteObject(ms, Root, numbers);
        return ms.ToArray();
    }

    private static void WriteObject(MemoryStream ms, object? value, Dictionary<XfsObject, int> numbers)
    {
        Span<byte> hdr = stackalloc byte[8];
        if (value is null)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(hdr, 0xFFFE);
            BinaryPrimitives.WriteUInt16LittleEndian(hdr[2..], 0);
            ms.Write(hdr[..4]);
            return;
        }
        if (value is XfsBackReference br)
        {
            if (br.Target is null || !numbers.TryGetValue(br.Target, out int target))
                throw new XfsFormatException("Back reference target is not part of the document.");
            BinaryPrimitives.WriteUInt16LittleEndian(hdr, (ushort)(br.Target.ClassIndex << 1));
            BinaryPrimitives.WriteUInt16LittleEndian(hdr[2..], (ushort)target);
            ms.Write(hdr[..4]);
            return;
        }
        var obj = (XfsObject)value;
        long start = ms.Position;
        BinaryPrimitives.WriteUInt16LittleEndian(hdr, (ushort)((obj.ClassIndex << 1) | 1));
        BinaryPrimitives.WriteUInt16LittleEndian(hdr[2..], (ushort)numbers[obj]);
        ms.Write(hdr); // size patched below
        Span<byte> u32 = stackalloc byte[4];
        foreach (var f in obj.Fields)
        {
            BinaryPrimitives.WriteInt32LittleEndian(u32, f.Values.Count);
            ms.Write(u32);
            foreach (var v in f.Values)
            {
                switch (f.Def.Type)
                {
                    case XfsType.Class or XfsType.ClassRef:
                        WriteObject(ms, v, numbers);
                        break;
                    case XfsType.String:
                        ms.Write((byte[])v!); ms.WriteByte(0);
                        break;
                    case XfsType.Resource:
                        var r = (XfsResourceRef)v!;
                        ms.WriteByte(r.Flag);
                        if (r.Flag != 0) { ms.Write(r.ClassName!); ms.WriteByte(0); ms.Write(r.Path!); ms.WriteByte(0); }
                        break;
                    default:
                        var b = (byte[])v!;
                        if (b.Length != SizeOf(f.Def))
                            throw new XfsFormatException($"{f.Def.Name}: value has {b.Length} bytes, expected {SizeOf(f.Def)}.");
                        ms.Write(b);
                        break;
                }
            }
        }
        long end = ms.Position;
        ms.Position = start + 4;
        BinaryPrimitives.WriteUInt32LittleEndian(u32, (uint)(end - start - 4));
        ms.Write(u32);
        ms.Position = end;
    }

    /// <summary>
    /// Serialized size of a fixed-size value. Known types use their verified size; other non-variable types
    /// fall back to the schema's declared size, which equals the serialized size for every known fixed type.
    /// Correctness of the fallback is enforced by the byte-exact round-trip scan.
    /// </summary>
    public static int SizeOf(XfsPropertyDef p)
    {
        int n = FixedSize(p.Type);
        return n > 0 ? n : p.Size;
    }

    public static int FixedSize(XfsType t) => t switch
    {
        XfsType.Bool or XfsType.U8 or XfsType.S8 => 1,
        XfsType.U16 or XfsType.S16 => 2,
        XfsType.U32 or XfsType.S32 or XfsType.F32 or XfsType.Color => 4,
        XfsType.U64 or XfsType.S64 or XfsType.F64 or XfsType.Point or XfsType.Size => 8,
        XfsType.Rect or XfsType.Vector3 or XfsType.Vector4 or XfsType.Quaternion => 16,
        XfsType.Matrix => 64,
        _ => -1,
    };

    private sealed class Reader(byte[] d, List<XfsClassDef> classes)
    {
        private int _depth;
        private readonly Dictionary<int, XfsObject> _byInstance = new();
        private readonly List<XfsBackReference> _backRefs = new();

        public void ResolveBackReferences()
        {
            foreach (var r in _backRefs)
            {
                if (!_byInstance.TryGetValue(r.SourceInstance, out var t) || t.ClassIndex != r.ClassIndex)
                    throw new XfsFormatException($"Back reference to instance {r.SourceInstance} cannot be resolved.");
                r.Target = t;
            }
        }

        public object? ReadObject(ref int p)
        {
            Need(p, 4);
            ushort ci = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p));
            ushort inst = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p + 2));
            if (ci == 0xFFFE)
            {
                if (inst != 0) throw new XfsFormatException($"Null reference at 0x{p:X} has nonzero payload.");
                p += 4;
                return null;
            }
            if ((ci & 1) == 0)
            {
                if ((ci >> 1) >= classes.Count) throw new XfsFormatException($"Unexpected object tag 0x{ci:X4} at 0x{p:X}.");
                var br = new XfsBackReference(ci >> 1, inst);
                _backRefs.Add(br);
                p += 4;
                return br;
            }
            int cls = ci >> 1;
            if (cls >= classes.Count) throw new XfsFormatException($"Class index {cls} out of range at 0x{p:X}.");
            if (++_depth > 256) throw new XfsFormatException("Object nesting too deep.");
            Need(p, 8);
            int start = p;
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(p + 4));
            p += 8;
            var def = classes[cls];
            var fields = new List<XfsField>(def.Properties.Count);
            foreach (var prop in def.Properties)
            {
                Need(p, 4);
                int count = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(p));
                p += 4;
                if (count < 0 || count > d.Length) throw new XfsFormatException($"{prop.Name}: bad element count {count} at 0x{p - 4:X}.");
                var values = new List<object?>(Math.Min(count, 4096));
                for (int i = 0; i < count; i++) values.Add(ReadValue(prop, ref p));
                fields.Add(new XfsField(prop, values));
            }
            if (size != p - start - 4)
                throw new XfsFormatException($"Object at 0x{start:X}: declared size {size} does not match decoded {p - start - 4}.");
            _depth--;
            var obj = new XfsObject(cls, def, fields) { SourceOffset = start, SourceInstance = inst };
            if (!_byInstance.TryAdd(inst, obj)) throw new XfsFormatException($"Duplicate instance number {inst}.");
            return obj;
        }

        private object? ReadValue(XfsPropertyDef prop, ref int p)
        {
            switch (prop.Type)
            {
                case XfsType.Class or XfsType.ClassRef:
                    return ReadObject(ref p);
                case XfsType.String:
                    return ReadCString(ref p);
                case XfsType.Resource:
                    Need(p, 1);
                    byte flag = d[p++];
                    if (flag == 0) return new XfsResourceRef(0, null, null);
                    var cn = ReadCString(ref p);
                    var path = ReadCString(ref p);
                    return new XfsResourceRef(flag, cn, path);
                default:
                    int n = SizeOf(prop);
                    if (n <= 0) throw new XfsFormatException($"Unsupported property type 0x{(byte)prop.Type:X2} ({prop.Name}) at 0x{p:X}.");
                    Need(p, n);
                    var b = d.AsSpan(p, n).ToArray();
                    p += n;
                    return b;
            }
        }

        private byte[] ReadCString(ref int p)
        {
            int end = d.AsSpan(p).IndexOf((byte)0);
            if (end < 0) throw new XfsFormatException($"Unterminated string at 0x{p:X}.");
            var s = d.AsSpan(p, end).ToArray();
            p += end + 1;
            return s;
        }

        private void Need(int p, int n)
        {
            if (p < 0 || (long)p + n > d.Length) throw new XfsFormatException($"Unexpected end of data at 0x{p:X}.");
        }
    }
}

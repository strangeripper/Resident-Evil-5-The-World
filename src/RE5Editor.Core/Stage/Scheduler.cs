using System.Text;

namespace RE5Editor.Core.Stage;

/// <summary>
/// rScheduler ("SDL\0", version 17) as used by stage lighting (stage\sNNN\light\LightLnk\aNN\*): a header, 24-byte track
/// records and a string table. Layout read from s400 on the Steam release (2026-12-10, docs/FILE_FORMATS.md):
/// header u32 magic, u16 version, u16 track count, …, u32 string table offset at 0x10; tracks from 0x2C, each
/// u8 type, u8 sub, u16 key count, u32 parent, u32 name offset (string table), u32 0, u32 key data offset, u32 value offset.
/// Types seen: 02/04/05 groups (no keys), 06 int, 07 vector (4 floats), 08 float, 09 bool, 0A pointer, 0B resource, 0E curve (4 floats).
/// The table ends at the first key/value data offset (the count may overshoot by one).
/// Only values of single-key tracks are edited, in place: the file size and every other byte stay the same.
/// </summary>
public sealed class SchedulerFile
{
    public sealed record Track(int Index, byte Type, int Keys, int Parent, string Name, int ValueOffset)
    {
        public int FloatCount => Type switch { 0x08 => 1, 0x07 or 0x0E => 4, _ => 0 };
    }

    public byte[] Data { get; }
    public IReadOnlyList<Track> Tracks { get; }

    public SchedulerFile(byte[] data)
    {
        if (data.Length < 0x2C || Encoding.ASCII.GetString(data, 0, 3) != "SDL") throw new InvalidDataException("Not an SDL scheduler.");
        if (BitConverter.ToUInt16(data, 4) != 17) throw new InvalidDataException($"SDL version {BitConverter.ToUInt16(data, 4)} not supported (17 expected).");
        Data = (byte[])data.Clone();
        int count = BitConverter.ToUInt16(data, 6), strings = BitConverter.ToInt32(data, 0x10);
        if (strings <= 0 || strings >= data.Length || 0x2C + count * 24 > strings) throw new InvalidDataException("SDL header out of range.");
        var list = new List<Track>(count);
        // The count can include one more record than the table holds (s403/s407: the next "record" is already key data),
        // so the table ends where the first key or value data begins.
        int tableEnd = strings;
        for (int i = 0; i < count; i++)
        {
            int o = 0x2C + i * 24;
            if (o + 24 > tableEnd) break;
            int nameOff = BitConverter.ToInt32(data, o + 8);
            int s = strings + nameOff, e = s;
            if (nameOff < 0 || s >= data.Length) throw new InvalidDataException($"SDL track {i}: name outside the file.");
            while (e < data.Length && data[e] != 0) e++;
            foreach (int off in new[] { BitConverter.ToInt32(data, o + 16), BitConverter.ToInt32(data, o + 20) })
                if (off >= 0x2C + 24 && off < tableEnd) tableEnd = off;
            list.Add(new Track(i, data[o], BitConverter.ToUInt16(data, o + 2), BitConverter.ToInt32(data, o + 4),
                               Encoding.ASCII.GetString(data, s, e - s), BitConverter.ToInt32(data, o + 20)));
        }
        Tracks = list;
    }

    /// <summary>Tracks with this name that hold editable floats (one key).</summary>
    public IEnumerable<Track> Editable(string name) =>
        Tracks.Where(t => t.Name == name && t.Keys == 1 && t.FloatCount > 0 && t.ValueOffset > 0 && t.ValueOffset + t.FloatCount * 4 <= Data.Length);

    public float[] Get(Track t) => Enumerable.Range(0, t.FloatCount).Select(k => BitConverter.ToSingle(Data, t.ValueOffset + k * 4)).ToArray();

    public void Set(Track t, IReadOnlyList<float> values)
    {
        if (t.Keys != 1 || t.FloatCount == 0) throw new InvalidOperationException($"{t.Name} is not an editable value.");
        if (values.Count != t.FloatCount) throw new ArgumentException($"{t.Name} takes {t.FloatCount} number(s).");
        for (int k = 0; k < values.Count; k++)
        {
            if (!float.IsFinite(values[k])) throw new ArgumentException($"{t.Name}: not a number.");
            BitConverter.TryWriteBytes(Data.AsSpan(t.ValueOffset + k * 4), values[k]);
        }
    }
}

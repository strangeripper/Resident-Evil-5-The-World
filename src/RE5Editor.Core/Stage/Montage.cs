using System.Buffers.Binary;

namespace RE5Editor.Core.Stage;

/// <summary>
/// A character's skins ("montages"): resource type 0x4E2FEF36, magic "MTG\0", stored next to the model with the same path
/// (e.g. pawn\em\em14\model\em1400). Layout, verified locally on every MTG in the uEm*.arc archives (docs/FILE_FORMATS.md):
/// u32 magic, u32 version (2), u32 groupCount, u32 montageCount, u32 (24), u32 montageOffset; then groupCount × 8 bytes
/// {u16 mesh group, u16 slot, u32 choice mask}; then montageCount × 20 bytes {u8 choice per slot [16], f32 weight}.
/// A mesh group is drawn in a montage when bit (choice of its slot) of its mask is set; groups not listed are always drawn.
/// A placed enemy's set-info field mMontageNo selects the montage (0xFFFFFFFF on most records: assumed random by weight).
/// </summary>
public sealed class MontageTable
{
    public const uint TypeHash = 0x4E2FEF36;
    public sealed record GroupRule(int Group, int Slot, uint Mask);
    /// <param name="Value">The f32 after the choices (0.99–1.04 on em1000); meaning unknown (weight or scale).</param>
    public sealed record Skin(int Index, byte[] Choices, float Value)
    {
        /// <summary>Every used slot set to 0x1F (em1000 skins 25–28): an unused entry that shows no parts.</summary>
        public bool IsBlank(IEnumerable<int> slots) => slots.All(sl => Choices[sl] == 0x1F);
    }

    public IReadOnlyList<GroupRule> Groups { get; private init; } = [];
    public IReadOnlyList<Skin> Skins { get; private init; } = [];

    public static MontageTable Parse(byte[] d)
    {
        if (d.Length < 24 || !d.AsSpan(0, 4).SequenceEqual("MTG\0"u8)) throw new InvalidDataException("Not an MTG file.");
        uint ver = U32(d, 4), groups = U32(d, 8), count = U32(d, 12), off = U32(d, 20);
        if (ver != 2) throw new InvalidDataException($"MTG version {ver} is not supported.");
        if (24 + groups * 8 > off || off + count * 20 != d.Length) throw new InvalidDataException("MTG sizes do not add up.");
        var g = new List<GroupRule>();
        for (int i = 0; i < groups; i++)
        {
            int o = 24 + i * 8;
            int slot = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o + 2));
            if (slot >= 16) throw new InvalidDataException($"MTG slot {slot} out of range.");
            g.Add(new(BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o)), slot, U32(d, o + 4)));
        }
        var m = new List<Skin>();
        for (int i = 0; i < count; i++)
        {
            int o = (int)off + i * 20;
            m.Add(new(i, d.AsSpan(o, 16).ToArray(), BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 16))));
        }
        return new MontageTable { Groups = g, Skins = m };
    }

    /// <summary>Whether mesh group <paramref name="group"/> is drawn in skin <paramref name="skin"/>.</summary>
    public bool Shows(int skin, int group)
    {
        if (skin < 0 || skin >= Skins.Count) return true;
        var rules = Groups.Where(r => r.Group == group).ToList();
        if (rules.Count == 0) return true;
        var c = Skins[skin].Choices;
        return rules.Any(r => c[r.Slot] < 32 && ((r.Mask >> c[r.Slot]) & 1) != 0);
    }

    public IEnumerable<int> UsedSlots => Groups.Select(g => g.Slot).Distinct();
    /// <summary>Skins that show something (excludes blank placeholder entries).</summary>
    public IEnumerable<Skin> UsableSkins => Skins.Where(k => !k.IsBlank(UsedSlots) || !UsedSlots.Any());

    private static uint U32(byte[] d, int o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o));
}

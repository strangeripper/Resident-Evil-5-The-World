using System.Buffers.Binary;
using System.Globalization;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Editing;

/// <summary>What is known about a set-info field, and how sure we are.</summary>
public sealed record FieldInfo(string Name, string Label, string Evidence, bool Verified);

public static class FieldCatalog
{
    private static readonly Dictionary<string, FieldInfo> Known = new(StringComparer.Ordinal)
    {
        ["mLife"] = new("mLife", "Health",
            "Per-type values in game data (uEm10 800, uEm21 1400, uEm62 1); the RE5 randomizer edits it as enemy health. Verified in game (M15: health 1 = dies from one shot).", true),
        ["mPosition"] = new("mPosition", "Position", "Verified in game (M2).", true),
        ["mMontageNo"] = new("mMontageNo", "Skin (0 = first; 4294967295 = game picks)",
            "Index into the enemy's MTG skin table (docs/FILE_FORMATS.md); verified in the model data, in-game test M13 pending. Easier: Entities → Enemy Catalogue.", false),
        ["mAngle"] = new("mAngle", "Rotation (radians, y = yaw)", "Values decoded; facing not yet confirmed in game.", false),
    };

    public static FieldInfo? Describe(string field) => Known.GetValueOrDefault(field);

    /// <summary>
    /// Time bonus objects (uOm0100, cSetInfoInsModel, hourglass model sunadokei_360): mLife holds the bonus.
    /// Evidence: the 74 uOm0100 records on s400–s407 use only 30, 60 or 90, the three Mercenaries time bonus sizes;
    /// every other placed object uses 0. Confirmed in game (M6).
    /// </summary>
    public static readonly FieldInfo TimeBonus = new("mLife", "Time bonus (seconds)",
        "uOm0100 records use only 30, 60 or 90 (all other objects 0). Confirmed in game (M6, 2026-12-09): copies set to 90 gave their value.", true);

    /// <summary>Field description that depends on what is placed (mLife is health for enemies, seconds for time bonuses).</summary>
    public static FieldInfo? Describe(string field, string? unitClass) =>
        field == "mLife" && string.Equals(unitClass, "uOm0100", StringComparison.OrdinalIgnoreCase) ? TimeBonus
        : field == "mLife" && unitClass is not null && !unitClass.StartsWith("uEm", StringComparison.OrdinalIgnoreCase) ? null
        : Describe(field);

    public static bool IsScalar(XfsType t) => t is XfsType.Bool or XfsType.U8 or XfsType.U16 or XfsType.U32 or XfsType.U64
        or XfsType.S8 or XfsType.S16 or XfsType.S32 or XfsType.S64 or XfsType.F32 or XfsType.F64;

    /// <summary>Fields with their own editors or meaning that must not be typed over generically.</summary>
    public static bool IsEditableGenerically(XfsPropertyDef def) =>
        IsScalar(def.Type) && def.Name is not ("mParentNo" or "mOrder");

    public static string Format(XfsType t, byte[] b)
    {
        var ci = CultureInfo.InvariantCulture;
        return t switch
        {
            XfsType.Bool => b[0] != 0 ? "true" : "false",
            XfsType.U8 => b[0].ToString(ci),
            XfsType.S8 => ((sbyte)b[0]).ToString(ci),
            XfsType.U16 => BinaryPrimitives.ReadUInt16LittleEndian(b).ToString(ci),
            XfsType.S16 => BinaryPrimitives.ReadInt16LittleEndian(b).ToString(ci),
            XfsType.U32 => BinaryPrimitives.ReadUInt32LittleEndian(b).ToString(ci),
            XfsType.S32 => BinaryPrimitives.ReadInt32LittleEndian(b).ToString(ci),
            XfsType.U64 => BinaryPrimitives.ReadUInt64LittleEndian(b).ToString(ci),
            XfsType.S64 => BinaryPrimitives.ReadInt64LittleEndian(b).ToString(ci),
            XfsType.F32 => BinaryPrimitives.ReadSingleLittleEndian(b).ToString("G7", ci),
            XfsType.F64 => BinaryPrimitives.ReadDoubleLittleEndian(b).ToString("G15", ci),
            _ => Convert.ToHexString(b),
        };
    }

    /// <summary>Parses text into the field's binary form; returns an error message instead of throwing.</summary>
    public static byte[]? Parse(XfsType t, string text, out string? error)
    {
        error = null;
        var ci = CultureInfo.InvariantCulture;
        var s = text.Trim();
        try
        {
            switch (t)
            {
                case XfsType.Bool:
                    if (s is "1" or "true" or "True") return [1];
                    if (s is "0" or "false" or "False") return [0];
                    error = "Enter true or false."; return null;
                case XfsType.U8: return [byte.Parse(s, ci)];
                case XfsType.S8: return [(byte)sbyte.Parse(s, ci)];
                case XfsType.U16: { var b = new byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, ushort.Parse(s, ci)); return b; }
                case XfsType.S16: { var b = new byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, short.Parse(s, ci)); return b; }
                case XfsType.U32: { var b = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, uint.Parse(s, ci)); return b; }
                case XfsType.S32: { var b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, int.Parse(s, ci)); return b; }
                case XfsType.U64: { var b = new byte[8]; BinaryPrimitives.WriteUInt64LittleEndian(b, ulong.Parse(s, ci)); return b; }
                case XfsType.S64: { var b = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, long.Parse(s, ci)); return b; }
                case XfsType.F32:
                {
                    float f = float.Parse(s, NumberStyles.Float, ci);
                    if (!float.IsFinite(f)) { error = "Value must be a finite number."; return null; }
                    var b = new byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, f); return b;
                }
                case XfsType.F64:
                {
                    double f = double.Parse(s, NumberStyles.Float, ci);
                    if (!double.IsFinite(f)) { error = "Value must be a finite number."; return null; }
                    var b = new byte[8]; BinaryPrimitives.WriteDoubleLittleEndian(b, f); return b;
                }
                default: error = $"{t} fields cannot be edited here."; return null;
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            error = $"'{text}' is not a valid {t} value.";
            return null;
        }
    }
}

/// <summary>Sets one scalar set-info field (e.g. mLife) on one or more entities.</summary>
public sealed class SetFieldCommand : IEditCommand
{
    private readonly PlacedEntity[] _entities;
    private readonly string _field;
    private readonly byte[][] _before;
    private readonly byte[] _after;

    public SetFieldCommand(IReadOnlyList<PlacedEntity> entities, string field, string value)
    {
        if (entities.Count == 0) throw new ArgumentException("Nothing selected.");
        var defs = entities.Select(e => e.Info.Field(field)?.Def).ToList();
        if (defs.Any(d => d is null)) throw new ArgumentException($"Not every selected entity has a {field} field.");
        var def = defs[0]!;
        if (defs.Any(d => d!.Type != def.Type) || !FieldCatalog.IsEditableGenerically(def))
            throw new ArgumentException($"{field} cannot be edited here.");
        _after = FieldCatalog.Parse(def.Type, value, out var err) ?? throw new ArgumentException(err);
        _entities = entities.ToArray(); _field = field;
        _before = _entities.Select(e => e.Info.Field(field)!.Values is [byte[] b] ? b.ToArray()
                                        : throw new ArgumentException($"{field} is not a single value.")).ToArray();
        var label = FieldCatalog.Describe(field)?.Label ?? field;
        Description = entities.Count == 1 ? $"Set {label} of {entities[0].DisplayName} to {value.Trim()}" : $"Set {label} of {entities.Count} entities to {value.Trim()}";
    }

    public string Description { get; }
    public void Do() { foreach (var e in _entities) Set(e, _after); }
    public void Undo() { for (int i = 0; i < _entities.Length; i++) Set(_entities[i], _before[i]); }
    private void Set(PlacedEntity e, byte[] v) { var f = e.Info.Require(_field); f.Values.Clear(); f.Values.Add(v.ToArray()); }
}

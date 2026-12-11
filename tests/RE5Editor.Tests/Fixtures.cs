using System.Buffers.Binary;
using System.Text;

namespace RE5Editor.Tests;

/// <summary>Synthetic binary fixtures. No game data is used or stored in the repository.</summary>
internal static class Fixtures
{
    // ---- Minimal XFS v6 writer for fixtures (layout per docs/FILE_FORMATS.md) ----

    internal sealed record Prop(string Name, byte Type, ushort Size = 4);
    internal sealed record Cls(uint Hash, params Prop[] Props);
    /// <summary>An object: class index + one value list per property. Values: float, int, uint, string, Vec, Node.</summary>
    internal sealed record Node(int Class, params object[][] Values);
    internal readonly record struct Vec(float X, float Y, float Z);

    public static byte[] Xfs(Cls[] classes, Node root)
    {
        var strings = new MemoryStream();
        var nameOffsets = new Dictionary<string, int>();
        int classTableSize = classes.Length * 4;
        int poolStart = classTableSize + classes.Sum(c => 8 + c.Props.Length * 24);
        foreach (var c in classes)
            foreach (var p in c.Props)
                if (!nameOffsets.ContainsKey(p.Name))
                {
                    nameOffsets[p.Name] = poolStart + (int)strings.Length;
                    strings.Write(Encoding.ASCII.GetBytes(p.Name)); strings.WriteByte(0);
                }
        var schema = new MemoryStream();
        var w = new BinaryWriter(schema);
        int off = classTableSize;
        foreach (var c in classes) { w.Write(off); off += 8 + c.Props.Length * 24; }
        foreach (var c in classes)
        {
            w.Write(c.Hash); w.Write(c.Props.Length);
            foreach (var p in c.Props)
            {
                w.Write(nameOffsets[p.Name]); w.Write(p.Type); w.Write((byte)0); w.Write(p.Size);
                w.Write(new byte[16]);
            }
        }
        w.Write(strings.ToArray());

        var data = new MemoryStream();
        var dw = new BinaryWriter(data);
        int inst = 0;
        void WriteNode(Node n)
        {
            long s = data.Position;
            dw.Write((ushort)((n.Class << 1) | 1)); dw.Write((ushort)inst++); dw.Write(0u);
            foreach (var vals in n.Values)
            {
                dw.Write(vals.Length);
                foreach (var v in vals)
                    switch (v)
                    {
                        case float f: dw.Write(f); break;
                        case int i: dw.Write(i); break;
                        case uint u: dw.Write(u); break;
                        case string str: dw.Write(Encoding.ASCII.GetBytes(str)); dw.Write((byte)0); break;
                        case Vec vec: dw.Write(vec.X); dw.Write(vec.Y); dw.Write(vec.Z); dw.Write(0f); break;
                        case Node child: WriteNode(child); break;
                        default: throw new ArgumentException(v?.GetType().Name);
                    }
            }
            long e = data.Position; data.Position = s + 4; dw.Write((uint)(e - s - 4)); data.Position = e;
        }
        WriteNode(root);

        var outp = new MemoryStream();
        var ow = new BinaryWriter(outp);
        ow.Write("XFS\0"u8.ToArray()); ow.Write((ushort)6); ow.Write((ushort)4);
        ow.Write(classes.Length); ow.Write((uint)schema.Length);
        ow.Write(schema.ToArray());
        ow.Write(data.ToArray());
        return outp.ToArray();
    }

    private static readonly Cls LayoutRoot = new(0x15302EF4, new("mQuality", 0x06), new("mSetInfos", 0x02));
    private static readonly Cls SetInfo = new(0x6195AF10, new("mInfoClass", 0x0E), new("mUnitClass", 0x0E), new("mpInfo", 0x02));

    /// <summary>
    /// rLayout-shaped XFS: root{mQuality, mSetInfos[]} -> rec{mInfoClass, mUnitClass, mpInfo} -> info{mPosition, mAngle, mLife}.
    /// </summary>
    public static byte[] LayoutXfs(params (string Unit, float X, float Y, float Z, float Yaw, uint Life)[] recs)
    {
        var classes = new[] { LayoutRoot, SetInfo,
            new Cls(0x04EE4467, new("mPosition", 0x14, 16), new("mAngle", 0x14, 16), new("mLife", 0x06)) };
        var list = recs.Select(r => (object)new Node(1, ["cSetInfoEm10"], [r.Unit],
            [new Node(2, [new Vec(r.X, r.Y, r.Z)], [new Vec(0, r.Yaw, 0)], [r.Life])])).ToArray();
        return Xfs(classes, new Node(0, [2u], list));
    }

    /// <summary>Item layout: info{mPosition, mAngle, mItemSet[]} -> set{Pos, Ang, ItemId}. Pos/Ang mirror the record, as in game data.</summary>
    public static byte[] ItemXfs(params (string Unit, float X, float Y, float Z, int ItemId)[] recs)
    {
        var classes = new[] { LayoutRoot, SetInfo,
            new Cls(0x16C2D639, new("mPosition", 0x14, 16), new("mAngle", 0x14, 16), new("mItemSet", 0x02)),
            new Cls(0x58F29ED8, new("Pos", 0x14, 16), new("Ang", 0x14, 16), new("ItemId", 0x0A)) };
        var list = recs.Select(r => (object)new Node(1, ["cSetInfoItem"], [r.Unit],
            [new Node(2, [new Vec(r.X, r.Y, r.Z)], [new Vec(1.5f, 0, 0)],
                [new Node(3, [new Vec(r.X, r.Y, r.Z)], [new Vec(1.5f, 0, 0)], [r.ItemId])])])).ToArray();
        return Xfs(classes, new Node(0, [2u], list));
    }

    /// <summary>rAIFSM-shaped XFS with one EnemySet parameter listing (mType=2, mNo0, mNo1) records.</summary>
    public static byte[] SpawnFsmXfs(string paramName, params (int No0, int No1)[] refs)
    {
        var classes = new[]
        {
            new Cls(0x66B45610, new("mFSMName", 0x0E), new("mFuncParamList", 0x02)),
            new Cls(0x7E0D5C15, new("mParamName", 0x0E), new("mpArray", 0x02)),
            new Cls(0x31D52CED, new("mType", 0x0A), new("mNo0", 0x0A), new("mNo1", 0x0A)),
        };
        var list = refs.Select(r => (object)new Node(2, [2], [r.No0], [r.No1])).ToArray();
        return Xfs(classes, new Node(0, ["StartEmSet"], [new Node(1, [paramName], list)]));
    }

    /// <summary>rAIFSM with one enemy-add group (shape of class 6532636C, reduced): settings plus a stock list.</summary>
    public static byte[] EnemyAddFsmXfs(string paramName, float wait, int keep, int add, int min, params (int No0, int No1)[] stock)
    {
        var classes = new[]
        {
            new Cls(0x66B45610, new("mFSMName", 0x0E), new("mFuncParamList", 0x02)),
            new Cls(0x6532636C, new("mParamName", 0x0E), new("mWaitTimer", 0x0C), new("mKeepEmNum", 0x0A),
                    new("mAddEmNum", 0x0A), new("mMinEmNum", 0x0A), new("mStockList", 0x02)),
            new Cls(0x71134D41, new Prop("mpArray", 0x02)),
            new Cls(0x31D52CED, new("mType", 0x0A), new("mNo0", 0x0A), new("mNo1", 0x0A)),
        };
        var refs = stock.Select(r => (object)new Node(3, [2], [r.No0], [r.No1])).ToArray();
        var param = new Node(1, [paramName], [wait], [keep], [add], [min], [new Node(2, refs)]);
        return Xfs(classes, new Node(0, ["EmSetArea0"], [param]));
    }

    /// <summary>
    /// Area table (type 0x65B275E5) shaped like s4xx_fsm, reduced: root{mQuality, mArray[]} -> list{mpArray[]} ->
    /// entry{Param[], Shape[], Arg[]}; Param{mTaskType}; Shape{Box.mHeight, Box.mPosY, Box.mSetPos0..3}; Arg{mFSMName}.
    /// </summary>
    public static byte[] AreaTableXfs(params (int Task, string Fsm, float X0, float Z0, float X1, float Z1, float Y, float H)[] areas)
    {
        var classes = new[]
        {
            new Cls(0x65B275E5, new("mQuality", 0x06), new("mArray", 0x02)),
            new Cls(0x71134D41, new Prop("mpArray", 0x02)),
            new Cls(0x1DA4BE42, new("Param", 0x02), new("Shape", 0x02), new("Arg", 0x02)),
            new Cls(0x3A21D417, new Prop("mTaskType", 0x06)),
            new Cls(0x12904066, new("Box.mHeight", 0x0C), new("Box.mPosY", 0x0C), new("Box.mSetPos0", 0x15, 16),
                    new("Box.mSetPos1", 0x15, 16), new("Box.mSetPos2", 0x15, 16), new("Box.mSetPos3", 0x15, 16)),
            new Cls(0x2BA223A3, new Prop("mFSMName", 0x0E)),
        };
        var entries = areas.Select(a => (object)new Node(2,
            [new Node(3, [(uint)a.Task])],
            [new Node(4, [a.H], [a.Y], [new Vec(a.X0, a.Y, a.Z1)], [new Vec(a.X1, a.Y, a.Z1)], [new Vec(a.X1, a.Y, a.Z0)], [new Vec(a.X0, a.Y, a.Z0)])],
            [new Node(5, [a.Fsm])])).ToArray();
        return Xfs(classes, new Node(0, [2u], [new Node(1, entries)]));
    }

    /// <summary>
    /// BossEmSet-shaped rAIFSM, reduced: init --(EnemyKillNum, mCondition 8, mConstS32 = kills)--> Boss1, whose EnemySet
    /// action names a parameter with one spawn record (mType 2, no0, no1).
    /// </summary>
    public static byte[] BossFsmXfs(int kills, int no0, int no1)
    {
        var classes = new[]
        {
            new Cls(0x66B45610, new("mFSMName", 0x0E), new("mStateList", 0x02), new("mFuncParamList", 0x02)),
            new Cls(0x4B81A51A, new("mStateName", 0x0E), new("mActionList", 0x02), new("mTransitionList", 0x02)),
            new Cls(0x422BA386, new("mActionName", 0x0E), new("mParamName", 0x0E)),
            new Cls(0x5B6E28F7, new("mDestinationStateName", 0x0E), new("mConditionList", 0x02)),
            new Cls(0x75CA154E, new("mCondition", 0x06), new("mParameterList", 0x02)),
            new Cls(0x71BB62B2, new Prop("mPropertyName", 0x0E)),
            new Cls(0x06665DF6, new Prop("mConstS32", 0x0A)),
            new Cls(0x7E0D5C15, new("mParamName", 0x0E), new("mSetList", 0x02)),
            new Cls(0x31D52CED, new("mType", 0x0A), new("mNo0", 0x0A), new("mNo1", 0x0A)),
        };
        var cond = new Node(4, [8u], [new Node(5, ["EnemyKillNum"]), new Node(6, [kills])]);
        var init = new Node(1, ["init"], [], [new Node(3, ["Boss1"], [cond])]);
        var boss = new Node(1, ["Boss1"], [new Node(2, ["EnemySet"], ["Boss1_p0000"])], []);
        var param = new Node(7, ["Boss1_p0000"], [new Node(8, [2], [no0], [no1])]);
        return Xfs(classes, new Node(0, ["BossEmSet"], [init, boss], [param]));
    }

    /// <summary>CoreResource player-start resource (type 0x671F21DA): root → InfoList → mpArray of {Pos, Ang, OfsPos, OfsAng}.</summary>
    public static byte[] StartsXfs(params (float X, float Y, float Z, float Ang)[] starts)
    {
        var classes = new[]
        {
            new Cls(0x671F21DA, new("mQuality", 0x06), new("InfoList", 0x02)),
            new Cls(0x71134D41, new("mAutoDelete", 0x06), new("mpArray", 0x02)),
            new Cls(0x6F5C7D88, new("Pos", 0x15, 16), new("Ang", 0x0C), new("OfsPos", 0x15, 16), new("OfsAng", 0x0C)),
        };
        var list = starts.Select(st => (object)new Node(2, [new Vec(st.X, st.Y, st.Z)], [st.Ang], [new Vec(-100, 0, 250)], [0f])).ToArray();
        return Xfs(classes, new Node(0, [2u], [new Node(1, [0u], list)]));
    }

    /// <summary>StartEmSet-shaped rAIFSM: one state whose EnemySet spawns em(no0) #no1 at match start.</summary>
    public static byte[] StartFsmXfs(int no0, int no1)
    {
        var classes = new[]
        {
            new Cls(0x66B45610, new("mFSMName", 0x0E), new("mStateList", 0x02), new("mFuncParamList", 0x02)),
            new Cls(0x4B81A51A, new("mStateName", 0x0E), new("mActionList", 0x02), new("mTransitionList", 0x02)),
            new Cls(0x422BA386, new("mActionName", 0x0E), new("mParamName", 0x0E)),
            new Cls(0x7E0D5C15, new("mParamName", 0x0E), new("mSetList", 0x02)),
            new Cls(0x31D52CED, new("mType", 0x0A), new("mNo0", 0x0A), new("mNo1", 0x0A)),
        };
        var st = new Node(1, ["s0000"], [new Node(2, ["EnemySet"], ["s0000_p0000"])], []);
        var param = new Node(3, ["s0000_p0000"], [new Node(4, [2], [no0], [no1])]);
        return Xfs(classes, new Node(0, ["StartEmSet"], [st], [param]));
    }

    public static void PutU32(byte[] b, int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(o), v);
}

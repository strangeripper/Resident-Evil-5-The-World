using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace RE5Editor.App.Viewport;

internal sealed class ShaderProgram : IDisposable
{
    public int Handle { get; }
    private readonly Dictionary<string, int> _locations = new();

    public ShaderProgram(string vs, string fs)
    {
        int v = Compile(ShaderType.VertexShader, vs), f = Compile(ShaderType.FragmentShader, fs);
        Handle = GL.CreateProgram();
        GL.AttachShader(Handle, v); GL.AttachShader(Handle, f);
        GL.LinkProgram(Handle);
        GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException("Shader link failed: " + GL.GetProgramInfoLog(Handle));
        GL.DeleteShader(v); GL.DeleteShader(f);
    }

    private static int Compile(ShaderType type, string src)
    {
        int s = GL.CreateShader(type);
        GL.ShaderSource(s, src);
        GL.CompileShader(s);
        GL.GetShader(s, ShaderParameter.CompileStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException($"{type} compile failed: " + GL.GetShaderInfoLog(s));
        return s;
    }

    public void Use() => GL.UseProgram(Handle);

    private int Loc(string name)
    {
        if (!_locations.TryGetValue(name, out int l)) _locations[name] = l = GL.GetUniformLocation(Handle, name);
        return l;
    }

    /// <summary>
    /// OpenTK matrices use the row-vector convention (v * M) and are stored row-major. Uploading them without
    /// transposition yields the column-vector matrix GLSL expects, so shaders compute M * v.
    /// (Verified visually: the transposed variant collapses the scene to a vanishing point.)
    /// </summary>
    public void Set(string name, Matrix4 m) => GL.UniformMatrix4(Loc(name), false, ref m);
    public void Set(string name, Vector3 v) => GL.Uniform3(Loc(name), v);
    public void Set(string name, Vector2 v) => GL.Uniform2(Loc(name), v);
    public void Set(string name, Vector4 v) => GL.Uniform4(Loc(name), v);
    public void Set(string name, float v) => GL.Uniform1(Loc(name), v);
    public void Set(string name, int v) => GL.Uniform1(Loc(name), v);

    public void Dispose() => GL.DeleteProgram(Handle);
}

/// <summary>Static position+normal triangle mesh on the GPU.</summary>
internal sealed class GpuMesh : IDisposable
{
    private readonly int _vao, _vbo, _ebo;
    public int IndexCount { get; }

    /// <param name="floatsPerVertex">6 = position + normal; 10 = position + normal + uv0 + uv1 (attributes 2 and 3).</param>
    public GpuMesh(float[] interleavedPosNormal, int[] indices, int floatsPerVertex = 6)
    {
        int stride = floatsPerVertex * 4;
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer(); _ebo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, interleavedPosNormal.Length * 4, interleavedPosNormal, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * 4, indices, BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 12);
        if (floatsPerVertex >= 10)
        {
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 24);
            GL.EnableVertexAttribArray(3);
            GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, stride, 32);
        }
        GL.BindVertexArray(0);
        IndexCount = indices.Length;
    }

    public void Draw(int first = 0, int count = -1)
    {
        GL.BindVertexArray(_vao);
        GL.DrawElements(PrimitiveType.Triangles, count < 0 ? IndexCount : count, DrawElementsType.UnsignedInt, first * 4);
    }

    public void Dispose()
    {
        GL.DeleteBuffer(_vbo); GL.DeleteBuffer(_ebo); GL.DeleteVertexArray(_vao);
    }

    public static GpuMesh Box()
    {
        var p = new List<float>(); var idx = new List<int>();
        void Face(Vector3 n, Vector3 u, Vector3 v)
        {
            int b = p.Count / 6;
            foreach (var (su, sv) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var q = (n + u * su + v * sv) * 0.5f;
                p.AddRange([q.X, q.Y, q.Z, n.X, n.Y, n.Z]);
            }
            idx.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]);
        }
        Face(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ); Face(-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY);
        Face(Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX); Face(-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ);
        Face(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY); Face(-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX);
        return new GpuMesh(p.ToArray(), idx.ToArray());
    }

    /// <summary>Unit octahedron (diamond) spanning -0.5..0.5 on each axis.</summary>
    public static GpuMesh Diamond()
    {
        Vector3[] v = [new(0.5f, 0, 0), new(-0.5f, 0, 0), new(0, 0.5f, 0), new(0, -0.5f, 0), new(0, 0, 0.5f), new(0, 0, -0.5f)];
        int[][] faces = [[0, 2, 4], [4, 2, 1], [1, 2, 5], [5, 2, 0], [4, 3, 0], [1, 3, 4], [5, 3, 1], [0, 3, 5]];
        var p = new List<float>(); var idx = new List<int>();
        foreach (var f in faces)
        {
            var n = Vector3.Normalize(Vector3.Cross(v[f[1]] - v[f[0]], v[f[2]] - v[f[0]]));
            foreach (int i in f) { p.AddRange([v[i].X, v[i].Y, v[i].Z, n.X, n.Y, n.Z]); idx.Add(idx.Count); }
        }
        return new GpuMesh(p.ToArray(), idx.ToArray());
    }
}

/// <summary>Immediate-style coloured line batch, re-uploaded each frame.</summary>
internal sealed class LineBatch : IDisposable
{
    private readonly int _vao, _vbo;
    private readonly List<float> _data = new();

    public LineBatch()
    {
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 28, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 28, 12);
        GL.BindVertexArray(0);
    }

    public void Clear() => _data.Clear();

    public void Add(Vector3 a, Vector3 b, Vector4 c)
    {
        _data.AddRange([a.X, a.Y, a.Z, c.X, c.Y, c.Z, c.W, b.X, b.Y, b.Z, c.X, c.Y, c.Z, c.W]);
    }

    public void Circle(Vector3 center, float radius, Vector4 c, int segments = 64)
    {
        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments, a1 = MathF.Tau * (i + 1) / segments;
            Add(center + new Vector3(MathF.Sin(a0), 0, MathF.Cos(a0)) * radius,
                center + new Vector3(MathF.Sin(a1), 0, MathF.Cos(a1)) * radius, c);
        }
    }

    public void Draw()
    {
        if (_data.Count == 0) return;
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        var arr = _data.ToArray();
        GL.BufferData(BufferTarget.ArrayBuffer, arr.Length * 4, arr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Lines, 0, arr.Length / 7);
    }

    public void Dispose() { GL.DeleteBuffer(_vbo); GL.DeleteVertexArray(_vao); }
}

/// <summary>GL textures uploaded from RE5 TEX files (block-compressed, all mip levels), cached by archive path.</summary>
internal sealed class TextureCache : IDisposable
{
    private readonly Dictionary<string, (int Handle, bool Alpha, OpenTK.Mathematics.Vector3 Scale)> _cache = new(StringComparer.OrdinalIgnoreCase);
    public Func<string, RE5Editor.Core.Stage.TexFile?>? Source { get; set; }
    public int Loaded => _cache.Count(c => c.Value.Handle != 0);
    public int Missing => _cache.Count(c => c.Value.Handle == 0);

    public (int Handle, bool Alpha, OpenTK.Mathematics.Vector3 Scale) Get(string? name)
    {
        if (name is null || Source is null) return (0, false, OpenTK.Mathematics.Vector3.One);
        if (_cache.TryGetValue(name, out var t)) return t;
        RE5Editor.Core.Stage.TexFile? tex = null;
        try { tex = Source(name); } catch (InvalidDataException) { }
        t = tex is { Mips.Count: > 0 }
            ? (Upload(tex), tex.HasAlpha || tex.HasPunchThrough, new OpenTK.Mathematics.Vector3(tex.ColorScale.X, tex.ColorScale.Y, tex.ColorScale.Z))
            : (0, false, OpenTK.Mathematics.Vector3.One);
        _cache[name] = t;
        return t;
    }

    private static int Upload(RE5Editor.Core.Stage.TexFile tex)
    {
        // S3TC enums (EXT_texture_compression_s3tc): DXT1 with 1-bit alpha 0x83F1, DXT3 0x83F2, DXT5 0x83F3.
        var fmt = (InternalFormat)(tex.Format switch
        {
            RE5Editor.Core.Stage.TexFormat.Dxt1 => 0x83F1,
            RE5Editor.Core.Stage.TexFormat.Dxt3 => 0x83F2,
            _ => 0x83F3,
        });
        int h = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, h);
        int w = tex.Width, ht = tex.Height;
        for (int m = 0; m < tex.Mips.Count; m++)
        {
            var data = tex.Mips[m].ToArray();
            GL.CompressedTexImage2D(TextureTarget.Texture2D, m, fmt, w, ht, 0, data.Length, data);
            w = Math.Max(1, w / 2); ht = Math.Max(1, ht / 2);
        }
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, tex.Mips.Count - 1);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, 8f); // anisotropic filtering (widely supported)
        return h;
    }

    public void Clear()
    {
        foreach (var t in _cache.Values) if (t.Handle != 0) GL.DeleteTexture(t.Handle);
        _cache.Clear();
    }

    public void Dispose() => Clear();
}

using System.Diagnostics;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using RE5Editor.Core.Stage;
using NVec3 = System.Numerics.Vector3;

namespace RE5Editor.App.Viewport;

internal enum GizmoMode { Translate, Rotate }

internal enum GizmoHandle { None, X, Y, Z, PlaneXZ, RotateY }

/// <summary>Transform produced by a finished gizmo drag (one undoable command).</summary>
internal sealed record GizmoDragResult(IReadOnlyList<PlacedEntity> Entities,
    IReadOnlyList<(NVec3 Pos, NVec3 Ang)> Before, string Description, bool Vertical = false);

/// <summary>
/// OpenGL 3.3 core viewport: stage geometry, entity markers, picking, box selection and transform gizmos.
/// Controls: RMB+mouse = look, RMB+WASD/QE = fly (Shift faster), MMB = pan, Alt+LMB = orbit,
/// wheel = dolly, F = focus selection, LMB = select (Ctrl toggles), Shift+LMB drag = box select,
/// W/E (without RMB) = translate/rotate gizmo.
/// </summary>
internal sealed class StageViewport : UserControl
{
    private readonly GLControl _gl;
    private readonly Camera _cam = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private bool _ready;
    private ShaderProgram? _lit, _lines;
    private GpuMesh? _stage, _box, _diamond;
    private LineBatch? _lineBatch;
    private readonly List<(string Name, int First, int Count, Vector3 Min, Vector3 Max)> _ranges = [];
    private readonly List<(string Model, int First, int Count, string? Base, string? Light)> _subRanges = [];
    private readonly TextureCache _textures = new();
    private ShaderProgram? _tex;
    /// <summary>Draw stage geometry with its game textures and baked lightmaps (otherwise flat grey shading).</summary>
    public bool Textured { get; set; } = true;
    /// <summary>True: the game's baked shadows (lightmaps). False: even lighting from above, easier to read dark areas.</summary>
    public bool GameLighting { get; set; } = true;
    /// <summary>The map's own lights and fog (from its light links); null = none read.</summary>
    public StageLightRig? LightRig { get; set; }
    /// <summary>Draw lamps and spotlights as markers with their reach.</summary>
    public bool ShowLights { get; set; } = true;
    public StageLight? SelectedLight { get; set; }

    /// <summary>
    /// Game lighting uniforms: models, and stage parts without a lightmap, get the map's sun, sky and nearest lamps
    /// (parts with a lightmap keep their baked light).
    /// </summary>
    private void SetGameLights(bool models)
    {
        var rig = GameLighting ? LightRig : null;
        _tex!.Set("uGame", rig is not null ? 1 : 0);
        _tex.Set("uFogOn", rig is { FogEnd: > 0 } ? 1 : 0);
        if (rig is null) { _tex.Set("uSuns", 0); _tex.Set("uPts", 0); return; }
        _tex.Set("uFogCol", new Vector4(rig.FogColor.X, rig.FogColor.Y, rig.FogColor.Z, rig.FogColor.W));
        _tex.Set("uFogRange", new Vector2(rig.FogStart, rig.FogEnd));
        var main = rig.MainSet.ToList();
        var sky = main.FirstOrDefault(l => l.Kind == StageLightKind.Sky);
        _tex.Set("uAmbient", new Vector3(rig.Ambient.X, rig.Ambient.Y, rig.Ambient.Z) * 0.5f);
        _tex.Set("uSkyCol", sky is null ? new Vector3(0.35f) : ToTk(sky.Color));
        _tex.Set("uGroundCol", sky is null ? new Vector3(0.2f) : ToTk(sky.GroundColor));
        _tex.Set("uSkyDir", sky is null || sky.Direction == System.Numerics.Vector3.Zero ? Vector3.UnitY : Vector3.Normalize(ToTk(sky.Direction)));
        var suns = main.Where(l => l.Kind == StageLightKind.Sun && l.Direction != System.Numerics.Vector3.Zero).Take(4).ToList();
        _tex.Set("uSuns", suns.Count);
        for (int i = 0; i < suns.Count; i++)
        {
            _tex.Set($"uSunDir[{i}]", Vector3.Normalize(ToTk(suns[i].Direction)));
            _tex.Set($"uSunCol[{i}]", ToTk(suns[i].Color) * 0.45f);
        }
        var eye = _cam.Position;
        var pts = rig.Placed.Where(l => l.End > 0).OrderBy(l => (ToTk(l.Position) - eye).LengthSquared).Take(16).ToList();
        _tex.Set("uPts", pts.Count);
        for (int i = 0; i < pts.Count; i++)
        {
            _tex.Set($"uPtPos[{i}]", ToTk(pts[i].Position));
            _tex.Set($"uPtCol[{i}]", ToTk(pts[i].Color) * 0.5f);
            _tex.Set($"uPtRange[{i}]", new Vector2(pts[i].Start, pts[i].End));
        }
    }

    /// <summary>Lamps: a star in the light's colour with a ring showing how far it reaches; spotlights also show their beam.</summary>
    private void DrawLights(LineBatch lines)
    {
        if (!ShowLights || LightRig is null) return;
        foreach (var l in LightRig.Placed)
        {
            var p = ToTk(l.Position);
            var c = ToTk(l.Color);
            float m = Math.Max(c.X, Math.Max(c.Y, c.Z));
            var col = new Vector4(m > 0 ? c / m : Vector3.One, 1);
            bool sel = SelectedLight == l;
            if (sel) col = new Vector4(1, 0.95f, 0.3f, 1);
            float r = sel ? 60 : 35;
            lines.Add(p - Vector3.UnitX * r, p + Vector3.UnitX * r, col);
            lines.Add(p - Vector3.UnitY * r, p + Vector3.UnitY * r, col);
            lines.Add(p - Vector3.UnitZ * r, p + Vector3.UnitZ * r, col);
            var d = new Vector3(r, r, r) * 0.6f;
            lines.Add(p - d, p + d, col); lines.Add(p - new Vector3(d.X, -d.Y, d.Z), p + new Vector3(d.X, -d.Y, d.Z), col);
            var faint = new Vector4(col.Xyz, sel ? 0.9f : 0.45f);
            if (l.Kind == StageLightKind.Point && l.End > 0) lines.Circle(p, l.End, faint, 32);
            if (l.Kind == StageLightKind.Spot && l.Direction != System.Numerics.Vector3.Zero && l.End > 0)
            {
                var dir = Vector3.Normalize(ToTk(l.Direction));
                var end = p + dir * l.End;
                lines.Add(p, end, faint);
                float rad = l.End * MathF.Tan(MathF.Min(l.Cone, 170) * 0.5f * MathF.PI / 180f);
                var side = Vector3.Normalize(Vector3.Cross(dir, MathF.Abs(dir.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
                var up = Vector3.Cross(side, dir);
                for (int k = 0; k < 8; k++)
                {
                    float a0 = k * MathF.PI / 4, a1 = (k + 1) * MathF.PI / 4;
                    var e0 = end + (side * MathF.Cos(a0) + up * MathF.Sin(a0)) * rad;
                    var e1 = end + (side * MathF.Cos(a1) + up * MathF.Sin(a1)) * rad;
                    lines.Add(e0, e1, faint);
                    if (k % 2 == 0) lines.Add(p, e0, faint);
                }
            }
        }
    }
    /// <summary>Brightness multiplier for the textured view (1 = as before).</summary>
    public float Brightness { get; set; } = 1f;
    /// <summary>Hide the far side of walls (back faces) so you can look into caves and buildings from outside.</summary>
    public bool SeeThroughWalls { get; set; }
    /// <summary>Winding the game's front faces use (set by a self-check while confirming it).</summary>
    public FrontFaceDirection FrontWinding { get; set; } = FrontFaceDirection.Ccw;
    private readonly Dictionary<string, UnitGpu?> _units = new(StringComparer.OrdinalIgnoreCase);
    private sealed record UnitGpu(GpuMesh Mesh, List<(int First, int Count, string? Base)> Subs, TextureCache Tex);
    /// <summary>Supplies the game model for a unit class (e.g. uEm10); null keeps the marker.</summary>
    public Func<string, UnitModel?>? UnitModels { get; set; }
    /// <summary>Show enemies, items and objects as their game models instead of diamond markers.</summary>
    public bool ShowUnitModels { get; set; } = true;

    private int? _poseMotion;
    /// <summary>Still pose for character models: first frame of this motion slot, or null for the bind (T) pose.</summary>
    public int? PoseMotion
    {
        get => _poseMotion;
        set
        {
            if (_poseMotion == value) return;
            _poseMotion = value;
            if (!_ready) return; // nothing drawn yet
            _gl.MakeCurrent();
            foreach (var u in _units.Values) { u?.Mesh.Dispose(); u?.Tex.Dispose(); }
            _units.Clear();
            Invalidate();
        }
    }
    public string TextureStats => $"{_textures.Loaded} textures loaded, {_textures.Missing} not found";
    private float[] _triPositions = [];
    private readonly HashSet<Keys> _keys = [];
    private Point _lastMouse, _boxStart;
    private bool _looking, _panning, _orbiting, _boxSelecting;
    private Vector3 _orbitPivot;
    private double _lastFrame;
    private Vector3? _glideTo;          // smooth camera move target (zoom, focus, double-click)
    private float _panDepth = 1000;     // distance to the point grabbed by a pan, so the map follows the cursor
    private float _lastHitDistance = 1000;
    private int _frames;
    private double _fpsTime;

    // Gizmo drag state
    private GizmoHandle _hover = GizmoHandle.None, _drag = GizmoHandle.None;
    private Vector3 _dragCenter, _dragStartPoint;
    private float _dragStartParam, _dragStartAngle;
    private List<(NVec3 Pos, NVec3 Ang)> _dragBefore = [];

    public IReadOnlyList<PlacedEntity> Entities { get; set; } = [];
    public Func<PlacedEntity, bool> IsVisible { get; set; } = _ => true;

    /// <summary>Scenario trigger areas of the current variant (wire boxes); null hides them.</summary>
    public IReadOnlyList<TriggerArea>? TriggerAreas { get; set; }
    /// <summary>
    /// Story maps only: the trigger boxes of the editor's own scripts (enemies added there appear when the player walks
    /// in). Always drawn, with handles: drag a corner or a side to stretch, the centre square to move.
    /// </summary>
    public IReadOnlyList<TriggerArea>? StoryTriggers { get; set; }
    /// <summary>A story trigger box was stretched or moved by its handles: new centre and size in x/z.</summary>
    public event Action<TriggerArea, System.Numerics.Vector2, System.Numerics.Vector2>? StoryTriggerResized;
    private TriggerArea? _boxArea, _boxHoverArea;
    private int _boxHandle = -1, _boxHoverHandle = -1;
    private Vector2 _boxMin, _boxMax, _boxStartHit;
    private System.Numerics.Vector2 _boxStartMin, _boxStartMax;
    public bool ShowTriggerAreas { get; set; }
    /// <summary>FSM whose activation areas are drawn highlighted (the selected spawn group's FSM).</summary>
    public string? HighlightFsm { get; set; }

    /// <summary>Player start positions (CoreResource.arc): post, ring and facing arrow; the selected one brighter.</summary>
    public IReadOnlyList<PlayerStart>? PlayerStarts { get; set; }
    public PlayerStart? SelectedStart { get; set; }
    /// <summary>Enemy catalogue preview: one character drawn at the origin (no stage), in <see cref="PreviewSkin"/>.</summary>
    public string? PreviewUnit { get; set; }
    public int? PreviewSkin { get; set; }
    public float PreviewYaw { get; set; }
    public bool IsReady => _ready;

    /// <summary>Points the camera at the preview character from the front.</summary>
    public void FramePreview()
    {
        if (PreviewUnit is null || UnitModels?.Invoke(PreviewUnit) is not { } m) return;
        var g = m.ForSkin(PreviewSkin);
        var min = new Vector3(g.BoundsMin.X, g.BoundsMin.Y, g.BoundsMin.Z); var max = new Vector3(g.BoundsMax.X, g.BoundsMax.Y, g.BoundsMax.Z);
        if (g.Positions.Length > 0)
        {
            min = new Vector3(float.MaxValue); max = new Vector3(float.MinValue);
            foreach (var p in g.Positions) { min = Vector3.ComponentMin(min, new Vector3(p.X, p.Y, p.Z)); max = Vector3.ComponentMax(max, new Vector3(p.X, p.Y, p.Z)); }
        }
        // Centre the model on the spin axis. A flat-lying weapon (thinnest along Y, much longer than high) is stood on
        // its side by a quarter turn about its long horizontal axis, so the spinning preview shows its side, not its top edge.
        var ext = max - min;
        _previewBase = Matrix4.CreateTranslation(-(min + max) * 0.5f);
        if (PreviewUnit.StartsWith("uWp", StringComparison.OrdinalIgnoreCase) // weapons only: ammo boxes and plates should lie flat
            && ext.Y < 0.35f * MathF.Max(ext.X, ext.Z) && ext.Y <= MathF.Min(ext.X, ext.Z))
        {
            _previewBase *= ext.X >= ext.Z ? Matrix4.CreateRotationX(-MathF.PI / 2) : Matrix4.CreateRotationZ(MathF.PI / 2);
            ext = ext.X >= ext.Z ? new Vector3(ext.X, ext.Z, ext.Y) : new Vector3(ext.Y, ext.X, ext.Z);
        }
        _glideTo = null;
        _cam.Yaw = 0; _cam.Pitch = -0.12f; // yaw 0 looks along -Z: the front of a model facing +Z
        _cam.LookAt(Vector3.Zero, Math.Max(ext.Length, 50) * 1.1f);
        _gl.Invalidate();
    }

    private Matrix4 _previewBase = Matrix4.Identity;
    /// <summary>Highlight every start (the simple "Player start" item moves all of them together).</summary>
    public bool HighlightAllStarts { get; set; }
    /// <summary>
    /// "Place on map" mode: the next left click on the stage surface calls this with the point instead of selecting.
    /// Cleared after one placement or with Esc.
    /// </summary>
    public Action<NVec3>? PlaceHandler
    {
        get => _placeHandler;
        set { _placeHandler = value; _gl.Cursor = value is null ? Cursors.Default : Cursors.Cross; }
    }
    private Action<NVec3>? _placeHandler;
    public bool ShowPlayerStarts { get; set; } = true;
    /// <summary>Story cutscenes of the stage (camera shots); drawn as a film marker where each starts and ends.</summary>
    public IReadOnlyList<RE5Editor.Core.Stage.Cutscene>? Cutscenes { get; set; }
    public RE5Editor.Core.Stage.Cutscene? SelectedCutscene { get; set; }
    public bool ShowCutscenes { get; set; } = true;

    private void DrawCutscenes(LineBatch lines)
    {
        if (Cutscenes is null || !ShowCutscenes) return;
        foreach (var c in Cutscenes)
        {
            bool sel = c == SelectedCutscene;
            var start = sel ? new Vector4(1f, 0.75f, 0.2f, 1) : new Vector4(0.95f, 0.6f, 0.15f, 0.85f);
            var end = sel ? new Vector4(1f, 0.4f, 0.9f, 1) : new Vector4(0.85f, 0.35f, 0.8f, 0.85f);
            Clapper(lines, Tk(c.Start), start, sel ? 70 : 50);
            Clapper(lines, Tk(c.End), end, sel ? 70 : 50);
            lines.Add(Tk(c.Start) + new Vector3(0, 60, 0), Tk(c.End) + new Vector3(0, 60, 0), sel ? new Vector4(1, 1, 1, 0.9f) : new Vector4(0.8f, 0.5f, 0.6f, 0.35f));
            if (!sel) continue;
            // The camera of every shot: where it stands (small box) and what it looks at.
            foreach (var sh in c.Shots)
            {
                var col = new Vector4(0.95f, 0.95f, 0.5f, 0.8f);
                lines.Add(Tk(sh.EyeStart), Tk(sh.TargetStart), col);
                Box(lines, Tk(sh.EyeStart), 12, col);
            }
        }
        static Vector3 Tk(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    }

    private static void Box(LineBatch lines, Vector3 c, float r, Vector4 col)
    {
        var x = new Vector3(r, 0, 0); var y = new Vector3(0, r, 0); var z = new Vector3(0, 0, r);
        foreach (var (a, b) in new[] { (-x - y - z, x - y - z), (-x + y - z, x + y - z), (-x - y + z, x - y + z), (-x + y + z, x + y + z),
                                       (-x - y - z, -x + y - z), (x - y - z, x + y - z), (-x - y + z, -x + y + z), (x - y + z, x + y + z),
                                       (-x - y - z, -x - y + z), (x - y - z, x - y + z), (-x + y - z, -x + y + z), (x + y - z, x + y + z) })
            lines.Add(c + a, c + b, col);
    }

    /// <summary>A film-clapper marker: a post, a square board and a slanted bar on top.</summary>
    private static void Clapper(LineBatch lines, Vector3 p, Vector4 col, float r)
    {
        var top = p + new Vector3(0, 160, 0);
        lines.Add(p, top, col);
        var a = top + new Vector3(-r, 0, 0); var b = top + new Vector3(r, 0, 0); var c2 = top + new Vector3(r, r * 1.2f, 0); var d = top + new Vector3(-r, r * 1.2f, 0);
        lines.Add(a, b, col); lines.Add(b, c2, col); lines.Add(c2, d, col); lines.Add(d, a, col);
        lines.Add(d, d + new Vector3(r * 2, r * 0.6f, 0), col);
        lines.Add(a, c2, col);
    }

    /// <summary>Puts the camera at <paramref name="eye"/> looking at <paramref name="target"/>.</summary>
    public void LookFrom(System.Numerics.Vector3 eye, System.Numerics.Vector3 target)
    {
        var d = target - eye;
        if (d.LengthSquared() < 1e-4f) d = new System.Numerics.Vector3(0, 0, -1);
        d = System.Numerics.Vector3.Normalize(d);
        CameraState = [eye.X, eye.Y, eye.Z, MathF.Atan2(d.X, -d.Z), MathF.Asin(Math.Clamp(d.Y, -1f, 1f)), 0, _cam.OrthoHeight];
    }

    private void DrawPlayerStarts(LineBatch lines)
    {
        if (PlayerStarts is null || !ShowPlayerStarts) return;
        foreach (var s in PlayerStarts)
        {
            bool sel = s == SelectedStart || HighlightAllStarts;
            var col = sel ? new Vector4(0.3f, 1f, 0.4f, 1) : new Vector4(0.2f, 0.85f, 0.95f, 0.9f);
            var p = new Vector3(s.Position.X, s.Position.Y, s.Position.Z);
            float r = sel ? 80 : 60;
            lines.Add(p, p + new Vector3(0, 200, 0), col);
            for (int i = 0; i < 16; i++)
            {
                float a0 = i * MathF.Tau / 16, a1 = (i + 1) * MathF.Tau / 16;
                lines.Add(p + new Vector3(MathF.Sin(a0) * r, 2, MathF.Cos(a0) * r), p + new Vector3(MathF.Sin(a1) * r, 2, MathF.Cos(a1) * r), col);
            }
            var fwd = new Vector3(MathF.Sin(s.Angle), 0, MathF.Cos(s.Angle));
            var side = new Vector3(fwd.Z, 0, -fwd.X);
            var tip = p + fwd * (r + 70) + new Vector3(0, 2, 0);
            lines.Add(p + new Vector3(0, 2, 0), tip, col);
            lines.Add(tip, tip - fwd * 30 + side * 18, col);
            lines.Add(tip, tip - fwd * 30 - side * 18, col);
            if (s.IsModified)
            {
                var o = new Vector3(s.OriginalPosition.X, s.OriginalPosition.Y, s.OriginalPosition.Z);
                var ghost = new Vector4(0.6f, 0.6f, 0.6f, 0.6f);
                lines.Add(o, o + new Vector3(0, 120, 0), ghost);
                lines.Add(o + new Vector3(0, 2, 0), p + new Vector3(0, 2, 0), ghost);
            }
        }
    }

    // Handles 0..3 corners (min/min, max/min, max/max, min/max in x/z), 4..7 sides (-z, +x, +z, -x), 8 centre.
    private static Vector2 HandleXz(Vector2 mn, Vector2 mx, int h) => h switch
    {
        0 => mn, 1 => new(mx.X, mn.Y), 2 => mx, 3 => new(mn.X, mx.Y),
        4 => new((mn.X + mx.X) / 2, mn.Y), 5 => new(mx.X, (mn.Y + mx.Y) / 2), 6 => new((mn.X + mx.X) / 2, mx.Y), 7 => new(mn.X, (mn.Y + mx.Y) / 2),
        _ => (mn + mx) / 2,
    };

    private (Vector2 Min, Vector2 Max) BoxRect(TriggerArea a) =>
        a == _boxArea ? (_boxMin, _boxMax) : (new Vector2(a.Min.X, a.Min.Y), new Vector2(a.Max.X, a.Max.Y));

    private void DrawStoryTriggers(LineBatch lines)
    {
        if (StoryTriggers is null) return;
        foreach (var a in StoryTriggers)
        {
            var (mn, mx) = BoxRect(a);
            float y0 = a.FloorY, y1 = a.FloorY + a.Height;
            var col = a == _boxArea ? new Vector4(1f, 1f, 0.3f, 1) : new Vector4(0.2f, 0.9f, 1f, 0.95f);
            var c = new[] { HandleXz(mn, mx, 0), HandleXz(mn, mx, 1), HandleXz(mn, mx, 2), HandleXz(mn, mx, 3) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                lines.Add(new(c[i].X, y0, c[i].Y), new(c[j].X, y0, c[j].Y), col);
                lines.Add(new(c[i].X, y1, c[i].Y), new(c[j].X, y1, c[j].Y), col);
                lines.Add(new(c[i].X, y0, c[i].Y), new(c[i].X, y1, c[i].Y), col);
            }
            for (int h = 0; h < 9; h++)
            {
                var p = HandleXz(mn, mx, h);
                var w = new Vector3(p.X, y0, p.Y);
                float s = _cam.ScreenScale(w) * (h == 8 ? 0.06f : 0.04f);
                var hc = (a == _boxHoverArea && h == _boxHoverHandle) || (a == _boxArea && h == _boxHandle) ? new Vector4(1, 1, 0.3f, 1) : col;
                var q = new[] { w + new Vector3(-s, 0, -s), w + new Vector3(s, 0, -s), w + new Vector3(s, 0, s), w + new Vector3(-s, 0, s) };
                for (int i = 0; i < 4; i++) lines.Add(q[i], q[(i + 1) % 4], hc);
                if (h == 8) { lines.Add(q[0], q[2], hc); lines.Add(q[1], q[3], hc); }
            }
        }
    }

    private (TriggerArea? Area, int Handle) HitStoryTrigger(int x, int y)
    {
        if (StoryTriggers is null) return (null, -1);
        TriggerArea? best = null; int bh = -1; float bd = 12;
        foreach (var a in StoryTriggers)
        {
            var (mn, mx) = BoxRect(a);
            for (int h = 0; h < 9; h++)
            {
                var p = HandleXz(mn, mx, h);
                if (!_cam.Project(new Vector3(p.X, a.FloorY, p.Y), _gl.Width, _gl.Height, out var px)) continue;
                float d = (px - new Vector2(x, y)).Length;
                if (d < bd) { bd = d; best = a; bh = h; }
            }
        }
        return (best, bh);
    }

    private void BeginBoxDrag(TriggerArea a, int h, int x, int y)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (!RayPlaneY(o, d, a.FloorY, out var hit)) return;
        _boxArea = a; _boxHandle = h; _boxStartHit = hit.Xz;
        _boxStartMin = a.Min; _boxStartMax = a.Max;
        _boxMin = new(a.Min.X, a.Min.Y); _boxMax = new(a.Max.X, a.Max.Y);
    }

    private void UpdateBoxDrag(int x, int y)
    {
        var a = _boxArea!;
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (!RayPlaneY(o, d, a.FloorY, out var hit)) return;
        var delta = hit.Xz - _boxStartHit;
        delta = new(Snap(delta.X, GridSnap), Snap(delta.Y, GridSnap));
        Vector2 mn = new(_boxStartMin.X, _boxStartMin.Y), mx = new(_boxStartMax.X, _boxStartMax.Y);
        const float MinSize = 100;
        bool left = _boxHandle is 0 or 3 or 7, right = _boxHandle is 1 or 2 or 5, near = _boxHandle is 0 or 1 or 4, far = _boxHandle is 2 or 3 or 6;
        if (_boxHandle == 8) { mn += delta; mx += delta; }
        if (left) mn.X = Math.Min(mn.X + delta.X, mx.X - MinSize);
        if (right) mx.X = Math.Max(mx.X + delta.X, mn.X + MinSize);
        if (near) mn.Y = Math.Min(mn.Y + delta.Y, mx.Y - MinSize);
        if (far) mx.Y = Math.Max(mx.Y + delta.Y, mn.Y + MinSize);
        _boxMin = mn; _boxMax = mx;
        _gl.Invalidate();
    }

    /// <summary>Self-check: drags handle <paramref name="h"/> of a story trigger to the screen point of <paramref name="to"/>, through the mouse code path.</summary>
    public bool SelfTestStretch(TriggerArea a, int h, NVec3 to)
    {
        var p = HandleXz(new(a.Min.X, a.Min.Y), new(a.Max.X, a.Max.Y), h);
        if (!_cam.Project(new Vector3(p.X, a.FloorY, p.Y), _gl.Width, _gl.Height, out var from) || !_cam.Project(ToTk(to), _gl.Width, _gl.Height, out var dest)) return false;
        if (HitStoryTrigger((int)from.X, (int)from.Y) is not ({ } hitA, var hitH) || hitA != a || hitH != h) return false;
        BeginBoxDrag(a, h, (int)from.X, (int)from.Y);
        UpdateBoxDrag((int)dest.X, (int)dest.Y);
        EndBoxDrag();
        return true;
    }

    private void EndBoxDrag()
    {
        var a = _boxArea!;
        _boxArea = null; _boxHandle = -1;
        var size = new System.Numerics.Vector2(_boxMax.X - _boxMin.X, _boxMax.Y - _boxMin.Y);
        var centre = new System.Numerics.Vector2((_boxMin.X + _boxMax.X) / 2, (_boxMin.Y + _boxMax.Y) / 2);
        if (centre != a.Center || size != a.Size) StoryTriggerResized?.Invoke(a, centre, size);
        _gl.Invalidate();
    }

    private void DrawTriggerAreas(LineBatch lines)
    {
        if (TriggerAreas is null) return;
        foreach (var a in TriggerAreas)
        {
            bool hi = HighlightFsm is not null && a.TaskType == TriggerArea.TaskStartFsm && a.Fsms.Contains(HighlightFsm);
            if (!ShowTriggerAreas && !hi) continue; // the selected spawn group's area is always shown
            var col = hi ? new Vector4(1f, 0.85f, 0.2f, 1) : a.TaskType == 6 ? new Vector4(1f, 0.5f, 0.15f, 0.9f)
                    : a.TaskType == 7 ? new Vector4(0.6f, 0.6f, 0.65f, 0.7f) : new Vector4(0.7f, 0.45f, 1f, 0.8f);
            var lo = a.Corners.Select(c => new Vector3(c.X, a.FloorY, c.Z)).ToArray();
            var up = lo.Select(c => c + new Vector3(0, a.Height, 0)).ToArray();
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                lines.Add(lo[i], lo[j], col); lines.Add(up[i], up[j], col); lines.Add(lo[i], up[i], col);
            }
        }
    }
    public List<PlacedEntity> Selection { get; } = [];
    public GizmoMode Mode { get; set; } = GizmoMode.Translate;
    public bool Wireframe { get; set; }
    public bool ShowGeometry { get; set; } = true;
    public bool ShowDirections { get; set; } = true;
    /// <summary>Before/after view: ghost marker at each moved placement's original position, linked to where it is now.</summary>
    public bool ShowOriginals { get; set; } = true;
    /// <summary>Player/enemy collision (rCollision *_scr) overlay.</summary>
    public bool ShowCollision { get; set; }
    /// <summary>Enemy navigation mesh (rNavigationMesh) overlay.</summary>
    public bool ShowNavMesh { get; set; }
    private readonly List<(GpuMesh Mesh, OverlayKind Kind)> _overlays = [];
    private readonly List<(GpuMesh Mesh, int Band)> _density = [];
    /// <summary>Enemy density heatmap over the navigation mesh.</summary>
    public bool ShowDensity { get; set; }

    /// <summary>Uploads the heatmap: navmesh triangles grouped by density band (1 = few … 5 = many; 0 not drawn).</summary>
    public void SetDensity(OverlayMesh? nav, int[]? bands)
    {
        _gl.MakeCurrent();
        foreach (var d in _density) d.Mesh.Dispose();
        _density.Clear();
        if (nav is null || bands is null) { Invalidate(); return; }
        foreach (var g in Enumerable.Range(0, bands.Length).Where(t => bands[t] > 0).GroupBy(t => bands[t]))
        {
            var tris = g.ToList();
            var v = new float[tris.Count * 18];
            var idx = new int[tris.Count * 3];
            for (int k = 0; k < tris.Count; k++)
                for (int c = 0; c < 3; c++)
                {
                    var p = nav.Vertices[nav.Indices[tris[k] * 3 + c]];
                    int o = (k * 3 + c) * 6;
                    v[o] = p.X; v[o + 1] = p.Y + 4; v[o + 2] = p.Z; v[o + 4] = 1;
                    idx[k * 3 + c] = k * 3 + c;
                }
            _density.Add((new GpuMesh(v, idx), g.Key));
        }
        Invalidate();
    }

    /// <summary>
    /// Uploads overlay meshes. Triangles are de-indexed with flat normals so the lit shader shades each face.
    /// Collision is drawn only for *_scr resources (the walkable/blocking set; *_eff is a much denser second set).
    /// </summary>
    public void SetOverlays(IEnumerable<OverlayMesh> meshes)
    {
        _gl.MakeCurrent();
        foreach (var o in _overlays) o.Mesh.Dispose();
        _overlays.Clear();
        foreach (var m in meshes)
        {
            if (m.Kind == OverlayKind.Collision && !m.EntryPath.EndsWith("_scr", StringComparison.OrdinalIgnoreCase)) continue;
            var v = new float[m.Indices.Length * 6];
            var idx = new int[m.Indices.Length];
            for (int t = 0; t < m.TriangleCount; t++)
            {
                var a = m.Vertices[m.Indices[t * 3]]; var b = m.Vertices[m.Indices[t * 3 + 1]]; var c = m.Vertices[m.Indices[t * 3 + 2]];
                var n = NVec3.Cross(b - a, c - a);
                n = n.LengthSquared() > 0 ? NVec3.Normalize(n) : NVec3.UnitY;
                if (n.Y < 0) n = -n;
                for (int k = 0; k < 3; k++)
                {
                    var p = k == 0 ? a : k == 1 ? b : c;
                    int o = (t * 3 + k) * 6;
                    v[o] = p.X; v[o + 1] = p.Y; v[o + 2] = p.Z; v[o + 3] = n.X; v[o + 4] = n.Y; v[o + 5] = n.Z;
                    idx[t * 3 + k] = t * 3 + k;
                }
            }
            _overlays.Add((new GpuMesh(v, idx), m.Kind));
        }
        Invalidate();
    }
    public float GridSnap { get; set; }
    public float RotationSnapDegrees { get; set; }
    public HashSet<string> HiddenModels { get; } = new(StringComparer.OrdinalIgnoreCase);
    public float Fps { get; private set; }
    public string? GlInfo { get; private set; }
    public (NVec3 Min, NVec3 Max)? GeometryBounds { get; private set; }

    public float CameraSpeed { get => _cam.Speed; set => _cam.Speed = value; }
    public bool Orthographic { get => _cam.Orthographic; set { _cam.Orthographic = value; Invalidate(); } }

    public event Action? SelectionChanged;
    public event Action<GizmoDragResult>? DragCompleted;
    public event Action? TransformPreview;
    public event Action<NVec3?>? CursorWorld;
    /// <summary>Right-click without dragging: (screen point in the view, entity under it or null, ground point under it or null).</summary>
    public event Action<Point, PlacedEntity?, NVec3?>? ContextRequested;
    /// <summary>The entity under the mouse changed (null = none), with the mouse position in the view.</summary>
    public event Action<PlacedEntity?, Point>? HoverChanged;
    private Point _rightDown; private bool _rightMoved; private PlacedEntity? _hoverEntity;
    public Control GlControl => _gl;

    public StageViewport()
    {
        _gl = new GLControl(new GLControlSettings
        {
            API = ContextAPI.OpenGL, APIVersion = new Version(3, 3), Profile = ContextProfile.Core,
            Flags = ContextFlags.ForwardCompatible, NumberOfSamples = 4, DepthBits = 24,
        }) { Dock = DockStyle.Fill };
        Controls.Add(_gl);
        _gl.Load += (_, _) => InitGl();
        _gl.Paint += (_, _) => Render();
        _gl.Resize += (_, _) => _gl.Invalidate();
        _gl.MouseDown += OnMouseDown;
        _gl.MouseUp += OnMouseUp;
        _gl.MouseMove += OnMouseMove;
        _gl.MouseWheel += OnMouseWheel;
        _gl.KeyDown += (_, e) => OnKey(e, true);
        _gl.KeyUp += (_, e) => OnKey(e, false);
        _gl.PreviewKeyDown += (_, e) => e.IsInputKey = true;
        _gl.LostFocus += (_, _) => _keys.Clear();
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            if (_ready)
            {
                _gl.MakeCurrent();
                foreach (var u in _units.Values) { u?.Mesh.Dispose(); u?.Tex.Dispose(); }
                _stage?.Dispose(); _box?.Dispose(); _diamond?.Dispose(); _lineBatch?.Dispose();
                _lit?.Dispose(); _lines?.Dispose(); _tex?.Dispose(); _textures.Dispose();
            }
        }
        base.Dispose(disposing);
    }

    private const string LitVs = """
        #version 330 core
        layout(location=0) in vec3 aPos; layout(location=1) in vec3 aNormal;
        uniform mat4 uModel; uniform mat4 uViewProj;
        out vec3 vNormal; out vec3 vWorld;
        void main(){ vec4 w = uModel * vec4(aPos,1.0); vWorld = w.xyz;
          vNormal = normalize((uModel * vec4(aNormal,0.0)).xyz); gl_Position = uViewProj * w; }
        """;
    private const string LitFs = """
        #version 330 core
        in vec3 vNormal; in vec3 vWorld; uniform vec4 uColor; uniform int uLit; uniform vec3 uEye;
        out vec4 frag;
        void main(){
          if (uLit == 0) { frag = uColor; return; }
          vec3 n = normalize(vNormal); if (!gl_FrontFacing) n = -n;
          float key = max(dot(n, normalize(vec3(0.35,0.8,0.45))), 0.0);
          float hemi = 0.5 + 0.5*n.y;
          vec3 c = uColor.rgb * (0.30 + 0.35*hemi + 0.45*key);
          float d = length(uEye - vWorld); c = mix(c, vec3(0.16,0.17,0.19), clamp((d-6000.0)/30000.0,0.0,0.6));
          frag = vec4(c, uColor.a); }
        """;
    // Textured stage shader: base map (uv0) modulated by the baked lightmap (uv1). Lightmap scale 2.0 is the usual MT
    // convention and is a visual choice here, not verified against the game's shaders.
    private const string TexVs = """
        #version 330 core
        layout(location=0) in vec3 aPos; layout(location=1) in vec3 aNormal; layout(location=2) in vec2 aUv0; layout(location=3) in vec2 aUv1;
        uniform mat4 uViewProj; uniform mat4 uModel;
        out vec3 vNormal; out vec3 vWorld; out vec2 vUv0; out vec2 vUv1;
        void main(){ vec4 w = uModel * vec4(aPos,1.0); vWorld = w.xyz; vNormal = (uModel * vec4(aNormal,0.0)).xyz;
          vUv0 = aUv0; vUv1 = aUv1; gl_Position = uViewProj * w; }
        """;
    private const string TexFs = """
        #version 330 core
        in vec3 vNormal; in vec3 vWorld; in vec2 vUv0; in vec2 vUv1;
        uniform sampler2D uBase; uniform sampler2D uLight; uniform int uHasBase; uniform int uHasLight; uniform int uAlphaTest;
        uniform vec3 uEye; uniform vec3 uTint; uniform vec3 uLightScale; uniform int uLightRgbm; uniform float uBright;
        uniform int uGame; uniform vec3 uAmbient; uniform vec3 uSkyCol; uniform vec3 uGroundCol; uniform vec3 uSkyDir;
        uniform int uSuns; uniform vec3 uSunDir[4]; uniform vec3 uSunCol[4];
        uniform int uPts; uniform vec3 uPtPos[16]; uniform vec3 uPtCol[16]; uniform vec2 uPtRange[16];
        uniform int uFogOn; uniform vec4 uFogCol; uniform vec2 uFogRange;
        out vec4 frag;
        void main(){
          vec4 b = uHasBase == 1 ? texture(uBase, vUv0) : vec4(0.6,0.6,0.58,1.0);
          if (uAlphaTest == 1 && b.a < 0.4) discard;
          vec3 n = normalize(vNormal); if (!gl_FrontFacing) n = -n;
          vec3 light;
          if (uHasLight == 1) { vec4 l = texture(uLight, vUv1); light = max(l.rgb * 2.0, vec3(0.12)); }
          // Header colour scale / RGBM alpha (uLightScale, uLightRgbm) are passed but not applied: applying them
          // over-exposed s403 against the game, so their meaning is still unconfirmed.
          else if (uGame == 1) {
            // The map's own lights (light links): sky light, suns, lamps; then a soft curve so values above 1 stay readable.
            light = uAmbient + mix(uGroundCol, uSkyCol, 0.5 + 0.5*dot(n, uSkyDir));
            for (int i = 0; i < uSuns; i++) light += uSunCol[i] * max(dot(n, uSunDir[i]), 0.0);
            for (int i = 0; i < uPts; i++) { vec3 L = uPtPos[i] - vWorld; float dl = max(length(L), 1.0);
              float a = 1.0 - smoothstep(uPtRange[i].x, max(uPtRange[i].y, uPtRange[i].x + 1.0), dl);
              light += uPtCol[i] * a * (0.35 + 0.65*max(dot(n, L/dl), 0.0)); }
            light = max(light / (1.0 + 0.3*max(light - 1.0, 0.0)), vec3(0.12));
          }
          else { float key = max(dot(n, normalize(vec3(0.35,0.8,0.45))), 0.0); light = vec3(0.45 + 0.25*(0.5+0.5*n.y) + 0.45*key); }
          vec3 c = b.rgb * light * uTint * uBright;
          float d = length(uEye - vWorld);
          if (uFogOn == 1) c = mix(c, uFogCol.rgb, clamp((d - uFogRange.x) / max(uFogRange.y - uFogRange.x, 1.0), 0.0, 1.0) * clamp(uFogCol.a, 0.0, 1.0));
          else c = mix(c, vec3(0.16,0.17,0.19), clamp((d-30000.0)/90000.0,0.0,0.3));
          frag = vec4(c, 1.0); }
        """;
    private const string LineVs = """
        #version 330 core
        layout(location=0) in vec3 aPos; layout(location=1) in vec4 aColor; uniform mat4 uViewProj; out vec4 vColor;
        void main(){ vColor = aColor; gl_Position = uViewProj * vec4(aPos,1.0); }
        """;
    private const string LineFs = """
        #version 330 core
        in vec4 vColor; out vec4 frag; void main(){ frag = vColor; }
        """;

    private void InitGl()
    {
        _gl.MakeCurrent();
        _lit = new ShaderProgram(LitVs, LitFs);
        _lines = new ShaderProgram(LineVs, LineFs);
        _tex = new ShaderProgram(TexVs, TexFs);
        _box = GpuMesh.Box();
        _diamond = GpuMesh.Diamond();
        _lineBatch = new LineBatch();
        GlInfo = $"{GL.GetString(StringName.Renderer)} / OpenGL {GL.GetString(StringName.Version)}";
        _ready = true;
        _cam.Speed = Math.Max(_cam.Speed, 50);
    }

    public void SetGeometry(IReadOnlyList<MeshGeometry> meshes, Func<string, TexFile?>? textureSource = null)
    {
        if (!_ready) throw new InvalidOperationException("Viewport not initialised.");
        _gl.MakeCurrent();
        _stage?.Dispose();
        _ranges.Clear();
        _subRanges.Clear();
        _textures.Clear();
        _textures.Source = textureSource;
        var verts = new List<float>(); var idx = new List<int>(); var tri = new List<float>();
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        foreach (var m in meshes)
        {
            int baseV = verts.Count / 10, first = idx.Count;
            var mn = new Vector3(float.MaxValue); var mx = new Vector3(float.MinValue);
            for (int i = 0; i < m.Positions.Length; i++)
            {
                var p = m.Positions[i]; var n = m.Normals[i];
                var t0 = i < m.Uv0.Length ? m.Uv0[i] : default; var t1 = i < m.Uv1.Length ? m.Uv1[i] : default;
                verts.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, t0.X, t0.Y, t1.X, t1.Y]);
                mn = Vector3.ComponentMin(mn, new Vector3(p.X, p.Y, p.Z)); mx = Vector3.ComponentMax(mx, new Vector3(p.X, p.Y, p.Z));
            }
            foreach (int t in m.Triangles) idx.Add(baseV + t);
            foreach (var sm in m.SubMeshes) _subRanges.Add((m.Name, first + sm.FirstIndex, sm.IndexCount, sm.BaseMap, sm.LightMap));
            for (int t = 0; t < m.Triangles.Length; t++)
            {
                var p = m.Positions[m.Triangles[t]];
                tri.Add(p.X); tri.Add(p.Y); tri.Add(p.Z);
            }
            if (m.Positions.Length > 0)
            {
                _ranges.Add((m.Name, first, m.Triangles.Length, mn, mx));
                min = Vector3.ComponentMin(min, mn); max = Vector3.ComponentMax(max, mx);
            }
        }
        _stage = new GpuMesh(verts.ToArray(), idx.ToArray(), 10);
        _triPositions = tri.ToArray();
        if (_ranges.Count > 0) GeometryBounds = (new NVec3(min.X, min.Y, min.Z), new NVec3(max.X, max.Y, max.Z));
        ResetView();
        _gl.Invalidate();
    }

    /// <summary>Overview of the whole stage (View → Reset View, Home key).</summary>
    public void ResetView()
    {
        _glideTo = null;
        if (GeometryBounds is not { } b) return;
        var min = ToTk(b.Min); var max = ToTk(b.Max);
        _cam.Yaw = 0; _cam.Pitch = -0.6f;
        _cam.LookAt((min + max) * 0.5f, (max - min).Length * 0.45f);
        _gl.Invalidate();
    }

    /// <summary>Renders one frame and reads it back from the framebuffer (diagnostics and thumbnails).</summary>
    public Bitmap CaptureImage()
    {
        _gl.MakeCurrent();
        Render(swap: false);
        int w = Math.Max(_gl.ClientSize.Width, 1), h = Math.Max(_gl.ClientSize.Height, 1);
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
        GL.ReadBuffer(ReadBufferMode.Back);
        GL.ReadPixels(0, 0, w, h, OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
        bmp.UnlockBits(data);
        bmp.RotateFlip(RotateFlipType.RotateNoneFlipY);
        return bmp;
    }

    /// <summary>Camera state for bookmarks: x, y, z, yaw, pitch, orthographic (0/1), ortho height.</summary>
    public float[] CameraState
    {
        get => [_cam.Position.X, _cam.Position.Y, _cam.Position.Z, _cam.Yaw, _cam.Pitch, _cam.Orthographic ? 1 : 0, _cam.OrthoHeight];
        set
        {
            if (value is not { Length: >= 7 } || value.Any(f => !float.IsFinite(f))) return;
            _glideTo = null;
            _cam.Position = new Vector3(value[0], value[1], value[2]);
            _cam.Yaw = value[3]; _cam.Pitch = Math.Clamp(value[4], -1.55f, 1.55f);
            _cam.Orthographic = value[5] != 0; _cam.OrthoHeight = Math.Max(10, value[6]);
            Invalidate();
        }
    }

    /// <summary>
    /// Axis view around the current point of interest (selection centre, else the point the camera looks at).
    /// "top" is orthographic straight down; "front"/"side" look horizontally along -Z / -X.
    /// </summary>
    public void AxisView(string which)
    {
        var target = Selection.Count > 0 ? Centroid() : _cam.Position + _cam.Forward * Math.Max(_lastHitDistance, 500);
        float extent = Selection.Count > 1
            ? Selection.Select(e => (ToTk(e.Position) - target).Length).Max() * 2.5f + 600
            : Math.Max(1500, _cam.Orthographic ? _cam.OrthoHeight : (target - _cam.Position).Length);
        (_cam.Yaw, _cam.Pitch) = which switch
        {
            "top" => (0f, -1.55f),
            "front" => (0f, 0f),
            "side" => (MathF.PI / 2, 0f),
            _ => (_cam.Yaw, _cam.Pitch),
        };
        _cam.Orthographic = which == "top" || _cam.Orthographic;
        _cam.OrthoHeight = extent;
        _glideTo = null;
        _cam.Position = target - _cam.Forward * Math.Max(extent, 3000);
        Invalidate();
    }

    /// <summary>Camera right vector (world), used to lay formations out across the screen.</summary>
    public NVec3 CameraRight => new(_cam.Right.X, _cam.Right.Y, _cam.Right.Z);

    public string CameraDescription => $"pos {_cam.Position} yaw {_cam.Yaw:F2} pitch {_cam.Pitch:F2}";

    public IEnumerable<string> ModelNames => _ranges.Select(r => r.Name);

    public void FocusSelection()
    {
        if (Selection.Count == 0) return;
        var c = Centroid() + new Vector3(0, 90, 0);
        _glideTo = c - _cam.Forward * 700;
        _gl.Invalidate();
    }

    public void FocusPoint(NVec3 p)
    {
        _glideTo = ToTk(p) + new Vector3(0, 90, 0) - _cam.Forward * 700;
        _gl.Invalidate();
    }

    public new void Invalidate() => _gl.Invalidate();

    private Vector3 Centroid()
    {
        var s = Vector3.Zero;
        foreach (var e in Selection) s += ToTk(e.Position);
        return Selection.Count > 0 ? s / Selection.Count : s;
    }

    private static Vector3 ToTk(NVec3 v) => new(v.X, v.Y, v.Z);
    private static NVec3 ToN(Vector3 v) => new(v.X, v.Y, v.Z);

    private static Vector4 KindColor(PlacedEntity e) => e.Kind switch
    {
        EntityKind.Enemy when e.IsSpawnDisabled => new Vector4(0.45f, 0.45f, 0.48f, 1),
        EntityKind.Enemy => e.SpawnsAtStart ? new Vector4(0.95f, 0.35f, 0.25f, 1) : new Vector4(0.85f, 0.55f, 0.2f, 1),
        EntityKind.Item => new Vector4(0.3f, 0.85f, 0.4f, 1),
        EntityKind.Object => new Vector4(0.35f, 0.65f, 0.95f, 1),
        _ => new Vector4(0.7f, 0.7f, 0.7f, 1),
    };

    private static Vector3 MarkerScale(PlacedEntity e) => e.Kind == EntityKind.Enemy ? new Vector3(50, 180, 50) : new Vector3(40, 40, 40);

    private void Render() => Render(swap: true);

    private void Render(bool swap)
    {
        if (!_ready) return;
        _gl.MakeCurrent();
        int w = Math.Max(_gl.ClientSize.Width, 1), h = Math.Max(_gl.ClientSize.Height, 1);
        GL.Viewport(0, 0, w, h);
        GL.ClearColor(0.16f, 0.17f, 0.19f, 1);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.Enable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        var vp = _cam.View * _cam.Projection(w / (float)h);

        _lit!.Use();
        _lit.Set("uViewProj", vp);
        _lit.Set("uEye", _cam.Position);
        _lit.Set("uLit", 1);
        if (_stage is not null && ShowGeometry && Textured && !Wireframe && _subRanges.Count > 0)
        {
            var frustum = Frustum.FromMatrix(vp);
            var visible = _ranges.Where(r => !HiddenModels.Contains(r.Name) && frustum.Intersects(r.Min, r.Max)).Select(r => r.Name).ToHashSet();
            _tex!.Use();
            _tex.Set("uViewProj", vp);
            _tex.Set("uEye", _cam.Position);
            _tex.Set("uBase", 0); _tex.Set("uLight", 1);
            _tex.Set("uModel", Matrix4.Identity); _tex.Set("uTint", Vector3.One);
            _tex.Set("uBright", Brightness);
            SetGameLights(false);
            if (SeeThroughWalls) { GL.Enable(EnableCap.CullFace); GL.FrontFace(FrontWinding); GL.CullFace(TriangleFace.Back); }
            foreach (var r in _subRanges)
            {
                if (!visible.Contains(r.Model)) continue;
                var (bt, alpha, _) = _textures.Get(r.Base);
                var (lt, lAlpha, lScale) = _textures.Get(r.Light);
                _tex.Set("uLightScale", lScale);
                _tex.Set("uLightRgbm", lAlpha ? 1 : 0);
                GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2D, bt);
                GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2D, lt);
                _tex.Set("uHasBase", bt != 0 ? 1 : 0);
                _tex.Set("uHasLight", lt != 0 && GameLighting ? 1 : 0);
                _tex.Set("uAlphaTest", alpha ? 1 : 0);
                _stage.Draw(r.First, r.Count);
            }
            GL.Disable(EnableCap.CullFace);
            GL.ActiveTexture(TextureUnit.Texture0);
            _lit!.Use();
        }
        else if (_stage is not null && ShowGeometry)
        {
            _lit.Set("uModel", Matrix4.Identity);
            _lit.Set("uColor", new Vector4(0.62f, 0.6f, 0.56f, 1));
            var frustum = Frustum.FromMatrix(vp);
            GL.PolygonMode(MaterialFace.FrontAndBack, Wireframe ? PolygonMode.Line : PolygonMode.Fill);
            foreach (var r in _ranges)
                if (!HiddenModels.Contains(r.Name) && frustum.Intersects(r.Min, r.Max))
                    _stage.Draw(r.First, r.Count);
            GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        }

        // Overlays: translucent fill (pulled towards the camera so it wins over coplanar stage faces) plus edges.
        if (_overlays.Count > 0 && (ShowCollision || ShowNavMesh))
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.DepthMask(false);
            _lit.Set("uModel", Matrix4.Identity);
            foreach (var (mesh, kind) in _overlays)
            {
                if (kind == OverlayKind.Collision ? !ShowCollision : !ShowNavMesh) continue;
                var col = kind == OverlayKind.Collision ? new Vector4(1f, 0.35f, 0.25f, 1) : new Vector4(0.25f, 0.85f, 1f, 1);
                GL.Enable(EnableCap.PolygonOffsetFill);
                GL.PolygonOffset(-1.5f, -4f);
                _lit.Set("uLit", 1);
                _lit.Set("uColor", new Vector4(col.Xyz, 0.20f));
                mesh.Draw();
                GL.Disable(EnableCap.PolygonOffsetFill);
                GL.Enable(EnableCap.PolygonOffsetLine);
                GL.PolygonOffset(-2f, -8f);
                GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
                _lit.Set("uLit", 0);
                _lit.Set("uColor", new Vector4(col.Xyz, 0.75f));
                mesh.Draw();
                GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
                GL.Disable(EnableCap.PolygonOffsetLine);
            }
            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
            _lit.Set("uLit", 1);
        }

        if (ShowDensity && _density.Count > 0)
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.DepthMask(false);
            GL.Enable(EnableCap.PolygonOffsetFill);
            GL.PolygonOffset(-2f, -6f);
            _lit.Set("uModel", Matrix4.Identity);
            _lit.Set("uLit", 0);
            Vector4[] ramp = [default, new(0.2f, 0.4f, 1f, 0.35f), new(0.2f, 0.9f, 0.9f, 0.4f), new(0.4f, 1f, 0.3f, 0.45f), new(1f, 0.85f, 0.2f, 0.5f), new(1f, 0.25f, 0.15f, 0.55f)];
            foreach (var (mesh, band) in _density)
            {
                _lit.Set("uColor", ramp[Math.Clamp(band, 1, ramp.Length - 1)]);
                mesh.Draw();
            }
            GL.Disable(EnableCap.PolygonOffsetFill);
            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
            _lit.Set("uLit", 1);
        }

        // Entity markers (diamond, base at the stored position).
        var lines = _lineBatch!;
        lines.Clear();
        DrawTriggerAreas(lines);
        DrawPlayerStarts(lines);
        DrawCutscenes(lines);
        DrawLights(lines);
        var modelled = new List<(PlacedEntity E, UnitGpu U)>();
        foreach (var e in Entities)
        {
            if (!IsVisible(e)) continue;
            var p = ToTk(e.Position);
            var sc = MarkerScale(e);
            bool sel = Selection.Contains(e);
            var col = sel ? new Vector4(1f, 0.95f, 0.3f, 1) : KindColor(e);
            var unit = ShowUnitModels && !Wireframe ? UnitMesh(e.UnitClass, SkinOf(e)) : null;
            if (unit is not null) modelled.Add((e, unit));
            else
            {
                var m = Matrix4.CreateScale(sc) * Matrix4.CreateRotationY(e.Angle.Y) * Matrix4.CreateTranslation(p + new Vector3(0, sc.Y * 0.5f, 0));
                _lit.Set("uModel", m);
                _lit.Set("uColor", col);
                _diamond!.Draw();
            }
            if (ShowDirections)
            {
                var fwd = new Vector3(MathF.Sin(e.Angle.Y), 0, MathF.Cos(e.Angle.Y));
                var b = p + new Vector3(0, 20, 0);
                lines.Add(b, b + fwd * 120, sel ? new Vector4(1, 1, 0.4f, 1) : new Vector4(col.Xyz * 0.9f, 1));
            }
            if (sel) lines.Circle(p + new Vector3(0, 2, 0), 60, new Vector4(1, 0.95f, 0.3f, 1), 24);
            if (ShowOriginals && !e.IsAdded && e.Position != e.OriginalPosition)
            {
                var o = ToTk(e.OriginalPosition);
                var ghost = new Vector4(0.75f, 0.75f, 0.8f, 0.9f);
                lines.Circle(o + new Vector3(0, 2, 0), 45, ghost, 16);
                lines.Add(o + new Vector3(0, 5, 0), p + new Vector3(0, 5, 0), new Vector4(0.95f, 0.95f, 1f, 0.85f));
            }
        }
        UnitGpu? preview = PreviewUnit is { } pu ? UnitMesh(pu, PreviewSkin) : null;
        if (modelled.Count > 0 || preview is not null)
        {
            _tex!.Use();
            _tex.Set("uViewProj", vp); _tex.Set("uEye", _cam.Position);
            _tex.Set("uBase", 0); _tex.Set("uLight", 1); _tex.Set("uHasLight", 0); _tex.Set("uBright", Brightness);
            SetGameLights(true);
            GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2D, 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            foreach (var (e, u) in modelled)
            {
                bool sel = Selection.Contains(e);
                _tex.Set("uModel", Matrix4.CreateRotationY(e.Angle.Y) * Matrix4.CreateTranslation(ToTk(e.Position)));
                // Tint: normal, selected (warm highlight) or not spawned (grey).
                _tex.Set("uTint", sel ? new Vector3(1.6f, 1.45f, 0.6f) : e.IsSpawnDisabled ? new Vector3(0.45f) : Vector3.One);
                foreach (var sub in u.Subs)
                {
                    var (bt, alpha, _) = u.Tex.Get(sub.Base);
                    GL.BindTexture(TextureTarget.Texture2D, bt);
                    _tex.Set("uHasBase", bt != 0 ? 1 : 0);
                    _tex.Set("uAlphaTest", alpha ? 1 : 0);
                    u.Mesh.Draw(sub.First, sub.Count);
                }
            }
            if (preview is not null)
            {
                _tex.Set("uModel", _previewBase * Matrix4.CreateRotationY(PreviewYaw));
                _tex.Set("uTint", Vector3.One);
                foreach (var sub in preview.Subs)
                {
                    var (bt, alpha, _) = preview.Tex.Get(sub.Base);
                    GL.BindTexture(TextureTarget.Texture2D, bt);
                    _tex.Set("uHasBase", bt != 0 ? 1 : 0);
                    _tex.Set("uAlphaTest", alpha ? 1 : 0);
                    preview.Mesh.Draw(sub.First, sub.Count);
                }
            }
            _lit.Use();
        }
        _lines!.Use();
        _lines.Set("uViewProj", vp);
        lines.Draw();
        if (StoryTriggers is { Count: > 0 })
        {
            // Drawn through walls so the handles can always be grabbed.
            GL.Disable(EnableCap.DepthTest);
            lines.Clear();
            DrawStoryTriggers(lines);
            lines.Draw();
            GL.Enable(EnableCap.DepthTest);
        }

        if (Selection.Count > 0) DrawGizmo(vp);
        if (_boxSelecting) DrawBox(w, h);

        if (!swap) return;
        _gl.SwapBuffers();
        _frames++;
        double now = _clock.Elapsed.TotalSeconds;
        if (now - _fpsTime >= 0.5) { Fps = (float)(_frames / (now - _fpsTime)); _frames = 0; _fpsTime = now; }
    }

    /// <summary>
    /// The skin to draw for a placed enemy: its mMontageNo (docs/FILE_FORMATS.md, MTG). 0xFFFFFFFF (the game picks one)
    /// and out-of-range values draw the default look.
    /// </summary>
    public static int? SkinOf(PlacedEntity e) =>
        e.Kind == EntityKind.Enemy && e.Info.GetInteger("mMontageNo") is { } m && m is >= 0 and < 0xFFFF ? (int)m : null;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, MeshGeometry?> _posed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Works out the posed shape of every model the entities need, on any thread (map opening runs it on a worker
    /// while the progress window shows), so the first frame only has to upload them.
    /// </summary>
    public void PrepareUnits(IEnumerable<PlacedEntity> entities, int? motion, Func<string, UnitModel?> models)
    {
        var keys = entities.Select(e => (e.UnitClass, Skin: SkinOf(e))).Distinct().ToList();
        Parallel.ForEach(keys, k =>
        {
            try
            {
                var model = models(k.UnitClass);
                int? skin = k.Skin is { } s0 && model?.Montage is not null && s0 < model.SkinCount ? k.Skin : null;
                _posed.TryAdd($"{k.UnitClass}#{skin}@{motion}", model?.Posed(motion, skin));
            }
            catch { /* drawn as a marker */ }
        });
    }

    private UnitGpu? UnitMesh(string unitClass, int? skin = null)
    {
        if (UnitModels is null) return null;
        var model = UnitModels(unitClass);
        if (skin is { } sk0 && (model?.Montage is null || sk0 >= model.SkinCount)) skin = null;
        string key = skin is { } k ? $"{unitClass}#{k}" : unitClass;
        if (_units.TryGetValue(key, out var u)) return u;
        u = null;
        var posed = _posed.TryRemove($"{unitClass}#{skin}@{PoseMotion}", out var pre) ? pre : model?.Posed(PoseMotion, skin);
        if (posed is { } g && g.Triangles.Length > 0)
        {
            var verts = new float[g.Positions.Length * 10];
            for (int i = 0; i < g.Positions.Length; i++)
            {
                var p = g.Positions[i]; var n = g.Normals[i]; var t = i < g.Uv0.Length ? g.Uv0[i] : default;
                verts[i * 10] = p.X; verts[i * 10 + 1] = p.Y; verts[i * 10 + 2] = p.Z;
                verts[i * 10 + 3] = n.X; verts[i * 10 + 4] = n.Y; verts[i * 10 + 5] = n.Z;
                verts[i * 10 + 6] = t.X; verts[i * 10 + 7] = t.Y;
            }
            u = new UnitGpu(new GpuMesh(verts, g.Triangles, 10), g.SubMeshes.Select(s => (s.FirstIndex, s.IndexCount, s.BaseMap)).ToList(),
                            new TextureCache { Source = model.Textures });
        }
        _units[key] = u;
        return u;
    }

    private void DrawGizmo(Matrix4 vp)
    {
        var c = Centroid();
        float s = _cam.ScreenScale(c);
        GL.Disable(EnableCap.DepthTest);
        var lines = _lineBatch!;
        lines.Clear();
        if (Mode == GizmoMode.Translate)
        {
            _lit!.Use();
            _lit.Set("uLit", 0);
            void Axis(GizmoHandle hnd, Vector3 dir, Vector4 col)
            {
                var hc = (_hover == hnd || _drag == hnd) ? new Vector4(1, 1, 0.3f, 1) : col;
                float t = s * 0.035f;
                var shaft = Matrix4.CreateScale(new Vector3(t) + dir * (s - t)) * Matrix4.CreateTranslation(c + dir * s * 0.5f);
                _lit.Set("uModel", shaft); _lit.Set("uColor", hc); _box!.Draw();
                var tip = Matrix4.CreateScale(new Vector3(t * 3)) * Matrix4.CreateTranslation(c + dir * s);
                _lit.Set("uModel", tip); _diamond!.Draw();
            }
            Axis(GizmoHandle.X, Vector3.UnitX, new Vector4(0.9f, 0.25f, 0.25f, 1));
            Axis(GizmoHandle.Y, Vector3.UnitY, new Vector4(0.3f, 0.85f, 0.3f, 1));
            Axis(GizmoHandle.Z, Vector3.UnitZ, new Vector4(0.3f, 0.45f, 0.95f, 1));
            var pc = (_hover == GizmoHandle.PlaneXZ || _drag == GizmoHandle.PlaneXZ) ? new Vector4(1, 1, 0.3f, 0.8f) : new Vector4(0.8f, 0.8f, 0.8f, 0.6f);
            var plane = Matrix4.CreateScale(new Vector3(s * 0.25f, s * 0.01f, s * 0.25f)) * Matrix4.CreateTranslation(c + new Vector3(s * 0.2f, 0, s * 0.2f));
            _lit.Set("uModel", plane); _lit.Set("uColor", pc); _box!.Draw();
            _lit.Set("uLit", 1);
        }
        else
        {
            var rc = (_hover == GizmoHandle.RotateY || _drag == GizmoHandle.RotateY) ? new Vector4(1, 1, 0.3f, 1) : new Vector4(0.3f, 0.85f, 0.3f, 1);
            lines.Circle(c, s * 0.9f, rc, 96);
            lines.Circle(c + new Vector3(0, s * 0.01f, 0), s * 0.88f, rc, 96);
            if (Selection.Count == 1)
            {
                float yaw = Selection[0].Angle.Y;
                lines.Add(c, c + new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)) * s * 0.9f, new Vector4(1, 1, 1, 1));
            }
        }
        _lines!.Use();
        _lines.Set("uViewProj", vp);
        lines.Draw();
        GL.Enable(EnableCap.DepthTest);
    }

    private void DrawBox(int w, int h)
    {
        var a = _boxStart; var b = _lastMouse;
        Vector3 P(float x, float y) => new(2 * x / w - 1, 1 - 2 * y / h, 0);
        var lines = _lineBatch!;
        lines.Clear();
        var col = new Vector4(0.4f, 0.7f, 1f, 1);
        Vector3 p0 = P(a.X, a.Y), p1 = P(b.X, a.Y), p2 = P(b.X, b.Y), p3 = P(a.X, b.Y);
        lines.Add(p0, p1, col); lines.Add(p1, p2, col); lines.Add(p2, p3, col); lines.Add(p3, p0, col);
        GL.Disable(EnableCap.DepthTest);
        _lines!.Use();
        _lines.Set("uViewProj", Matrix4.Identity);
        lines.Draw();
        GL.Enable(EnableCap.DepthTest);
    }

    // ---------------------------------------------------------------- input

    /// <summary>
    /// Menu shortcuts while the 3D view has focus. The GL view is a native child window, so its key presses never reach
    /// the form's menu shortcut handling (Ctrl+D etc. did nothing after clicking in the view). Return true when handled.
    /// </summary>
    public Func<Keys, bool>? ShortcutHandler { get; set; }

    /// <summary>Gives the 3D view keyboard focus, as a click in it does.</summary>
    public void FocusView() => _gl.Focus();

    private void OnKey(KeyEventArgs e, bool down)
    {
        if (down && !_looking && ShortcutHandler?.Invoke(e.KeyData) == true) { e.Handled = true; e.SuppressKeyPress = true; return; }
        if (down) _keys.Add(e.KeyCode); else _keys.Remove(e.KeyCode);
        if (!down || _looking) return;
        switch (e.KeyCode)
        {
            case Keys.F: FocusSelection(); break;
            case Keys.Home: ResetView(); break;
            case Keys.W: Mode = GizmoMode.Translate; _gl.Invalidate(); break;
            case Keys.E: Mode = GizmoMode.Rotate; _gl.Invalidate(); break;
            case Keys.Oemplus or Keys.Add: CameraSpeed = Math.Min(CameraSpeed * 1.5f, 20000); break;
            case Keys.OemMinus or Keys.Subtract: CameraSpeed = Math.Max(CameraSpeed / 1.5f, 20); break;
        }
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Min(now - _lastFrame, 0.1);
        _lastFrame = now;
        if (_glideTo is { } target)
        {
            _cam.Position = Vector3.Lerp(_cam.Position, target, 1 - MathF.Exp(-dt * 12));
            if ((_cam.Position - target).Length < 1) { _cam.Position = target; _glideTo = null; }
            _gl.Invalidate();
        }
        var move = Vector3.Zero;
        // Arrow keys / Page Up / Page Down move the camera without holding a mouse button.
        var flat = Vector3.Normalize(new Vector3(_cam.Forward.X, 0, _cam.Forward.Z) + new Vector3(0.0001f, 0, 0));
        if (_keys.Contains(Keys.Up)) move += flat;
        if (_keys.Contains(Keys.Down)) move -= flat;
        if (_keys.Contains(Keys.Right)) move += _cam.Right;
        if (_keys.Contains(Keys.Left)) move -= _cam.Right;
        if (_keys.Contains(Keys.PageUp)) move += Vector3.UnitY;
        if (_keys.Contains(Keys.PageDown)) move -= Vector3.UnitY;
        if (_looking)
        {
            if (_keys.Contains(Keys.W)) move += _cam.Forward;
            if (_keys.Contains(Keys.S)) move -= _cam.Forward;
            if (_keys.Contains(Keys.D)) move += _cam.Right;
            if (_keys.Contains(Keys.A)) move -= _cam.Right;
            if (_keys.Contains(Keys.E)) move += Vector3.UnitY;
            if (_keys.Contains(Keys.Q)) move -= Vector3.UnitY;
        }
        if (move != Vector3.Zero)
        {
            _glideTo = null;
            float speed = _cam.Speed * (_keys.Contains(Keys.ShiftKey) ? 4 : 1);
            _cam.Position += Vector3.Normalize(move) * speed * dt;
            _gl.Invalidate();
        }
    }

    private void OnMouseWheel(object? sender, MouseEventArgs e)
    {
        float step = e.Delta / 120f;
        if (_looking) { CameraSpeed = Math.Clamp(CameraSpeed * MathF.Pow(1.2f, step), 20, 20000); return; }
        if (_cam.Orthographic) { _cam.OrthoHeight = Math.Max(50, _cam.OrthoHeight * MathF.Pow(0.85f, step)); _gl.Invalidate(); return; }
        // Zoom toward whatever is under the cursor: each notch covers a fixed share of the remaining distance,
        // so it slows down near the target and never flies past it.
        var from = _glideTo ?? _cam.Position;
        var (o, d) = _cam.Ray(e.X, e.Y, _gl.Width, _gl.Height);
        float dist = PointDistance(o, d) ?? _lastHitDistance;
        dist = Math.Max((from - o).Length + dist, 1) - (from - o).Length;
        var point = o + d * dist;
        float share = step > 0 ? 1 - MathF.Pow(0.75f, step) : -(MathF.Pow(1 / 0.75f, -step) - 1);
        var to = from + (point - from) * share;
        if (step > 0 && (point - to).Length < 40) to = point - Vector3.Normalize(point - from) * 40; // stop short of the surface
        _glideTo = to;
        _gl.Invalidate();
    }

    /// <summary>Distance along a ray to the stage surface or an entity, whichever is nearer.</summary>
    private float? PointDistance(Vector3 o, Vector3 d)
    {
        float? best = RaycastGeometry(o, d);
        foreach (var e in Entities)
        {
            if (!IsVisible(e)) continue;
            var sc = MarkerScale(e);
            if (RaySphere(o, d, ToTk(e.Position) + new Vector3(0, sc.Y * 0.5f, 0), Math.Max(sc.X, sc.Y) * 0.5f, out float t) && (best is null || t < best))
                best = t;
        }
        if (best is { } b) _lastHitDistance = Math.Clamp(b, 50, 50000);
        return best;
    }

    /// <summary>Diagnostics: zooms with the wheel at a pixel and reports where the targeted point ends up on screen.</summary>
    public string ZoomSelfTest(int x, int y, int notches)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (PointDistance(o, d) is not { } t) return "zoom test: nothing under the pixel";
        var p = o + d * t;
        for (int i = 0; i < Math.Abs(notches); i++)
            OnMouseWheel(this, new MouseEventArgs(MouseButtons.None, 0, x, y, notches > 0 ? 120 : -120));
        if (_glideTo is { } g) { _cam.Position = g; _glideTo = null; }
        _cam.Project(p, _gl.Width, _gl.Height, out var px);
        return $"zoom test: {notches} notches at ({x},{y}); distance {t:F0} -> {(p - _cam.Position).Length:F0}; point now at ({px.X:F0},{px.Y:F0})";
    }

    /// <summary>Glides the camera so the point under the cursor ends up centred and close (double-click).</summary>
    private void FlyToCursor(int x, int y)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (PointDistance(o, d) is not { } t) return;
        var p = o + d * t;
        // Turn to face the point, then glide to a comfortable viewing distance.
        var dir = Vector3.Normalize(p - _cam.Position);
        _cam.Yaw = MathF.Atan2(dir.X, -dir.Z);
        _cam.Pitch = Math.Clamp(MathF.Asin(Math.Clamp(dir.Y, -1, 1)), -1.55f, 1.55f);
        _glideTo = p - _cam.Forward * Math.Min(600, t);
        _gl.Invalidate();
    }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        _gl.Focus();
        _lastMouse = e.Location;
        _glideTo = null;
        if (e.Button == MouseButtons.Right) { _looking = true; _gl.Capture = true; _rightDown = e.Location; _rightMoved = false; return; }
        if (e.Button == MouseButtons.Middle)
        {
            _panning = true;
            var (po, pd) = _cam.Ray(e.X, e.Y, _gl.Width, _gl.Height);
            _panDepth = Vector3.Dot(pd, _cam.Forward) * (PointDistance(po, pd) ?? _lastHitDistance);
            return;
        }
        if (e.Button == MouseButtons.Left && e.Clicks == 2 && (ModifierKeys & (Keys.Alt | Keys.Shift | Keys.Control)) == 0)
        {
            FlyToCursor(e.X, e.Y);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if ((ModifierKeys & Keys.Alt) != 0)
        {
            _orbiting = true;
            // Orbit around the point under the cursor; fall back to the selection, then to a point ahead.
            var (oo, od) = _cam.Ray(e.X, e.Y, _gl.Width, _gl.Height);
            _orbitPivot = PointDistance(oo, od) is { } ot ? oo + od * ot
                        : Selection.Count > 0 ? Centroid() : _cam.Position + _cam.Forward * _lastHitDistance;
            return;
        }
        if (Selection.Count > 0)
        {
            var h = HitGizmo(e.X, e.Y);
            if (h != GizmoHandle.None) { BeginDrag(h, e.X, e.Y); return; }
        }
        if ((ModifierKeys & (Keys.Shift | Keys.Control)) == 0 && HitStoryTrigger(e.X, e.Y) is ({ } sa, var sh))
        {
            BeginBoxDrag(sa, sh, e.X, e.Y);
            if (_boxArea is not null) return;
        }
        if (_placeHandler is { } place && (ModifierKeys & (Keys.Shift | Keys.Control)) == 0)
        {
            var (po, pd) = _cam.Ray(e.X, e.Y, _gl.Width, _gl.Height);
            if (RaycastGeometry(po, pd) is { } t)
            {
                var hit = po + pd * t;
                PlaceHandler = null;
                place(new NVec3(hit.X, hit.Y, hit.Z));
            }
            return;
        }
        if ((ModifierKeys & Keys.Shift) != 0) { _boxSelecting = true; _boxStart = e.Location; return; }
        PickAt(e.X, e.Y, (ModifierKeys & Keys.Control) != 0);
    }

    private void OnMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            _looking = false; _gl.Capture = false; _keys.Clear();
            if (!_rightMoved) ContextRequested?.Invoke(e.Location, EntityAt(e.X, e.Y), SurfaceAt(e.X, e.Y));
        }
        if (e.Button == MouseButtons.Middle) _panning = false;
        if (e.Button == MouseButtons.Left)
        {
            _orbiting = false;
            if (_drag != GizmoHandle.None) EndDrag();
            if (_boxArea is not null) EndBoxDrag();
            if (_boxSelecting) { _boxSelecting = false; BoxSelect(_boxStart, e.Location, (ModifierKeys & Keys.Control) != 0); }
        }
        _gl.Invalidate();
    }

    private long _lastCursorPick;

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        int dx = e.X - _lastMouse.X, dy = e.Y - _lastMouse.Y;
        _lastMouse = e.Location;
        if (_looking)
        {
            if (Math.Abs(e.X - _rightDown.X) + Math.Abs(e.Y - _rightDown.Y) > 4) _rightMoved = true;
            if (_rightMoved) { _cam.Look(dx * 0.004f, -dy * 0.004f); _gl.Invalidate(); }
            return;
        }
        if (_orbiting) { _cam.Orbit(_orbitPivot, dx * 0.006f, -dy * 0.006f); _gl.Invalidate(); return; }
        if (_panning)
        {
            // Grab-and-drag: the point under the cursor stays under the cursor.
            float k = _cam.Orthographic ? _cam.OrthoHeight / Math.Max(_gl.Height, 1)
                    : 2 * Math.Max(_panDepth, 10) * MathF.Tan(_cam.FieldOfView / 2) / Math.Max(_gl.Height, 1);
            _cam.Position += (-_cam.Right * dx + _cam.Up * dy) * k;
            _gl.Invalidate(); return;
        }
        if (_drag != GizmoHandle.None) { UpdateDrag(e.X, e.Y); return; }
        if (_boxArea is not null) { UpdateBoxDrag(e.X, e.Y); return; }
        if (_boxSelecting) { _gl.Invalidate(); return; }
        {
            var (ha, hh) = HitStoryTrigger(e.X, e.Y);
            if (ha != _boxHoverArea || hh != _boxHoverHandle)
            {
                _boxHoverArea = ha; _boxHoverHandle = hh;
                _gl.Cursor = ha is null ? Cursors.Default : hh == 8 ? Cursors.SizeAll : hh is 4 or 6 ? Cursors.SizeNS : hh is 5 or 7 ? Cursors.SizeWE : hh is 0 or 2 ? Cursors.SizeNESW : Cursors.SizeNWSE;
                _gl.Invalidate();
            }
        }
        if (Selection.Count > 0)
        {
            var h = HitGizmo(e.X, e.Y);
            if (h != _hover) { _hover = h; _gl.Invalidate(); }
        }
        long t = _clock.ElapsedMilliseconds;
        if (t - _lastCursorPick > 100)
        {
            _lastCursorPick = t;
            var (o, d) = _cam.Ray(e.X, e.Y, _gl.Width, _gl.Height);
            float? hit = RaycastGeometry(o, d);
            CursorWorld?.Invoke(hit is { } dist ? ToN(o + d * dist) : null);
            var he = EntityAt(e.X, e.Y);
            if (he != _hoverEntity) { _hoverEntity = he; HoverChanged?.Invoke(he, e.Location); }
        }
    }

    // ---------------------------------------------------------------- picking

    /// <summary>The visible entity under a point of the view (not hidden behind geometry), or null.</summary>
    public PlacedEntity? EntityAt(int x, int y)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        float? geo = RaycastGeometry(o, d);
        PlacedEntity? best = null; float bestT = float.MaxValue;
        foreach (var e in Entities)
        {
            if (!IsVisible(e)) continue;
            var sc = MarkerScale(e);
            var c = ToTk(e.Position) + new Vector3(0, sc.Y * 0.5f, 0);
            float r = Math.Max(sc.X, sc.Y) * 0.5f;
            if (RaySphere(o, d, c, r, out float t) && t < bestT) { bestT = t; best = e; }
        }
        return best is not null && geo is { } g && bestT > g + 150 ? null : best;
    }

    /// <summary>The stage surface under a point of the view, or null.</summary>
    public NVec3? SurfaceAt(int x, int y)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        return RaycastGeometry(o, d) is { } t ? ToN(o + d * t) : null;
    }

    /// <summary>Selects the entity under the point (keeps the selection when it is already part of it).</summary>
    public void SelectAt(PlacedEntity? e)
    {
        if (e is null || Selection.Contains(e)) return;
        Selection.Clear(); Selection.Add(e);
        SelectionChanged?.Invoke();
        _gl.Invalidate();
    }

    private void PickAt(int x, int y, bool toggle)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        float? geo = RaycastGeometry(o, d);
        PlacedEntity? best = null; float bestT = float.MaxValue;
        foreach (var e in Entities)
        {
            if (!IsVisible(e)) continue;
            var sc = MarkerScale(e);
            var c = ToTk(e.Position) + new Vector3(0, sc.Y * 0.5f, 0);
            float r = Math.Max(sc.X, sc.Y) * 0.5f;
            if (RaySphere(o, d, c, r, out float t) && t < bestT) { bestT = t; best = e; }
        }
        // Markers occluded by geometry are not pickable unless the ray hits them first (with tolerance).
        if (best is not null && geo is { } g && bestT > g + 150) best = null;
        if (!toggle) Selection.Clear();
        if (best is not null)
        {
            if (toggle && Selection.Contains(best)) Selection.Remove(best); else Selection.Add(best);
        }
        SelectionChanged?.Invoke();
        _gl.Invalidate();
    }

    private void BoxSelect(Point a, Point b, bool add)
    {
        var rect = Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        if (!add) Selection.Clear();
        if (rect.Width > 2 && rect.Height > 2)
            foreach (var e in Entities)
                if (IsVisible(e) && _cam.Project(ToTk(e.Position), _gl.Width, _gl.Height, out var px) &&
                    rect.Contains((int)px.X, (int)px.Y) && !Selection.Contains(e))
                    Selection.Add(e);
        SelectionChanged?.Invoke();
    }

    public void SetSelection(IEnumerable<PlacedEntity> entities)
    {
        Selection.Clear();
        Selection.AddRange(entities);
        _gl.Invalidate();
    }

    private static bool RaySphere(Vector3 o, Vector3 d, Vector3 c, float r, out float t)
    {
        var oc = o - c;
        float b = Vector3.Dot(oc, d), cc = Vector3.Dot(oc, oc) - r * r, disc = b * b - cc;
        t = 0;
        if (disc < 0) return false;
        t = -b - MathF.Sqrt(disc);
        if (t < 0) t = -b + MathF.Sqrt(disc);
        return t >= 0;
    }

    /// <summary>Möller–Trumbore against all visible stage triangles. Returns the nearest hit distance.</summary>
    public float? RaycastGeometry(Vector3 o, Vector3 d)
    {
        float best = float.MaxValue;
        var p = _triPositions;
        foreach (var r in _ranges)
        {
          if (HiddenModels.Contains(r.Name) || !RayBox(o, d, r.Min, r.Max)) continue;
          int end = Math.Min(p.Length, (r.First + r.Count) * 3);
          for (int i = r.First * 3; i + 8 < end; i += 9)
          {
            var v0 = new Vector3(p[i], p[i + 1], p[i + 2]);
            var e1 = new Vector3(p[i + 3], p[i + 4], p[i + 5]) - v0;
            var e2 = new Vector3(p[i + 6], p[i + 7], p[i + 8]) - v0;
            var h = Vector3.Cross(d, e2);
            float a = Vector3.Dot(e1, h);
            if (a > -1e-6f && a < 1e-6f) continue;
            float f = 1 / a; var s = o - v0;
            float u = f * Vector3.Dot(s, h);
            if (u < 0 || u > 1) continue;
            var q = Vector3.Cross(s, e1);
            float v = f * Vector3.Dot(d, q);
            if (v < 0 || u + v > 1) continue;
            float t = f * Vector3.Dot(e2, q);
            if (t > 0.01f && t < best) best = t;
          }
        }
        return best < float.MaxValue ? best : null;
    }

    private static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max)
    {
        float t0 = 0, t1 = float.MaxValue;
        for (int a = 0; a < 3; a++)
        {
            float inv = 1 / (MathF.Abs(d[a]) < 1e-9f ? 1e-9f : d[a]);
            float n = (min[a] - 1 - o[a]) * inv, f = (max[a] + 1 - o[a]) * inv;
            if (n > f) (n, f) = (f, n);
            t0 = Math.Max(t0, n); t1 = Math.Min(t1, f);
            if (t0 > t1) return false;
        }
        return true;
    }

    /// <summary>Height of the first stage surface below <paramref name="p"/> (searched from 100 units above).</summary>
    public float? GroundBelow(NVec3 p)
    {
        var o = new Vector3(p.X, p.Y + 100, p.Z);
        float? t = RaycastGeometry(o, -Vector3.UnitY);
        return t is { } d ? o.Y - d : null;
    }

    // ---------------------------------------------------------------- gizmo

    private GizmoHandle HitGizmo(int x, int y)
    {
        var c = Centroid();
        float s = _cam.ScreenScale(c);
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (Mode == GizmoMode.Rotate)
        {
            if (!RayPlaneY(o, d, c.Y, out var hit)) return GizmoHandle.None;
            float r = (hit - c).Xz.Length;
            return MathF.Abs(r - s * 0.9f) < s * 0.1f ? GizmoHandle.RotateY : GizmoHandle.None;
        }
        if (RayPlaneY(o, d, c.Y, out var ph))
        {
            var rel = ph - c;
            if (rel.X > s * 0.075f && rel.X < s * 0.325f && rel.Z > s * 0.075f && rel.Z < s * 0.325f) return GizmoHandle.PlaneXZ;
        }
        GizmoHandle best = GizmoHandle.None; float bestDist = s * 0.08f;
        foreach (var (hnd, axis) in new[] { (GizmoHandle.X, Vector3.UnitX), (GizmoHandle.Y, Vector3.UnitY), (GizmoHandle.Z, Vector3.UnitZ) })
        {
            float dist = RaySegmentDistance(o, d, c, c + axis * s * 1.05f);
            if (dist < bestDist) { bestDist = dist; best = hnd; }
        }
        return best;
    }

    private static bool RayPlaneY(Vector3 o, Vector3 d, float y, out Vector3 hit)
    {
        hit = default;
        if (MathF.Abs(d.Y) < 1e-5f) return false;
        float t = (y - o.Y) / d.Y;
        if (t < 0) return false;
        hit = o + d * t;
        return true;
    }

    private static float RaySegmentDistance(Vector3 o, Vector3 d, Vector3 a, Vector3 b)
    {
        var u = b - a; float len = u.Length; u /= len;
        var w = o - a;
        float du = Vector3.Dot(d, u), denom = 1 - du * du;
        float sRay, tSeg;
        if (denom < 1e-6f) { sRay = 0; tSeg = Vector3.Dot(w, u); }
        else
        {
            sRay = (du * Vector3.Dot(w, u) - Vector3.Dot(w, d)) / denom;
            tSeg = (Vector3.Dot(w, u) - du * Vector3.Dot(w, d)) / denom;
        }
        sRay = Math.Max(sRay, 0); tSeg = Math.Clamp(tSeg, 0, len);
        return ((o + d * sRay) - (a + u * tSeg)).Length;
    }

    private static float AxisParam(Vector3 o, Vector3 d, Vector3 c, Vector3 axis)
    {
        var w = o - c;
        float da = Vector3.Dot(d, axis), denom = 1 - da * da;
        if (denom < 1e-6f) return Vector3.Dot(w, axis);
        return (Vector3.Dot(w, axis) - da * Vector3.Dot(w, d)) / denom;
    }

    private static Vector3 AxisOf(GizmoHandle h) => h switch
    {
        GizmoHandle.X => Vector3.UnitX, GizmoHandle.Y => Vector3.UnitY, _ => Vector3.UnitZ,
    };

    private void BeginDrag(GizmoHandle h, int x, int y)
    {
        _drag = h;
        _dragCenter = Centroid();
        _dragBefore = Selection.Select(e => (e.Position, e.Angle)).ToList();
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        if (h is GizmoHandle.X or GizmoHandle.Y or GizmoHandle.Z) _dragStartParam = AxisParam(o, d, _dragCenter, AxisOf(h));
        else if (RayPlaneY(o, d, _dragCenter.Y, out var hit))
        {
            _dragStartPoint = hit;
            _dragStartAngle = MathF.Atan2(hit.X - _dragCenter.X, hit.Z - _dragCenter.Z);
        }
    }

    private float Snap(float v, float step) => step > 0 ? MathF.Round(v / step) * step : v;

    private void UpdateDrag(int x, int y)
    {
        var (o, d) = _cam.Ray(x, y, _gl.Width, _gl.Height);
        Vector3 delta = Vector3.Zero; float dYaw = 0;
        switch (_drag)
        {
            case GizmoHandle.X or GizmoHandle.Y or GizmoHandle.Z:
                var axis = AxisOf(_drag);
                delta = axis * Snap(AxisParam(o, d, _dragCenter, axis) - _dragStartParam, GridSnap);
                break;
            case GizmoHandle.PlaneXZ:
                if (!RayPlaneY(o, d, _dragCenter.Y, out var hit)) return;
                delta = hit - _dragStartPoint;
                delta = new Vector3(Snap(delta.X, GridSnap), 0, Snap(delta.Z, GridSnap));
                break;
            case GizmoHandle.RotateY:
                if (!RayPlaneY(o, d, _dragCenter.Y, out var rh)) return;
                float ang = MathF.Atan2(rh.X - _dragCenter.X, rh.Z - _dragCenter.Z);
                dYaw = ang - _dragStartAngle;
                if (RotationSnapDegrees > 0) dYaw = Snap(dYaw, MathHelper.DegreesToRadians(RotationSnapDegrees));
                break;
        }
        for (int i = 0; i < Selection.Count; i++)
        {
            var (p0, a0) = _dragBefore[i];
            Selection[i].Position = p0 + ToN(delta);
            if (dYaw != 0) Selection[i].Angle = a0 with { Y = WrapPi(a0.Y + dYaw) };
        }
        TransformPreview?.Invoke();
        _gl.Invalidate();
    }

    private static float WrapPi(float a)
    {
        while (a > MathF.PI) a -= MathF.Tau;
        while (a < -MathF.PI) a += MathF.Tau;
        return a;
    }

    private void EndDrag()
    {
        var h = _drag;
        _drag = GizmoHandle.None;
        bool changed = Selection.Select((e, i) => e.Position != _dragBefore[i].Pos || e.Angle != _dragBefore[i].Ang).Any(c => c);
        if (!changed) return;
        string what = h == GizmoHandle.RotateY ? "Rotate" : "Move";
        DragCompleted?.Invoke(new GizmoDragResult(Selection.ToList(), _dragBefore,
            $"{what} {(Selection.Count == 1 ? Selection[0].DisplayName : $"{Selection.Count} entities")}", h == GizmoHandle.Y));
    }
}

/// <summary>View-frustum planes for bounding-box culling.</summary>
internal readonly struct Frustum
{
    private readonly Vector4[] _planes;
    private Frustum(Vector4[] p) => _planes = p;

    public static Frustum FromMatrix(Matrix4 m)
    {
        // Row-vector convention (v * M): planes come from the matrix columns.
        Vector4 c0 = m.Column0, c1 = m.Column1, c2 = m.Column2, c3 = m.Column3;
        var p = new[] { c3 + c0, c3 - c0, c3 + c1, c3 - c1, c3 + c2, c3 - c2 };
        return new Frustum(p);
    }

    public bool Intersects(Vector3 min, Vector3 max)
    {
        foreach (var p in _planes)
        {
            var v = new Vector3(p.X >= 0 ? max.X : min.X, p.Y >= 0 ? max.Y : min.Y, p.Z >= 0 ? max.Z : min.Z);
            if (p.X * v.X + p.Y * v.Y + p.Z * v.Z + p.W < 0) return false;
        }
        return true;
    }
}

using System.Numerics;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.App;

/// <summary>
/// Lighting &amp; Fog: fog distance, colour and strength, and the brightness of the map's lights, glow and fill light.
/// Every change is one undoable command; values are recomputed from the map's own files each time.
/// Distances are shown in metres (game units / 100).
/// </summary>
public sealed class LightingForm : Form
{
    private readonly Func<StageDocument?> _stage;
    private readonly Action<IEditCommand> _execute;
    private readonly ComboBox _preset = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly NumericUpDown _fogStart = Num(0, 500, 1), _fogEnd = Num(1, 1000, 1), _strength = Num(0, 100, 0),
                                   _light = Num(0, 300, 0), _bloom = Num(0, 300, 0), _ambient = Num(0, 300, 0);
    private readonly Button _color = new() { Width = 120, Height = 26, FlatStyle = FlatStyle.Flat, Text = "" };
    private readonly Button _reset = new() { Text = "Back to the map's own lighting", AutoSize = true };
    private readonly Label _info = new() { AutoSize = false, Height = 84, Dock = DockStyle.Bottom, Padding = new Padding(8, 4, 8, 4) };
    private bool _loading;

    private sealed record Preset(string Name, Func<LightingSettings, LightingSettings>? Make)
    {
        public override string ToString() => Name;
    }

    private static readonly Preset[] Presets =
    [
        new("Choose a look…", null),
        new("The map's own", o => o),
        new("Light haze", o => o with { FogStart = 1000, FogEnd = 6000, FogColor = o.FogColor with { W = 0.6f } }),
        new("Thick fog (Silent Hill)", o => o with { FogStart = 0, FogEnd = 500, FogColor = new(0.62f, 0.62f, 0.6f, 1) }),
        new("Overcast (thick fog, dim sun)", o => o with { FogStart = 0, FogEnd = 500, FogColor = new(0.55f, 0.55f, 0.55f, 1), LightScale = 0.3f, BloomScale = 0.2f, AmbientScale = 0.8f }),
        new("Red fog", o => o with { FogStart = 0, FogEnd = 1500, FogColor = new(1, 0.05f, 0.05f, 0.9f) }),
        new("Dusk", o => o with { FogStart = 500, FogEnd = 4000, FogColor = new(0.55f, 0.3f, 0.2f, 0.8f), LightScale = 0.55f, AmbientScale = 0.7f }),
        new("Dark night", o => o with { FogStart = 0, FogEnd = 2500, FogColor = new(0.02f, 0.03f, 0.06f, 1), LightScale = 0.12f, BloomScale = 0.3f, AmbientScale = 0.35f }),
    ];

    public LightingForm(Func<StageDocument?> stage, Action<IEditCommand> execute)
    {
        _stage = stage; _execute = execute;
        Text = "Lighting & Fog"; Width = 470; Height = 550; FormBorderStyle = FormBorderStyle.Sizable; MinimizeBox = false; MaximizeBox = false;
        ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        _preset.Items.AddRange(Presets);
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10), AutoScroll = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string label, Control c, string tip)
        {
            var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 0, 0) };
            grid.Controls.Add(l); grid.Controls.Add(c);
            var tt = new ToolTip(); tt.SetToolTip(l, tip); tt.SetToolTip(c, tip);
        }
        void Header(string text)
        {
            var l = new Label { Text = text, AutoSize = true, Font = new Font(Theme.UiFont, FontStyle.Bold), Margin = new Padding(0, 12, 0, 2) };
            grid.Controls.Add(l); grid.SetColumnSpan(l, 2);
        }
        Row("Quick look", _preset, "Pick a ready-made look, then fine-tune it below.");
        Header("Fog");
        Row("Fog starts at (metres)", _fogStart, "Things nearer than this have no fog.");
        Row("Fully foggy at (metres)", _fogEnd, "Things this far away disappear into the fog. Lower = thicker fog.");
        Row("Fog colour", _color, "Click to pick the colour of the fog.");
        Row("Fog strength (%)", _strength, "100 = things far away are completely hidden; lower lets them show through.");
        Header("Light (% of the map's own)");
        Row("Sun and lamps", _light, "Brightness of the sun and the map's other lights. 100 = unchanged.");
        Row("Glow (bloom)", _bloom, "The bright glow around sunlit and shiny things. 100 = unchanged.");
        Row("Fill light (shadows)", _ambient, "How bright shadowed areas are. 100 = unchanged.");
        grid.Controls.Add(new Label()); grid.Controls.Add(_reset);
        _info.Text = "The 3D view shows your fog and light when View > Lighting > Game Lighting is on. " +
                     "They go into your mod when you build. Ctrl+Z undoes a change.";
        Controls.Add(grid); Controls.Add(_info);
        Theme.Apply(this);
        _info.ForeColor = Theme.TextDim;

        foreach (var n in new[] { _fogStart, _fogEnd, _strength, _light, _bloom, _ambient }) n.ValueChanged += (_, _) => Commit();
        _color.Click += (_, _) =>
        {
            var l = _stage()?.Lighting; if (l is null) return;
            var c = l.Settings.FogColor;
            using var dlg = new ColorDialog { FullOpen = true, Color = ToColor(c) };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            Run(l, l.Settings with { FogColor = new Vector4(dlg.Color.R / 255f, dlg.Color.G / 255f, dlg.Color.B / 255f, c.W) });
        };
        _preset.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _preset.SelectedItem is not Preset { Make: { } make } || _stage()?.Lighting is not { } l) return;
            Run(l, make(l.Original));
        };
        _reset.Click += (_, _) => { if (_stage()?.Lighting is { } l) Run(l, l.Original); };
        RefreshFromStage();
    }

    private static NumericUpDown Num(decimal min, decimal max, int decimals) =>
        new() { Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = decimals > 0 ? 1 : 5, Width = 120 };

    private static Color ToColor(Vector4 c) =>
        Color.FromArgb((int)Math.Clamp(c.X * 255, 0, 255), (int)Math.Clamp(c.Y * 255, 0, 255), (int)Math.Clamp(c.Z * 255, 0, 255));

    private void Run(StageLighting l, LightingSettings s)
    {
        if (s == l.Settings) { RefreshFromStage(); return; }
        try { _execute(new SetLightingCommand(l, s)); }
        catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "Lighting & Fog", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        RefreshFromStage();
    }

    private void Commit()
    {
        if (_loading || _stage()?.Lighting is not { } l) return;
        float start = (float)_fogStart.Value * 100, end = (float)_fogEnd.Value * 100;
        if (end <= start) end = start + 100;
        var s = l.Settings with
        {
            FogStart = start, FogEnd = end, FogColor = l.Settings.FogColor with { W = (float)_strength.Value / 100 },
            LightScale = (float)_light.Value / 100, BloomScale = (float)_bloom.Value / 100, AmbientScale = (float)_ambient.Value / 100,
        };
        // Keep the map's exact values when a box still shows them (no rounding changes).
        if (Math.Abs(s.FogStart - l.Original.FogStart) < 1) s = s with { FogStart = l.Original.FogStart };
        if (Math.Abs(s.FogEnd - l.Original.FogEnd) < 1) s = s with { FogEnd = l.Original.FogEnd };
        if (Math.Abs(s.FogColor.W - l.Original.FogColor.W) < 0.005f && s.FogColor.AsVector3() == l.Original.FogColor.AsVector3()) s = s with { FogColor = l.Original.FogColor };
        Run(l, s);
    }

    /// <summary>Shows the current stage's values (after opening a map, undo or redo).</summary>
    public void RefreshFromStage()
    {
        _loading = true;
        try
        {
            var l = _stage()?.Lighting;
            foreach (Control c in new Control[] { _fogStart, _fogEnd, _strength, _light, _bloom, _ambient, _color, _preset, _reset }) c.Enabled = l is not null;
            if (l is null) { Text = "Lighting & Fog (open a map first)"; return; }
            var s = l.Settings;
            Text = l.IsModified ? "Lighting & Fog (changed)" : "Lighting & Fog";
            Set(_fogStart, s.FogStart / 100); Set(_fogEnd, s.FogEnd / 100); Set(_strength, s.FogColor.W * 100);
            Set(_light, s.LightScale * 100); Set(_bloom, s.BloomScale * 100); Set(_ambient, s.AmbientScale * 100);
            _color.BackColor = ToColor(s.FogColor);
            _preset.SelectedIndex = 0;
        }
        finally { _loading = false; }
    }

    private static void Set(NumericUpDown n, float v) => n.Value = Math.Clamp((decimal)Math.Round(v, n.DecimalPlaces), n.Minimum, n.Maximum);
}

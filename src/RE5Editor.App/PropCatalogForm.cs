using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;
using RE5Editor.App.Viewport;

namespace RE5Editor.App;

/// <summary>
/// Entities → Prop Catalogue (Ctrl+Shift+O): every prop the game places on any map (crates, drums, barrels, vehicles …) with a
/// 3D preview. "Add to map" places one (next click on the ground); Grid Snap, Rotation Snap and Arrange Selection line them up.
/// </summary>
internal sealed class PropCatalogForm : Form
{
    public sealed record Callbacks(Func<StageDocument?> Stage, Func<string> Variant, Func<string> ModeName, Action<string> Add);

    private readonly UnitModelLibrary _lib;
    private readonly string _archiveDir;
    private readonly AppSettings _settings;
    private readonly Callbacks _cb;
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false, MultiSelect = false };
    private readonly TextBox _filter = new() { PlaceholderText = "Search props…", Dock = DockStyle.Top };
    private readonly StageViewport _preview = new() { Dock = DockStyle.Fill };
    private readonly Label _title = new() { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 4, 0), Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
    private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 72, Padding = new Padding(8, 4, 8, 0) };
    private readonly CheckBox _allModes = new() { Text = "Also add to the other Mercenaries modes (No Mercy, Reunion)", AutoSize = true, Padding = new Padding(8, 8, 0, 0) };
    private readonly Button _add = new() { Text = "Add to map", AutoSize = true, Height = 32 };
    private readonly Button _rename = new() { Text = "Name it…", AutoSize = true, Height = 32 };
    private readonly System.Windows.Forms.Timer _spin = new() { Interval = 33 };
    private string? _unit;
    private CatalogThumbnails? _thumbs;
    public int ThumbsRemaining => _thumbs?.Remaining ?? 0;

    public string? CurrentUnit => _unit;

    public PropCatalogForm(UnitModelLibrary lib, string archiveDir, AppSettings settings, Callbacks cb)
    {
        _lib = lib; _archiveDir = archiveDir; _settings = settings; _cb = cb;
        Text = "Prop catalogue"; Width = 1000; Height = 680; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(760, 480);
        _list.Columns.Add("Name", 200); _list.Columns.Add("Type", _settings.AdvancedMode ? 80 : 0); _list.Columns.Add("On map / from", 96); _list.Columns.Add("Section", 170); _list.ShowGroups = false;
        _list.SelectedIndexChanged += (_, _) => { if (_list.SelectedItems.Count == 1) Show((string)_list.SelectedItems[0].Tag!); };
        _filter.TextChanged += (_, _) => Fill();
        _add.Click += (_, _) => { if (_unit is not null) _cb.Add(_unit); };
        _rename.Click += (_, _) => Rename();
        new ToolTip().SetToolTip(_add, "Then click the ground in the map where it should lie. Undo with Ctrl+Z.");

        var left = new Panel { Dock = DockStyle.Left, Width = 390 };
        left.Controls.Add(_list); left.Controls.Add(_filter);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 76, Padding = new Padding(6, 4, 0, 0) };
        actions.Controls.AddRange([_add, _rename, _allModes, _why]);
        _allModes.Checked = _settings.AddToAllModes;
        _allModes.CheckedChanged += (_, _) => { _settings.AddToAllModes = _allModes.Checked; _settings.Save(); };
        new ToolTip().SetToolTip(_allModes, "Each mode keeps its own enemies and items. With this on, one click puts the prop into every Mercenaries mode of this map.");
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_preview); right.Controls.Add(_title); right.Controls.Add(actions); right.Controls.Add(_info);
        Controls.Add(right); Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 }); Controls.Add(left);
        Theme.Apply(this);

        _preview.UnitModels = _lib.GetForCatalog;
        _preview.ShowUnitModels = true;
        _spin.Tick += (_, _) => { if (_preview.PreviewUnit is not null && !_preview.ContainsFocus) { _preview.PreviewYaw += 0.015f; _preview.Invalidate(); } };
        Shown += (_, _) => { Fill(); _spin.Start(); };
        Activated += (_, _) => UpdateButtons();
        _thumbs = new CatalogThumbnails(_preview, _lib, _list);
        _thumbs.Progress += n => Text = n > 0 ? $"Prop catalogue (making pictures: {n} left)" : "Prop catalogue";
        FormClosed += (_, _) => { _spin.Dispose(); _thumbs.Dispose(); };
    }

    public void Fill()
    {
        string? keep = _unit;
        var entries = PropCatalog.Build(_cb.Stage(), _cb.Variant(), _settings.PropNames);
        string q = _filter.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear(); _list.Groups.Clear();
        var groups = new Dictionary<PropCatalog.Status, ListViewGroup>
        {
            [PropCatalog.Status.OnThisMap] = new($"On this map ({_cb.ModeName()})"),
            [PropCatalog.Status.Confirmed] = new("From other maps: checked in game"),
            [PropCatalog.Status.Untested] = new("From other maps: not tried in game yet"),
            [PropCatalog.Status.Crashes] = new("Vehicles: crash the game (preview only)"),
        };
        foreach (var g in groups.Values) _list.Groups.Add(g);
        foreach (var e in entries)
        {
            if (q.Length > 0 && !e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !e.UnitClass.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            var it = new ListViewItem([e.Name, e.UnitClass, e.OnMap > 0 ? e.OnMap.ToString() : e.FromStage ?? "", groups[e.Status].Header], groups[e.Status]) { Tag = e.UnitClass };
            if (!e.NameKnown || e.Status == PropCatalog.Status.Crashes) it.ForeColor = Theme.TextDim;
            _list.Items.Add(it);
            if (e.UnitClass == keep) it.Selected = true;
        }
        _list.EndUpdate();
        _thumbs?.Attach();
        if (_list.SelectedItems.Count == 0 && _list.Items.Count > 0) _list.Items[0].Selected = true;
    }

    public void Show(string unit)
    {
        _unit = unit;
        var m = _lib.GetForCatalog(unit);
        _title.Text = _settings.AdvancedMode || PropCatalog.NameOf(unit, _settings.PropNames) is null ? $"{PropCatalog.NameOf(unit, _settings.PropNames) ?? "Not named yet"}   ·   {unit}" : PropCatalog.NameOf(unit, _settings.PropNames)!;
        _preview.PreviewUnit = m is null ? null : unit;
        _preview.PreviewYaw = 0;
        if (_preview.IsReady) _preview.FramePreview(); else _preview.HandleCreated += (_, _) => BeginInvoke(_preview.FramePreview);
        _preview.Invalidate();
        string tag = "";
        _info.Text = (m is null ? "No 3D picture for this one." : !_settings.AdvancedMode ? "" : $"Model {m.ModelPath}{(m.ModelGuessed ? " (the only model in its archive)" : "")}.") + tag
                     + "\nTip: Entities menu → Grid Snap, Rotation Snap and Arrange Selection line props up; Ctrl+D duplicates the selection.";
        UpdateButtons();
    }

    private readonly Label _why = new() { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = SystemColors.GrayText, Padding = new Padding(8, 8, 0, 0), Visible = false };

    private void UpdateButtons()
    {
        var st = _cb.Stage();
        bool can = st is not null && _unit is not null && AddPropCommand.CanAdd(st, _cb.Variant(), _unit);
        _add.Enabled = can;
        bool story = st is not null && Core.Editing.StoryHelp.IsStory(_cb.Variant());
        string? why = st is not null && _unit is not null && !can && story ? Core.Editing.StoryHelp.WhyNoProp(st, _unit) : null;
        _why.Text = why ?? ""; _why.Visible = why is not null;
        _allModes.Visible = !story;
        _add.Text = st is null ? "Add to map (open a map first)" : can ? story ? "Add to map (there from the start)" : $"Add to map ({_cb.ModeName()})"
                    : _unit is not null && PropCatalog.CrashesGame(_unit) ? "Crashes the game: can't be added" : "Can't be added to this map";
    }

    private void Rename()
    {
        if (_unit is null) return;
        string cur = _settings.PropNames.GetValueOrDefault(_unit) ?? PropCatalog.NameOf(_unit) ?? "";
        using var f = new Form { Text = $"Name {_unit}", Width = 380, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
        var tb = new TextBox { Text = cur, Dock = DockStyle.Top };
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 32 };
        f.Controls.Add(new Label { Text = "A name you'll recognise (only stored on this PC):", Dock = DockStyle.Top, Height = 24 });
        f.Controls.Add(tb); f.Controls.Add(ok); f.AcceptButton = ok;
        Theme.Apply(f);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        if (string.IsNullOrWhiteSpace(tb.Text)) _settings.PropNames.Remove(_unit); else _settings.PropNames[_unit] = tb.Text.Trim();
        _settings.Save();
        Fill(); Show(_unit);
    }

    public Bitmap CapturePreview() => _preview.CaptureImage();
}

using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;
using RE5Editor.App.Viewport;

namespace RE5Editor.App;

/// <summary>
/// Entities → Item Catalogue (Ctrl+Shift+I): every item and weapon archive of the game with a 3D preview. "Add to map" places
/// one in the open map (next click on the ground). Modeless.
/// </summary>
internal sealed class ItemCatalogForm : Form
{
    public sealed record Callbacks(Func<StageDocument?> Stage, Func<string> Variant, Func<string> ModeName, Action<string> Add);

    private readonly UnitModelLibrary _lib;
    private readonly string _archiveDir;
    private readonly AppSettings _settings;
    private readonly Callbacks _cb;
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false, MultiSelect = false };
    private readonly TextBox _filter = new() { PlaceholderText = "Search items…", Dock = DockStyle.Top };
    private readonly StageViewport _preview = new() { Dock = DockStyle.Fill };
    private readonly Label _title = new() { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 4, 0), Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
    private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(8, 4, 8, 0) };
    private readonly CheckBox _allModes = new() { Text = "Also add to the other Mercenaries modes (No Mercy, Reunion)", AutoSize = true, Padding = new Padding(8, 8, 0, 0) };
    private readonly Button _add = new() { Text = "Add to map", AutoSize = true, Height = 32 };
    private readonly Button _rename = new() { Text = "Name it…", AutoSize = true, Height = 32 };
    private readonly System.Windows.Forms.Timer _spin = new() { Interval = 33 };
    private IReadOnlyList<string> _units = [];
    private string? _unit;
    private CatalogThumbnails? _thumbs;
    public int ThumbsRemaining => _thumbs?.Remaining ?? 0;

    public string? CurrentUnit => _unit;

    public ItemCatalogForm(UnitModelLibrary lib, string archiveDir, AppSettings settings, Callbacks cb)
    {
        _lib = lib; _archiveDir = archiveDir; _settings = settings; _cb = cb;
        Text = "Item catalogue"; Width = 1000; Height = 680; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(760, 480);
        _list.Columns.Add("Name", 200); _list.Columns.Add("Type", _settings.AdvancedMode ? 80 : 0); _list.Columns.Add("On this map", 86); _list.Columns.Add("Section", 150); _list.ShowGroups = false;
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
        new ToolTip().SetToolTip(_allModes, "Each mode keeps its own enemies and items. With this on, one click puts the item into every Mercenaries mode of this map.");
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_preview); right.Controls.Add(_title); right.Controls.Add(actions); right.Controls.Add(_info);
        Controls.Add(right); Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 }); Controls.Add(left);
        Theme.Apply(this);

        _preview.UnitModels = _lib.GetForCatalog;
        _preview.ShowUnitModels = true;
        _spin.Tick += (_, _) => { if (_preview.PreviewUnit is not null && !_preview.ContainsFocus) { _preview.PreviewYaw += 0.015f; _preview.Invalidate(); } };
        Shown += (_, _) => { _units = ItemCatalog.UnitClasses(_archiveDir); Fill(); _spin.Start(); };
        Activated += (_, _) => UpdateButtons();
        _thumbs = new CatalogThumbnails(_preview, _lib, _list);
        _thumbs.Progress += n => Text = n > 0 ? $"Item catalogue (making pictures: {n} left)" : "Item catalogue";
        FormClosed += (_, _) => { _spin.Dispose(); _thumbs.Dispose(); };
    }

    public void Fill()
    {
        string? keep = _unit;
        var entries = ItemCatalog.Build(_units, _cb.Stage(), _cb.Variant(), _settings.ItemNames);
        string q = _filter.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear(); _list.Groups.Clear();
        var groups = Enum.GetValues<ItemCatalog.Category>().ToDictionary(c => c, c => new ListViewGroup(ItemCatalog.CategoryName(c)));
        foreach (var g in groups.Values) _list.Groups.Add(g);
        foreach (var e in entries)
        {
            if (q.Length > 0 && !e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !e.UnitClass.Contains(q, StringComparison.OrdinalIgnoreCase)
                && !ItemCatalog.CategoryName(e.Category).Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            var it = new ListViewItem([e.Name, e.UnitClass, e.OnMap > 0 ? e.OnMap.ToString() : "", groups[e.Category].Header], groups[e.Category]) { Tag = e.UnitClass };
            if (!e.NameKnown) it.ForeColor = Theme.TextDim;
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
        _title.Text = _settings.AdvancedMode || ItemCatalog.NameOf(unit, _settings.ItemNames) is null ? $"{ItemCatalog.NameOf(unit, _settings.ItemNames) ?? "Not named yet"}   ·   {unit}" : ItemCatalog.NameOf(unit, _settings.ItemNames)!;
        _preview.PreviewUnit = m is null ? null : unit;
        _preview.PreviewYaw = 0;
        if (_preview.IsReady) _preview.FramePreview(); else _preview.HandleCreated += (_, _) => BeginInvoke(_preview.FramePreview);
        _preview.Invalidate();
        string tag = ItemCatalog.Tags.TryGetValue(unit, out var t) ? $" Game tag: {t}." : "";
        _info.Text = (m is null ? "No 3D picture for this one." : !_settings.AdvancedMode ? "" : $"Model {m.ModelPath}{(m.ModelGuessed ? " (the only model in its archive)" : "")}.") + tag
                     + "\nDrag in the preview to look around (right mouse), scroll to zoom.";
        UpdateButtons();
    }

    private readonly Label _why = new() { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = SystemColors.GrayText, Padding = new Padding(8, 8, 0, 0), Visible = false };

    private void UpdateButtons()
    {
        var st = _cb.Stage();
        bool can = st is not null && _unit is not null && AddItemCommand.CanAdd(st, _cb.Variant(), _unit);
        _add.Enabled = can;
        bool story = st is not null && Core.Editing.StoryHelp.IsStory(_cb.Variant());
        string? why = st is not null && _unit is not null && !can && story ? Core.Editing.StoryHelp.WhyNoItem(st, _unit) : null;
        _why.Text = why ?? ""; _why.Visible = why is not null;
        _allModes.Visible = !story;
        _add.Text = st is null ? "Add to map (open a map first)" : can ? story ? "Add to map (there from the start)" : $"Add to map ({_cb.ModeName()})" : "Can't be added to this map";
    }

    private void Rename()
    {
        if (_unit is null) return;
        string cur = _settings.ItemNames.GetValueOrDefault(_unit) ?? ItemCatalog.NameOf(_unit) ?? "";
        using var f = new Form { Text = $"Name {_unit}", Width = 380, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
        var tb = new TextBox { Text = cur, Dock = DockStyle.Top };
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 32 };
        f.Controls.Add(new Label { Text = "A name you'll recognise (only stored on this PC):", Dock = DockStyle.Top, Height = 24 });
        f.Controls.Add(tb); f.Controls.Add(ok); f.AcceptButton = ok;
        Theme.Apply(f);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        if (string.IsNullOrWhiteSpace(tb.Text)) _settings.ItemNames.Remove(_unit); else _settings.ItemNames[_unit] = tb.Text.Trim();
        _settings.Save();
        Fill(); Show(_unit);
    }

    public Bitmap CapturePreview() => _preview.CaptureImage();
}

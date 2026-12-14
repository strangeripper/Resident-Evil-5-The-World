using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;
using RE5Editor.App.Viewport;

namespace RE5Editor.App;

/// <summary>
/// Entities → Enemy Catalogue (Ctrl+Shift+E): every enemy and character archive of the game with a 3D preview and its
/// skins (MTG montages). From here an enemy can be added to the open map (at the start of the match) in a chosen skin, or
/// the chosen skin given to the selected enemies. Modeless.
/// </summary>
internal sealed class EnemyCatalogForm : Form
{
    public sealed record Callbacks(
        Func<StageDocument?> Stage, Func<string> Variant, Func<string> ModeName,
        Action<string, uint> Add, Action<string, uint> ApplySkin, Func<IReadOnlyList<PlacedEntity>> SelectedEnemies);

    private readonly UnitModelLibrary _lib;
    private readonly string _archiveDir;
    private readonly AppSettings _settings;
    private readonly Callbacks _cb;
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false, MultiSelect = false };
    private readonly TextBox _filter = new() { PlaceholderText = "Search enemies…", Dock = DockStyle.Top };
    private readonly StageViewport _preview = new() { Dock = DockStyle.Fill };
    private readonly Label _title = new() { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 4, 0), Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
    private readonly Label _info = new() { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(8, 4, 8, 0) };
    private readonly Button _prev = new() { Text = "◀", Width = 36, Height = 30 };
    private readonly Button _next = new() { Text = "▶", Width = 36, Height = 30 };
    private readonly Label _skinLabel = new() { AutoSize = true, Padding = new Padding(4, 7, 8, 0) };
    private readonly CheckBox _random = new() { Text = "Usual look (as on the game's own maps)", AutoSize = true, Padding = new Padding(8, 5, 0, 0) };
    private readonly CheckBox _allModes = new() { Text = "Also add to the other Mercenaries modes (No Mercy, Reunion)", AutoSize = true, Padding = new Padding(8, 8, 0, 0) };
    private readonly Button _add = new() { Text = "Add to map (at the start)", AutoSize = true, Height = 32 };
    private readonly ToolTip _addTip = new();
    private readonly Label _why = new() { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = SystemColors.GrayText, Padding = new Padding(8, 8, 0, 0), Visible = false };
    private const string StoryTipText = "Story maps bring their enemies in through scripted events. Enemies you add get the editor's own " +
        "trigger around them (a light blue box, about 12 m across), so they appear when the player walks into it. Drag the box's " +
        "corners or sides to stretch it. Undo with Ctrl+Z.";
    private const string AddTipText = "Adds one of these enemies to the map you have open, in the current game mode. It is there when the match starts. Undo with Ctrl+Z.";
    private readonly Button _apply = new() { Text = "Give selected enemies this skin", AutoSize = true, Height = 32 };
    private readonly Button _rename = new() { Text = "Name it…", AutoSize = true, Height = 32 };
    private readonly System.Windows.Forms.Timer _spin = new() { Interval = 33 };
    private IReadOnlyList<string> _units = [];
    private string? _unit;
    private CatalogThumbnails? _thumbs;
    public int ThumbsRemaining => _thumbs?.Remaining ?? 0;
    private List<int> _skins = [];
    private int _skinPos;

    public string? CurrentUnit => _unit;
    public int? CurrentSkin => _skins.Count > 0 ? _skins[_skinPos] : null;

    public EnemyCatalogForm(UnitModelLibrary lib, string archiveDir, AppSettings settings, Callbacks cb)
    {
        _lib = lib; _archiveDir = archiveDir; _settings = settings; _cb = cb;
        Text = "Enemy catalogue"; Width = 1100; Height = 700; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(800, 500);
        _list.Columns.Add("Name", 190); _list.Columns.Add("Type", _settings.AdvancedMode ? 120 : 0); _list.Columns.Add("On this map", 90); _list.Columns.Add("Section", 170); _list.ShowGroups = false;
        _list.SelectedIndexChanged += (_, _) => { if (_list.SelectedItems.Count == 1) Show((string)_list.SelectedItems[0].Tag!); };
        _filter.TextChanged += (_, _) => Fill();
        _prev.Click += (_, _) => StepSkin(-1);
        _next.Click += (_, _) => StepSkin(1);
        _random.CheckedChanged += (_, _) => UpdateSkinUi();
        _add.Click += (_, _) => { if (_unit is not null) _cb.Add(_unit, ChosenSkin()); UpdateButtons(); };
        _apply.Click += (_, _) => { if (_unit is not null) _cb.ApplySkin(_unit, ChosenSkin()); };
        _rename.Click += (_, _) => Rename();
        _addTip.SetToolTip(_add, AddTipText);
        new ToolTip().SetToolTip(_apply, "Selected enemies of this type get the skin shown here.");
        new ToolTip().SetToolTip(_random, "Keeps the skin setting this enemy type has in the game: for townsfolk that means a different look each time.");

        var left = new Panel { Dock = DockStyle.Left, Width = 420 };
        left.Controls.Add(_list); left.Controls.Add(_filter);
        var skinBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(6, 4, 0, 0) };
        skinBar.Controls.AddRange([new Label { Text = "Skin:", AutoSize = true, Padding = new Padding(0, 7, 2, 0) }, _prev, _skinLabel, _next, _random]);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 76, Padding = new Padding(6, 4, 0, 0) };
        actions.Controls.AddRange([_add, _apply, _rename, _allModes, _why]);
        _allModes.Checked = _settings.AddToAllModes;
        _allModes.CheckedChanged += (_, _) => { _settings.AddToAllModes = _allModes.Checked; _settings.Save(); };
        new ToolTip().SetToolTip(_allModes, "Each mode keeps its own enemies and items. With this on, one click puts the enemy into every Mercenaries mode of this map.");
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_preview); right.Controls.Add(_title); right.Controls.Add(skinBar); right.Controls.Add(actions); right.Controls.Add(_info);
        Controls.Add(right); Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 }); Controls.Add(left);
        Theme.Apply(this);

        _preview.UnitModels = _lib.GetForCatalog;
        _preview.PoseMotion = settings.PoseMotion;
        _preview.ShowUnitModels = true;
        _spin.Tick += (_, _) => { if (_preview.PreviewUnit is not null && !_preview.ContainsFocus) { _preview.PreviewYaw += 0.012f; _preview.Invalidate(); } };
        Shown += (_, _) => { _units = EnemyCatalog.UnitClasses(_archiveDir); Fill(); _spin.Start(); };
        Activated += (_, _) => UpdateButtons();
        _thumbs = new CatalogThumbnails(_preview, _lib, _list);
        _thumbs.Progress += n => Text = n > 0 ? $"Enemy catalogue (making pictures: {n} left)" : "Enemy catalogue";
        FormClosed += (_, _) => { _spin.Dispose(); _thumbs.Dispose(); };
    }

    private uint ChosenSkin() => _random.Checked || CurrentSkin is null ? Core.Editing.AddEnemyCommand.RandomSkin : (uint)CurrentSkin.Value;

    public void Fill()
    {
        string? keep = _unit;
        var entries = EnemyCatalog.Build(_units, _cb.Stage(), _cb.Variant(), _settings.EnemyNames);
        string q = _filter.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear(); _list.Groups.Clear();
        string mode = _cb.ModeName();
        // Story maps have no start list: an added enemy copies a nearby one and comes in with it (AddEnemyCommand.StoryCandidates).
        bool story = _cb.Stage() is { } stg && !Core.Editing.AddEnemyCommand.HasStartTable(stg, _cb.Variant());
        string where = story ? "On this map" : $"On this map ({mode})"; // story maps have one layout, no mode name
        var groups = new Dictionary<EnemyCatalog.Group, ListViewGroup>
        {
            [EnemyCatalog.Group.BossOnThisMap] = new($"Bosses o{where[1..]}"),
            [EnemyCatalog.Group.OnThisMap] = new($"{where}: can be added"),
            [EnemyCatalog.Group.Addable] = new("From other maps: can be added too"),
            [EnemyCatalog.Group.NewKind] = new("From other maps, new kind of record (not tested in game yet)"),
            [EnemyCatalog.Group.Other] = new("Other enemies and characters (preview only: this map has no matching record)"),
        };
        foreach (var g in groups.Values) _list.Groups.Add(g);
        foreach (var e in entries)
        {
            if (q.Length > 0 && !e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !e.UnitClass.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            string section = e.Group == EnemyCatalog.Group.NewKind ? EnemyCatalog.NewKindLabel(e.UnitClass) : groups[e.Group].Header;
            var it = new ListViewItem([e.Name, e.UnitClass, e.OnMap > 0 ? e.OnMap.ToString() : "", section], groups[e.Group]) { Tag = e.UnitClass };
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
        _skins = m?.Montage?.UsableSkins.Select(k => k.Index).ToList() ?? [];
        _skinPos = 0;
        _random.Checked = true; // safest default: the look the game gives this type; the arrows pick a fixed skin
        string name = EnemyCatalog.NameOf(unit, _settings.EnemyNames) ?? "Not named yet";
        _title.Text = _settings.AdvancedMode ? $"{name}   ·   {unit}" : name;
        _preview.PreviewUnit = m is null ? null : unit;
        _preview.PreviewYaw = 0;
        UpdateSkinUi();
        if (_preview.IsReady) _preview.FramePreview(); else _preview.HandleCreated += (_, _) => BeginInvoke(_preview.FramePreview);
        string model = m is null ? "No 3D picture for this one." : !_settings.AdvancedMode ? "" : $"Model {m.ModelPath}{(m.ModelGuessed ? " (picked as the largest model in the archive)" : "")}.";
        _info.Text = $"{model} {(_skins.Count > 0 ? $"{_skins.Count} skins." : "One look only.")}\nDrag in the preview to look around (right mouse), scroll to zoom.";
        UpdateButtons();
    }

    private void StepSkin(int d)
    {
        if (_skins.Count == 0) return;
        _random.Checked = false;
        _skinPos = (_skinPos + d + _skins.Count) % _skins.Count;
        UpdateSkinUi();
    }

    public void SetSkinIndex(int skin)
    {
        int i = _skins.IndexOf(skin);
        if (i >= 0) { _skinPos = i; _random.Checked = false; UpdateSkinUi(); }
    }

    private void UpdateSkinUi()
    {
        bool has = _skins.Count > 0;
        _prev.Enabled = _next.Enabled = has; _random.Enabled = has;
        _skinLabel.Text = !has ? "only one" : _random.Checked ? $"usual (showing {_skinPos + 1} of {_skins.Count})" : $"{_skinPos + 1} of {_skins.Count}";
        _preview.PreviewSkin = CurrentSkin;
        _preview.Invalidate();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var st = _cb.Stage();
        bool canAdd = st is not null && _unit is not null && Core.Editing.AddEnemyCommand.CanAdd(st, _cb.Variant(), _unit);
        _add.Enabled = canAdd;
        bool story = st is not null && !Core.Editing.AddEnemyCommand.HasStartTable(st, _cb.Variant());
        _allModes.Visible = !story;
        string? why = st is not null && _unit is not null && !canAdd && Core.Editing.StoryHelp.IsStory(_cb.Variant()) ? Core.Editing.StoryHelp.WhyNoEnemy(st, _unit) : null;
        _add.Text = st is null ? "Add to map (open a map first)" : !canAdd ? "Can't be added to this map" : story ? "Add to map (appears when the player walks up)" : $"Add to map ({_cb.ModeName()}, at the start)";
        _addTip.SetToolTip(_add, why ?? (story ? StoryTipText : AddTipText));
        _why.Text = why ?? "";
        _why.Visible = why is not null;
        var sel = _cb.SelectedEnemies();
        _apply.Enabled = _unit is not null && _skins.Count > 0 && !_random.Checked && sel.Count > 0 && sel.All(e => e.UnitClass.Equals(_unit, StringComparison.OrdinalIgnoreCase));
    }

    private void Rename()
    {
        if (_unit is null) return;
        if (TypeCatalog.KnownNames.ContainsKey(_unit)) { MessageBox.Show(this, "This one's name was confirmed in game and is fixed.", Text); return; }
        string cur = _settings.EnemyNames.GetValueOrDefault(_unit) ?? EnemyCatalog.NameOf(_unit) ?? "";
        using var f = new Form { Text = $"Name {_unit}", Width = 380, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
        var tb = new TextBox { Text = cur, Dock = DockStyle.Top };
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 32 };
        f.Controls.Add(new Label { Text = "A name you'll recognise (only stored on this PC):", Dock = DockStyle.Top, Height = 24 });
        f.Controls.Add(tb); f.Controls.Add(ok); f.AcceptButton = ok;
        Theme.Apply(f);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        if (string.IsNullOrWhiteSpace(tb.Text)) _settings.EnemyNames.Remove(_unit); else _settings.EnemyNames[_unit] = tb.Text.Trim();
        _settings.Save();
        Fill(); Show(_unit);
    }

    /// <summary>Captures the preview (self-checks).</summary>
    public Bitmap CapturePreview() => _preview.CaptureImage();
}

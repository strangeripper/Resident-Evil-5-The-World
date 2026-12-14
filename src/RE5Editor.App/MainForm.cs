using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using RE5Editor.App.Viewport;
using RE5Editor.Core.Analysis;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Build;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Game;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Project;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Validation;
using RE5Editor.Core.Xfs;

namespace RE5Editor.App;

internal sealed class MainForm : Form
{
    private static readonly string EditorVersion =
        typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly CommandStack _commands = new();
    private GameInstall? _game;
    private StageDocument? _stage;
    private EditorProject? _project;
    private string? _projectPath;
    private string _variant = "merce";
    private string? _lastBuild;
    private string _buildStatus = "Not built";
    private const string BuiltOk = "Built and checked";
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer _autosaveTimer = new() { Interval = 120_000 };
    private bool _suppressTreeEvents;

    // UI
    private readonly MenuStrip _menu = new();
    private readonly StageViewport _viewport = new() { Dock = DockStyle.Fill };
    private readonly TreeView _tree = new() { Dock = DockStyle.Fill, HideSelection = false, CheckBoxes = true, FullRowSelect = true };
    private readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Find (e.g. Chainsaw, barrel) · Enter selects all" };
    private readonly DataGridView _props = new() { Dock = DockStyle.Fill, ReadOnly = false, EditMode = DataGridViewEditMode.EditOnEnter, AllowUserToAddRows = false, AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly Label _inspectorTitle = new() { Dock = DockStyle.Top, Height = 46, Padding = new Padding(6, 4, 4, 4) };
    private readonly NumericUpDown _px = Num(), _py = Num(), _pz = Num(), _yaw = Num(-180, 180, 2);
    private readonly Panel _transformPanel = new() { Dock = DockStyle.Top, Height = 118, Padding = new Padding(6) };
    private readonly TextBox _console = MonoBox();
    private readonly TextBox _buildOutput = MonoBox();
    private readonly ListView _validation = DetailList("Severity", "Code", "Message");
    private readonly ListView _changes = DetailList("Entity", "Original", "Current");
    private readonly ListView _history = DetailList("#", "Command");
    private readonly ListView _resources = DetailList("#", "Type", "Size", "Compressed", "Path");
    private readonly TabControl _bottomTabs = new() { Dock = DockStyle.Fill };
    private readonly SplitContainer _hSplitLeft = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
    private readonly SplitContainer _hSplitRight = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
    private readonly SplitContainer _vSplit = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, FixedPanel = FixedPanel.Panel2 };
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _stStage = new(), _stSel = new(), _stCursor = new(), _stFps = new(), _stDirty = new(), _stBuild = new() { Spring = true, TextAlign = ContentAlignment.MiddleRight };
    private readonly ToolStripComboBox _variantBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, ToolTipText = "Which game mode's enemies and items you are editing. Each mode has its own set on the same map." };

    /// <summary>A variant shown with a plain-language mode name (docs/STAGE_MAPPING.md; Reunion = the mercedc data in sNNNSub.arc).</summary>
    private sealed record VariantItem(string Id)
    {
        public override string ToString() => Id switch
        {
            "merce" => "Mercenaries",
            "merceex" => "No Mercy (400 enemies)",
            "mercedc" => "Reunion",
            "vsm" => "Versus 1",
            "vss" => "Versus 2",
            _ => Id,
        };
    }
    private void SelectVariant(string id) => _variantBox.SelectedItem = _variantBox.Items.Cast<VariantItem>().FirstOrDefault(v => v.Id == id);
    private readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden };
    private readonly Dictionary<string, ToolStripMenuItem> _items = new();
    private readonly Dictionary<string, Keys> _defaultShortcuts = new();
    private readonly HashSet<EntityKind> _hiddenKinds = [];
    private readonly Dictionary<PlacedEntity, TreeNode> _nodeOf = new();
    private readonly Dictionary<SpawnGroup, TreeNode> _groupNodes = new();
    private readonly Dictionary<KillTrigger, TreeNode> _killNodes = new();
    private KillTrigger? _kill;
    private PlayerStart? _start;
    /// <summary>True when the simple "Player start" item is selected: edits move all start points together.</summary>
    private bool _startAll;
    private readonly Button _placeStart = new() { Text = "Place on the map (then click the ground)", Dock = DockStyle.Top, Height = 34, Visible = false };
    private readonly Dictionary<PlayerStart, TreeNode> _startNodes = new();
    private TreeNode? _startAllNode;
    private System.Numerics.Vector3? _lastCursor;
    private string? _lastCoreBuild;
    private string? _lastSubBuild;
    /// <summary>Spawn group shown in the inspector (its stock enemies are selected in the viewport).</summary>
    private SpawnGroup? _group;

    private readonly string[] _args;

    public MainForm(string[] args)
    {
        _args = args;
        Text = "Resident Evil 5 The World";
        Font = Theme.UiFont;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Back;
        Size = new Size(1600, 950);
        StartPosition = FormStartPosition.CenterScreen;
        Log.ShowDetails = _settings.AdvancedMode || (_args.Contains("--capture") && !_args.Contains("--clean"));
        BuildMenu();
        PlainMenuWords();
        MenuTips();
        ApplyAdvancedMode();
        foreach (var (k, mi) in _items) _defaultShortcuts[k] = mi.ShortcutKeys;
        ApplyShortcutOverrides();
        BuildLayout();
        Theme.Apply(this);
        BuildStartPanel();
        _startPanel.BackColor = Color.FromArgb(24, 24, 26);
        Theme.DarkTabs(_bottomTabs);
        _inspectorTitle.ForeColor = Theme.Text;
        Log.Message += s => { if (IsHandleCreated) BeginInvoke(() => _console.AppendText(s + Environment.NewLine)); };
        foreach (var l in Log.Drain()) _console.AppendText(l + Environment.NewLine);

        _commands.Changed += OnCommandsChanged;
        _viewport.SelectionChanged += OnViewportSelection;
        _viewport.ShortcutHandler = RunMenuShortcut;
        _viewport.DragCompleted += OnDragCompleted;
        _viewport.StoryTriggerResized += (a, c, s) =>
        {
            try
            {
                _commands.Execute(new SetAreaBoxCommand(a, c, s, a.FloorY, a.Height));
                Log.Write($"Trigger {a.Fsms.FirstOrDefault()} is now {s.X / 100:0.#} × {s.Y / 100:0.#} m. The enemies in it appear when the player walks into it. Ctrl+Z undoes it.");
                WarnTriggerOverStart(a);
            }
            catch (ArgumentException ex) { Log.Write(ex.Message); }
            RefreshInspector();
        };
        _viewport.ContextRequested += (pt, ent, ground) => Guard(() => ShowViewportMenu(pt, ent, ground));
        _viewport.HoverChanged += ShowHoverLabel;
        _search.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || _stage is null) return;
            e.SuppressKeyPress = true;
            var hits = _nodeOf.Keys.ToList();
            if (hits.Count == 0) { _stBuild.Text = "Nothing found"; return; }
            SelectEntities(hits, false);
            _viewport.FocusSelection();
            _stBuild.Text = $"Found {hits.Count}";
        };
        _viewport.TransformPreview += RefreshTransformFields;
        _viewport.CursorWorld += p => { _stCursor.Text = p is { } v ? $"Cursor {v.X:F0}, {v.Y:F0}, {v.Z:F0}" : "Cursor –"; if (p is not null) _lastCursor = p; };
        _viewport.CameraSpeed = _settings.CameraSpeed;
        _viewport.GameLighting = _settings.GameLighting;
        _viewport.Brightness = Math.Clamp(_settings.Brightness, 0.5f, 3f);
        if (_args.Contains("--even-lighting")) _viewport.GameLighting = false;
        _viewport.SeeThroughWalls = _settings.SeeThroughWalls || _args.Contains("--see-through");
        if (_args.Contains("--winding-cw")) _viewport.FrontWinding = OpenTK.Graphics.OpenGL4.FrontFaceDirection.Cw;
        _viewport.IsVisible = e => e.Variant == _variant && !_hiddenKinds.Contains(e.Kind) && (!_nodeOf.TryGetValue(e, out var n) || n.Checked)
                                   && (_settings.ShowHelpers || _viewport.Selection.Contains(e) || !IsHelper(e));
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _statusTimer.Start();
        _autosaveTimer.Tick += (_, _) => Autosave();
        _autosaveTimer.Start();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape || ActiveControl is TextBoxBase or NumericUpDown) return;
            if (_viewport.PlaceHandler is not null) { _viewport.PlaceHandler = null; Log.Write("Placing cancelled."); return; }
            SelectEntities([], true);
        };
        Load += OnLoad;
        FormClosing += OnClosing;
        UpdateCommandStates();
    }

    // ------------------------------------------------------------------ layout

    private static NumericUpDown Num(decimal min = -100000, decimal max = 100000, int decimals = 3) => new()
    {
        Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = decimals == 2 ? 5 : 10, Width = 95,
        BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Right,
    };

    private static TextBox MonoBox() => new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = Theme.MonoFont,
    };

    private static ListView DetailList(params string[] cols)
    {
        var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, Font = Theme.UiFont };
        foreach (var c in cols) lv.Columns.Add(c, c is "Message" or "Path" or "Command" ? 600 : c == "Entity" ? 320 : 140);
        return lv;
    }

    private ToolStripMenuItem PoseMenu()
    {
        var m = new ToolStripMenuItem("Enemy &Pose");
        m.DropDownItems.Add(Item("posenat", "&Natural Pose", () => SetPose(_viewport.PoseMotion is null ? FirstMotion() : null)));
        m.DropDownItems.Add(Item("posenext", "N&ext Pose", () => StepPose(+1), Keys.Control | Keys.OemPeriod, "Ctrl+."));
        m.DropDownItems.Add(Item("poseprev", "&Previous Pose", () => StepPose(-1), Keys.Control | Keys.Oemcomma, "Ctrl+,"));
        return m;
    }

    /// <summary>Motion slots of the most common enemy model on this stage (poses are previewed by slot for every model).</summary>
    private IReadOnlyList<int> PoseSlots()
    {
        if (_stage is null || _unitModels is null) return [];
        var cls = _stage.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.UnitClass).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
        return cls is null ? [] : _unitModels.Get(cls)?.MotionIndices ?? [];
    }

    private int? FirstMotion() => PoseSlots() is { Count: > 0 } s ? s[0] : null;

    private void StepPose(int dir)
    {
        var slots = PoseSlots();
        if (slots.Count == 0) { Log.Write("Pose: no motions found for this stage's enemies."); return; }
        int i = _viewport.PoseMotion is { } cur ? slots.ToList().IndexOf(cur) : -1;
        i = ((i < 0 ? (dir > 0 ? -1 : 0) : i) + dir + slots.Count) % slots.Count;
        SetPose(slots[i]);
    }

    private void SetPose(int? motion)
    {
        _viewport.PoseMotion = motion;
        _settings.PoseMotion = motion;
        SyncChecks();
        Log.Write(motion is { } m ? $"Enemy pose: first frame of motion {m} (Ctrl+. / Ctrl+, for other poses)." : "Enemy pose: bind pose (T-pose).");
    }

    /// <summary>Camera bookmarks 1–4 per stage: Ctrl+Shift+digit saves, Ctrl+digit jumps.</summary>
    private ToolStripMenuItem BookmarkMenu()
    {
        var m = new ToolStripMenuItem("Camera &Bookmarks");
        for (int i = 1; i <= 4; i++)
        {
            int n = i;
            var digit = Keys.D0 + n;
            m.DropDownItems.Add(Item("bmgo" + n, $"Go to Bookmark {n}", () => GoBookmark(n), Keys.Control | digit));
        }
        m.DropDownItems.Add(new ToolStripSeparator());
        for (int i = 1; i <= 4; i++)
        {
            int n = i;
            m.DropDownItems.Add(Item("bmset" + n, $"Save Bookmark {n}", () => SaveBookmark(n), Keys.Control | Keys.Shift | (Keys.D0 + n)));
        }
        return m;
    }

    private string BookmarkKey(int n) => $"{_stage?.StageId ?? "-"}:{n}";

    private void SaveBookmark(int n)
    {
        if (_stage is null) return;
        _settings.CameraBookmarks[BookmarkKey(n)] = _viewport.CameraState;
        _settings.Save();
        Log.Write($"Camera bookmark {n} saved for {_stage.StageId}.");
    }

    private void GoBookmark(int n)
    {
        if (_settings.CameraBookmarks.TryGetValue(BookmarkKey(n), out var s)) { _viewport.CameraState = s; SyncChecks(); }
        else Log.Write($"No camera bookmark {n} for this stage yet (Ctrl+Shift+{n} saves one).");
    }

    /// <summary>Runs the menu command bound to <paramref name="keys"/> (used when the 3D view has keyboard focus).</summary>
    private bool RunMenuShortcut(Keys keys)
    {
        if (keys == Keys.None || _items.Values.FirstOrDefault(m => m.ShortcutKeys == keys) is not { } mi) return false;
        if (!mi.Enabled) return true;
        mi.PerformClick();
        return true;
    }

    private ToolStripMenuItem Item(string key, string text, Action action, Keys shortcut = Keys.None, string? shortcutText = null)
    {
        if (shortcut != Keys.None && _items.Values.FirstOrDefault(m => m.ShortcutKeys == shortcut) is { } clash)
            throw new InvalidOperationException($"Shortcut {shortcut} is used by both '{clash.Text}' and '{text}'.");
        var mi = new ToolStripMenuItem(text, null, (_, _) => Guard(action)) { ShortcutKeys = shortcut };
        if (shortcutText != null) mi.ShortcutKeyDisplayString = shortcutText;
        _items[key] = mi;
        return mi;
    }

    private void BuildMenu()
    {
        var file = new ToolStripMenuItem("&File");
        var stages = new ToolStripMenuItem("Open &Stage");
        foreach (var s in StageCatalog.Mercenaries)
        {
            var st = s;
            stages.DropDownItems.Add(Item("stage:" + s.Id, s.Name, () => OpenStage(st.Id)));
        }
        // Story maps (experimental): every sNNN.arc of the game that is not a Mercenaries map, listed when the menu opens.
        var story = new ToolStripMenuItem("Story Maps");
        story.DropDownItems.Add("(select the game folder first)");
        story.DropDownOpening += (_, _) => FillStoryMaps(story);
        stages.DropDownItems.Add(new ToolStripSeparator());
        stages.DropDownItems.Add(story);
        var recent = new ToolStripMenuItem("&Recent Projects");
        recent.DropDownOpening += (_, _) => FillRecent(recent);
        recent.DropDownItems.Add("(none)");
        file.DropDownItems.AddRange(
        [
            Item("game", "Select &Game Folder…", SelectGameFolder),
            stages,
            Item("openmerc", "Open a &Mercenaries Map (with pictures)…", ShowMercPicker),
            Item("openstory", "Open a S&tory Map (with pictures)…", ShowStoryPicker),
            Item("openmodmap", "Open a Map from a &Mod (.zip or s4xx.arc)…", OpenModMapDialog),
            new ToolStripSeparator(),
            Item("new", "&New Project", NewProject, Keys.Control | Keys.N),
            Item("open", "&Open Project…", OpenProjectDialog, Keys.Control | Keys.O),
            Item("save", "&Save Project", () => SaveProject(false), Keys.Control | Keys.S),
            Item("saveas", "Save Project &As…", () => SaveProject(true), Keys.Control | Keys.Shift | Keys.S),
            recent,
            new ToolStripSeparator(),
            Item("exit", "E&xit", Close),
        ]);

        var edit = new ToolStripMenuItem("&Edit");
        edit.DropDownItems.AddRange(
        [
            Item("undo", "&Undo", () => _commands.Undo(), Keys.Control | Keys.Z),
            Item("redo", "&Redo", () => _commands.Redo(), Keys.Control | Keys.Y),
            new ToolStripSeparator(),
            Item("restore", "Restore &Original Transform", RestoreSelected, Keys.Control | Keys.R),
            Item("drop", "&Drop to Ground", DropToGround, Keys.Control | Keys.G),
            Item("walkable", "Put on &Walkable Ground (fix floating or stuck)", () => PlaceOnWalkable(_viewport.Selection.ToList(), "Put on walkable ground"), Keys.Control | Keys.Shift | Keys.W),
            Item("fixall", "&Fix All Placements (everything you moved or added)", FixAllPlacements),
            Item("keepground", "&Keep on Ground While Moving", () => { _settings.KeepOnGround = !_settings.KeepOnGround; _settings.Save(); SyncChecks(); }),
            Item("selnone", "Select &None", () => SelectEntities([], true), Keys.None, "Esc"),
        ]);

        var view = new ToolStripMenuItem("&View");
        var speed = new ToolStripMenuItem("Camera &Speed");
        foreach (var v in new[] { 200, 500, 800, 1500, 3000, 6000 })
        {
            int sp = v;
            speed.DropDownItems.Add(Item("speed" + v, $"{v} units/s", () => { _viewport.CameraSpeed = sp; }));
        }
        view.DropDownItems.AddRange(
        [
            Item("advanced", "&Advanced Mode (every field, file lists, expert tools)", () => { _settings.AdvancedMode = !_settings.AdvancedMode; Log.ShowDetails = _settings.AdvancedMode; _settings.Save(); ApplyAdvancedMode(); RebuildTree(); RefreshInspector(); }),
            Item("helpers", "Show Invisible &Helper Points (cover, crouch, use points…)", () => { _settings.ShowHelpers = !_settings.ShowHelpers; _settings.Save(); SyncChecks(); _viewport.Invalidate(); }),
            new ToolStripSeparator(),
            Item("persp", "&Perspective", () => SetOrtho(false)),
            Item("ortho", "&Orthographic", () => SetOrtho(true)),
            new ToolStripSeparator(),
            Item("textured", "&Textured", () => { _viewport.Textured = true; SetWire(false); }),
            Item("solid", "&Solid", () => { _viewport.Textured = false; SetWire(false); }),
            Item("wire", "&Wireframe", () => SetWire(true)),
            LightingMenu(),
            Item("geo", "Stage &Geometry", () => { _viewport.ShowGeometry = !_viewport.ShowGeometry; SyncChecks(); _viewport.Invalidate(); }),
            Item("units", "&Game Models (enemies, items, objects)", () => { _viewport.ShowUnitModels = !_viewport.ShowUnitModels; SyncChecks(); _viewport.Invalidate(); }),
            PoseMenu(),
            Item("dirs", "&Direction Indicators", () => { _viewport.ShowDirections = !_viewport.ShowDirections; SyncChecks(); _viewport.Invalidate(); }),
            Item("originals", "Original &Positions (before/after)", () => { _viewport.ShowOriginals = !_viewport.ShowOriginals; SyncChecks(); _viewport.Invalidate(); }),
            Item("triggers", "&Trigger Areas", ToggleTriggerAreas, Keys.Control | Keys.Shift | Keys.A),
            Item("density", "Enemy &Density Heatmap", ToggleDensity, Keys.Control | Keys.Shift | Keys.H),
            Item("collision", "&Collision", () => { _viewport.ShowCollision = !_viewport.ShowCollision; SyncChecks(); _viewport.Invalidate(); }, Keys.Control | Keys.Shift | Keys.C),
            Item("navmesh", "&Navigation Mesh (where enemies walk)", () => { _viewport.ShowNavMesh = !_viewport.ShowNavMesh; SyncChecks(); _viewport.Invalidate(); }, Keys.Control | Keys.Shift | Keys.N),
            new ToolStripSeparator(),
            Item("focus", "&Focus Selection", () => _viewport.FocusSelection(), Keys.None, "F"),
            Item("vtop", "&Top View", () => { _viewport.AxisView("top"); SyncChecks(); }, Keys.Control | Keys.Shift | Keys.T),
            Item("vfront", "F&ront View", () => { _viewport.AxisView("front"); SyncChecks(); }, Keys.Control | Keys.Shift | Keys.F),
            Item("vside", "S&ide View", () => { _viewport.AxisView("side"); SyncChecks(); }, Keys.Control | Keys.Shift | Keys.R),
            BookmarkMenu(),
            speed,
        ]);

        var stageMenu = new ToolStripMenuItem("&Stage");
        stageMenu.DropDownItems.AddRange(
        [
            Item("stageinfo", "Stage &Information", ShowStageInfo),
            Item("reload", "&Reload from Game Archive", ReloadStage),
        ]);
        // Game modes also as a menu, so Reunion etc. can be found without spotting the toolbar box.
        var modeMenu = new ToolStripMenuItem("&Game Mode") { ToolTipText = "Each mode has its own enemies and items on this map." };
        modeMenu.DropDownOpening += (_, _) =>
        {
            modeMenu.DropDownItems.Clear();
            foreach (VariantItem v in _variantBox.Items)
                modeMenu.DropDownItems.Add(new ToolStripMenuItem(v.ToString(), null, (_, _) => SelectVariant(v.Id)) { Checked = v.Id == _variant });
            if (modeMenu.DropDownItems.Count == 0) modeMenu.DropDownItems.Add(new ToolStripMenuItem("(open a stage first)") { Enabled = false });
        };
        modeMenu.DropDownItems.Add("(open a stage first)");
        stageMenu.DropDownItems.Insert(0, modeMenu);
        stageMenu.DropDownItems.Insert(1, new ToolStripSeparator());

        var entities = new ToolStripMenuItem("E&ntities");
        var typeMenu = Item("changetype", "Change &Type", () => { });
        typeMenu.DropDownOpening += (_, _) => FillTypeMenu(typeMenu);
        typeMenu.DropDownItems.Add("(none)");
        entities.DropDownItems.AddRange(
        [
            Item("types", "&Type Browser…", ShowTypeBrowser, Keys.Control | Keys.T),
            Item("catalog", "&Enemy Catalogue (skins, 3D preview, add to map)…", ShowEnemyCatalog, Keys.Control | Keys.Shift | Keys.E),
            Item("itemcatalog", "&Item Catalogue (3D preview, add to map)…", ShowItemCatalog, Keys.Control | Keys.Shift | Keys.I),
            Item("propcatalog", "&Prop Catalogue (crates, drums, barrels… from every map)…", ShowPropCatalog, Keys.Control | Keys.Shift | Keys.O),
            Item("lighting", "&Lighting && Fog (fog, sun, glow)…", ShowLighting, Keys.Control | Keys.Shift | Keys.L),
            Item("timebonus", "Set All &Time Bonuses (seconds)…", SetAllTimeBonuses),
            Item("lineup", "Enemies from Another &Map (waves and bosses)…", () => ShowLineup(null)),
            Item("startcursor", "Move Player &Start to Cursor", MoveStartToCursor, Keys.Control | Keys.Shift | Keys.P),
            Item("dup", "&Duplicate", DuplicateSelected, Keys.Control | Keys.D),
            Item("copy", "&Copy (to paste here or on another map)", CopySelection, Keys.Control | Keys.C),
            Item("paste", "&Paste at the Cursor", () => PasteAt(null), Keys.Control | Keys.V),
            Item("find", "&Find…", () => { _search.Focus(); _search.SelectAll(); }, Keys.Control | Keys.F),
            FormationMenu(),
            Item("nospawn", "Remove from &Spawn Tables", DisableSelectedSpawns, Keys.Control | Keys.Delete),
            typeMenu,
            new ToolStripSeparator(),
            Item("tmove", "&Move Gizmo", () => { _viewport.Mode = GizmoMode.Translate; SyncChecks(); _viewport.Invalidate(); }, Keys.None, "W"),
            Item("trot", "&Rotate Gizmo", () => { _viewport.Mode = GizmoMode.Rotate; SyncChecks(); _viewport.Invalidate(); }, Keys.None, "E"),
            new ToolStripSeparator(),
            Item("snap0", "Grid Snap &Off", () => SetSnap(0)),
            Item("snap10", "Grid Snap 10", () => SetSnap(10)),
            Item("snap50", "Grid Snap 50", () => SetSnap(50)),
            Item("snap100", "Grid Snap 100", () => SetSnap(100)),
            Item("rsnap", "Rotation Snap 15°", () => { _viewport.RotationSnapDegrees = _viewport.RotationSnapDegrees > 0 ? 0 : 15; SyncChecks(); }),
            new ToolStripSeparator(),
            Item("showEnemy", "Show &Enemies", () => ToggleKind(EntityKind.Enemy)),
            Item("showItem", "Show &Items", () => ToggleKind(EntityKind.Item)),
            Item("showObject", "Show &Objects", () => ToggleKind(EntityKind.Object)),
        ]);

        var tools = new ToolStripMenuItem("&Tools");
        tools.DropDownItems.AddRange(
        [
            Item("validate", "&Validate", () => RunValidation(), Keys.F7),
            Item("summary", "&Encounter Summary", ShowEncounterSummary, Keys.F8),
            PresetMenu(),
            Item("recipes", "&One-Click Mods…", ShowRecipes, Keys.F6),
            Item("remix", "&Remix Encounter (seeded)…", RemixEncounter, Keys.Control | Keys.Shift | Keys.M),
            Item("conflicts", "Check Mod &Conflicts…", CheckModConflicts),
            Item("graph", "Trigger &Graph (state machines)", () => ShowTriggerGraph(), Keys.Control | Keys.Shift | Keys.G),
            Item("verifyarc", "Verify Source &Archive Round Trip", VerifySourceRoundTrip),
            Item("workspace", "Open &Workspace Folder", () => OpenFolder(AppSettings.Folder)),
        ]);

        var build = new ToolStripMenuItem("&Build");
        build.DropDownItems.AddRange(
        [
            Item("validatemod", "&Validate Mod", () => RunValidation()),
            Item("build", "&Build Mod", BuildMod, Keys.F5),
            Item("openbuild", "&Open Build Folder", () => OpenFolder(_settings.EffectiveBuildRoot)),
            new ToolStripSeparator(),
            Item("install", "&Install Build into Game…", InstallBuild),
            Item("testplay", "&Test Play (build, install, start the game)", TestPlay, Keys.Control | Keys.F5),
            Item("restoreorig", "&Restore Original Game…", RestoreOriginalArchive),
            new ToolStripSeparator(),
            Item("exportpkg", "&Export Mod Package (.zip to share)…", () => ExportModPackage(null)),
            Item("installpkg", "Install a Mod &Package (.zip)…", InstallModPackageDialog),
        ]);

        var window = new ToolStripMenuItem("&Window");
        window.DropDownItems.AddRange(
        [
            Item("wleft", "&Hierarchy Panel", () => TogglePanel(_hSplitLeft, true)),
            Item("wright", "&Inspector Panel", () => TogglePanel(_hSplitRight, false)),
            Item("wbottom", "&Output Panel", () => TogglePanel(_vSplit, false)),
            Item("wreset", "&Reset Layout", ResetLayout),
        ]);

        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.AddRange(
        [
            Item("controls", "Viewport &Controls", ShowControls, Keys.F1),
            Item("shortcuts", "&Keyboard Shortcuts…", EditShortcuts),
            Item("howto", "&How Do I…?", ShowHowTo),
            Item("guide", "&Your First Mod (step by step)…", ShowGuide),
            Item("welcome", "&Welcome Screen…", ShowWelcome),
            Item("report", "Copy a &Problem Report", () => { Clipboard.SetText(ProblemReport.Build(null)); Log.Write("Problem report copied. Paste it when asking for help (your folders and name are left out)."); }),
            Item("about", "&About", ShowAbout),
        ]);

        var mod = new ToolStripMenuItem("&Mod");
        mod.DropDownItems.AddRange(
        [
            Item("wsnew", "&New Mod (many maps)…", NewWorkspace),
            Item("wsopen", "&Open Mod…", OpenWorkspaceDialog),
            Item("wssave", "&Save Mod", () => SaveWorkspace(false)),
            Item("wssaveas", "Save Mod &As…", () => SaveWorkspace(true)),
            new ToolStripSeparator(),
            Item("wsoverview", "Mod &Overview (every map, what you changed)…", ShowWorkspaceOverview),
            Item("wsmany", "&Change Many Maps at Once…", ShowApplyToMany),
            new ToolStripSeparator(),
            Item("wsbuild", "&Build Whole Mod", () => BuildWholeMod()),
            Item("wsexport", "&Export Whole Mod Package (.zip)…", () => ExportWholeMod(null)),
            Item("wsinstall", "&Install Whole Mod into Game…", InstallWholeMod),
        ]);
        _menu.Items.AddRange([file, edit, view, stageMenu, entities, tools, build, mod, window, help]);
        MainMenuStrip = _menu;
    }

    private void BuildLayout()
    {
        _variantBox.AutoSize = false;
        _variantBox.Size = new Size(LogicalToDeviceUnits(230), _variantBox.Height);
        _variantBox.DropDownWidth = LogicalToDeviceUnits(260);
        _variantBox.SelectedIndexChanged += (_, _) =>
        {
            if (_variantBox.SelectedItem is VariantItem { Id: var v } && v != _variant) { _variant = v; SelectEntities([], true); RebuildTree(); UpdateDensity(); _viewport.Invalidate();
                if (_stage is not null && RE5Editor.Core.Editing.StoryHelp.IsStory(v)) Log.Write(RE5Editor.Core.Editing.StoryHelp.Summary(_stage)); }
        };
        _toolbar.Items.AddRange(
        [
            new ToolStripLabel("Game mode:") { Font = new Font(Font, FontStyle.Bold), ToolTipText = "Mercenaries, No Mercy, Reunion and Versus each have their own enemies and items on this map. Pick the one to edit." }, _variantBox, new ToolStripSeparator(),
            ToolButton("Move (W)", () => _items["tmove"].PerformClick(), "Drag the arrows in the 3D view to move what you selected."),
            ToolButton("Rotate (E)", () => _items["trot"].PerformClick(), "Drag the ring in the 3D view to turn what you selected."),
            new ToolStripSeparator(),
            ToolButton("Undo", () => _items["undo"].PerformClick(), "Take back the last change (Ctrl+Z)."),
            ToolButton("Redo", () => _items["redo"].PerformClick(), "Do the change again (Ctrl+Y)."),
            new ToolStripSeparator(),
            ToolButton("One-Click Mods", () => _items["recipes"].PerformClick(), "Ready-made changes: one-hit enemies, twice the enemies, night, thick fog… (F6)"),
            ToolButton("Test Play", () => _items["testplay"].PerformClick(), "Put your changes into the game and start it. Asks first; your game's files are saved. (Ctrl+F5)"),
        ]);

        var hierarchy = new Panel { Dock = DockStyle.Fill };
        hierarchy.Controls.Add(_tree);
        hierarchy.Controls.Add(_search);
        hierarchy.Controls.Add(Header("ON THIS MAP"));
        var left = _leftSplit;
        _leftSplit.Panel1.Controls.Add(_modMaps);
        var choose = new Button { Text = "Choose maps…", Dock = DockStyle.Bottom, Height = 26, FlatStyle = FlatStyle.Flat };
        choose.Click += (_, _) => Guard(ChooseWorkspaceMaps);
        _leftSplit.Panel1.Controls.Add(choose);
        _leftSplit.Panel1.Controls.Add(_modMapsHeader);
        _leftSplit.Panel2.Controls.Add(hierarchy);
        _leftSplit.Panel1Collapsed = true;
        _modMaps.NodeMouseClick += (_, e) => { if (e.Node.Tag is string id && id != _stage?.StageId) Guard(() => OpenStage(id)); };
        _search.TextChanged += (_, _) => RebuildTree();
        _tree.AfterSelect += OnTreeSelect;
        _tree.AfterCheck += OnTreeCheck;
        _tree.NodeMouseDoubleClick += (_, e) => { if (e.Node.Tag is PlacedEntity) _viewport.FocusSelection(); };

        BuildTransformPanel();
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_props);
        right.Controls.Add(_transformPanel);
        right.Controls.Add(_placeStart);
        _placeStart.Click += (_, _) => BeginPlaceStart();
        right.Controls.Add(_inspectorTitle);
        right.Controls.Add(Header("SELECTED"));
        _props.Columns.Add("Property", "Property");
        _props.Columns.Add("Value", "Value");
        _props.Columns[0].FillWeight = 130; // wide enough for labels like "Seconds between waves"
        _props.Columns[0].ReadOnly = true;
        _props.CellEndEdit += OnPropertyEdited;

        AddTab("Messages", _console);
        AddTab("Problems", _validation);
        AddTab("Your changes", _changes);
        AddTab("Undo list", _history);
        AddTab("Build", _buildOutput);
        AddTab("Files", _resources);
        _resources.ItemActivate += (_, _) => InspectResource();
        _validation.DoubleClick += (_, _) => NavigateDiagnostic();
        _changes.DoubleClick += (_, _) =>
        {
            if (_changes.SelectedItems.Count == 1 && _changes.SelectedItems[0].Tag is PlacedEntity e) { SelectEntities([e], true); _viewport.FocusSelection(); }
        };

        _hSplitRight.Panel1.Controls.Add(_viewport);
        _hSplitRight.Panel1.Controls.Add(_startPanel);
        _startPanel.BringToFront();
        _hSplitRight.Panel2.Controls.Add(right);
        _vSplit.Panel1.Controls.Add(_hSplitRight);
        _vSplit.Panel2.Controls.Add(_bottomTabs);
        _hSplitLeft.Panel1.Controls.Add(left);
        _hSplitLeft.Panel2.Controls.Add(_vSplit);
        foreach (var s in new[] { _hSplitLeft, _hSplitRight, _vSplit }) s.SplitterWidth = 3;

        _status.Items.AddRange([_stStage, Sep(), _stSel, Sep(), _stCursor, Sep(), _stFps, Sep(), _stDirty, _stBuild]);
        _status.SizingGrip = false;

        Controls.Add(_hSplitLeft);
        Controls.Add(_toolbar);
        Controls.Add(_menu);
        Controls.Add(_status);
    }

    private static ToolStripStatusLabel Sep() => new("|") { ForeColor = Theme.Border };

    /// <summary>Menu words a beginner understands (the menu code keeps its keys; shortcuts are unchanged).</summary>
    private void PlainMenuWords()
    {
        var words = new Dictionary<string, string>
        {
            ["restore"] = "&Back to Original Place",
            ["drop"] = "&Drop Straight Down",
            ["geo"] = "Map &Scenery",
            ["navmesh"] = "&Walkable Area (where enemies walk)",
            ["collision"] = "&Collision (what you bump into)",
            ["triggers"] = "&Trigger Areas (zones that start events)",
            ["density"] = "Enemy &Crowding (heat map)",
            ["units"] = "&Models (enemies, items, objects)",
            ["dirs"] = "&Facing Arrows",
            ["originals"] = "&Where Things Were (before and after)",
            ["nospawn"] = "Don't &Spawn (take out of the match)",
            ["tmove"] = "&Move Tool",
            ["trot"] = "&Rotate Tool",
            ["validate"] = "&Check for Problems",
            ["validatemod"] = "Check the &Whole Mod for Problems",
            ["summary"] = "&Enemy Summary",
            ["remix"] = "&Remix Enemies (your own settings)…",
            ["install"] = "&Install into Game…",
            ["lgame"] = "&Game Lighting (lamps, sun, fog)",
            ["stageinfo"] = "Map &Information",
            ["reload"] = "&Reload the Map",
            ["lineup"] = "Enemies from Another &Map…",
        };
        foreach (var (k, t) in words) if (_items.TryGetValue(k, out var it)) it.Text = t;
        foreach (ToolStripMenuItem top in _menu.Items.OfType<ToolStripMenuItem>())
            if (top.Text == "&Stage") top.Text = "&Map";
        foreach (var it in _menu.Items.OfType<ToolStripMenuItem>().SelectMany(m => m.DropDownItems.OfType<ToolStripMenuItem>()))
        {
            if (it.Text == "Open &Stage") it.Text = "Open a Mercenaries &Map";
            if (it.Text == "Encounter &Presets") it.Text = "Wave &Presets";
        }
    }

    private static readonly (string Q, string A)[] HowTo =
    [
        ("Make my first mod", "Help > Your First Mod walks you through it in six steps: open a map, add an enemy, try it in the game, put the game back."),
        ("Add an enemy", "Entities > Enemy Catalogue. Pick an enemy (and a look, if it has several), press Add to Map, then click the ground in the 3D view. Item and Prop Catalogues work the same way."),
        ("Change what an enemy is", "Select it, then right-click > Change Type, or Entities > Change Type. Only types that fit that spot are offered."),
        ("Make enemies stronger or weaker", "Select enemies and type a new Health on the right. For the whole map: Tools > One-Click Mods (one hit, tougher). For many maps: Mod > Change Many Maps at Once."),
        ("Move things", "Click to select, then drag the arrows (Move tool, W) or the ring (Rotate tool, E). Things stay on the ground while you move them. If something floats or sinks: right-click > Put on Walkable Ground."),
        ("Copy enemies to another map", "Select them, Ctrl+C, open the other map, right-click the ground > Paste Here."),
        ("Find something", "Type in the box above the list on the left, for example Chainsaw or grenade. Enter selects every match."),
        ("Change the enemy waves", "Open Wave groups in the list on the left and select one: on the right you can set how many enemies come at once and how fast. Tools > Wave Presets has ready settings."),
        ("Change where I start", "Right-click the ground > Move Player Start Here, or select the Player start in the list and move it."),
        ("Change fog and light", "Tools > Lighting & Fog. The 3D view shows the change at once. Tools > One-Click Mods has Night and Thick fog."),
        ("Change time bonuses", "Tools > Set All Time Bonuses, or One-Click Mods > More time."),
        ("Make a mod with many maps", "Mod > New Mod. Pick the whole game or the maps you want; they appear on the left and you switch with one click. Mod > Mod Overview shows what you changed where."),
        ("Try my mod in the game", "Build > Test Play (Ctrl+F5). It asks first, saves your game's files, puts your changes in and starts the game."),
        ("Share my mod", "Build > Export Mod Package. You get a .zip, a picture and text ready to paste on a mod site."),
        ("Install a mod I downloaded", "Build > Install a Mod Package and pick its .zip. To look at it or change it first: File > Open a Map from a Mod."),
        ("Put the game back to normal", "Build > Restore Original Game. Everything Resident Evil 5 The World installed goes back to how it was."),
        ("Undo a mistake", "Ctrl+Z (Edit > Undo). Every change can be undone. Right-click > Back to Original Place puts a moved thing back."),
        ("Keep my work", "File > Save Project saves one map's changes; Mod > Save Mod saves a mod with many maps. If the editor closes by accident, it offers to bring your work back."),
        ("Something went wrong", "Help > Copy a Problem Report, then paste it when you ask for help. It leaves out your folders and name."),
    ];

    /// <summary>Help > How Do I…?: plain questions on the left, short answers on the right.</summary>
    private void ShowHowTo()
    {
        using var f = new Form { Text = "How do I…?", Width = 820, Height = 520, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false };
        var list = new ListBox { Dock = DockStyle.Left, Width = 300, IntegralHeight = false, Font = new Font(Font.FontFamily, 10.5f) };
        var answer = new Label { Dock = DockStyle.Fill, Padding = new Padding(16), Font = new Font(Font.FontFamily, 11f) };
        foreach (var (q, _) in HowTo) list.Items.Add(q);
        list.SelectedIndexChanged += (_, _) => answer.Text = list.SelectedIndex >= 0 ? HowTo[list.SelectedIndex].A : "";
        f.Controls.Add(answer); f.Controls.Add(list);
        list.SelectedIndex = 0;
        Theme.Apply(f);
        if (_args.Contains("--howto-check")) CaptureDialog(f, "howto.png", () => Log.Write($"How do I: {list.Items.Count} questions."));
        f.ShowDialog(this);
    }

    /// <summary>A short tip under the mouse for the menu items people use most.</summary>
    private void MenuTips()
    {
        var tips = new Dictionary<string, string>
        {
            ["catalog"] = "Every enemy in the game with pictures and looks. Add any of them to this map.",
            ["itemcatalog"] = "Weapons, ammo, herbs, grenades… Add them to this map.",
            ["propcatalog"] = "Crates, drums, barrels and more from every map.",
            ["lighting"] = "Fog distance and colour, sun and glow. The view shows it at once.",
            ["recipes"] = "Ready-made changes in one click. Ctrl+Z takes them back.",
            ["walkable"] = "Moves the selection onto ground enemies can walk on.",
            ["fixall"] = "Puts everything you moved or added back on walkable ground.",
            ["nospawn"] = "The selected enemies or items won't appear in the match. Nothing is deleted.",
            ["build"] = "Makes your changed map files and checks them. Nothing goes into the game yet.",
            ["install"] = "Puts your changes into the game. Asks first and saves your game's files.",
            ["testplay"] = "Build, install and start the game in one go.",
            ["restoreorig"] = "Undo every install: your game goes back to normal.",
            ["exportpkg"] = "Saves a .zip others can install, with a picture and text for a mod site.",
            ["installpkg"] = "Install a mod .zip. Your game's files are saved first.",
            ["openmodmap"] = "Look at or change a map from a mod you downloaded.",
            ["helpers"] = "Points the game uses but never draws: where you take cover, crouch or use things.",
            ["advanced"] = "Shows raw field names, the map's file list and expert tools.",
            ["wsnew"] = "One mod with many maps, or the whole game.",
            ["wsmany"] = "For example: enemy health ×2 on every map of chapter 1.",
        };
        foreach (var (k, t) in tips) if (_items.TryGetValue(k, out var it)) it.ToolTipText = t;
        foreach (var m in _menu.Items.OfType<ToolStripMenuItem>()) m.DropDown.ShowItemToolTips = true;
    }

    private ToolStripMenuItem? _advancedMenu;

    /// <summary>Expert tools (state machine graph, file checks, raw lists) live in Tools > Advanced, shown only in Advanced Mode.</summary>
    private void ApplyAdvancedMode()
    {
        var tools = _menu.Items.OfType<ToolStripMenuItem>().First(m => m.Text == "&Tools");
        if (_advancedMenu is null)
        {
            _advancedMenu = new ToolStripMenuItem("&Advanced");
            foreach (var k in new[] { "graph", "verifyarc", "workspace", "types", "stageinfo", "reload", "remix" })
                if (_items.TryGetValue(k, out var it))
                {
                    (it.OwnerItem as ToolStripMenuItem)?.DropDownItems.Remove(it);
                    _advancedMenu.DropDownItems.Add(it);
                }
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(_advancedMenu);
        }
        _advancedMenu.Visible = _settings.AdvancedMode;
    }

    private static ToolStripButton ToolButton(string text, Action a, string tip) => new(text, null, (_, _) => a()) { DisplayStyle = ToolStripItemDisplayStyle.Text, ToolTipText = tip };

    private static Label Header(string text) => new()
    {
        Text = text, Dock = DockStyle.Top, Height = 22, Padding = new Padding(6, 4, 0, 0),
        Font = new Font("Segoe UI Semibold", 8f), ForeColor = Theme.TextDim, BackColor = Theme.Panel,
    };

    private void AddTab(string title, Control c)
    {
        var page = new TabPage(title) { BackColor = Theme.Back, ForeColor = Theme.Text };
        page.Controls.Add(c);
        _bottomTabs.TabPages.Add(page);
    }

    private void BuildTransformPanel()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 3 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.TextDim };
        grid.Controls.Add(L("Position"), 0, 0);
        grid.Controls.Add(_px, 1, 0); grid.Controls.Add(_py, 2, 0); grid.Controls.Add(_pz, 3, 0);
        grid.Controls.Add(L("Facing"), 0, 1);
        grid.Controls.Add(_yaw, 1, 1);
        var apply = new Button { Text = "Apply", Width = 80, Height = 30, Anchor = AnchorStyles.Right };
        apply.Click += (_, _) => Guard(ApplyNumericTransform);
        grid.Controls.Add(apply, 3, 1);
        var axes = L("across · height · along");
        grid.Controls.Add(axes, 1, 2);
        grid.SetColumnSpan(axes, 3);
        foreach (var n in new[] { _px, _py, _pz, _yaw })
        {
            n.Dock = DockStyle.Fill;
            n.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Guard(ApplyNumericTransform); e.SuppressKeyPress = true; } };
        }
        _transformPanel.Controls.Add(grid);
        _transformPanel.Enabled = false;
    }

    // ------------------------------------------------------------------ startup

    private void OnLoad(object? sender, EventArgs e)
    {
        if (_settings.WindowBounds is [var x, var y, var w, var h] && SystemInformation.VirtualScreen.IntersectsWith(new Rectangle(x, y, w, h)))
            Bounds = new Rectangle(x, y, w, h);
        if (_settings.Maximized) WindowState = FormWindowState.Maximized;
        ApplyLayout();
        bool crashed = !_settings.CleanExit;
        _settings.CleanExit = false;
        _settings.Save();
        Log.Write($"Resident Evil 5 The World {EditorVersion}");
        Log.Detail($"Viewport: {_viewport.GlInfo ?? "initialising"}");
        ProblemReport.GraphicsInfo = _viewport.GlInfo;

        string root = _settings.GameRoot ?? GameInstall.DefaultSteamPath;
        if (GameInstall.TryOpen(root, out var g, out _)) SetGame(g!);
        else Log.Write("Game folder not set. Use File > Select Game Folder.");

        if (crashed && File.Exists(AppSettings.AutosavePath) &&
            MessageBox.Show(this, "The editor did not shut down cleanly last time. Recover the autosaved project?",
                "Crash recovery", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            OpenProject(AppSettings.AutosavePath, isRecovery: true);
        SyncChecks();
        // Diagnostics: --capture <stageId> <png> [entityIndex] renders the stage, selects an enemy and saves a window capture.
        int ci = Array.IndexOf(_args, "--capture");
        if (ci >= 0 && ci + 2 < _args.Length) BeginInvoke(() => Guard(() => Capture(_args[ci + 1], _args[ci + 2])));
        // --open <stageId> opens a stage at start-up (shortcuts, testing).
        int oi = Array.IndexOf(_args, "--open");
        if (oi >= 0 && oi + 1 < _args.Length && _game is not null) BeginInvoke(() => Guard(() => LoadStage(_args[oi + 1])));
        if (_args.Length == 0 && _settings.ShowWelcome && _stage is null) BeginInvoke(() => Guard(ShowWelcome));
    }

    /// <summary>First screen: find the game, then one big button per way to start (Mercenaries, story, a mod, many maps, saved work).</summary>
    private void ShowWelcome()
    {
        using var f = new Form { Text = "Welcome to Resident Evil 5 The World", Width = 720, Height = 600, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var medal = _game is null ? null : GameEmblem.Medal(_game.ArchiveDir);
        int left = medal is null ? 24 : 112;
        var title = new Label { Left = left, Top = 16, Width = 684 - left, Height = 36, Font = new Font(Font.FontFamily, 16, FontStyle.Bold), Text = "What do you want to do?" };
        var game = new Label { Left = left, Top = 56, Width = 544 - left, Height = 40 };
        if (medal is not null) f.Controls.Add(new PictureBox { Left = 20, Top = 10, Width = 84, Height = 84, SizeMode = PictureBoxSizeMode.Zoom, Image = medal, BackColor = Color.Transparent });
        var gameBtn = new Button { Left = 552, Top = 56, Width = 136, Height = 32, Text = "Find my game…" };
        void GameText() => game.Text = _game is null ? "Step 1: show me where Resident Evil 5 is installed (the folder with re5dx9.exe)." : $"Game found: {_game.Root}";
        GameText();
        gameBtn.Click += (_, _) => { Guard(SelectGameFolder); GameText(); };
        f.Controls.AddRange([title, game, gameBtn]);
        int top = 110;
        void Big(string text, string hint, Action act)
        {
            var b = new Button { Left = 24, Top = top, Width = 664, Height = 62, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0),
                                 Text = text + "\n" + hint, Font = new Font(Font.FontFamily, 10.5f) };
            b.Click += (_, _) =>
            {
                if (_game is null && text != "Open my saved work") { MessageBox.Show(f, "First show me where the game is (Find my game…).", "Welcome"); return; }
                f.Close(); Guard(act);
            };
            f.Controls.Add(b); top += 70;
        }
        Big("Show me how (5 minutes)", "Make your first mod step by step: add an enemy, try it in the game", ShowGuide);
        Big("Edit a Mercenaries map", "Enemies, waves, items, start point and fog on the 8 Mercenaries maps", ShowMercPicker);
        Big("Edit a story map", "Add, move and change enemies, items and props in any chapter (experimental)", ShowStoryPicker);
        Big("Open a mod I downloaded", "A .zip or a map .arc from a mod: look at it, change it, install it", OpenModMapDialog);
        Big("Make a mod with many maps", "One mod for the whole game or the maps you pick", NewWorkspace);
        Big("Open my saved work", "A saved mod (.re5mod) or project", () =>
        {
            using var d = new OpenFileDialog { Title = "Open saved work", Filter = "Mods and projects (*.re5mod;*.axis;*.re5proj)|*.re5mod;*.axis;*.re5proj" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            if (d.FileName.EndsWith(".re5mod", StringComparison.OrdinalIgnoreCase)) OpenWorkspace(d.FileName); else OpenProject(d.FileName);
        });
        var again = new CheckBox { Left = 24, Top = top + 6, Width = 400, Text = "Show this when the editor starts", Checked = _settings.ShowWelcome };
        again.CheckedChanged += (_, _) => { _settings.ShowWelcome = again.Checked; _settings.Save(); };
        f.Controls.Add(again);
        f.Height = top + 90;
        Theme.Apply(f);
        if (_args.Contains("--welcome-check")) CaptureDialog(f, "welcome.png", () => Log.Write($"Welcome screen: {f.Controls.OfType<Button>().Count()} buttons, game {(_game is null ? "not found" : "found")}."));
        f.ShowDialog(this);
    }

    private async void Capture(string stageId, string png)
    {
        WindowState = FormWindowState.Normal;
        Bounds = new Rectangle(0, 0, 1600, 950);
        TopMost = true;
        if (_args.Contains("--start-panel"))
        {
            UpdateStatus(); await Task.Delay(400); Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(Location, Point.Empty, Size);
                bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(png))!, "start_panel.png"));
            }
            Log.Write($"Start panel: visible {_startPanel.Visible}, medal {_startMedal.Visible}, map {_stage?.StageId ?? "none"}, game {_game is not null}");
        }
        int fi = Array.IndexOf(_args, "--file");
        if (fi >= 0 && fi + 1 < _args.Length) OpenModMap(_args[fi + 1]); else LoadStage(stageId);
        if (_args.FirstOrDefault(a => a.StartsWith("--variant=")) is { } va) SelectVariant(va[10..]);
        if (_args.Contains("--modes"))
        {
            var sm = _menu.Items.OfType<ToolStripMenuItem>().First(m => m.Text == "&Stage");
            var gm = sm.DropDownItems.OfType<ToolStripMenuItem>().First(m => m.Text == "&Game Mode");
            sm.ShowDropDown(); gm.ShowDropDown();
            await Task.Delay(500);
            Snap(png.Replace(".png", "_modes.png"));
            Log.Write("Game Mode menu: " + string.Join(" | ", gm.DropDownItems.OfType<ToolStripMenuItem>().Select(i => (i.Checked ? "[x] " : "") + i.Text)));
            gm.DropDownItems.OfType<ToolStripMenuItem>().First(i => i.Text.StartsWith("Reunion")).PerformClick();
            sm.HideDropDown();
            Log.Write($"After picking Reunion from the menu: {_variant}");
        }
        Log.Detail($"Variant shown: {_variantBox.SelectedItem} (variants: {string.Join(", ", _variantBox.Items.Cast<object>())})");
        // Maps without enemies (s312) select the first placement of any kind instead.
        var e = _stage!.Entities.FirstOrDefault(x => x.Variant == _variant && x.Kind == EntityKind.Enemy) ?? _stage.Entities.FirstOrDefault(x => x.Variant == _variant);
        await Task.Delay(500);
        Log.Detail("camera " + _viewport.CameraDescription);
        using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", "_vp_overview.png"));
        _hiddenKinds.UnionWith([EntityKind.Enemy, EntityKind.Item, EntityKind.Object]);
        using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", "_vp_geometry.png"));
        _hiddenKinds.Clear();
        Snap(png.Replace(".png", "_overview.png"));
        if (e is not null) { SelectEntities([e], true); _viewport.FocusSelection(); }
        await Task.Delay(800);
        using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", "_vp_selected.png"));
        Snap(png);
        if (_args.Contains("--walkable-check") && _nav is not null)
        {
            // Placement fixes: float one enemy, bury one, push one off the walkable area, float an item; then Fix All;
            // then a gizmo-style move with Keep on Ground.
            var ens = _stage!.Entities.Where(x => x.Variant == _variant && x.Kind == EntityKind.Enemy && _nav.IsOnMesh(x.Position, 40)).Take(4).ToList();
            var item = _stage.Entities.FirstOrDefault(x => x.Variant == _variant && x.Kind == EntityKind.Item);
            var orig = ens.Select(x => x.Position).ToList();
            var targets = ens.Take(3).ToList(); var after = new List<EntityTransform>
            {
                new(orig[0] + new Vector3(0, 800, 0), ens[0].Angle), new(orig[1] - new Vector3(0, 300, 0), ens[1].Angle), new(orig[2] + new Vector3(1500, 0, 1500), ens[2].Angle),
            };
            if (item is not null) { targets.Add(item); after.Add(new(item.Position + new Vector3(0, 500, 0), item.Angle)); }
            _commands.Execute(new SetTransformCommand("walkable check", targets, targets.Select(SetTransformCommand.Capture).ToList(), after));
            string State() => string.Join("; ", targets.Select(x => $"{x.DisplayName} y {x.Position.Y:0} on walkable {_nav.IsOnMesh(x.Position, 40)} ground {(_viewport.GroundBelow(x.Position) is { } gy ? (x.Position.Y - gy).ToString("0") : "-")} above"));
            Log.Write("Walkable check, broken: " + State() + $"; need fixing: {targets.Count(NeedsFix)}");
            FixAllPlacements();
            Log.Write("Walkable check, fixed: " + State() + $"; need fixing: {targets.Count(NeedsFix)}; floated back down by {orig[0].Y + 800 - ens[0].Position.Y:0}");
            _commands.Undo();
            Log.Write($"Walkable check, undo: first enemy back at y {ens[0].Position.Y:0}");
            _commands.Undo();
            var before = new List<(System.Numerics.Vector3, System.Numerics.Vector3)> { (ens[3].Position, ens[3].Angle) };
            ens[3].Position += new Vector3(0, 600, 0);
            bool keep = _settings.KeepOnGround; _settings.KeepOnGround = true;
            OnDragCompleted(new GizmoDragResult([ens[3]], before, "Move test"));
            Log.Write($"Walkable check, drag with Keep on Ground: lifted 600, now {ens[3].Position.Y - orig[3].Y:0} from where it was, on walkable {_nav.IsOnMesh(ens[3].Position, 40)}");
            ens[3].Position += new Vector3(0, 600, 0);
            OnDragCompleted(new GizmoDragResult([ens[3]], [(ens[3].Position - new Vector3(0, 600, 0), ens[3].Angle)], "Move test", Vertical: true));
            Log.Write($"Walkable check, vertical drag kept: {ens[3].Position.Y - orig[3].Y:0} above");
            _settings.KeepOnGround = keep;
            _commands.Undo(); _commands.Undo();
        }
        if (_args.Contains("--guide-check")) ShowGuide();
        if (_args.Contains("--howto-check")) ShowHowTo();
        if (_args.Contains("--merc-picker")) { ShowMercPicker(); Log.Write($"After picking: open map {_stage?.StageId} ({MapLabel(_stage?.StageId ?? "")}), {_stage?.Entities.Count} placements"); }
        if (_args.Contains("--welcome-check")) ShowWelcome();
        if (_args.Contains("--recipes-check") && _stage is not null)
        {
            ShowRecipes();
            foreach (var r in Recipes())
            {
                int before = _stage.Entities.Count;
                var hp = _stage.Entities.Where(e => e.Variant == _variant && e.Kind == EntityKind.Enemy).Select(e => e.Info.GetInteger("mLife") ?? 0).Take(3).ToList();
                var cmd = r.Make();
                if (cmd is null) { Log.Write($"Recipe '{r.Title}': not for this map"); continue; }
                _commands.Execute(cmd);
                var hp2 = _stage.Entities.Where(e => e.Variant == _variant && e.Kind == EntityKind.Enemy).Select(e => e.Info.GetInteger("mLife") ?? 0).Take(3).ToList();
                Log.Write($"Recipe '{r.Title}': +{_stage.Entities.Count - before} records, health {string.Join("/", hp)} -> {string.Join("/", hp2)}, fog {_stage.Lighting?.Settings.FogStart}-{_stage.Lighting?.Settings.FogEnd}, time bonus {string.Join(",", TimeBonuses(out _).Select(e => e.Info.GetInteger("mLife")).Distinct())}");
                _commands.Undo();
            }
            Log.Write($"Recipes undone: modified = {_commands.IsDirty}");
            _assumeYes = true;
            BuildMod();
            Log.Write("Recipes build after undo: " + _buildStatus);
            var all = Recipes().Where(r => r.Title is "Enemies die in one hit" or "Twice the enemies" or "Night" or "More time").ToList();
            foreach (var r in all) if (r.Make() is { } c) _commands.Execute(c);
            BuildMod();
            Log.Write("Recipes combined build: " + _buildStatus);
            _assumeYes = false;
        }
        if (_args.Contains("--story-trigger-check") && _stage is not null)
        {
            // Story map: add a Gatling gun Majini, show its trigger box, stretch the box by its +x side handle.
            var e0 = _stage.Entities.FirstOrDefault(x => x.Variant == _variant && x.Kind == EntityKind.Enemy);
            var at = e0 is not null ? e0.Position + new Vector3(400, 0, 0) : _stage.PlayerStarts!.Starts[0].Position + new Vector3(0, 0, -1500);
            Log.Write($"Story trigger check: enemies on the map {(e0 is null ? "none" : "yes")}; Gatling gun Majini can be added: {RE5Editor.Core.Editing.AddEnemyCommand.CanAdd(_stage, _variant, "uEm23")}");
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(_stage, _variant, "uEm23", RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, at);
            _commands.Execute(cmd);
            SelectEntities([cmd.Created!], true);
            var trig = _stage.StoryTriggerOf(cmd.Created!);
            Log.Write($"Story trigger: {trig?.Label} {(trig is null ? "" : AreaText(trig))}; drawn {_viewport.StoryTriggers?.Count ?? 0}; inspector rows {string.Join(", ", _props.Rows.Cast<DataGridViewRow>().Where(r => r.Tag is string t && t.StartsWith("area:")).Select(r => r.Cells[0].Value))}");
            _viewport.FocusPoint(at - new Vector3(0, -1500, 1500)); await Task.Delay(1500);
            Snap(png.Replace(".png", "_trigger.png"));
            if (trig is not null)
            {
                bool ok = _viewport.SelfTestStretch(trig, 5, new Vector3(trig.Max.X + 800, trig.FloorY, trig.Center.Y));
                await Task.Delay(800);
                Log.Write($"Story trigger stretched by its side handle: {ok}; now {AreaText(trig)}");
                Snap(png.Replace(".png", "_trigger_stretched.png"));
                _commands.Undo();
                Log.Write($"Story trigger after undo: {AreaText(trig)}");
            }
        }
        if (_args.Contains("--qol-check"))
        {
            // Hover label, right-click menu, copy/paste (here and on another map), find, test play (self-check: no game start).
            var e0 = _stage!.Entities.First(x => x.Variant == _variant && x.Kind == EntityKind.Enemy && x.Info.GetInteger("mLife") is > 0);
            _viewport.FocusPoint(e0.Position); await Task.Delay(1200);
            ShowHoverLabel(e0, new Point(400, 300));
            Log.Write("Problem report sample: " + ProblemReport.Build("self-check").Split('\n').Take(8).Aggregate((x, y) => x + " | " + y));
            Log.Write("QoL hover: " + _hoverTip.GetToolTip(_viewport.GlControl) + "|" + string.Join(" / ", FriendlyName(e0), e0.Info.GetInteger("mLife")));
            ShowViewportMenu(new Point(400, 300), e0, e0.Position + new Vector3(300, 0, 0));
            await Task.Delay(500);
            Snap(png.Replace(".png", "_rightclick.png"));
            Log.Write("QoL right-click: selected " + string.Join(",", _viewport.Selection.Select(x => x.Id)));
            SendKeys.SendWait("{ESC}");
            var items = _stage.Entities.Where(x => x.Variant == _variant && x.Kind == EntityKind.Item).Take(2).ToList();
            SelectEntities([e0, .. items], true);
            CopySelection();
            int before = _stage.Entities.Count;
            PasteAt(e0.Position + new Vector3(400, 0, 400));
            Log.Write($"QoL paste here: {_stage.Entities.Count - before} added; selected {string.Join(", ", _viewport.Selection.Select(x => $"{x.UnitClass} hp {x.Info.GetInteger("mLife")} on walkable {(_nav?.IsOnMesh(x.Position, 40) ?? false)}"))}");
            _search.Text = "grenade"; await Task.Delay(300);
            _search.Focus(); SendKeys.SendWait("{ENTER}"); await Task.Delay(300);
            Log.Write($"QoL find 'grenade': {_nodeOf.Count} in the list, {_viewport.Selection.Count} selected");
            _search.Text = "";
            _viewport.Focus();
            string other = _stage.StageId == "s400" ? "s401" : "s400";
            _assumeYes = true;
            _commands.MarkSaved();
            OpenStage(other);
            before = _stage.Entities.Count;
            var spot = _stage.Entities.First(x => x.Variant == _variant && x.Kind == EntityKind.Enemy).Position;
            PasteAt(spot + new Vector3(300, 0, 0));
            Log.Write($"QoL paste on {other}: {_stage.Entities.Count - before} added: {string.Join(", ", _viewport.Selection.Select(x => x.UnitClass))}");
            _assumeYes = false;
        }
        if (_args.Contains("--cutscenes"))
        {
            var root = _tree.Nodes.Cast<TreeNode>().FirstOrDefault(n => n.Tag is "cutscenes");
            Log.Write($"Cutscenes: {_cutscenes.Count}; " + string.Join(" | ", root?.Nodes.Cast<TreeNode>().Select(n => n.Text + ": " + string.Join(", ", n.Nodes.Cast<TreeNode>().Select(c => c.Text))) ?? []));
            int k = 0;
            foreach (TreeNode n in root is null ? [] : root.Nodes.Cast<TreeNode>().ToArray())
            {
                if (k >= 2) break;
                _tree.SelectedNode = n; await Task.Delay(700);
                using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", $"_cut{k}_shot.png"));
                _tree.SelectedNode = n.Nodes[1]; await Task.Delay(1200);
                using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", $"_cut{k}_end.png"));
                k++;
            }
            if (_startAllNode is not null) { _tree.SelectedNode = _startAllNode.Nodes[0].Nodes[0]; await Task.Delay(800); using var sb = _viewport.CaptureImage(); sb.Save(png.Replace(".png", "_start1.png")); }
        }
        if (_args.Contains("--starts") && _stage?.PlayerStarts is { } cps && _startAllNode is not null)
        {
            _startAllNode.Expand();
            _tree.SelectedNode = _startAllNode;
            await Task.Delay(800);
            Snap(png.Replace(".png", "_start_selected.png"));
            Log.Write($"Start check: place button visible = {_placeStart.Visible}");
            _placeStart.PerformClick();
            Log.Write($"Start check: place mode = {_viewport.PlaceHandler is not null}");
            var target = cps.Starts[0].Position + new System.Numerics.Vector3(300, 0, 0);
            _viewport.PlaceHandler!(target); // what a click on the ground does
            _viewport.PlaceHandler = null;
            await Task.Delay(800);
            Snap(png.Replace(".png", "_start_moved.png"));
            Log.Write($"Start check: all moved = {cps.Starts.All(x => x.Position == target)}, undo = {_commands.UndoText}");
            Log.Write("Start check validation: " + string.Join("; ", Validator.Run(_stage, null, _nav).Where(d => d.Code is "I005" or "W007").Select(d => d.Code)));
            var br = ModBuilder.Build(_stage, Path.Combine(Path.GetDirectoryName(png)!, "startcheck_build"), _game is null ? _ => false : _game.Contains);
            Log.Write($"Start check build: {(br.Success ? "verified" : "FAILED")}, core = {br.CoreArchive ?? "none"}");
            foreach (var l in br.Report.Split((char)10).Where(l => l.Contains("player") || l.Contains("CoreResource"))) Log.Write("  " + l.TrimEnd());
            _commands.Undo();
            Log.Write($"Start check after one undo: modified = {cps.IsModified}");
        }
        if (_args.Contains("--types") && _stage is not null)
        {
            var f = ShowTypeBrowser(false);
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(Location.X + 300, Location.Y + 120);
            f.Show(this);
            await Task.Delay(500);
            var lv = f.Controls.OfType<ListView>().First();
            var row = lv.Items.Cast<ListViewItem>().FirstOrDefault(i => i.Text == "uEm21");
            if (row is not null) { row.Selected = true; lv.Select(); }
            await Task.Delay(800);
            f.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                bmp.Save(png.Replace(".png", "_types.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            f.Hide();
            Snap(png.Replace(".png", "_types_selected.png"));
        }
        if (_args.Contains("--catalog") && ShowEnemyCatalog(false) is { } cat)
        {
            cat.StartPosition = FormStartPosition.Manual; cat.Location = new Point(Location.X + 60, Location.Y + 60);
            cat.Show(this);
            await Task.Delay(1500);
            string onlyEm = Environment.GetEnvironmentVariable("ENEMIES") ?? "";
            var shots = onlyEm.Length > 0 ? onlyEm.Split(',').Select(u => (u, new[] { 0 })).ToArray()
                : new[] { ("uEm14", new[] { 0, 7, 30 }), ("uEm10", new[] { 0, 12 }), ("uEm20", new[] { 0 }), ("uEm86Irving_1", new[] { 0 }) };
            foreach (var (unit, skins) in shots)
            {
                cat.Show(unit);
                foreach (int k in skins)
                {
                    cat.SetSkinIndex(k);
                    await Task.Delay(400); Application.DoEvents();
                    using var bmp = cat.CapturePreview();
                    bmp.Save(png.Replace(".png", $"_cat_{unit}_{k}.png"), System.Drawing.Imaging.ImageFormat.Png);
                    Log.Write($"Catalogue {unit} skin {k}: shown {cat.CurrentSkin?.ToString() ?? "default"}");
                }
            }
            cat.Show("uEm14"); cat.SetSkinIndex(7);
            await Task.Delay(500); cat.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(cat.Width, cat.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(cat.Location, Point.Empty, cat.Size);
                bmp.Save(png.Replace(".png", "_catalog.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            if (_stage is not null && _stage.Entities.FirstOrDefault(e => e.Variant == _variant && e.Kind == EntityKind.Enemy && e.SpawnsAtStart) is { } anchor)
            {
                string unit = anchor.UnitClass;
                int before = _stage.Entities.Count;
                var added = AddEnemyAt(unit, 2, anchor.Position + new Vector3(80, 0, 0));
                Log.Write($"Catalogue add: {unit} → {(added is null ? "FAILED" : $"{added.Id}, at start = {added.SpawnsAtStart}, mMontageNo = {added.Info.GetInteger("mMontageNo")}, viewport skin = {StageViewport.SkinOf(added)}")}, entities {before} → {_stage.Entities.Count}");
                Snap(png.Replace(".png", "_cat_added.png"));
                _commands.Undo();
                Log.Write($"Catalogue add after undo: entities = {_stage.Entities.Count}");
                var x = AddEnemyAt("uEm14", 7, anchor.Position + new Vector3(-80, 0, 0));
                Log.Write($"Catalogue add from another map: uEm14 → {(x is null ? "FAILED" : $"{x.Id} {x.UnitClass} (record {x.OriginalUnitClass}), at start = {x.SpawnsAtStart}, mMontageNo = {x.Info.GetInteger("mMontageNo")}, mLife = {x.Info.GetInteger("mLife")}, mArmId = {x.Info.GetInteger("mArmId")}")}");
                Snap(png.Replace(".png", "_cat_added_other.png"));
                cat.Fill();
                await Task.Delay(300); cat.Refresh(); Application.DoEvents();
                using (var bmp = new Bitmap(cat.Width, cat.Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(cat.Location, Point.Empty, cat.Size);
                    bmp.Save(png.Replace(".png", "_catalog_groups.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                _commands.Undo();
                Log.Write($"Catalogue add from another map after undo: entities = {_stage.Entities.Count}");
            }
            cat.Hide();
        }
        if (_args.Contains("--items") && ShowItemCatalog(false) is { } icat)
        {
            icat.StartPosition = FormStartPosition.Manual; icat.Location = new Point(Location.X + 60, Location.Y + 60);
            icat.Show(this);
            await Task.Delay(1500);
            string only = Environment.GetEnvironmentVariable("ITEMS") ?? "";
            var units = only.Length > 0 ? only.Split(',') : ["uIt0301", "uWp06"];
            foreach (var u in units)
            {
                icat.Show(u);
                await Task.Delay(300); Application.DoEvents();
                using var bmp = icat.CapturePreview();
                bmp.Save(png.Replace(".png", $"_item_{u}.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            icat.Show("uIt0301"); icat.Fill();
            await Task.Delay(400); icat.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(icat.Width, icat.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(icat.Location, Point.Empty, icat.Size);
                bmp.Save(png.Replace(".png", "_itemcatalog.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            if (_stage is not null && _stage.Entities.FirstOrDefault(e => e.Variant == _variant && e.Kind == EntityKind.Enemy && e.SpawnsAtStart) is { } anchor)
            {
                int before = _stage.Entities.Count;
                var a1 = AddItemAt("uIt0301", anchor.Position + new Vector3(60, 0, 0));
                var a2 = AddItemAt("uWp1b", anchor.Position + new Vector3(-60, 0, 0));
                Log.Write($"Item add: {a1?.UnitClass} id {a1?.Info.Children("mItemSet").FirstOrDefault()?.GetInteger("ItemId")}, {a2?.UnitClass} id {a2?.Info.Children("mItemSet").FirstOrDefault()?.GetInteger("ItemId")} (expect 0x11B = 283), entities {before} → {_stage.Entities.Count}");
                Snap(png.Replace(".png", "_item_added.png"));
                _commands.Undo(); _commands.Undo();
                Log.Write($"Item add after undo: entities = {_stage.Entities.Count}");
            }
            icat.Hide();
        }
        if (_args.Contains("--thumbs"))
        {
            foreach (var (name, form) in new (string, Form?)[] { ("items", ShowItemCatalog(false)), ("props", ShowPropCatalog(false)), ("enemies", ShowEnemyCatalog(false)) })
            {
                if (form is null) continue;
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(Location.X + 60, Location.Y + 60);
                form.Show(this);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                await Task.Delay(1500);
                Func<int> left = form switch { ItemCatalogForm i => () => i.ThumbsRemaining, PropCatalogForm pr => () => pr.ThumbsRemaining, EnemyCatalogForm en => () => en.ThumbsRemaining, _ => () => 0 };
                while (left() > 0 && sw.Elapsed.TotalSeconds < 400) await Task.Delay(500);
                Log.Write($"Thumbnails {name}: {left()} left after {sw.Elapsed.TotalSeconds:0} s");
                await Task.Delay(500); form.Refresh(); Application.DoEvents();
                using (var bmp = new Bitmap(form.Width, form.Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(form.Location, Point.Empty, form.Size);
                    bmp.Save(png.Replace(".png", $"_thumbs_{name}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                form.Hide();
            }
        }
        if (_args.Contains("--keys") && _stage is not null && _stage.Entities.FirstOrDefault(e => e.Variant == _variant && e.Kind == EntityKind.Enemy) is { } k0)
        {
            // Real key presses (SendKeys) into whatever has focus, like a user: Ctrl+D three times after clicking the 3D view.
            Activate();
            SelectEntities([k0], true);
            int before = _stage.Entities.Count;
            for (int i = 0; i < 3; i++)
            {
                _viewport.FocusView();
                await Task.Delay(200); Application.DoEvents();
                string focus = ActiveControl?.GetType().Name ?? "none";
                SendKeys.SendWait("^d");
                await Task.Delay(300); Application.DoEvents();
                Log.Write($"Key test {i + 1}: focus {focus}/{(_viewport.ContainsFocus ? "viewport" : "elsewhere")}, entities {before} → {_stage.Entities.Count}");
            }
            int made = _stage.Entities.Count - before;
            Log.Write($"Key test: Ctrl+D x3 made {made} copies (expect 3)");
            for (int i = 0; i < made; i++) { _viewport.FocusView(); SendKeys.SendWait("^z"); await Task.Delay(200); Application.DoEvents(); }
            Log.Write($"Key test: Ctrl+Z x{made} from the 3D view → entities {_stage.Entities.Count} (expect {before})");
        }
        if (_args.Contains("--newkind") && _stage is not null && _stage.Entities.FirstOrDefault(e => e.Variant == _variant && e.Kind == EntityKind.Enemy && e.SpawnsAtStart) is { } nk)
        {
            int before = _stage.Entities.Count;
            var a1 = AddEnemyAt("uEm22", AddEnemyCommand.RandomSkin, nk.Position + new Vector3(150, 0, 0));
            var a2 = AddEnemyAt("uEm34", AddEnemyCommand.RandomSkin, nk.Position + new Vector3(-150, 0, 0));
            Log.Write($"New kind: uEm22 → {a1?.Id} {a1?.InfoClass}; uEm34 → {a2?.Id} {a2?.InfoClass}; entities {before} → {_stage.Entities.Count}");
            if (a1 is not null && a2 is not null)
            {
                SelectEntities([a1, a2], true); _viewport.FocusSelection();
                await Task.Delay(800); Application.DoEvents();
                Snap(png.Replace(".png", "_newkind.png"));
                var br = RE5Editor.Core.Build.ModBuilder.Build(_stage, Path.Combine(Path.GetTempPath(), "re5axis_newkind_check"), _ => false);
                Log.Write($"New kind build: {(br.Success ? "BUILD VERIFIED" : "FAILED")}");
            }
            if (a2 is not null) _commands.Undo();
            if (a1 is not null) _commands.Undo();
            Log.Write($"New kind after undo: entities {_stage.Entities.Count}, s400_em00 classes {_stage.Entities.First(e => e.Variant == _variant && e.Kind == EntityKind.Enemy).Resource.Document.Classes.Count}");
        }
        int ic = Array.IndexOf(_args, "--install-check");
        if (ic >= 0 && ic + 1 < _args.Length && _stage is not null && GameInstall.TryOpen(_args[ic + 1], out var fake, out _))
        {
            // Install into a COPY of the game folder, check every file, restore, check again. Backups go to a scratch folder.
            // With --install-twice the build is installed twice over (a second, different build on top of the first) before restoring.
            var real = _game;
            AppSettings.BackupFolderOverride = Path.Combine(Path.GetTempPath(), "re5axis_installcheck_" + Environment.ProcessId);
            string Hashes() => string.Join(", ", Directory.GetFiles(fake!.ArchiveDir, "*.arc").OrderBy(f => f).Select(f => $"{Path.GetFileName(f)}={ArcIntegrity.Sha256File(f)[..8]}"));
            try
            {
                _game = fake; _assumeYes = true;
                Log.Write("Install check, before: " + Hashes());
                BuildMod();
                InstallBuild();
                Log.Write("Install check, installed: " + Hashes());
                if (_args.Contains("--install-twice"))
                {
                    var t = _stage.Entities.First(e => e.Kind == EntityKind.Enemy);
                    _commands.Execute(new SetTransformCommand("install check move", [t], [SetTransformCommand.Capture(t)], [new EntityTransform(t.Position + new Vector3(10, 0, 0), t.Angle)]));
                    BuildMod();
                    InstallBuild();
                    Log.Write("Install check, installed again: " + Hashes());
                }
                RestoreOriginalArchive();
                Log.Write("Install check, restored: " + Hashes());
            }
            finally
            {
                _game = real; _assumeYes = false;
                try { Directory.Delete(AppSettings.BackupFolder, true); } catch (IOException) { }
                AppSettings.BackupFolderOverride = null;
            }
        }
        int pc = Array.IndexOf(_args, "--package-check");
        if (pc >= 0 && pc + 1 < _args.Length && _stage is not null && GameInstall.TryOpen(_args[pc + 1], out var fakeGame, out _))
        {
            // Edit, export a package, install it into a COPY of the game folder, restore. Backups go to a scratch folder.
            var real = _game;
            AppSettings.BackupFolderOverride = Path.Combine(Path.GetTempPath(), "re5axis_packagecheck_" + Environment.ProcessId);
            string zip = Path.Combine(Path.GetTempPath(), $"re5axis_package_{Environment.ProcessId}.zip");
            string Hashes() => string.Join(", ", Directory.GetFiles(fakeGame!.ArchiveDir, "*.arc").OrderBy(f => f).Select(f => $"{Path.GetFileName(f)}={ArcIntegrity.Sha256File(f)[..8]}"));
            try
            {
                _assumeYes = true;
                var t = _stage.Entities.First(e => e.Kind == EntityKind.Enemy);
                _commands.Execute(new SetTransformCommand("package check move", [t], [SetTransformCommand.Capture(t)], [new EntityTransform(t.Position + new Vector3(10, 0, 0), t.Angle)]));
                ExportModPackage(zip);
                using (var zr = System.IO.Compression.ZipFile.OpenRead(zip))
                    Log.Write($"Package check, zip: {string.Join(", ", zr.Entries.Select(e => $"{e.FullName} {e.Length}"))}; info: {ModPackage.ReadInfo(zip)}; built map {ArcIntegrity.Sha256File(_lastBuild!)[..8]}");
                _game = fakeGame;
                Log.Write("Package check, before: " + Hashes());
                InstallModPackage(zip);
                Log.Write("Package check, installed: " + Hashes());
                RestoreOriginalArchive();
                Log.Write("Package check, restored: " + Hashes());
            }
            finally
            {
                _game = real; _assumeYes = false;
                try { Directory.Delete(AppSettings.BackupFolder, true); } catch (IOException) { }
                AppSettings.BackupFolderOverride = null;
                File.Delete(zip);
                _commands.Undo();
            }
        }
        int sp = Array.IndexOf(_args, "--story-pictures");
        if (sp >= 0 && sp + 1 < _args.Length && _game is not null)
        {
            // Contact sheet of the game's own story map pictures with the editor's labels, to check the labels by eye.
            var pics = StoryPictures();
            int cols = 6, cw = 341, ch = 191 + 34;
            using var sheet = new Bitmap(cols * cw, (StoryCatalog.Maps.Count + cols - 1) / cols * ch);
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.Black);
                using var font = new Font("Segoe UI", 9f);
                for (int i = 0; i < StoryCatalog.Maps.Count; i++)
                {
                    var m = StoryCatalog.Maps[i];
                    int x = i % cols * cw, y = i / cols * ch;
                    if (pics.TryGetValue(m.Id, out var bmp)) g.DrawImage(bmp, x, y, 341, 191);
                    g.DrawString($"{m.Id} {StoryCatalog.Label(m)}", font, Brushes.White, new RectangleF(x + 2, y + 192, cw - 4, 32));
                }
            }
            sheet.Save(_args[sp + 1]);
            Log.Write($"Story pictures: {pics.Count} of {StoryCatalog.Maps.Count} maps have a picture in the game's menu.");
        }
        int wc = Array.IndexOf(_args, "--workspace-check");
        if (wc >= 0 && wc + 1 < _args.Length && _stage is not null && GameInstall.TryOpen(_args[wc + 1], out var fakeWs, out _))
        {
            // Mod workspace: chapter 1 health ×2, a move on the open map, switch maps back and forth, overview, whole-mod package,
            // install into a COPY of the game folder and restore. Backups go to a scratch folder.
            var real = _game;
            AppSettings.BackupFolderOverride = Path.Combine(Path.GetTempPath(), "re5axis_wscheck_" + Environment.ProcessId);
            string zip = Path.Combine(Path.GetTempPath(), $"re5axis_ws_{Environment.ProcessId}.zip");
            string Hashes() => string.Join(", ", Directory.GetFiles(fakeWs!.ArchiveDir, "*.arc").OrderBy(f => f).Select(f => $"{Path.GetFileName(f)}={ArcIntegrity.Sha256File(f)[..8]}"));
            try
            {
                _assumeYes = true;
                string first = _stage.StageId;
                _workspace = new ModWorkspace { Name = "Workspace check" };
                ChooseWorkspaceMaps();
                Log.Write($"Workspace check: map list {string.Join(" ", _workspace.MapList)}; side list {_modMaps.Nodes.Count} groups, {_modMaps.Nodes.Cast<TreeNode>().Sum(n => n.Nodes.Count)} maps.");
                ShowApplyToMany();
                var t = _stage.Entities.First(e => e.Kind == EntityKind.Enemy);
                var moved = t.Position + new Vector3(25, 0, 0);
                _commands.Execute(new SetTransformCommand("ws check move", [t], [SetTransformCommand.Capture(t)], [new EntityTransform(moved, t.Angle)]));
                OpenStage("s114");
                var orig = StageDocument.Open(_game!.StageArchive("s114"), "s114");
                int doubled = orig.Entities.Count(o => o.Kind == EntityKind.Enemy && o.Info.GetInteger("mLife") is long l && l > 0 && _stage!.Entities.First(x => x.Id == o.Id).Info.GetInteger("mLife") == l * 2);
                Log.Write($"Workspace check: s114 open with {doubled} enemies at double health; mod holds {string.Join(" ", _workspace.Maps.Keys)}.");
                _modMaps.Nodes.Cast<TreeNode>().SelectMany(n => n.Nodes.Cast<TreeNode>()).First(n => (string)n.Tag! == "s100").EnsureVisible();
                { using var bmp = new Bitmap(Width, Height); DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_args[Array.IndexOf(_args, "--capture") + 2]))!, "workspace_side.png")); }
                OpenStage(first);
                Log.Write($"Workspace check: back on {first}, moved enemy kept: {_stage!.Entities.First(x => x.Id == t.Id).Position == moved}.");
                ShowWorkspaceOverview();
                ExportWholeMod(zip);
                _game = fakeWs;
                Log.Write("Workspace check, before: " + Hashes());
                InstallWholeMod();
                Log.Write("Workspace check, installed: " + Hashes());
                var again = Directory.GetFiles(fakeWs!.ArchiveDir, "*.arc").Where(f => InstalledMods().ContainsKey(Path.GetFileName(f)))
                    .Select(f => (f, f, ArcIntegrity.Sha256File(f), "")).ToList();
                Log.Write("Conflict check: " + ConflictText(again).Replace("\n", " | "));
                Log.Write("Package page: " + PackagePageText(new ModInfo(_workspace!.Name, "Check", "Me", "1.0", "Stages"), _workspace.Maps, ["s400.arc"]).Replace("\n", " | "));
                RestoreOriginalArchive();
                Log.Write("Workspace check, restored: " + Hashes());
            }
            finally
            {
                _game = real; _assumeYes = false; _workspace = null; _workspaceDirty = false;
                try { Directory.Delete(AppSettings.BackupFolder, true); } catch (IOException) { }
                AppSettings.BackupFolderOverride = null;
                File.Delete(zip);
            }
        }
        if (_args.Contains("--story-picker")) Guard(ShowStoryPicker);
        if (_args.Contains("--story"))
        {
            var m = new ToolStripMenuItem();
            FillStoryMaps(m);
            Log.Write("Story maps menu: " + string.Join(" | ", m.DropDownItems.OfType<ToolStripMenuItem>().Select(x => x.Text + (x.DropDownItems.Count > 0 ? ": " + string.Join(",", x.DropDownItems.OfType<ToolStripItem>().Select(y => y.Text)) : ""))));
        }
        if (_args.Contains("--lineup") && _stage is not null)
        {
            var shot = new System.Windows.Forms.Timer { Interval = 2500 };
            shot.Tick += (_, _) =>
            {
                shot.Stop();
                if (Application.OpenForms.OfType<Form>().LastOrDefault(x => x.Text == "Enemies from another map") is not { } lf) return;
                using (var bmp = new Bitmap(lf.Width, lf.Height))
                {
                    lf.DrawToBitmap(bmp, new Rectangle(Point.Empty, lf.Size));
                    bmp.Save(png.Replace(".png", "_lineupdialog.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                lf.Close();
            };
            shot.Start();
            ShowLineup(null);
            ShowLineup("s405");
            var bosses = _stage.KillTriggers.Where(k => k.Variant == _variant).SelectMany(_stage.SpawnedBy).Select(e => e.UnitClass);
            Log.Write($"Lineup check: bosses now {string.Join(", ", bosses)}");
            var br = RE5Editor.Core.Build.ModBuilder.Build(_stage, Path.Combine(Path.GetTempPath(), "re5axis_lineup_check"), _ => false);
            Log.Write($"Lineup check build: {(br.Success ? "BUILD VERIFIED" : "FAILED")}");
            _commands.Undo();
            Log.Write($"Lineup check after undo: bosses {string.Join(", ", _stage.KillTriggers.Where(k => k.Variant == _variant).SelectMany(_stage.SpawnedBy).Select(e => e.UnitClass))}, modified {_stage.Entities.Count(e => e.IsModified)}, added {_stage.Entities.Count(e => e.IsAdded)}");
            var sel = _stage.Entities.Where(e => e.Variant == _variant && e.UnitClass == "uEm10").Take(2).ToList();
            SelectEntities(sel, true);
            var tm = new ToolStripMenuItem(); FillTypeMenu(tm);
            Log.Write($"Change Type menu for 2 town majini: {string.Join(" | ", tm.DropDownItems.OfType<ToolStripMenuItem>().Select(i => i.Text + (i.DropDownItems.Count > 0 ? ": " + string.Join(", ", i.DropDownItems.OfType<ToolStripMenuItem>().Select(x => x.Text)) : "")))}");
        }
        if (_args.Contains("--bonus") && _stage is not null)
        {
            var tb = TimeBonuses(out var tm);
            Log.Write($"Time bonuses: {tb.Count} in {string.Join("/", tm)}: {string.Join(", ", tb.Select(e => e.Info.GetInteger("mLife")))}");
            SetAllTimeBonuses(52);
            Log.Write($"After set: {string.Join(", ", tb.Select(e => e.Info.GetInteger("mLife")).Distinct())}");
            _commands.Undo();
            Log.Write($"After undo: {string.Join(", ", tb.Select(e => e.Info.GetInteger("mLife")))}");
        }
        if (_args.Contains("--lighting") && _stage?.Lighting is { } lt)
        {
            var lf = ShowLighting(false);
            lf.StartPosition = FormStartPosition.Manual; lf.Location = new Point(Location.X + 60, Location.Y + 60);
            lf.Show(this);
            Log.Write($"Lighting: {lt.Links.Count} files, fog {lt.Original.FogStart}–{lt.Original.FogEnd}, colour {lt.Original.FogColor}");
            _commands.Execute(new SetLightingCommand(lt, lt.Original with { FogStart = 0, FogEnd = 500, FogColor = new(0.62f, 0.62f, 0.6f, 1), LightScale = 0.3f }));
            Log.Write($"Lighting after change: modified = {lt.IsModified}, dirty files = {lt.Links.Count(l => l.IsDirty)}, title = {lf.Text}");
            Log.Write($"Lighting preview: fog {_viewport.LightRig?.FogStart}–{_viewport.LightRig?.FogEnd}, lights {_viewport.LightRig?.Lights.Count}, lamps {_viewport.LightRig?.Placed.Count()}");
            using (var lb = _viewport.CaptureImage()) lb.Save(png.Replace(".png", "_vp_lightfog.png"));
            await Task.Delay(400); lf.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(lf.Width, lf.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(lf.Location, Point.Empty, lf.Size);
                bmp.Save(png.Replace(".png", "_lighting.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            // Build with the change and check the result reopens with it.
            string outRoot = Path.Combine(Path.GetTempPath(), "re5axis_lighting_check");
            var br = RE5Editor.Core.Build.ModBuilder.Build(_stage!, outRoot, _ => false);
            Log.Write($"Lighting build: {(br.Success ? "BUILD VERIFIED" : "FAILED")}, modified {br.ModifiedEntries.Count}: {string.Join(" ", br.ModifiedEntries.Select(k => k[(k.LastIndexOf((char)92) + 1)..]))}");
            foreach (var line in br.Report.Split('\n').Where(x => x.Contains("Lighting") || x.Contains("MISMATCH"))) Log.Write("  " + line.Trim());
            _commands.Undo();
            Log.Write($"Lighting after undo: modified = {lt.IsModified}");
        }
        if (_args.Contains("--props") && ShowPropCatalog(false) is { } pcat)
        {
            pcat.StartPosition = FormStartPosition.Manual; pcat.Location = new Point(Location.X + 60, Location.Y + 60);
            pcat.Show(this);
            await Task.Delay(1500);
            pcat.Show("uOm0886"); pcat.Fill();
            await Task.Delay(400); pcat.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(pcat.Width, pcat.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(pcat.Location, Point.Empty, pcat.Size);
                bmp.Save(png.Replace(".png", "_propcatalog.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            // Evidence shots: wide list (Section column visible), a vehicle (blocked) and an untested prop selected.
            pcat.Width = 1400;
            foreach (var u in new[] { "uOm1304", "uOm0031", "uOm090b_SteelBox" })
            {
                pcat.Show(u); await Task.Delay(500); pcat.Refresh(); Application.DoEvents();
                using var wb = new Bitmap(pcat.Width, pcat.Height);
                using (var g = Graphics.FromImage(wb)) g.CopyFromScreen(pcat.Location, Point.Empty, pcat.Size);
                wb.Save(png.Replace(".png", $"_propcatalog_{u}.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            if (_stage is not null && _stage.PlayerStarts?.Starts.FirstOrDefault() is { } st)
            {
                int before = _stage.Entities.Count;
                var a1 = AddPropAt("uOm0886", st.Position + new Vector3(150, 0, 0));
                var a2 = AddPropAt("uOm092d", st.Position + new Vector3(-250, 0, 0));
                Log.Write($"Vehicle add allowed: {AddPropCommand.CanAdd(_stage, _variant, "uOm1304")} (expect False)");
                var a3 = AddPropAt("uOm090b_SteelBox", st.Position + new Vector3(0, 0, 250));
                Log.Write($"Prop add: {a1?.UnitClass} {a2?.UnitClass} scale {a2?.Info.Fields.FirstOrDefault(f => f.Def.Name == "mScale")?.Values.Count} {a3?.UnitClass}, entities {before} → {_stage.Entities.Count}");
                Snap(png.Replace(".png", "_prop_added.png"));
                _commands.Undo(); _commands.Undo(); _commands.Undo();
                Log.Write($"Prop add after undo: entities = {_stage.Entities.Count}");
            }
            pcat.Hide();
        }
        if (_args.Contains("--shortcuts"))
        {
            Log.Write("Shortcut check (Ctrl+Shift+R for Remix): " + (ShortcutsForm.Check(_items, "remix", Keys.Control | Keys.Shift | Keys.R) ?? "allowed"));
            Log.Write("Shortcut check (W for Remix): " + (ShortcutsForm.Check(_items, "remix", Keys.W) ?? "allowed"));
            Log.Write("Shortcut check (Ctrl+Alt+M for Remix): " + (ShortcutsForm.Check(_items, "remix", Keys.Control | Keys.Alt | Keys.M) ?? "allowed"));
            var f = new ShortcutsForm(_items, _defaultShortcuts) { StartPosition = FormStartPosition.Manual, Location = Location };
            f.Show(this);
            await Task.Delay(600);
            f.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                bmp.Save(png.Replace(".png", "_shortcuts.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            f.Close();
            Snap(png.Replace(".png", "_shortcut_log.png"));
        }
        if (_args.Contains("--remix-run") && _stage is not null)
        {
            ApplyRemix(new EncounterGenerator { Seed = 2026, Variant = _variant, SwapChance = 0.3, MoveRadius = 600, ExtraEnemies = 1, BossesAtStart = 2, MaxAtOnceFactor = 2 });
            Log.Write($"Remix check: {_stage.Entities.Count(e => e.Variant == _variant && e.Kind == EntityKind.Enemy)} enemies, undo = {_commands.UndoText}");
            await Task.Delay(800);
            Snap(png.Replace(".png", "_remixed.png"));
            var rb = ModBuilder.Build(_stage, Path.Combine(Path.GetDirectoryName(png)!, "remixcheck_build"), _game is null ? _ => false : _game.Contains);
            Log.Write($"Remix check build: {(rb.Success ? "verified" : "FAILED")}, sub = {rb.SubArchive ?? "none"}");
            foreach (var l in rb.Report.Split((char)10).Where(l => l.Contains("Sub") || l.Contains("verified after"))) Log.Write("  " + l.TrimEnd());
            _commands.Undo();
            Log.Write($"Remix check after undo: {_stage.Entities.Count(e => e.Variant == _variant && e.Kind == EntityKind.Enemy)} enemies, modified = {_stage.DirtyResources.Count()}");
            await Task.Delay(500);
            Snap(png.Replace(".png", "_remix_undone.png"));
        }
        if (_args.Contains("--remix") && _stage is not null)
        {
            var f = new RemixForm(new VariantItem(_variant).ToString()) { StartPosition = FormStartPosition.Manual, Location = Location };
            f.Show(this);
            await Task.Delay(600);
            f.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                bmp.Save(png.Replace(".png", "_remix.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            foreach (var name in new[] { "Light shuffle", "Randomizer", "Chaos", "Reset" })
            {
                AllControls(f).OfType<Button>().First(b => b.Text == name).PerformClick();
                var g = f.Generator(_variant);
                Log.Write($"Remix quick start '{name}': types {g.SwapChance:P0}, move {g.MoveRadius}, boss ±{g.BossTimingSpread:P0}, extra {g.ExtraEnemies:P0}, start bosses {g.BossesAtStart}, at once ×{g.MaxAtOnceFactor}");
            }
            f.Close();
        }
        if (_args.Contains("--graph") && _stage is not null)
        {
            foreach (var name in new[] { "BossEmSet", "EmSetArea1" })
            {
                var f = CreateGraph(name);
                f.StartPosition = FormStartPosition.Manual; f.Location = Location;
                f.Show(this);
                await Task.Delay(800);
                f.Refresh(); Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                    bmp.Save(png.Replace(".png", $"_graph_{name}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                f.Close();
            }
        }
        if (_args.Contains("--hex") && _stage is not null)
        {
            var he = _stage.Archive.Entries.First(x => x.TypeName.Contains("Xfs", StringComparison.OrdinalIgnoreCase) || x.Path.Contains("fsm"));
            var f = new HexInspectorForm(he.Path, he.TypeName, _stage.Archive.Extract(he)) { StartPosition = FormStartPosition.Manual, Location = Location };
            f.Show(this);
            await Task.Delay(800);
            f.Refresh(); Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                bmp.Save(png.Replace(".png", "_hex.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            f.Close();
        }
        if (_args.Contains("--triggers"))
        {
            _viewport.ShowTriggerAreas = true;
            _viewport.HighlightFsm = "EmSetArea1";
            SelectEntities(_stage!.Entities.Where(e => e.Variant == _variant && e.Kind == EntityKind.Enemy).ToList(), true);
            _viewport.AxisView("top");
            SelectEntities([], true);
            _viewport.HighlightFsm = "EmSetArea1";
            await Task.Delay(600); Snap(png.Replace(".png", "_triggers.png"));
            _viewport.ShowTriggerAreas = false;
        }
        if (_args.Contains("--density"))
        {
            _viewport.ShowDensity = true; UpdateDensity();
            SelectEntities(_stage!.Entities.Where(e => e.Variant == _variant && e.Kind == EntityKind.Enemy).ToList(), true);
            _viewport.AxisView("top");
            SelectEntities([], true);
            await Task.Delay(600); Snap(png.Replace(".png", "_density.png"));
            _viewport.ShowDensity = false; UpdateDensity();
        }
        if (_args.Contains("--pose"))
        {
            foreach (var mi in new int?[] { null, FirstMotion(), PoseSlots().Skip(5).FirstOrDefault() })
            {
                _viewport.PoseMotion = mi;
                await Task.Delay(600); Snap(png.Replace(".png", $"_pose{mi?.ToString() ?? "bind"}.png"));
            }
        }
        if (_args.Contains("--arrange"))
        {
            var start = _stage!.Entities.Where(e => e.Variant == _variant && e.SpawnsAtStart).ToList();
            SelectEntities(start, true);
            ArrangeSelection(FormationKind.Circle);
            _viewport.AxisView("top");
            _viewport.ShowNavMesh = true;
            await Task.Delay(500); Snap(png.Replace(".png", "_arrange.png"));
            _viewport.ShowNavMesh = false;
        }
        if (_args.Contains("--overlays"))
        {
            _viewport.ShowCollision = true; _viewport.ShowNavMesh = false; _viewport.Invalidate();
            await Task.Delay(400); Snap(png.Replace(".png", "_collision.png"));
            _viewport.ShowCollision = false; _viewport.ShowNavMesh = true; _viewport.Invalidate();
            await Task.Delay(400); Snap(png.Replace(".png", "_navmesh.png"));
            _viewport.ShowNavMesh = false;
        }
        if (_args.Contains("--group") && _stage!.SpawnGroups.FirstOrDefault(g => g.Variant == _variant) is { } sg)
        {
            _tree.SelectedNode = _groupNodes[sg];
            _commands.Execute(new SetGroupFieldCommand([sg], "mKeepEmNum", "20"));
            await Task.Delay(500);
            Snap(png.Replace(".png", "_group.png"));
        }
        if (_args.Contains("--nav"))
        {
            SelectEntities([], true);
            _viewport.ResetView();
            int zx = _viewport.ClientSize.Width * 7 / 10, zy = _viewport.ClientSize.Height * 6 / 10;
            Log.Write(_viewport.ZoomSelfTest(zx, zy, 6));
            using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", "_vp_zoom6.png"));
            Log.Write(_viewport.ZoomSelfTest(zx, zy, 10));
            using (var b = _viewport.CaptureImage()) b.Save(png.Replace(".png", "_vp_zoom16.png"));
            Log.Write(_viewport.ZoomSelfTest(zx, zy, -8));
        }
        Application.DoEvents(); // console lines are appended via BeginInvoke; flush them before saving the log
        File.WriteAllLines(png.Replace(".png", "_log.txt"), _console.Lines);
        _settings.CleanExit = true;
        _settings.Save();
        Environment.Exit(0);
    }

    private static IEnumerable<Control> AllControls(Control root) =>
        root.Controls.Cast<Control>().SelectMany(c => AllControls(c).Prepend(c));

    private void Snap(string path)
    {
        Refresh();
        Application.DoEvents();
        using var bmp = new Bitmap(Width, Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(Location, Point.Empty, Size);
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Log.Detail("Captured " + path);
    }

    private void ApplyLayout()
    {
        _hSplitLeft.SplitterDistance = Math.Clamp(_settings.LeftWidth, 120, Math.Max(130, Width / 2));
        _hSplitRight.SplitterDistance = Math.Max(200, _hSplitRight.Width - Math.Clamp(_settings.RightWidth, 160, 700));
        _vSplit.SplitterDistance = Math.Max(150, _vSplit.Height - Math.Clamp(_settings.BottomHeight, 80, 600));
    }

    private void ResetLayout()
    {
        _settings.LeftWidth = 280; _settings.RightWidth = 320; _settings.BottomHeight = 200;
        _hSplitLeft.Panel1Collapsed = _hSplitRight.Panel2Collapsed = _vSplit.Panel2Collapsed = false;
        ApplyLayout();
        SyncChecks();
    }

    private void TogglePanel(SplitContainer s, bool first)
    {
        if (first) s.Panel1Collapsed = !s.Panel1Collapsed; else s.Panel2Collapsed = !s.Panel2Collapsed;
        SyncChecks();
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmDiscard()) { e.Cancel = true; return; }
        if (_workspace is not null && _workspaceDirty && !_assumeYes)
        {
            var r = MessageBox.Show(this, $"Save changes to the mod \"{_workspace.Name}\"?", "Unsaved mod", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) { e.Cancel = true; return; }
            if (r == DialogResult.Yes && !SaveWorkspace(false)) { e.Cancel = true; return; }
        }
        _settings.Maximized = WindowState == FormWindowState.Maximized;
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.WindowBounds = [b.X, b.Y, b.Width, b.Height];
        if (!_hSplitLeft.Panel1Collapsed) _settings.LeftWidth = _hSplitLeft.SplitterDistance;
        if (!_hSplitRight.Panel2Collapsed) _settings.RightWidth = _hSplitRight.Width - _hSplitRight.SplitterDistance;
        if (!_vSplit.Panel2Collapsed) _settings.BottomHeight = _vSplit.Height - _vSplit.SplitterDistance;
        _settings.CameraSpeed = _viewport.CameraSpeed;
        _settings.CleanExit = true;
        _settings.Save();
        if (File.Exists(AppSettings.AutosavePath)) File.Delete(AppSettings.AutosavePath);
    }

    private void Guard(Action a)
    {
        try { a(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArcFormatException or XfsFormatException
                                       or InvalidOperationException or UnauthorizedAccessException or ArgumentException
                                       or System.Text.Json.JsonException)
        {
            Log.Write("Problem: " + ex.Message);
            ProblemReport.Show(this, ex.Message, ex);
        }
    }

    // ------------------------------------------------------------------ game / stage

    private void SelectGameFolder()
    {
        using var dlg = new FolderBrowserDialog { Description = "Select the Resident Evil 5 installation folder", UseDescriptionForTitle = true, SelectedPath = _game?.Root ?? GameInstall.DefaultSteamPath };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (!GameInstall.TryOpen(dlg.SelectedPath, out var g, out var err)) { MessageBox.Show(this, err, "Game folder", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        SetGame(g!);
        _settings.GameRoot = g!.Root;
        _settings.Save();
    }

    private bool _iconHooked;

    // Shown in place of the 3D view while no map is open: the medal in the middle and one line on how to start.
    private readonly Panel _startPanel = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 24, 26) };
    private readonly PictureBox _startMedal = new() { Width = 220, Height = 220, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    private readonly Label _startText = new() { AutoSize = false, Height = 70, TextAlign = ContentAlignment.TopCenter, ForeColor = Color.FromArgb(200, 200, 200) };
    private readonly Button _startButton = new() { Text = "Open a map…", Width = 180, Height = 36 };

    private void BuildStartPanel()
    {
        _startText.Font = new Font(Font.FontFamily, 12f);
        _startText.Text = "Resident Evil 5 The World\nOpen a map to start, or press Help > Your First Mod.";
        _startButton.Click += (_, _) => Guard(ShowMercPicker);
        _startPanel.Controls.AddRange([_startMedal, _startText, _startButton]);
        void Place()
        {
            int cx = _startPanel.Width / 2, top = Math.Max(10, _startPanel.Height / 2 - 190);
            _startMedal.Location = new Point(cx - _startMedal.Width / 2, top);
            _startText.Width = Math.Max(200, _startPanel.Width - 40);
            _startText.Location = new Point(20, top + _startMedal.Height + 16);
            _startButton.Location = new Point(cx - _startButton.Width / 2, _startText.Bottom + 6);
        }
        _startPanel.Resize += (_, _) => Place();
        Place();
    }

    private void UpdateStartPanel()
    {
        _startPanel.Visible = _stage is null;
        _startMedal.Image = _game is null ? null : GameEmblem.Medal(_game.ArchiveDir);
        _startMedal.Visible = _startMedal.Image is not null;
    }

    private void SetGame(GameInstall g)
    {
        _game = g;
        ProblemReport.GameRoot = g.Root;
        // The BSAA medal from the player's own game becomes the window and taskbar icon (nothing from the game ships).
        if (GameEmblem.Medal(g.ArchiveDir) is { } medal && GameEmblem.MakeIcon(medal) is { } icon)
        {
            Theme.AppIcon = icon;
            foreach (Form open in Application.OpenForms) open.Icon = icon;
            if (!_iconHooked)
            {
                // Every window gets it, also ones that never pass through Theme.Apply (checked when the app is idle).
                _iconHooked = true;
                Application.Idle += (_, _) =>
                {
                    if (Theme.AppIcon is not { } ai) return;
                    foreach (Form open in Application.OpenForms) if (!ReferenceEquals(open.Icon, ai)) open.Icon = ai;
                };
            }
        }
        Log.Write("Game found.");
        Log.Detail($"Game: {g.Root} — {g.Describe()}");
        foreach (var s in StageCatalog.Mercenaries)
            _items["stage:" + s.Id].Enabled = File.Exists(g.StageArchive(s.Id));
        UpdateCommandStates();
    }

    private Dictionary<string, Bitmap>? _storyPictures;

    /// <summary>The game's own picture of each story map (chapter-select menu), cut from the menu textures. Cached.</summary>
    private Dictionary<string, Bitmap> StoryPictures()
    {
        if (_storyPictures is not null) return _storyPictures;
        _storyPictures = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        if (_game is null) return _storyPictures;
        try
        {
            var menu = ArcArchive.Open(Path.Combine(_game.ArchiveDir, "MenuResource.arc"));
            var sheets = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, (texPath, l, t, r, b)) in StoryCatalog.PictureRects(menu))
            {
                if (!sheets.TryGetValue(texPath, out var sheet))
                {
                    var e = menu.Entries.FirstOrDefault(x => x.Path.Equals(texPath, StringComparison.OrdinalIgnoreCase));
                    if (e is null) continue;
                    var tex = TexFile.Parse(menu.Extract(e));
                    byte[] bgra = DxtDecoder.DecodeBgra(tex);
                    sheet = new Bitmap(tex.Width, tex.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    var bd = sheet.LockBits(new Rectangle(0, 0, tex.Width, tex.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, sheet.PixelFormat);
                    System.Runtime.InteropServices.Marshal.Copy(bgra, 0, bd.Scan0, bgra.Length);
                    sheet.UnlockBits(bd);
                    sheets[texPath] = sheet;
                }
                var rect = Rectangle.FromLTRB(l, t, r, b);
                rect.Intersect(new Rectangle(0, 0, sheet.Width, sheet.Height));
                if (rect.Width > 0 && rect.Height > 0) _storyPictures[id] = sheet.Clone(rect, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            }
            foreach (var s in sheets.Values) s.Dispose();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or ArcFormatException) { Log.Write("No story map pictures: " + ex.Message); }
        return _storyPictures;
    }

    /// <summary>Story map ids present in the game folder (real archives, not stubs), Mercenaries maps left out.</summary>
    private List<string> StoryMapIds() => _game is null ? [] :
        Directory.GetFiles(_game.ArchiveDir, "s*.arc").Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Where(id => System.Text.RegularExpressions.Regex.IsMatch(id, @"^s\d{3}$") && !StageCatalog.Mercenaries.Any(m => m.Id == id)
                         && new FileInfo(_game.StageArchive(id)).Length > 1024).Order().ToList();

    private void FillStoryMaps(ToolStripMenuItem menu)
    {
        if (_game is null) return;
        menu.DropDownItems.Clear();
        menu.DropDownItems.Add(Item("storybrowse", "&Browse Story Maps with Pictures…", ShowStoryPicker));
        menu.DropDownItems.Add(new ToolStripSeparator());
        var ids = StoryMapIds();
        var pics = StoryPictures();
        foreach (var grp in StoryCatalog.Maps.Where(m => ids.Contains(m.Id)).GroupBy(m => m.Group))
        {
            var sub = new ToolStripMenuItem(grp.Key);
            foreach (var m in grp)
            {
                var it = new ToolStripMenuItem(_settings.AdvancedMode ? $"{StoryCatalog.Label(m)}   ({m.Id})" : StoryCatalog.Label(m)) { ImageScaling = ToolStripItemImageScaling.None, ToolTipText = _settings.AdvancedMode ? m.Evidence : null };
                if (pics.TryGetValue(m.Id, out var b)) it.Image = new Bitmap(b, 96, 54);
                string id = m.Id;
                it.Click += (_, _) => Guard(() => OpenStage(id));
                sub.DropDownItems.Add(it);
            }
            menu.DropDownItems.Add(sub);
        }
        var rest = _settings.AdvancedMode ? ids.Where(id => StoryCatalog.Find(id) is null).ToList() : [];
        if (rest.Count > 0)
        {
            var sub = new ToolStripMenuItem("Cutscene scenery (nothing to place)");
            foreach (var id in rest) { string i2 = id; sub.DropDownItems.Add(i2, null, (_, _) => Guard(() => OpenStage(i2))); }
            menu.DropDownItems.Add(sub);
        }

    }

    private Dictionary<string, Bitmap>? _mercPictures;

    /// <summary>
    /// The game's own picture of each Mercenaries map: MerceResource.arc id\jpn\merce\merce_01…merce_08 are the stage-select
    /// pictures in the game's order (Public Assembly … Prison = s400 … s407; checked by eye against each map, 2026-12-11).
    /// The 1024×512 texture has black bands above and below; the picture is cut from between them. Cached.
    /// </summary>
    private Dictionary<string, Bitmap> MercPictures()
    {
        if (_mercPictures is not null) return _mercPictures;
        _mercPictures = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        if (_game is null) return _mercPictures;
        try
        {
            var arc = ArcArchive.Open(Path.Combine(_game.ArchiveDir, "MerceResource.arc"));
            for (int i = 0; i < StageCatalog.Mercenaries.Count; i++)
            {
                var e = arc.Find($@"id\jpn\merce\merce_{i + 1:00}_360_NOMIP_BM", ResourceTypes.Texture);
                if (e is null) continue;
                var tex = TexFile.Parse(arc.Extract(e));
                byte[] bgra = DxtDecoder.DecodeBgra(tex);
                using var full = new Bitmap(tex.Width, tex.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var bd = full.LockBits(new Rectangle(0, 0, tex.Width, tex.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, full.PixelFormat);
                System.Runtime.InteropServices.Marshal.Copy(bgra, 0, bd.Scan0, bgra.Length);
                full.UnlockBits(bd);
                int top = tex.Height * 18 / 100, bottom = tex.Height * 82 / 100; // the picture between the black bands
                var pic = new Bitmap(full.Width, bottom - top, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(pic)) g.DrawImage(full, new Rectangle(0, 0, pic.Width, pic.Height), new Rectangle(0, top, full.Width, pic.Height), GraphicsUnit.Pixel);
                _mercPictures[StageCatalog.Mercenaries[i].Id] = pic;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or ArcFormatException) { Log.Detail("No Mercenaries map pictures: " + ex.Message); }
        return _mercPictures;
    }

    /// <summary>The 8 Mercenaries maps as big pictures (the game's own stage-select pictures); click one to open it.</summary>
    private void ShowMercPicker()
    {
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        var pics = MercPictures();
        using var f = new Form { Text = "Mercenaries maps", Width = 1300, Height = 450, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false };
        var head = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 10, 12, 0), Text = "Click a map to start editing it.", Font = new Font(Font.FontFamily, 11f) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };
        string? chosen = null;
        var picks = new List<Action>();
        foreach (var m in StageCatalog.Mercenaries)
        {
            bool have = File.Exists(_game.StageArchive(m.Id));
            var tile = new Panel { Width = 300, Height = 160, Margin = new Padding(6), Padding = new Padding(4), Cursor = have ? Cursors.Hand : Cursors.Default };
            var pic = new PictureBox { Dock = DockStyle.Top, Height = 114, SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Color.Black };
            if (pics.TryGetValue(m.Id, out var b)) pic.Image = b;
            var name = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(Font.FontFamily, 11.5f, FontStyle.Bold),
                                   Text = have ? m.Name : $"{m.Name} (not in your game)" };
            tile.Controls.Add(name); tile.Controls.Add(pic);
            string id = m.Id;
            void Pick(object? _, EventArgs __) { if (!have) return; chosen = id; f.DialogResult = DialogResult.OK; }
            picks.Add(() => Pick(null, EventArgs.Empty));
            void Hover(bool on) => tile.BackColor = on ? Theme.Accent : Theme.Panel;
            foreach (Control c in new Control[] { tile, pic, name })
            {
                c.Click += Pick;
                c.MouseEnter += (_, _) => Hover(have);
                c.MouseLeave += (_, _) => Hover(false);
            }
            flow.Controls.Add(tile);
        }
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 44 };
        var story = new Button { Text = "Story maps instead…", Left = 12, Top = 6, Width = 170, Height = 30 };
        story.Click += (_, _) => { chosen = "story"; f.DialogResult = DialogResult.OK; };
        var cancel = new Button { Text = "Cancel", Anchor = AnchorStyles.Right | AnchorStyles.Top, Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
        bottom.Controls.AddRange([story, cancel]);
        bottom.Resize += (_, _) => cancel.Location = new Point(bottom.Width - cancel.Width - 12, 6);
        f.Controls.AddRange([flow, head, bottom]); f.CancelButton = cancel;
        // Four pictures per row whatever the window size or screen scaling.
        void Fit()
        {
            int w = Math.Max(160, (flow.ClientSize.Width - flow.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth) / 4 - 12);
            foreach (var t in flow.Controls.OfType<Panel>())
            {
                t.Width = w;
                var pb = t.Controls.OfType<PictureBox>().First();
                pb.Height = w * 34 / 100;
                t.Height = pb.Height + 46;
            }
        }
        flow.Resize += (_, _) => Fit();
        f.Shown += (_, _) => Fit();
        Theme.Apply(f);
        foreach (var t in flow.Controls.OfType<Panel>()) t.BackColor = Theme.Panel;
        bool check = _args.Contains("--merc-picker");
        if (check)
        {
            var t = new System.Windows.Forms.Timer { Interval = 600 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_args[Array.IndexOf(_args, "--capture") + 2]))!, "merc_picker.png"));
                Log.Write($"Mercenaries picker: {flow.Controls.Count} maps, {pics.Count} pictures.");
                picks[1](); // click The Mines
            };
            t.Start();
        }
        if (f.ShowDialog(this) != DialogResult.OK) return;
        if (check) Log.Write($"Mercenaries picker chose: {chosen}");
        if (chosen == "story") ShowStoryPicker();
        else if (chosen is not null) OpenStage(chosen);
    }

    /// <summary>A picture browser of the story maps: pick a chapter, see each area as the game shows it in chapter select, double-click to open.</summary>
    private void ShowStoryPicker()
    {
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        var ids = StoryMapIds();
        var pics = StoryPictures();
        using var f = new Form { Text = "Story maps", Width = 1180, Height = 760, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false };
        var chapters = new ListBox { Dock = DockStyle.Left, Width = 190, IntegralHeight = false };
        var images = new ImageList { ImageSize = new Size(240, 135), ColorDepth = ColorDepth.Depth32Bit };
        var list = new ListView { Dock = DockStyle.Fill, View = View.LargeIcon, LargeImageList = images, MultiSelect = false };
        var info = new Label { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 4, 8, 4), Text = "Pick a chapter, then double-click an area to open it." };
        var open = new Button { Text = "Open", Dock = DockStyle.Right, Width = 100, Enabled = false };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 40 };
        bottom.Controls.Add(open);
        var maps = StoryCatalog.Maps.Where(m => ids.Contains(m.Id)).ToList();
        foreach (var m in maps) if (pics.TryGetValue(m.Id, out var b)) images.Images.Add(m.Id, b);
        var groups = maps.Select(m => m.Group).Distinct().ToList();
        foreach (var g in groups) chapters.Items.Add(g);
        if (_settings.AdvancedMode && ids.Any(id => StoryCatalog.Find(id) is null)) chapters.Items.Add("Cutscene scenery");
        void Fill()
        {
            list.BeginUpdate(); list.Items.Clear();
            string g = chapters.SelectedItem as string ?? "";
            if (g == "Cutscene scenery")
                foreach (var id in ids.Where(id => StoryCatalog.Find(id) is null)) list.Items.Add(new ListViewItem($"{id}\nscenery only") { Tag = id });
            else
            {
                // Areas the game names twice (two files for one place) get "part 2" so they can be told apart.
                var seen = new Dictionary<string, int>();
                foreach (var m in maps.Where(m => m.Group == g))
                {
                    string label = StoryCatalog.Label(m);
                    int n = seen[label] = seen.GetValueOrDefault(label) + 1;
                    string shown = (n > 1 ? $"{label} (part {n})" : label) + (_settings.AdvancedMode ? $"\n{m.Id}" : "");
                    list.Items.Add(new ListViewItem(shown, images.Images.ContainsKey(m.Id) ? m.Id : "") { Tag = m.Id, ToolTipText = _settings.AdvancedMode ? m.Evidence : null });
                }
            }
            list.EndUpdate();
        }
        list.ShowItemToolTips = true;
        chapters.SelectedIndexChanged += (_, _) => Fill();
        string? chosen = null;
        list.SelectedIndexChanged += (_, _) =>
        {
            open.Enabled = list.SelectedItems.Count == 1;
            if (list.SelectedItems.Count == 1 && !_settings.AdvancedMode)
                info.Text = $"{list.SelectedItems[0].Text.Split('\n')[0]}: double-click or press Open to edit it.";
            else if (list.SelectedItems.Count == 1 && StoryCatalog.Find((string)list.SelectedItems[0].Tag!) is { } m)
                info.Text = $"{m.Id}: {m.Group}{(m.Chapter is "" or "DLC" ? "" : " " + m.Chapter)}, {m.Area}. {(m.Sure ? "Confirmed" : "Likely")}: {m.Evidence}.";
        };
        void Choose() { if (list.SelectedItems.Count == 1) { chosen = (string)list.SelectedItems[0].Tag!; f.DialogResult = DialogResult.OK; } }
        list.ItemActivate += (_, _) => Choose();
        open.Click += (_, _) => Choose();
        f.Controls.AddRange([list, chapters, info, bottom]);
        Theme.Apply(f);
        if (chapters.Items.Count > 0) chapters.SelectedIndex = 0;
        if (_args.Contains("--story-picker"))
        {
            // App self-check: capture the picker with chapter 1 shown, then close it.
            var t = new System.Windows.Forms.Timer { Interval = 800 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_args[Array.IndexOf(_args, "--capture") + 2]))!, "story_picker.png"));
                Log.Write($"Story picker: {chapters.Items.Count} groups, {list.Items.Count} areas in {chapters.SelectedItem}, {images.Images.Count} pictures.");
                f.Close();
            };
            t.Start();
        }
        if (f.ShowDialog(this) == DialogResult.OK && chosen is not null) OpenStage(chosen);
    }

    private void OpenStage(string stageId)
    {
        if (!ConfirmDiscard()) return;
        LoadStage(stageId);
        _project = null;
        _projectPath = null;
        if (_workspace is not null && _workspace.Maps.TryGetValue(stageId, out var wp))
        {
            ApplyProject(wp);
            _commands.MarkSaved();
            Log.Write($"Mod \"{_workspace.Name}\": applied your earlier edits of {stageId}.");
        }
        UpdateTitle();
        RefreshModMaps();
    }

    // ------------------------------------------------------------------ mod workspace (one mod, many maps)

    private ModWorkspace? _workspace;
    private readonly SplitContainer _leftSplit = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 3 };
    private readonly TreeView _modMaps = new() { Dock = DockStyle.Fill, HideSelection = false, ShowLines = false, FullRowSelect = true, BorderStyle = BorderStyle.None };
    private readonly Label _modMapsHeader = Header("MOD MAPS");

    /// <summary>All maps a mod can use, in game order: (id, group, label).</summary>
    private List<(string Id, string Group, string Label)> AllModMaps()
    {
        var ids = StoryMapIds();
        return StageCatalog.Mercenaries.Select(m => (m.Id, "Mercenaries", m.Name))
            .Concat(StoryCatalog.Maps.Where(m => ids.Contains(m.Id)).Select(m => (m.Id, m.Group, StoryCatalog.Label(m)))).ToList();
    }

    /// <summary>Refreshes the side list of the mod's maps (hidden when no mod is open).</summary>
    private void RefreshModMaps()
    {
        bool show = _workspace is not null;
        if (_leftSplit.Panel1Collapsed == show)
        {
            _leftSplit.Panel1Collapsed = !show;
            if (show) _leftSplit.SplitterDistance = Math.Max(120, _leftSplit.Height * 45 / 100);
        }
        if (_workspace is null) return;
        var all = AllModMaps();
        var list = _workspace.MapList.Count == 0 ? all : all.Where(m => _workspace.MapList.Contains(m.Id, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var id in _workspace.Maps.Keys.Where(k => list.All(m => m.Id != k))) list.Add((id, "Other", id)); // edited but not in the list: keep visible
        _modMapsHeader.Text = $"MOD MAPS: {(_workspace.MapList.Count == 0 ? "whole game" : $"{list.Count} maps")}, {_workspace.Maps.Count} changed";
        _modMaps.BeginUpdate();
        _modMaps.Nodes.Clear();
        TreeNode? current = null;
        foreach (var g in list.GroupBy(m => m.Group))
        {
            var gn = new TreeNode(g.Key) { ForeColor = Color.Goldenrod };
            foreach (var m in g)
            {
                bool changed = _workspace.Maps.TryGetValue(m.Id, out var p);
                var n = new TreeNode($"{m.Label}  {m.Id}") { Tag = m.Id, ToolTipText = changed ? ChangeSummary(p!) : "not changed yet" };
                if (changed) { n.NodeFont = new Font(_modMaps.Font, FontStyle.Bold); n.Text = "● " + n.Text; }
                if (m.Id == _stage?.StageId) current = n;
                gn.Nodes.Add(n);
            }
            _modMaps.Nodes.Add(gn);
            if (_workspace.MapList.Count > 0 || g.Any(m => m.Id == _stage?.StageId || _workspace.Maps.ContainsKey(m.Id))) gn.Expand();
        }
        _modMaps.ShowNodeToolTips = true;
        _modMaps.SelectedNode = current;
        current?.EnsureVisible();
        _modMaps.EndUpdate();
    }

    /// <summary>Pick the maps this mod works on: the whole game, or a few. Ticking a chapter ticks its maps.</summary>
    private void ChooseWorkspaceMaps()
    {
        if (_workspace is null) throw new InvalidOperationException("Start or open a mod first (Mod > New Mod).");
        using var f = new Form { Text = $"Maps in {_workspace.Name}", Width = 520, Height = 700, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.Sizable };
        var intro = new Label { Dock = DockStyle.Top, Height = 58, Padding = new Padding(8, 6, 8, 0), Text = "Tick the maps you want to work on; only they appear on the left.\nTick a chapter to take all of it." };
        var whole = new CheckBox { Dock = DockStyle.Top, Height = 28, Padding = new Padding(8, 0, 0, 0), Text = "The whole game (every map)", Checked = _workspace.MapList.Count == 0 };
        var tree = new TreeView { Dock = DockStyle.Fill, CheckBoxes = true, ShowLines = false };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 32 };
        bool busy = false;
        foreach (var g in AllModMaps().GroupBy(m => m.Group))
        {
            var gn = new TreeNode(g.Key);
            foreach (var m in g) gn.Nodes.Add(new TreeNode($"{m.Label}  {m.Id}") { Tag = m.Id, Checked = _workspace.MapList.Contains(m.Id, StringComparer.OrdinalIgnoreCase) || _workspace.Maps.ContainsKey(m.Id) });
            gn.Checked = gn.Nodes.Cast<TreeNode>().All(n => n.Checked);
            tree.Nodes.Add(gn);
            if (gn.Nodes.Cast<TreeNode>().Any(n => n.Checked) && !gn.Checked) gn.Expand();
        }
        tree.AfterCheck += (_, e) =>
        {
            if (busy) return; busy = true;
            if (e.Node!.Tag is null) foreach (TreeNode c in e.Node.Nodes) c.Checked = e.Node.Checked;
            else e.Node.Parent!.Checked = e.Node.Parent.Nodes.Cast<TreeNode>().All(n => n.Checked);
            if (e.Node.Checked == false) whole.Checked = false;
            busy = false;
        };
        whole.CheckedChanged += (_, _) => { tree.Enabled = !whole.Checked; };
        tree.Enabled = !whole.Checked;
        f.Controls.AddRange([tree, whole, intro, ok]);
        f.AcceptButton = ok;
        Theme.Apply(f);
        if (_args.Contains("--workspace-check")) { whole.Checked = false; foreach (TreeNode g in tree.Nodes) if (g.Text is "Mercenaries" or "Chapter 1") g.Checked = true; CaptureDialog(f, "workspace_choose.png", () => f.DialogResult = DialogResult.OK); }
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _workspace.MapList = whole.Checked ? [] : tree.Nodes.Cast<TreeNode>().SelectMany(g => g.Nodes.Cast<TreeNode>()).Where(n => n.Checked).Select(n => (string)n.Tag!).ToList();
        _workspaceDirty = true;
        RefreshModMaps(); UpdateTitle();
    }
    private string? _workspacePath;
    private bool _workspaceDirty;

    /// <summary>Stores the open map's edits into the mod (in memory; Mod > Save Mod writes the file).</summary>
    private void StoreCurrentMap()
    {
        if (_workspace is null || _stage is null || !_commands.IsDirty) return;
        _workspace.Capture(_stage, EditorVersion, _game);
        _workspaceDirty = true;
        _commands.MarkSaved();
        RefreshModMaps();
    }

    private ModInfo? AskModInfo(string title, ModInfo start)
    {
        using var f = new Form { Text = title, Width = 560, Height = 330, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        TextBox Field(string label, string value, int top, int height = 24)
        {
            f.Controls.Add(new Label { Left = 12, Top = top + 3, Width = 100, Text = label });
            var t = new TextBox { Left = 116, Top = top, Width = 412, Height = height, Text = value, Multiline = height > 24 };
            f.Controls.Add(t); return t;
        }
        var name = Field("Name", start.Name, 12);
        var author = Field("Author", start.Author, 44);
        var version = Field("Version", start.Version, 76);
        var desc = Field("Description", start.Description, 108, 120);
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 448, Top = 240, Width = 80 };
        f.Controls.Add(ok); f.AcceptButton = ok; Theme.Apply(f);
        if (f.ShowDialog(this) != DialogResult.OK) return null;
        return new ModInfo(name.Text.Trim().Length > 0 ? name.Text.Trim() : start.Name, desc.Text.Trim(), author.Text.Trim(), version.Text.Trim(), "Stages");
    }

    private void NewWorkspace()
    {
        if (_workspace is not null && _workspaceDirty && MessageBox.Show(this, "Close the current mod without saving?", "New mod", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        if (_workspace is null && !ConfirmDiscard()) return;
        var info = AskModInfo("New mod", new ModInfo("My RE5 mod", "", "", "1.0", "Stages"));
        if (info is null) return;
        _workspace = new ModWorkspace { Name = info.Name, Author = info.Author, Version = info.Version, Description = info.Description, GameRoot = _game?.Root ?? "" };
        _workspacePath = null;
        _workspaceDirty = true;
        StoreCurrentMap();
        if (_stage is not null && _commands.IsDirty is false && _project is not null) _workspace.Capture(_stage, EditorVersion, _game);
        Log.Write($"New mod \"{info.Name}\". Every map you open now keeps its edits in this mod. Mod > Overview shows them.");
        UpdateTitle(); UpdateCommandStates(); RefreshModMaps();
        if (!_assumeYes) ChooseWorkspaceMaps();
    }

    private void OpenWorkspaceDialog()
    {
        using var d = new OpenFileDialog { Title = "Open mod", Filter = "Resident Evil 5 The World mod (*.re5mod)|*.re5mod" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        OpenWorkspace(d.FileName);
    }

    private void OpenWorkspace(string path)
    {
        if (_workspace is null && !ConfirmDiscard()) return;
        var ws = ModWorkspace.Load(path);
        if (_game is null && GameInstall.TryOpen(ws.GameRoot, out var g, out _)) SetGame(g!);
        _workspace = ws; _workspacePath = path; _workspaceDirty = false;
        _commands.MarkSaved();
        Log.Write($"Opened mod \"{ws.Name}\": {ws.Maps.Count} edited maps ({string.Join(", ", ws.Maps.Keys)}).");
        if (ws.Maps.Count > 0) OpenStage(ws.Maps.Keys.First());
        UpdateTitle(); UpdateCommandStates(); RefreshModMaps();
    }

    private bool SaveWorkspace(bool saveAs)
    {
        if (_workspace is null) return false;
        StoreCurrentMap();
        if (saveAs || _workspacePath is null)
        {
            string safe = string.Concat(_workspace.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            using var d = new SaveFileDialog { Title = "Save mod", Filter = "Resident Evil 5 The World mod (*.re5mod)|*.re5mod", FileName = safe + ".re5mod" };
            if (d.ShowDialog(this) != DialogResult.OK) return false;
            _workspacePath = d.FileName;
        }
        _workspace.GameRoot = _game?.Root ?? _workspace.GameRoot;
        _workspace.Save(_workspacePath);
        _workspaceDirty = false;
        Log.Write($"Saved mod {_workspacePath} ({_workspace.Maps.Count} maps).");
        UpdateTitle();
        return true;
    }

    private string MapLabel(string id) =>
        StageCatalog.Mercenaries.FirstOrDefault(m => m.Id == id) is { } mm ? $"Mercenaries: {mm.Name}"
        : StoryCatalog.Find(id) is { } sm ? $"{sm.Group}: {StoryCatalog.Label(sm)}" : id;

    private static string ChangeSummary(EditorProject p)
    {
        var parts = new List<string>();
        if (p.Overrides.Count > 0) parts.Add(p.Overrides.Count == 1 ? "1 enemy or item changed" : $"{p.Overrides.Count} enemies or items changed");
        if (p.Added.Count > 0) parts.Add($"{p.Added.Count} added");
        if (p.Groups.Count + p.Kills.Count + p.Areas.Count > 0) parts.Add("enemy waves changed");
        if (p.Starts.Count > 0) parts.Add("new start point");
        if (p.Lighting is not null) parts.Add("fog and light");
        return string.Join(", ", parts);
    }

    /// <summary>Every map of the game by chapter, with what this mod changes on each. Double-click to open a map.</summary>
    private void ShowWorkspaceOverview()
    {
        if (_workspace is null) throw new InvalidOperationException("Start or open a mod first (Mod > New Mod).");
        StoreCurrentMap();
        using var f = new Form { Text = $"Mod overview: {_workspace.Name}", Width = 900, Height = 680, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
        list.Columns.Add("Map", 330); list.Columns.Add("Id", _settings.AdvancedMode ? 60 : 0); list.Columns.Add("Your changes", 460);
        var info = new Label { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(8, 6, 8, 0) };
        var ids = StoryMapIds();
        var rows = StageCatalog.Mercenaries.Select(m => (Id: m.Id, Group: "Mercenaries", Label: m.Name))
            .Concat(StoryCatalog.Maps.Where(m => ids.Contains(m.Id)).Select(m => (Id: m.Id, Group: m.Group, Label: StoryCatalog.Label(m))));
        int edited = 0;
        string? lastGroup = null;
        foreach (var r in rows)
        {
            if (r.Group != lastGroup)
            {
                lastGroup = r.Group;
                list.Items.Add(new ListViewItem(r.Group.ToUpperInvariant()) { ForeColor = Color.Goldenrod, Font = new Font(list.Font, FontStyle.Bold) });
            }
            bool has = _workspace.Maps.TryGetValue(r.Id, out var p);
            if (has) edited++;
            var it = new ListViewItem(["    " + r.Label, r.Id, has ? ChangeSummary(p!) : ""]) { Tag = r.Id };
            if (has) it.Font = new Font(list.Font, FontStyle.Bold);
            if (_stage?.StageId == r.Id) it.Text += "   (open now)";
            list.Items.Add(it);
        }
        info.Text = $"{edited} maps changed in this mod. Double-click a map to work on it; your edits on every map are kept.";
        string? chosen = null;
        list.ItemActivate += (_, _) => { if (list.SelectedItems.Count == 1 && list.SelectedItems[0].Tag is string) { chosen = (string)list.SelectedItems[0].Tag!; f.DialogResult = DialogResult.OK; } };
        f.Controls.AddRange([list, info]);
        Theme.Apply(f);
        if (_args.Contains("--workspace-check")) f.Shown += (_, _) => CaptureDialog(f, "workspace_overview.png", () => Log.Write($"Mod overview: {list.Items.Count} maps listed, {edited} changed."));
        if (f.ShowDialog(this) == DialogResult.OK && chosen is not null) OpenStage(chosen);
    }

    /// <summary>App self-check only: draws a dialog to a PNG next to the capture file, then closes it.</summary>
    private void CaptureDialog(Form f, string name, Action? after = null)
    {
        var t = new System.Windows.Forms.Timer { Interval = 600 };
        t.Tick += (_, _) =>
        {
            t.Stop();
            using var bmp = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_args[Array.IndexOf(_args, "--capture") + 2]))!, name));
            after?.Invoke();
            f.Close();
        };
        t.Start();
    }

    /// <summary>Whole-game tools: one change applied to every map of the chosen chapters.</summary>
    private void ShowApplyToMany()
    {
        if (_workspace is null) throw new InvalidOperationException("Start or open a mod first (Mod > New Mod).");
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        var ids = StoryMapIds();
        var scopes = new List<(string Name, List<string> Ids)> { ("Mercenaries maps", StageCatalog.Mercenaries.Select(m => m.Id).ToList()) };
        foreach (var g in StoryCatalog.Maps.Where(m => ids.Contains(m.Id) && m.Group != "Other maps").GroupBy(m => m.Group)) scopes.Add((g.Key, g.Select(m => m.Id).ToList()));
        using var f = new Form { Text = "Change many maps at once", Width = 520, Height = 520, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var intro = new Label { Left = 12, Top = 10, Width = 480, Height = 36, Text = "Pick which maps, then the change. It is added to your mod for every map you pick; open any map afterwards to see or undo it there." };
        var which = new CheckedListBox { Left = 12, Top = 52, Width = 480, Height = 230, CheckOnClick = true };
        foreach (var sc in scopes) which.Items.Add($"{sc.Name}  ({sc.Ids.Count} maps)");
        var toolLabel = new Label { Left = 12, Top = 296, Width = 480, Text = "Change: multiply every enemy's health by" };
        var factor = new NumericUpDown { Left = 12, Top = 320, Width = 100, Minimum = 0.1m, Maximum = 100, DecimalPlaces = 1, Increment = 0.5m, Value = 2 };
        var hint = new Label { Left = 120, Top = 323, Width = 370, Text = "2 = twice as tough, 0.5 = half. Bosses included." };
        var ok = new Button { Text = "Apply", DialogResult = DialogResult.OK, Left = 412, Top = 440, Width = 80 };
        f.Controls.AddRange([intro, which, toolLabel, factor, hint, ok]); f.AcceptButton = ok; Theme.Apply(f);
        if (!_assumeYes && f.ShowDialog(this) != DialogResult.OK) return;
        var chosen = _assumeYes ? scopes.Where(s => s.Name == "Chapter 1").SelectMany(s => s.Ids).ToList()
                                : which.CheckedIndices.Cast<int>().SelectMany(i => scopes[i].Ids).Distinct().ToList();
        if (chosen.Count == 0) return;
        double k = (double)factor.Value;
        StoreCurrentMap();
        Cursor = Cursors.WaitCursor;
        List<string> log;
        try { log = _workspace.ApplyToMaps(_game, chosen.Where(id => File.Exists(_game.StageArchive(id))), EditorVersion, st => ModWorkspace.ScaleEnemyHealth(st, k), id => { _stBuild.Text = $"Changing {id}…"; Application.DoEvents(); }); }
        finally { Cursor = Cursors.Default; }
        _workspaceDirty = true;
        RefreshModMaps();
        foreach (var l in log) Log.Write("Mod: " + l);
        Log.Write($"Changed {log.Count} maps (enemy health ×{k:0.#}). Mod > Save Mod keeps it.");
        if (_stage is not null && chosen.Contains(_stage.StageId)) { _commands.MarkSaved(); string cur = _stage.StageId; LoadStage(cur); if (_workspace.Maps.TryGetValue(cur, out var wp)) { ApplyProject(wp); _commands.MarkSaved(); } }
        if (!_assumeYes) MessageBox.Show(this, $"Changed {log.Count} maps: enemy health ×{k:0.#}.\n\nSave the mod to keep it (Mod > Save Mod).", "Change many maps", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Builds every map of the mod, verified; returns the archives or null on failure (report in Build Output).</summary>
    private List<(string Name, string Path)>? BuildWholeMod()
    {
        if (_workspace is null) throw new InvalidOperationException("Start or open a mod first (Mod > New Mod).");
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        StoreCurrentMap();
        if (_workspace.Maps.Count == 0) { MessageBox.Show(this, "This mod has no changes yet.", "Build mod"); return null; }
        Cursor = Cursors.WaitCursor;
        (List<(string Name, string Path)> Archives, List<string> Report, bool Success) r;
        try { r = _workspace.BuildAll(_game, Path.Combine(_settings.EffectiveBuildRoot, "_mod"), id => { _stBuild.Text = $"Building {id}…"; Application.DoEvents(); }); }
        finally { Cursor = Cursors.Default; }
        _buildOutput.Text = string.Join(Environment.NewLine, r.Report.Prepend($"Mod \"{_workspace.Name}\": {_workspace.Maps.Count} maps").Append(r.Success ? $"WHOLE MOD BUILT AND VERIFIED: {r.Archives.Count} files" : "BUILD FAILED"));
        _bottomTabs.SelectedIndex = 4;
        Log.Write(r.Success ? $"Whole mod built and verified: {r.Archives.Count} files." : "Whole mod build failed; see Build Output.");
        return r.Success ? r.Archives : null;
    }

    private void ExportWholeMod(string? toFile)
    {
        var arcs = BuildWholeMod();
        if (arcs is null || _workspace is null) return;
        if (toFile is null)
        {
            string safe = string.Concat(_workspace.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            using var d = new SaveFileDialog { Title = "Save mod package", Filter = "Mod package (*.zip)|*.zip", FileName = safe + ".zip" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            toFile = d.FileName;
        }
        var info = new ModInfo(_workspace.Name, _workspace.Description, _workspace.Author, _workspace.Version, "Stages");
        string readme = PackagePageText(info, _workspace.Maps, arcs.Select(a => a.Name));
        byte[]? shot = null;
        try { using var bmp = _viewport.CaptureImage(); using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg); shot = ms.ToArray(); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException) { }
        Cursor = Cursors.WaitCursor;
        try { ModPackage.Write(toFile, info, arcs, shot, readme); }
        finally { Cursor = Cursors.Default; }
        Log.Write($"Saved the mod package {Path.GetFileName(toFile)} ({new FileInfo(toFile).Length / 1048576.0:F0} MB).");
        Log.Detail($"Whole-mod package {toFile}: {arcs.Count} files.");
        ShowPackagePage(toFile, readme, shot);
    }

    private void InstallWholeMod()
    {
        var arcs = BuildWholeMod();
        if (arcs is null || _game is null) return;
        var files = new List<(string Built, string Target, string ExpectedSha, string Backup)>();
        foreach (var (name, path) in arcs)
        {
            string target = Path.Combine(_game.ArchiveDir, name);
            if (!File.Exists(target)) continue;
            string sha = ArcIntegrity.Sha256File(target);
            if (ArcIntegrity.Sha256File(path) == sha) continue;
            files.Add((path, target, sha, Path.Combine(AppSettings.BackupFolder, InstallHistory.BackupName(name, sha))));
        }
        if (files.Count == 0) { MessageBox.Show(this, "Your game already has this mod.", "Install mod"); return; }
        string msg = $"Put \"{_workspace!.Name}\" into the game?\n\nChanged maps:\n" + FileList(files) + ConflictText(files)
                   + "\n\nYour game's files are saved first. Build > Restore Original Game puts them back.";
        if (!_assumeYes && MessageBox.Show(this, msg, "Install mod", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        CopyIntoGame(files, _workspace.Name);
    }

    private UnitModelLibrary? _unitModels;
    private EnemyTemplateLibrary? _templates;

    /// <summary>
    /// File → Open a Map from a Mod: opens a stage archive from anywhere (e.g. a downloaded mod's folder). Nothing is copied or
    /// installed; the game folder is still used for enemy and prop models. CoreResource.arc / sNNNSub.arc next to the file are used.
    /// </summary>
    // ------------------------------------------------------------------ mod packages

    /// <summary>The archives a package of the open map holds: the built map (and its Sub/CoreResource when built), plus,
    /// for a map opened from a mod folder, the mod's other archives from that folder (the map was made to run with them).</summary>
    private List<(string Name, string Path)> PackageArchives()
    {
        var list = new List<(string Name, string Path)> { (Path.GetFileName(_stage!.ArchivePath), _lastBuild!) };
        if (_lastSubBuild is not null && File.Exists(_lastSubBuild)) list.Add((StageDocument.SubArchiveName(_stage.StageId), _lastSubBuild));
        if (_lastCoreBuild is not null && File.Exists(_lastCoreBuild)) list.Add((PlayerStartSet.ArchiveName, _lastCoreBuild));
        if (!_game!.Contains(_stage.ArchivePath))
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_stage.ArchivePath)!, "*.arc"))
                if (!list.Any(x => x.Name.Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase))) list.Add((Path.GetFileName(f), f));
        return list;
    }

    /// <summary>Builds the open map and saves it as a mod package (.zip) someone else can install. <paramref name="toFile"/>: self-check only.</summary>
    private void ExportModPackage(string? toFile)
    {
        if (_stage is null || _game is null) throw new InvalidOperationException("Open a map first.");
        string stageName = StageCatalog.Mercenaries.FirstOrDefault(x => x.Id == _stage.StageId)?.Name ?? _stage.StageId;
        var info = new ModInfo($"{stageName} remix", "", "", "1.0", "Stages");
        if (toFile is null)
        {
            using var f = new Form { Text = "Export mod package", Width = 560, Height = 380, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
            var intro = new Label { Left = 12, Top = 10, Width = 520, Height = 36, Text = $"Saves your edits of {stageName} as one .zip that others can install (Resident Evil 5 The World: Build → Install a Mod Package). Your map is built and checked first." };
            TextBox Field(string label, string value, int top, int height = 24)
            {
                f.Controls.Add(new Label { Left = 12, Top = top + 3, Width = 100, Text = label });
                var t = new TextBox { Left = 116, Top = top, Width = 412, Height = height, Text = value, Multiline = height > 24 };
                f.Controls.Add(t); return t;
            }
            var name = Field("Name", info.Name, 54);
            var author = Field("Author", info.Author, 86);
            var version = Field("Version", info.Version, 118);
            var desc = Field("Description", "", 150, 110);
            var ok = new Button { Text = "Save…", DialogResult = DialogResult.OK, Left = 448, Top = 276, Width = 80 };
            f.Controls.AddRange([intro, ok]); f.AcceptButton = ok; Theme.Apply(f);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            info = new ModInfo(name.Text.Trim().Length > 0 ? name.Text.Trim() : info.Name, desc.Text.Trim(), author.Text.Trim(), version.Text.Trim(), "Stages");
        }
        BuildMod();
        if (_lastBuild is null || _buildStatus != BuiltOk) { Log.Write("The map did not build, so no package was made. See the Build tab."); return; }
        if (toFile is null)
        {
            string safe = string.Concat(info.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            using var d = new SaveFileDialog { Title = "Save mod package", Filter = "Mod package (*.zip)|*.zip", FileName = safe + ".zip" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            toFile = d.FileName;
        }
        var archives = PackageArchives();
        byte[]? shot = null;
        try
        {
            using var bmp = _viewport.CaptureImage();
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            shot = ms.ToArray();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException) { Log.Write("No screenshot in the package: " + ex.Message); }
        var one = new EditorProject(); one.CaptureFrom(_stage);
        string readme = PackagePageText(info, new SortedDictionary<string, EditorProject> { [_stage.StageId] = one }, archives.Select(a => a.Name));
        ModPackage.Write(toFile, info, archives, shot, readme);
        Log.Write($"Saved the mod package {Path.GetFileName(toFile)} ({new FileInfo(toFile).Length / 1024 / 1024.0:F1} MB).");
        Log.Detail($"Mod package {toFile}: {string.Join(", ", archives.Select(a => a.Name))}.");
        ShowPackagePage(toFile, readme, shot);
    }

    /// <summary>The mod's page text (also its readme.txt): what it is, what it changes in words, how to install and remove it. Ready to paste on a mod site.</summary>
    private string PackagePageText(ModInfo info, IReadOnlyDictionary<string, EditorProject> maps, IEnumerable<string> files)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(info.Name).Append(info.Version.Length > 0 ? " v" + info.Version : "").Append(info.Author.Length > 0 ? " by " + info.Author : "").Append("\n\n");
        if (info.Description.Length > 0) sb.Append(info.Description).Append("\n\n");
        sb.Append("What it changes:\n");
        foreach (var (id, p) in maps) sb.Append("- ").Append(MapLabel(id).Replace("  ", " ")).Append(ChangeSummary(p) is { Length: > 0 } c ? ": " + c : "").Append('\n');
        sb.Append("\nHow to install:\n")
          .Append("- With Resident Evil 5 The World: Build > Install a Mod Package, then pick this .zip. Your game files are saved first.\n")
          .Append("- By hand: back up these files in your game's nativePC_MT\\Image\\Archive folder, then copy the zip's nativePC_MT folder over the game's: ")
          .Append(string.Join(", ", files)).Append("\n")
          .Append("\nHow to remove it: Resident Evil 5 The World > Build > Restore Original Game (or put your backups back).\n")
          .Append("\nMade with Resident Evil 5 The World. Resident Evil 5 PC (Steam / Gold Edition).\n");
        return sb.ToString();
    }

    /// <summary>After saving a package: its picture and page text, with buttons to copy the text and show the file.</summary>
    private void ShowPackagePage(string zip, string text, byte[]? shot)
    {
        if (_assumeYes) return;
        using var f = new Form { Text = "Your mod is ready to share", Width = 760, Height = 640, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog };
        var top = new Label { Left = 12, Top = 10, Width = 720, Height = 22, Text = $"Saved {Path.GetFileName(zip)}. Upload the .zip, and use the text and picture below on the mod's page." };
        var pic = new PictureBox { Left = 12, Top = 36, Width = 720, Height = 250, SizeMode = PictureBoxSizeMode.Zoom };
        if (shot is not null) pic.Image = Image.FromStream(new MemoryStream(shot));
        var box = new TextBox { Left = 12, Top = 294, Width = 720, Height = 250, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = text.Replace("\n", "\r\n") };
        var copy = new Button { Left = 12, Top = 556, Width = 140, Height = 30, Text = "Copy the text" };
        copy.Click += (_, _) => { Clipboard.SetText(box.Text); copy.Text = "Copied"; };
        var show = new Button { Left = 160, Top = 556, Width = 140, Height = 30, Text = "Show the file" };
        show.Click += (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{zip}\"") { UseShellExecute = true });
        var close = new Button { Left = 632, Top = 556, Width = 100, Height = 30, Text = "Done", DialogResult = DialogResult.OK };
        f.Controls.AddRange([top, pic, box, copy, show, close]); f.AcceptButton = close;
        Theme.Apply(f);
        f.ShowDialog(this);
    }

    private void InstallModPackageDialog()
    {
        using var d = new OpenFileDialog { Title = "Install a mod package", Filter = "Mod package (*.zip)|*.zip" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        InstallModPackage(d.FileName);
    }

    /// <summary>Installs a mod .zip's Archive files into the game: each replaced file is backed up first, files another install already changed are named, and Restore Original puts everything back.</summary>
    private void InstallModPackage(string zip)
    {
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        var info = ModPackage.ReadInfo(zip);
        if (ModPackage.ArchivesIn(zip).Count == 0) { MessageBox.Show(this, $"{Path.GetFileName(zip)} has no game archives in a nativePC_MT\\Image\\Archive folder, so there is nothing the editor can install.", "Install mod package"); return; }
        string dest = Path.Combine(AppSettings.Folder, "Mods", Path.GetFileNameWithoutExtension(zip), "package");
        Cursor = Cursors.WaitCursor;
        List<(string Name, string Path)> arcs;
        try { arcs = ModPackage.ExtractArchives(zip, dest); }
        finally { Cursor = Cursors.Default; }
        var history = new InstallHistory(AppSettings.BackupFolder);
        var files = new List<(string Built, string Target, string ExpectedSha, string Backup)>();
        var skipped = new List<string>();
        foreach (var (name, path) in arcs)
        {
            string target = Path.Combine(_game.ArchiveDir, name);
            if (!File.Exists(target)) { skipped.Add(name); continue; }
            string sha = ArcIntegrity.Sha256File(target);
            if (ArcIntegrity.Sha256File(path) == sha) continue;
            files.Add((path, target, sha, Path.Combine(AppSettings.BackupFolder, InstallHistory.BackupName(name, sha))));
        }
        if (files.Count == 0) { if (!_assumeYes) MessageBox.Show(this, "Your game already has this mod.", "Install mod"); return; }
        string title = info.Name + (info.Version.Length > 0 ? " v" + info.Version : "") + (info.Author.Length > 0 ? " by " + info.Author : "");
        string msg = $"Install \"{title}\"?\n\n" + (info.Description.Length > 0 ? info.Description + "\n\n" : "")
                   + "Changed:\n" + FileList(files) + ConflictText(files)
                   + (skipped.Count > 0 ? $"\n\nLeft out (your game doesn't have them): {string.Join(", ", skipped.Select(FileWords))}" : "")
                   + "\n\nYour game's files are saved first. Build > Restore Original Game puts them back."
                   + "\nMusic and other files outside the game's Archive folder are not installed; see the mod's own notes.";
        if (!_assumeYes && MessageBox.Show(this, msg, "Install mod", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        CopyIntoGame(files, title);
        Log.Write($"Installed mod package {Path.GetFileName(zip)} ({title}).");
    }

    private void OpenModMapDialog()
    {
        using var d = new OpenFileDialog { Title = "Open a map from a mod", Filter = "Downloaded mod or map file (*.zip; s*.arc)|*.zip;s*.arc|Map archive (s*.arc)|s*.arc|Zip file (*.zip)|*.zip" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        Guard(() => OpenModMap(d.FileName));
    }

    /// <summary>Opens a map from an sNNN.arc file or from a downloaded .zip (the map's folder is unpacked into the editor's own folder).</summary>
    private void OpenModMap(string file)
    {
        string path = file;
        if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var maps = ModPackage.MapsIn(file);
            if (maps.Count == 0) { Log.Write($"{Path.GetFileName(file)} has no map file inside (map files are named like s403.arc). If the mod is a .7z or .rar, unpack it first and open the s4xx.arc."); return; }
            string entry = maps[0];
            if (maps.Count > 1)
            {
                using var f = new Form { Text = "Which map?", Width = 520, Height = 300, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
                var list = new ListBox { Left = 12, Top = 12, Width = 480, Height = 190 };
                foreach (var m in maps) list.Items.Add(StageCatalog.Mercenaries.FirstOrDefault(s => s.Id.Equals(Path.GetFileNameWithoutExtension(m), StringComparison.OrdinalIgnoreCase)) is { } st ? $"{st.Name} ({m})" : m);
                list.SelectedIndex = 0;
                var ok = new Button { Text = "Open", DialogResult = DialogResult.OK, Left = 412, Top = 214, Width = 80 };
                f.Controls.AddRange([list, ok]); f.AcceptButton = ok; Theme.Apply(f);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                entry = maps[list.SelectedIndex];
            }
            string dest = Path.Combine(AppSettings.Folder, "Mods", Path.GetFileNameWithoutExtension(file), Path.GetDirectoryName(entry.Replace('/', '\\'))?.Replace('\\', '_') ?? "");
            Cursor = Cursors.WaitCursor;
            try { path = ModPackage.ExtractMap(file, entry, dest); }
            finally { Cursor = Cursors.Default; }
            Log.Write($"Unpacked the map from {Path.GetFileName(file)} into {dest} (only .arc files from its folder).");
        }
        string id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, @"^s\d{3}$")) { Log.Write($"{Path.GetFileName(path)} is not a map file (map files are named like s403.arc)."); return; }
        LoadStage(id, path);
    }

    /// <summary>
    /// Runs slow work on a worker thread while a small progress window shows what is happening. The main window is
    /// disabled meanwhile, so the call still returns only when the work is done (callers stay simple).
    /// </summary>
    private T RunWithProgress<T>(string title, Func<Action<string, int>, T> work)
    {
        string step = ""; int pct = 0;
        var task = Task.Run(() => work((s, p) => { step = s; pct = Math.Clamp(p, 0, 100); }));
        if (task.Wait(250)) return task.GetAwaiter().GetResult(); // quick: no window
        using var f = new Form { Text = title, Width = 420, Height = 130, FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false,
                                 StartPosition = FormStartPosition.Manual, ShowInTaskbar = false };
        f.Location = new Point(Left + (Width - f.Width) / 2, Top + (Height - f.Height) / 2);
        var lbl = new Label { Left = 16, Top = 14, Width = 380, Height = 22 };
        var bar = new ProgressBar { Left = 16, Top = 42, Width = 372, Height = 20, Maximum = 100 };
        f.Controls.AddRange([lbl, bar]);
        Theme.Apply(f);
        bool wasEnabled = Enabled;
        Enabled = false;
        try
        {
            f.Show(this);
            while (!task.IsCompleted)
            {
                lbl.Text = step + "…"; bar.Value = pct;
                Application.DoEvents();
                task.Wait(30);
            }
            if (_args.Contains("--capture")) Log.Detail($"{title}: progress window shown");
        }
        finally { Enabled = wasEnabled; f.Close(); Activate(); }
        return task.GetAwaiter().GetResult();
    }

    private void LoadStage(string stageId, string? fromFile = null)
    {
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        string path = fromFile ?? _game.StageArchive(stageId);
        if (!File.Exists(path)) throw new IOException($"Stage archive not found: {path}");
        Cursor = Cursors.WaitCursor;
        try
        {
            var sw = Stopwatch.StartNew();
            var game = _game;
            bool story0 = StoryCatalog.Find(stageId) is not null;
            string timing = "";
            // The slow part runs off the UI thread with a progress window; textures are decoded in parallel up front.
            var loaded = RunWithProgress($"Opening {MapLabel(stageId)}", report =>
            {
                report("Reading the map", 5);
                var st = StageDocument.Open(path, stageId);
                _templates ??= new EnemyTemplateLibrary(game.ArchiveDir);
                st.ExternalTemplate = _templates.Find;
                st.StoryScriptTemplate = _templates.StoryScript;
                st.StoryLayoutTemplate = _templates.StoryLayout;
                st.StoryAreaScriptTemplate = _templates.StoryAreaScript;
                long t0 = sw.ElapsedMilliseconds;
                report("Building the scenery", 30);
                var ms = st.LoadGeometry();
                long t1 = sw.ElapsedMilliseconds;
                report("Loading textures", 55);
                var tex = new System.Collections.Concurrent.ConcurrentDictionary<string, TexFile?>(StringComparer.OrdinalIgnoreCase);
                var texEntries = st.Archive.Entries.Where(e => e.TypeHash == ResourceTypes.Texture).ToList();
                int done = 0;
                Parallel.ForEach(texEntries, te =>
                {
                    try { tex[te.Path] = TexFile.Parse(st.Archive.Extract(te)); } catch { tex[te.Path] = null; }
                    int d = Interlocked.Increment(ref done);
                    if (d % 16 == 0) report($"Loading textures ({d} of {texEntries.Count})", 55 + 35 * d / Math.Max(1, texEntries.Count));
                });
                long t2 = sw.ElapsedMilliseconds;
                report("Loading enemy and object models", 90);
                var lib = _unitModels ??= new UnitModelLibrary(game.ArchiveDir);
                // Only what will be drawn: enemies, and other things whose archive holds a model (helpers stay hidden).
                var drawn = st.Entities.Where(e => e.Variant == (st.Variants.Contains("merce") ? "merce" : st.Variants.FirstOrDefault()))
                              .Where(e => e.Kind == EntityKind.Enemy || lib.HasAnyModel(e.UnitClass)).ToList();
                _viewport.PrepareUnits(drawn, _settings.PoseMotion, lib.GetForCatalog);
                long t3 = sw.ElapsedMilliseconds;
                timing = ($"Open timing: read {t0} ms, scenery {t1 - t0} ms, textures {t2 - t1} ms ({texEntries.Count}), models {t3 - t2} ms");
                report("Loading cutscene places", 96);
                var csp = new List<string>();
                var cs = story0 ? Cutscene.ForStage(game.ArchiveDir, stageId, csp) : [];
                return (st, ms, tex, cs, csp);
            });
            Log.Detail(timing);
            long tset = sw.ElapsedMilliseconds;
            var stage = loaded.st;
            var meshes = loaded.ms;
            _unitModels ??= new UnitModelLibrary(_game.ArchiveDir);
            // A unit's own model, or the model its archive holds under another name (story units such as uEm52, uOm090b_SteelBox).
            _viewport.UnitModels = _unitModels.GetForCatalog;
            _viewport.PoseMotion = _settings.PoseMotion;
            _commands.Clear();
            _stage = stage;
            _viewport.SetSelection([]);
            _viewport.Entities = stage.Entities;
            _viewport.HiddenModels.Clear();
            foreach (var m in meshes.Where(m => StageDocument.IsShadowHelperModel(m.Name))) _viewport.HiddenModels.Add(m.Name);
            _viewport.SetGeometry(meshes, name => loaded.tex.TryGetValue(name, out var t) ? t
                                                : stage.Archive.Find(name, ResourceTypes.Texture) is { } te ? TexFile.Parse(stage.Archive.Extract(te)) : null);
            var overlays = OverlayMesh.FromArchive(stage.Archive, m => Log.Write("Overlay skipped: " + m)).ToList();
            _viewport.SetOverlays(overlays);
            _nav = overlays.FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
            _triggers = stage.TriggerAreas;
            _viewport.PlayerStarts = stage.PlayerStarts?.Starts;
            _viewport.SelectedStart = null;
            bool story = StoryCatalog.Find(stageId) is not null;
            _cutscenes = loaded.cs;
            foreach (var cp in loaded.csp) Log.Detail("Cutscene skipped: " + cp);
            _viewport.Cutscenes = _cutscenes;
            _viewport.SelectedCutscene = null;
            _viewport.LightRig = StageLightRig.From(stage.Lighting);
            ProblemReport.OpenMap = $"{stageId} ({MapLabel(stageId)})";
            _viewport.SelectedLight = null;
            _lastCoreBuild = null;
            _lastSubBuild = null;
            UpdateDensity();
            _variantBox.Items.Clear();
            foreach (var v in stage.Variants) _variantBox.Items.Add(new VariantItem(v));
            _variant = stage.Variants.Contains("merce") ? "merce" : stage.Variants.FirstOrDefault() ?? "";
            SelectVariant(_variant);
            RebuildTree();
            FillResources();
            if (fromFile is not null) Log.Write("Opened the map from the mod. Your game is not changed until you install.");
            long tg = sw.ElapsedMilliseconds;
            _viewport.Refresh();
            Log.Detail($"Open timing: set-up {tg - tset} ms, first frame {sw.ElapsedMilliseconds - tg} ms");
            Log.Write($"Opened {MapLabel(stageId)} in {sw.ElapsedMilliseconds / 1000.0:0.0} s.");
            if (RE5Editor.Core.Editing.StoryHelp.IsStory(_variant)) Log.Write(RE5Editor.Core.Editing.StoryHelp.Summary(stage));
            Log.Detail($"{stageId} ({Path.GetFileName(path)}, SHA-256 {stage.ArchiveSha256[..16]}…): {stage.Entities.Count} placements, " +
                      $"{meshes.Count} models, {meshes.Sum(m => m.Triangles.Length / 3):N0} triangles in {sw.ElapsedMilliseconds} ms");
            if (stage.ExcludedModels.Count > 0) Log.Detail("Backdrop models not shown: " + string.Join(", ", stage.ExcludedModels));
            foreach (var w in stage.Warnings.Take(50)) Log.Detail("warning: " + w);
            _buildStatus = "Not built";
            RunValidation();
            if (story && stage.PlayerStarts is { Starts.Count: > 0 } sps)
            {
                // Story maps open where the player begins (start point 1, likely the area start), seen from behind.
                ViewStart(sps.Starts[0]);
                Log.Write($"Story map: camera at start point 1 of {sps.Starts.Count}; {_cutscenes.Count} cutscene(s) shown as film markers (orange = starts, pink = ends).");
            }
        }
        finally { Cursor = Cursors.Default; }
        UpdateCommandStates();
    }

    private List<Cutscene> _cutscenes = [];

    /// <summary>Camera behind a start point, looking the way the player faces.</summary>
    private void ViewStart(PlayerStart st)
    {
        var fwd = new System.Numerics.Vector3(MathF.Sin(st.Angle), 0, MathF.Cos(st.Angle));
        _viewport.LookFrom(st.Position - fwd * 600 + new System.Numerics.Vector3(0, 1100, 0), st.Position + fwd * 250);
    }

    /// <summary>The start point closest to where a cutscene ends, when close enough to be where the player is put after it.</summary>
    private PlayerStart? LandingStart(Cutscene c) =>
        _stage?.PlayerStarts?.Starts.OrderBy(s => System.Numerics.Vector3.Distance(s.Position, c.End)).FirstOrDefault(s => System.Numerics.Vector3.Distance(s.Position, c.End) < 1000);

    private void ReloadStage()
    {
        if (_stage is null || !ConfirmDiscard()) return;
        var proj = _project; var path = _projectPath;
        LoadStage(_stage.StageId);
        _project = proj; _projectPath = path;
        if (_project is not null) ApplyProject(_project);
    }

    // ------------------------------------------------------------------ project

    private void NewProject()
    {
        if (_stage is null) throw new InvalidOperationException("Open a stage first (File > Open Stage).");
        if (!ConfirmDiscard()) return;
        LoadStage(_stage.StageId);
        _project = CreateProject();
        _projectPath = null;
        _commands.MarkSaved();
        Log.Write($"New project for {_stage.StageId}.");
        UpdateTitle();
    }

    private EditorProject CreateProject() => new()
    {
        EditorVersion = EditorVersion, StageId = _stage!.StageId,
        SourceArchiveName = Path.GetFileName(_stage.ArchivePath),
        SourceArchiveSha256 = _stage.ArchiveSha256, SourceArchiveLength = new FileInfo(_stage.ArchivePath).Length,
        GameExecutable = _game?.Executable is { } x ? Path.GetFileName(x) : "", GameExecutableSize = _game?.ExecutableSize ?? 0,
        GameRoot = _game?.Root ?? "",
    };

    private void SaveProject(bool saveAs)
    {
        if (_stage is null) throw new InvalidOperationException("Nothing to save: open a stage first.");
        _project ??= CreateProject();
        if (saveAs || _projectPath is null)
        {
            using var dlg = new SaveFileDialog { Filter = "Resident Evil 5 The World project (*.axis)|*.axis|Older project (*.re5proj)|*.re5proj", FileName = $"{_stage.StageId}_mod.axis" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            _projectPath = dlg.FileName;
        }
        _project.EditorVersion = EditorVersion;
        _project.CaptureFrom(_stage);
        _project.History.Add(new HistoryEntry { UtcTime = DateTime.UtcNow, Action = $"Saved with {_project.Overrides.Count} modified entities" });
        _project.Save(_projectPath);
        _commands.MarkSaved();
        _settings.AddRecent(_projectPath);
        _settings.Save();
        Log.Write($"Saved: {_projectPath} ({_project.Overrides.Count} things changed)");
        UpdateTitle();
    }

    private void OpenProjectDialog()
    {
        using var dlg = new OpenFileDialog { Filter = "Resident Evil 5 The World project (*.axis;*.re5proj)|*.axis;*.re5proj" };
        if (dlg.ShowDialog(this) == DialogResult.OK) OpenProject(dlg.FileName);
    }

    private void OpenProject(string path, bool isRecovery = false)
    {
        if (!isRecovery && !ConfirmDiscard()) return;
        var proj = EditorProject.Load(path);
        if (_game is null && GameInstall.TryOpen(proj.GameRoot, out var g, out _)) SetGame(g!);
        LoadStage(proj.StageId);
        _project = proj;
        _projectPath = isRecovery ? null : path;
        ApplyProject(proj);
        if (isRecovery) Log.Write("Recovered autosaved project. Save it to keep the changes.");
        else { _commands.MarkSaved(); _settings.AddRecent(path); _settings.Save(); }
        Log.Write($"Opened: {path} ({proj.Overrides.Count} things changed)");
        UpdateTitle();
    }

    private void ApplyProject(EditorProject proj)
    {
        var problems = proj.ApplyTo(_stage!);
        foreach (var p in problems) Log.Write("project: " + p);
        if (problems.Count > 0)
            MessageBox.Show(this, string.Join(Environment.NewLine, problems.Take(15)), "Project loaded with warnings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        RefreshAll();
    }

    private void FillRecent(ToolStripMenuItem menu)
    {
        menu.DropDownItems.Clear();
        foreach (var p in _settings.RecentProjects.Where(File.Exists))
        {
            string path = p;
            menu.DropDownItems.Add(new ToolStripMenuItem(path, null, (_, _) => Guard(() => OpenProject(path))));
        }
        if (menu.DropDownItems.Count == 0) menu.DropDownItems.Add(new ToolStripMenuItem("(none)") { Enabled = false });
    }

    private bool ConfirmDiscard()
    {
        if (_workspace is not null) { StoreCurrentMap(); return true; } // a mod keeps every map's edits; saved with Mod > Save Mod
        if (!HasUnsavedChanges) return true;
        var r = MessageBox.Show(this, "Save changes to the current project?", "Unsaved changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) { SaveProject(false); return !HasUnsavedChanges; }
        return true;
    }

    private bool HasUnsavedChanges => _stage is not null && _commands.IsDirty;

    private void Autosave()
    {
        if (!HasUnsavedChanges || _stage is null) return;
        try
        {
            var p = _project is null ? CreateProject() : EditorProject.Migrate(_project);
            var snap = new EditorProject
            {
                EditorVersion = EditorVersion, StageId = p.StageId, SourceArchiveName = p.SourceArchiveName,
                SourceArchiveSha256 = p.SourceArchiveSha256, SourceArchiveLength = p.SourceArchiveLength,
                GameExecutable = p.GameExecutable, GameExecutableSize = p.GameExecutableSize, GameRoot = p.GameRoot,
            };
            snap.CaptureFrom(_stage);
            Directory.CreateDirectory(AppSettings.Folder);
            snap.Save(AppSettings.AutosavePath);
        }
        catch (IOException ex) { Log.Write("Autosave failed: " + ex.Message); }
    }

    // ------------------------------------------------------------------ hierarchy

    private void RebuildTree()
    {
        _suppressTreeEvents = true;
        _tree.BeginUpdate();
        _tree.Nodes.Clear();
        _nodeOf.Clear();
        if (_stage is not null)
        {
            string q = _search.Text.Trim();
            bool Match(PlacedEntity e) => q.Length == 0 || e.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || e.InfoClass.Contains(q, StringComparison.OrdinalIgnoreCase)
                                          || (FriendlyName(e)?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);

            var geo = new TreeNode("Map scenery") { Checked = _viewport.ShowGeometry, Tag = "geometry" };
            foreach (var m in _viewport.ModelNames.Order())
                if (q.Length == 0 || m.Contains(q, StringComparison.OrdinalIgnoreCase))
                    geo.Nodes.Add(new TreeNode(m) { Tag = "model:" + m, Checked = !_viewport.HiddenModels.Contains(m) });
            _tree.Nodes.Add(geo);

            foreach (var (kind, label) in new[] { (EntityKind.Enemy, "Enemies"), (EntityKind.Item, "Items"), (EntityKind.Object, _settings.AdvancedMode ? "Objects" : "Props"), (EntityKind.Other, "Other") })
            {
                var ents = _stage.Entities.Where(e => e.Variant == _variant && e.Kind == kind && Match(e)).ToList();
                if (ents.Count == 0) continue;
                var root = new TreeNode($"{label} ({ents.Count})") { Tag = kind, Checked = !_hiddenKinds.Contains(kind) };
                var entGroups = ents.GroupBy(e => e.GroupName).ToList();
                int startGroups = entGroups.Count(g => kind == EntityKind.Enemy && g.Any(e => e.SpawnsAtStart)), startNo = 0, otherNo = 0;
                foreach (var grp in entGroups)
                {
                    bool atStart = kind == EntityKind.Enemy && grp.Any(e => e.SpawnsAtStart);
                    int groupNo = atStart ? ++startNo : ++otherNo;
                    if (atStart && startGroups == 1) groupNo = 0;
                    var gn = new TreeNode(_settings.AdvancedMode ? $"{grp.Key} ({grp.Count()}){(atStart ? "  · on the map at the start" : "")}" : $"{GroupLabel(grp.Key, kind, atStart, groupNo)} ({grp.Count()})") { Tag = "group", Checked = true,
                        ToolTipText = atStart ? "These enemies are already there when the match begins (StartEmSet)." : kind == EntityKind.Enemy ? "Enemies sent in later by the wave groups." : null };
                    foreach (var e in grp)
                    {
                        var n = new TreeNode(EntityNodeText(e)) { Tag = e, Checked = true };
                        _nodeOf[e] = n;
                        gn.Nodes.Add(n);
                    }
                    root.Nodes.Add(gn);
                }
                if (q.Length > 0) root.ExpandAll();
                _tree.Nodes.Add(root);
            }

            _groupNodes.Clear();
            var groups = _stage.SpawnGroups.Where(g => g.Variant == _variant).ToList();
            if (groups.Count > 0)
            {
                var gr = new TreeNode($"Wave groups ({groups.Count})") { Tag = "spawngroups", Checked = true, ToolTipText = "Spawn groups: they bring in new enemies during the match." };
                foreach (var g in groups)
                {
                    var n = new TreeNode(GroupNodeText(g)) { Tag = g, Checked = true, ToolTipText = $"Sends enemies in waves while you are inside its area: how many it keeps on the map and how fast it sends them.\n(game data: {g.FsmName} / {g.ParamName})" };
                    _groupNodes[g] = n;
                    gr.Nodes.Add(n);
                }
                _tree.Nodes.Add(gr);
            }
            _killNodes.Clear();
            var kills = _stage.KillTriggers.Where(k => k.Variant == _variant).ToList();
            if (kills.Count > 0)
            {
                var kr = new TreeNode($"Bosses and kill triggers ({kills.Count})") { Tag = "kills", Checked = true };
                foreach (var k in kills)
                {
                    var n = new TreeNode(KillNodeText(k)) { Tag = k, Checked = true, ToolTipText = "Something that happens after a number of kills, e.g. a boss appearing. Select it to change the number." };
                    _killNodes[k] = n;
                    kr.Nodes.Add(n);
                }
                _tree.Nodes.Add(kr);
            }
            _startNodes.Clear();
            _startAllNode = null;
            if (_stage.PlayerStarts is { } ps)
            {
                var sr = new TreeNode("Player start") { Tag = "startall", Checked = true, ToolTipText = StoryCatalog.Find(_stage.StageId) is null
                    ? "Where you begin the match. Select it, press \"Place player start on the map\" in the Inspector, then click the ground."
                    : "Where Chris and Sheva are put on this map: when the area begins and after cutscenes or continues (the Cutscenes list shows which start follows which cutscene)." };
                var adv = new TreeNode($"Advanced: {ps.Starts.Count} separate start points") { Tag = "startsadv", Checked = true,
                    ToolTipText = "The map has several start points and the game picks one. Moving \"Player start\" moves all of them; here you can move one at a time." };
                foreach (var st in ps.Starts)
                {
                    var n = new TreeNode(StartNodeText(st)) { Tag = st, Checked = true, ToolTipText = "One of the map's start points. The game picks among them (it can differ between runs), so moving only one means you start there only some of the time." };
                    _startNodes[st] = n;
                    adv.Nodes.Add(n);
                }
                sr.Nodes.Add(adv);
                _tree.Nodes.Add(sr);
                _startAllNode = sr;
            }
            if (_viewport.LightRig is { } rig && rig.Placed.Any())
            {
                var placed = rig.Placed.ToList();
                var ln = new TreeNode($"Lights ({placed.Count} lamps and spotlights)") { Tag = "lights", Checked = _viewport.ShowLights,
                    ToolTipText = "The map's lamps and spotlights from its light files. The ring shows how far each one reaches. Lighting > Game Lighting lights the enemies and objects with them; Lighting & Fog changes them." };
                foreach (var l in placed)
                    ln.Nodes.Add(new TreeNode(l.Describe()) { Tag = l, Checked = true });
                _tree.Nodes.Add(ln);
            }
            if (_cutscenes.Count > 0)
            {
                var cr = new TreeNode($"Cutscenes ({_cutscenes.Count})") { Tag = "cutscenes", Checked = _viewport.ShowCutscenes,
                    ToolTipText = "The story cutscenes that play on this map. Orange film marker = where one starts, pink = where it ends. Select one to look through its first camera shot." };
                int ci = 0;
                foreach (var c in _cutscenes)
                {
                    var land = LandingStart(c);
                    var n = new TreeNode($"Cutscene {++ci}  ({c.Name}, {c.Frames / 30 / 60}:{c.Frames / 30 % 60:00}, {c.Shots.Count} shots)") { Tag = c, Checked = true,
                        ToolTipText = "Select to see the first shot of the cutscene, as the game's camera shows it." };
                    n.Nodes.Add(new TreeNode("Starts here") { Tag = ("csstart", c), Checked = true });
                    n.Nodes.Add(new TreeNode("Ends here") { Tag = ("csend", c), Checked = true });
                    if (land is not null)
                        n.Nodes.Add(new TreeNode($"Player continues at start point {land.Index + 1} (likely)") { Tag = land, Checked = true,
                            ToolTipText = $"The start point nearest to where the cutscene ends ({System.Numerics.Vector3.Distance(land.Position, c.End):0} units away), so most likely where the game puts you after it." });
                    cr.Nodes.Add(n);
                }
                _tree.Nodes.Add(cr);
            }

            if (_settings.AdvancedMode)
            {
                var unknown = new TreeNode($"Files in the map ({_stage.Archive.Entries.Count})") { Tag = "resources", Checked = true };
                foreach (var g in _stage.Archive.Entries.GroupBy(e => e.TypeName).OrderBy(g => g.Key))
                    unknown.Nodes.Add(new TreeNode($"{g.Key} ({g.Count()})") { Tag = "restype", Checked = true });
                _tree.Nodes.Add(unknown);
            }
        }
        _tree.EndUpdate();
        _suppressTreeEvents = false;
        SyncTreeSelection();
    }

        private static string StartNodeText(PlayerStart s) =>
        $"Start point {s.Index + 1}{(s.IsModified ? " *" : "")}";

    private string KillNodeText(KillTrigger k)
    {
        var who = _stage!.SpawnedBy(k).GroupBy(e => e.UnitClass).Select(g => g.Count() > 1 ? $"{g.Count()}× {g.Key}" : g.Key).ToList();
        return $"{k.ToState} after {k.Kills} kills{(who.Count > 0 ? $" ({string.Join(", ", who)})" : "")}{(k.IsModified ? " *" : "")}";
    }

    private string EntityNodeText(PlacedEntity e) => _settings.AdvancedMode
        ? $"#{e.RecordIndex:00} {e.UnitClass}{(FriendlyName(e) is { } kn ? $" {kn}" : "")}{(e.IsModified ? " *" : "")}"
        : $"{FriendlyName(e) ?? $"Not named yet ({e.UnitClass})"}{(e.IsAdded ? " (added)" : "")}{(e.IsModified ? " *" : "")}";

    /// <summary>"Start group 1", "Wave enemies 2"… instead of the file name, unless Advanced Mode is on.</summary>
    private string GroupLabel(string groupName, EntityKind kind, bool atStart, int number) =>
        _settings.AdvancedMode ? groupName
        : kind == EntityKind.Enemy ? (atStart ? (number == 0 ? "Here at the start" : $"Here at the start {number}") : $"Sent in waves {number}")
        : $"Group {number}";

    /// <summary>The name a person would use: "Chainsaw Majini", "Shotgun", "Oil drum"… or null when unknown.</summary>
    private string? FriendlyName(PlacedEntity e) => FriendlyName(e.Kind, e.UnitClass);

    private string? FriendlyName(EntityKind kind, string unitClass) => kind switch
    {
        EntityKind.Enemy => EnemyCatalog.NameOf(unitClass, _settings.EnemyNames),
        EntityKind.Item => ItemCatalog.NameOf(unitClass, _settings.ItemNames),
        EntityKind.Object => PropCatalog.NameOf(unitClass, _settings.PropNames),
        _ => null,
    } ?? (RE5Editor.Core.Analysis.TypeCatalog.KnownNames.TryGetValue(unitClass, out var kn) ? kn : null);

    private string GroupNodeText(SpawnGroup g)
    {
        int n = (_stage?.SpawnGroups.Where(x => x.Variant == g.Variant).ToList().IndexOf(g) ?? -1) + 1;
        return $"Wave group {n}: up to {g.Get("mKeepEmNum")} at once, {g.Stock.Count} enemies{(g.IsModified ? " *" : "")}";
    }

    private void OnTreeCheck(object? sender, TreeViewEventArgs e)
    {
        if (_suppressTreeEvents || e.Node is null) return;
        _suppressTreeEvents = true;
        foreach (TreeNode c in Descendants(e.Node)) c.Checked = e.Node.Checked;
        _suppressTreeEvents = false;
        switch (e.Node.Tag)
        {
            case "geometry": _viewport.ShowGeometry = e.Node.Checked; break;
            case "cutscenes": _viewport.ShowCutscenes = e.Node.Checked; _viewport.Invalidate(); break;
            case "lights": _viewport.ShowLights = e.Node.Checked; _viewport.Invalidate(); break;
            case string s when s.StartsWith("model:"):
                if (e.Node.Checked) _viewport.HiddenModels.Remove(s[6..]); else _viewport.HiddenModels.Add(s[6..]);
                break;
            case EntityKind k:
                if (e.Node.Checked) _hiddenKinds.Remove(k); else _hiddenKinds.Add(k);
                break;
        }
        SyncChecks();
        _viewport.Invalidate();
    }

    private static IEnumerable<TreeNode> Descendants(TreeNode n)
    {
        foreach (TreeNode c in n.Nodes)
        {
            yield return c;
            foreach (var d in Descendants(c)) yield return d;
        }
    }

    private void OnTreeSelect(object? sender, TreeViewEventArgs e)
    {
        if (_suppressTreeEvents) return;
        if (e.Node?.Tag is PlacedEntity ent) SelectEntities([ent], false);
        else if (e.Node?.Tag is SpawnGroup g && _stage is not null)
            SelectEntities(_stage.StockEntities(g), false, g);
        else if (e.Node?.Tag is KillTrigger k && _stage is not null)
            SelectEntities(_stage.SpawnedBy(k), false, kill: k);
        else if (e.Node?.Tag is PlayerStart st)
        {
            SelectEntities([], false, start: st);
            _viewport.SelectedCutscene = null;
            ViewStart(st);
        }
        else if (e.Node?.Tag is Cutscene cs)
        {
            SelectEntities([], false);
            _viewport.SelectedCutscene = cs;
            _viewport.LookFrom(cs.Shots[0].EyeStart, cs.Shots[0].TargetStart);
            _stSel.Text = $"{cs.Name}: {cs.Shots.Count} camera shots, {cs.Frames / 30.0:0} s";
        }
        else if (e.Node?.Tag is StageLight sl)
        {
            SelectEntities([], false);
            _viewport.SelectedLight = sl;
            _viewport.LookFrom(sl.Position + new System.Numerics.Vector3(0, 500, 900), sl.Position);
            _stSel.Text = sl.Describe();
        }
        else if (e.Node?.Tag is (string kind, Cutscene cc))
        {
            SelectEntities([], false);
            _viewport.SelectedCutscene = cc;
            var at = kind == "csstart" ? cc.Start : cc.End;
            _viewport.LookFrom(at + new System.Numerics.Vector3(0, 450, 600), at);
        }
        else if (e.Node?.Tag is "startall" && _stage?.PlayerStarts is { Starts.Count: > 0 } aps)
        {
            SelectEntities([], false, start: aps.Starts[0], startAll: true);
            _viewport.FocusPoint(aps.Starts[0].Position);
        }
        else if (e.Node?.Tag is "group") SelectEntities(e.Node.Nodes.Cast<TreeNode>().Select(n => n.Tag).OfType<PlacedEntity>(), false);
    }

    private void SyncTreeSelection()
    {
        if (_viewport.Selection.Count >= 1 && _nodeOf.TryGetValue(_viewport.Selection[^1], out var n))
        {
            _suppressTreeEvents = true;
            _tree.SelectedNode = n;
            n.EnsureVisible();
            _suppressTreeEvents = false;
        }
    }

    private void SelectEntities(IEnumerable<PlacedEntity> ents, bool syncTree, SpawnGroup? group = null, KillTrigger? kill = null, PlayerStart? start = null, bool startAll = false)
    {
        _group = group;
        _kill = kill;
        _start = start;
        _startAll = start is not null && startAll;
        _viewport.SelectedStart = start;
        _viewport.HighlightAllStarts = _startAll;
        if (start is null) _viewport.PlaceHandler = null;
        _placeStart.Visible = start is not null;
        _viewport.HighlightFsm = group?.FsmName;
        _viewport.SetSelection(ents);
        if (syncTree) SyncTreeSelection();
        RefreshInspector();
        UpdateCommandStates();
    }

    private void OnViewportSelection()
    {
        _group = null; _kill = null;
        if (_viewport.Selection.Count > 0)
        {
            _start = null; _startAll = false; _viewport.SelectedStart = null; _viewport.HighlightAllStarts = false;
            _viewport.PlaceHandler = null; _placeStart.Visible = false;
        }
        _viewport.HighlightFsm = null;
        SyncTreeSelection();
        RefreshInspector();
        UpdateCommandStates();
    }

    // ------------------------------------------------------------------ inspector

    private void RefreshInspector()
    {
        if (_props.IsCurrentCellInEditMode) return;
        _props.Rows.Clear();
        _transformPanel.Visible = _group is null && _kill is null && _start is null && _viewport.Selection.Count == 1; // hide boxes that don't apply
        if (_group is not null) { GroupInspector(_group); return; }
        if (_kill is not null) { KillInspector(_kill); return; }
        if (_start is not null && _viewport.Selection.Count == 0) { StartInspector(_start); return; }
        var sel = _viewport.Selection;
        _transformPanel.Enabled = sel.Count == 1;
        if (sel.Count == 0) { _inspectorTitle.Text = "No selection"; return; }
        void Row(string k, object v) { int i = _props.Rows.Add(k, v); _props.Rows[i].ReadOnly = true; }
        if (sel.Count > 1)
        {
            _inspectorTitle.Text = $"{sel.Count} entities selected";
            foreach (var g in sel.GroupBy(e => e.UnitClass)) Row(g.Key, g.Count());
            EditableFieldRows(sel);
            return;
        }
        var e = sel[0];
        RefreshTransformFields();
        EditableFieldRows(sel);
        StoryTriggerRows(e);
        if (!_settings.AdvancedMode)
        {
            _inspectorTitle.Text = $"{FriendlyName(e) ?? e.UnitClass}{(e.IsModified ? "  ·  changed" : "")}";
            if (e.UnitClass != e.OriginalUnitClass) Row("Was", FriendlyName(e.Kind, e.OriginalUnitClass) ?? e.OriginalUnitClass);
            if (e.IsAdded) Row("Added by you", "yes");
            if (e.IsSpawnDisabled) Row("In the match", "no (taken out)");
            if (e.Kind == EntityKind.Enemy) Row("Here at the start", e.SpawnsAtStart ? "yes" : "no, sent in a wave");
            return;
        }
        _inspectorTitle.Text = $"{e.UnitClass}  ·  {e.Kind}{(e.IsModified ? "  ·  MODIFIED" : "")}\n{e.GroupName} #{e.RecordIndex}";
        Row("Identity", e.Id);
        Row("Source resource", $"{e.SourceEntry} [rLayout]");
        Row("Record index", e.RecordIndex);
        Row("Variant", e.Variant);
        Row("Unit class", e.UnitClass == e.OriginalUnitClass ? e.UnitClass : $"{e.UnitClass} (was {e.OriginalUnitClass})");
        if (e.ItemId is { } iid) Row("Item id", iid);
        if (e.IsAdded) Row("Added", $"copy of {e.DuplicatedFrom}");
        if (e.IsSpawnDisabled) Row("Spawn tables", "removed from all spawn tables");
        Row("Info class", e.InfoClass);
        Row("Spawns at start", e.SpawnsAtStart ? "yes (StartEmSet)" : "no");
        foreach (var r in e.References) Row("Referenced by", r);
        if (!e.IsAdded) Row("Original position", Fmt(e.OriginalPosition));
        Row("Original yaw (°)", (e.OriginalAngle.Y * 180 / MathF.PI).ToString("F2", CultureInfo.InvariantCulture));
        foreach (var f in e.Info.Fields)
        {
            if (f.Def.Type is XfsType.Class or XfsType.ClassRef) { Row(f.Def.Name, $"[{f.Values.Count} object(s)]"); continue; }
            if (FieldCatalog.IsEditableGenerically(f.Def)) continue; // shown above as editable
            Row(f.Def.Name, string.Join(", ", f.Values.Select(v => FormatValue(f.Def.Type, v))));
        }
    }

    /// <summary>
    /// A story trigger over a place the player starts goes off while the map is still loading; in game (2026-12-13) a box
    /// over the whole map closed the game ("Failed open file ...em2300.mod"). Warn so the box is moved or shrunk.
    /// </summary>
    private void WarnTriggerOverStart(TriggerArea? a)
    {
        if (a is null || _stage?.PlayerStarts is not { } ps) return;
        if (ps.Starts.Any(s => a.Contains(s.Position + new Vector3(0, 1, 0))))
            Log.Write($"Warning: trigger {a.Fsms.FirstOrDefault()} covers a place where the player starts. The game can close while the chapter loads. " +
                      "Move the enemy away, or drag the box so the start is outside it.");
    }

    /// <summary>Story maps: the size of the editor's trigger box that sets this added enemy (also stretchable in the view).</summary>
    private void StoryTriggerRows(PlacedEntity e)
    {
        if (_stage?.StoryTriggerOf(e) is not { } a) return;
        string tip = "The enemy appears when the player walks into this box (the light blue box in the view). Drag its corners or sides " +
                     "in the view to stretch it, or its centre square to move it. Units: 100 = 1 m.";
        foreach (var (prop, label, value) in new (string, string, float)[]
                 { ("w", "Trigger width", a.Size.X), ("d", "Trigger depth", a.Size.Y), ("h", "Trigger height", a.Height),
                   ("cx", "Trigger centre X", a.Center.X), ("cz", "Trigger centre Z", a.Center.Y), ("y", "Trigger floor Y", a.FloorY) })
        {
            int ri = _props.Rows.Add(label + (a.IsModified ? " *" : ""), value.ToString("0.##", CultureInfo.InvariantCulture));
            var row = _props.Rows[ri];
            row.Tag = $"area:{a.Id}:{prop}";
            row.Cells[0].Style = new DataGridViewCellStyle { ForeColor = Theme.Accent };
            row.Cells[1].Style = new DataGridViewCellStyle { BackColor = Theme.Field, ForeColor = Theme.Text };
            row.Cells[0].ToolTipText = row.Cells[1].ToolTipText = tip;
        }
    }

    /// <summary>Inspector for a kill trigger: the kill count is editable.</summary>
    private void StartInspector(PlayerStart s)
    {
        _transformPanel.Visible = false; // the enemy position boxes do not apply here
        _transformPanel.Enabled = false;
        var all = _startAll ? _stage!.PlayerStarts!.Starts : (IReadOnlyList<PlayerStart>)[s];
        bool modified = all.Any(x => x.IsModified);
        _inspectorTitle.Text = _startAll ? $"Player start{(modified ? "  ·  MODIFIED" : "")}\nWhere you begin the match"
                                         : $"Start point {s.Index + 1} of {_stage!.PlayerStarts!.Starts.Count}{(s.IsModified ? "  ·  MODIFIED" : "")}\nAdvanced: one of the map's start points";
        void Edit(string key, string label, float v, string help)
        {
            int i = _props.Rows.Add(label, v.ToString("0.###", CultureInfo.InvariantCulture));
            var row = _props.Rows[i];
            row.Tag = "start:" + key;
            row.Cells[0].Style = new DataGridViewCellStyle { ForeColor = Theme.Accent };
            row.Cells[1].Style = new DataGridViewCellStyle { BackColor = Theme.Field, ForeColor = Theme.Text };
            row.Cells[0].ToolTipText = row.Cells[1].ToolTipText = help;
        }
        Edit("x", "Position X", s.Position.X, "Where the player starts (confirmed in game, M11).");
        Edit("y", "Position Y (up)", s.Position.Y, "Height. Keep it on the floor; Ctrl+Shift+P places it on the ground under the cursor.");
        Edit("z", "Position Z", s.Position.Z, "Where the player starts (confirmed in game, M11).");
        Edit("yaw", "Facing (°)", s.Angle * 180f / MathF.PI, "Direction the player faces at the start.");
        void Row(string key, object v) { int r = _props.Rows.Add(key, v); _props.Rows[r].ReadOnly = true; }
        if (s.IsModified) Row("Was", $"({s.OriginalPosition.X:0}, {s.OriginalPosition.Y:0}, {s.OriginalPosition.Z:0}) facing {s.OriginalAngle * 180f / MathF.PI:0}°");
        if (_startAll && all.Select(x => x.Position).Distinct().Count() > 1)
            Row("Note", $"The game has {all.Count} different start points here; the values shown are point 1. Changing them puts all points on the same spot.");
        if (!_startAll)
        {
            Row("Note", "The game picks one of the start points for each match; moving only this one means you start here only some of the time.");
            Row("Partner offset", $"({s.PartnerOffset.X:0}, {s.PartnerOffset.Y:0}, {s.PartnerOffset.Z:0})");
            Row("Identity", s.Id);
        }
    }

    /// <summary>Moves the selected start (or all of them for the simple "Player start" item) as one undo step.</summary>
    private void SetStarts(System.Numerics.Vector3 pos, float angle)
    {
        if (_start is null || _stage?.PlayerStarts is not { } ps) return;
        var targets = _startAll ? ps.Starts : [_start];
        var parts = targets.Select(t => (IEditCommand)new SetPlayerStartCommand(t, pos, angle)).ToList();
        _commands.Execute(parts.Count == 1 ? parts[0] : new CompositeCommand("Move player start", parts));
        Log.Write($"{(_startAll ? "Player start" : $"Start point {_start.Index + 1}")} moved to ({pos.X:0}, {pos.Y:0}, {pos.Z:0}).");
    }

    private void BeginPlaceStart()
    {
        if (_start is null) return;
        _viewport.PlaceHandler = p => SetStarts(p, _start?.Angle ?? 0);
        Log.Write("Click the ground in the 3D view where the player should start (Esc cancels).");
        _viewport.Focus();
    }

    private void MoveStartToCursor()
    {
        if (_start is null) { Log.Write("Select \"Player start\" in the hierarchy first."); return; }
        if (_lastCursor is not { } c) { Log.Write("Point at the ground in the 3D view first."); return; }
        SetStarts(c, _start.Angle);
    }

    private void KillInspector(KillTrigger k)
    {
        _transformPanel.Enabled = false;
        _inspectorTitle.Text = $"Kill trigger  ·  {k.Variant}{(k.IsModified ? "  ·  MODIFIED" : "")}\n{k.FsmName}: {k.FromState} → {k.ToState}";
        int i = _props.Rows.Add("Kills needed" + (k.IsModified ? $" * (was {k.OriginalKills})" : ""), k.Kills.ToString(CultureInfo.InvariantCulture));
        var row = _props.Rows[i];
        row.Tag = "kill";
        row.Cells[0].Style = new DataGridViewCellStyle { ForeColor = Theme.Accent };
        row.Cells[1].Style = new DataGridViewCellStyle { BackColor = Theme.Field, ForeColor = Theme.Text };
        row.Cells[0].ToolTipText = row.Cells[1].ToolTipText =
            "Total kills in the match before this step happens. Later bosses also wait until the previous boss is dead.";
        void Row(string key, object v) { int r = _props.Rows.Add(key, v); _props.Rows[r].ReadOnly = true; }
        foreach (var t in _stage!.SpawnedBy(k).GroupBy(x => x.UnitClass)) Row("Brings in", $"{t.Count()}× {t.Key}");
        Row("From state", k.FromState);
        Row("To state", k.ToState);
        Row("Identity", k.Id);
    }

    /// <summary>Inspector for a spawn group: its settings are editable (one undoable command per edit).</summary>
    private void GroupInspector(SpawnGroup g)
    {
        _transformPanel.Enabled = false;
        _inspectorTitle.Text = $"Wave group{(g.IsModified ? "  ·  MODIFIED" : "")}\n{g.FsmName} {g.ParamName}";
        var editStyle = new DataGridViewCellStyle { BackColor = Theme.Field, ForeColor = Theme.Text };
        var keyStyle = new DataGridViewCellStyle { ForeColor = Theme.Accent };
        var changed = g.ChangedFields.ToHashSet();
        foreach (var st in SpawnGroup.Settings)
        {
            if (g.Get(st.Field) is not { } v) continue;
            string orig = FieldCatalog.Format(g.Node.Require(st.Field).Def.Type, g.OriginalValues[st.Field]);
            int i = _props.Rows.Add(st.Label + (changed.Contains(st.Field) ? $" * (was {orig})" : ""), v);
            var row = _props.Rows[i];
            row.Tag = "group:" + st.Field;
            row.Cells[0].Style = keyStyle; row.Cells[1].Style = editStyle;
            row.Cells[0].ToolTipText = row.Cells[1].ToolTipText = $"{st.Field}: {st.Help}";
        }
        void Row(string k, object v) { int i = _props.Rows.Add(k, v); _props.Rows[i].ReadOnly = true; }
        // Activation areas: editable box (centre, size, floor, height); one undoable command per edit.
        var areas = _stage!.AreasFor(g).ToList();
        for (int ai = 0; ai < areas.Count; ai++)
        {
            var a = areas[ai];
            string tip = $"Activation area: this group set only spawns while a player is inside this box (confirmed in game, M7). {a.Id}";
            string pre = areas.Count > 1 ? $"Area {ai + 1} " : "Area ";
            foreach (var (prop, label, value) in new (string, string, float)[]
                     { ("cx", "centre X", a.Center.X), ("cz", "centre Z", a.Center.Y), ("w", "width (X)", a.Size.X),
                       ("d", "depth (Z)", a.Size.Y), ("y", "floor Y", a.FloorY), ("h", "height", a.Height) })
            {
                int ri = _props.Rows.Add(pre + label + (a.IsModified ? " *" : ""), value.ToString("0.##", CultureInfo.InvariantCulture));
                var row = _props.Rows[ri];
                row.Tag = $"area:{a.Id}:{prop}";
                row.Cells[0].Style = keyStyle; row.Cells[1].Style = editStyle;
                row.Cells[0].ToolTipText = row.Cells[1].ToolTipText = tip;
                row.ReadOnly = !a.IsEditable;
            }
        }
        Row("Enemies in stock", g.Stock.Count);
        foreach (var t in _stage!.StockEntities(g).GroupBy(x => x.UnitClass).OrderByDescending(t => t.Count()))
            Row("  " + t.Key, t.Count());
        Row("Identity", g.Id);
        foreach (var f in g.Node.Fields)
            if (f.Values is [byte[] b] && SpawnGroup.Describe(f.Def.Name) is null && f.Def.Name != "mParamName")
                Row(f.Def.Name, FieldCatalog.Format(f.Def.Type, b));
    }

    /// <summary>
    /// Editable rows for every scalar field the selection has in common (Health first). Type a value and press Enter;
    /// each edit is one undoable command and applies to all selected entities.
    /// </summary>
    private void EditableFieldRows(IReadOnlyList<PlacedEntity> sel)
    {
        string? unitClass = sel.Select(x => x.UnitClass).Distinct().Count() == 1 ? sel[0].UnitClass
                          : sel.All(x => x.Kind == EntityKind.Enemy) ? "uEm" : "";
        var first = sel[0].Info.Fields.Where(f => f.Values is [byte[]] && FieldCatalog.IsEditableGenerically(f.Def)).ToList();
        var common = first.Where(f => sel.All(x => x.Info.Field(f.Def.Name) is { Values: [byte[]] } g && g.Def.Type == f.Def.Type))
                          .OrderBy(f => FieldCatalog.Describe(f.Def.Name, unitClass) is null).ToList();
        if (common.Count == 0) return;
        var editStyle = new DataGridViewCellStyle { BackColor = Theme.Field, ForeColor = Theme.Text };
        var keyStyle = new DataGridViewCellStyle { ForeColor = Theme.Accent };
        foreach (var f in common)
        {
            var values = sel.Select(x => FieldCatalog.Format(f.Def.Type, (byte[])x.Info.Require(f.Def.Name).Values[0]!)).Distinct().ToList();
            var known = FieldCatalog.Describe(f.Def.Name, unitClass);
            // Beginners see only the fields with a known meaning; View > Advanced Mode shows every raw field too.
            if (!_settings.AdvancedMode && (known is null || f.Def.Name is "mMontageNo" or "mAngle" or "mPosition")) continue;
            string label = known is null ? f.Def.Name : _settings.AdvancedMode ? $"{known.Label} ({f.Def.Name})" : known.Label;
            bool changed = sel.Any(x => x.ChangedFields.Contains(f.Def.Name));
            int i = _props.Rows.Add(label + (changed ? " *" : ""), values.Count == 1 ? values[0] : "(mixed)");
            var row = _props.Rows[i];
            row.Tag = f.Def.Name;
            row.Cells[1].Style = editStyle;
            if (known is not null) { row.Cells[0].Style = keyStyle; row.Cells[0].ToolTipText = known.Evidence; row.Cells[1].ToolTipText = known.Evidence; }
        }
    }

    private void OnPropertyEdited(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _props.Rows[e.RowIndex].Tag is not string field) return;
        string text = Convert.ToString(_props.Rows[e.RowIndex].Cells[1].Value, CultureInfo.InvariantCulture) ?? "";
        if (field.StartsWith("start:") && _start is { } st)
        {
            BeginInvoke(() =>
            {
                if (!float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || !float.IsFinite(v))
                { Log.Write($"'{text}' is not a number."); RefreshInspector(); return; }
                var p = st.Position; float ang = st.Angle;
                switch (field[6..])
                {
                    case "x": p.X = v; break;
                    case "y": p.Y = v; break;
                    case "z": p.Z = v; break;
                    case "yaw": ang = v * MathF.PI / 180f; break;
                }
                if (p == st.Position && ang == st.Angle && !_startAll) { RefreshInspector(); return; }
                try { SetStarts(p, ang); }
                catch (ArgumentException ex) { Log.Write(ex.Message); RefreshInspector(); }
            });
            return;
        }
        if (field == "kill" && _kill is { } kt)
        {
            BeginInvoke(() =>
            {
                if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                { Log.Write($"'{text}' is not a whole number."); RefreshInspector(); return; }
                if (v == kt.Kills) { RefreshInspector(); return; }
                try { _commands.Execute(new SetKillThresholdCommand(kt, v)); }
                catch (ArgumentException ex) { Log.Write(ex.Message); RefreshInspector(); }
            });
            return;
        }
        if (field.StartsWith("area:") && _stage is not null)
        {
            string id = field[5..field.LastIndexOf(':')], prop = field[(field.LastIndexOf(':') + 1)..];
            var area = _stage.TriggerAreas.FirstOrDefault(a => a.Id == id);
            BeginInvoke(() =>
            {
                if (area is null) return;
                if (!float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                { Log.Write($"'{text}' is not a number."); RefreshInspector(); return; }
                var c = area.Center; var s = area.Size; float y = area.FloorY, h = area.Height;
                switch (prop) { case "cx": c.X = v; break; case "cz": c.Y = v; break; case "w": s.X = v; break; case "d": s.Y = v; break; case "y": y = v; break; case "h": h = v; break; }
                if (c == area.Center && s == area.Size && y == area.FloorY && h == area.Height) { RefreshInspector(); return; }
                try { _commands.Execute(new SetAreaBoxCommand(area, c, s, y, h)); }
                catch (ArgumentException ex) { Log.Write(ex.Message); RefreshInspector(); }
            });
            return;
        }
        if (field.StartsWith("group:") && _group is { } grp)
        {
            string gf = field[6..];
            BeginInvoke(() =>
            {
                try
                {
                    if (grp.Get(gf) == text.Trim()) { RefreshInspector(); return; }
                    _commands.Execute(new SetGroupFieldCommand([grp], gf, text));
                }
                catch (ArgumentException ex) { Log.Write(ex.Message); RefreshInspector(); }
            });
            return;
        }
        var sel = _viewport.Selection.ToList();
        // Run after the grid has left edit mode: the command refreshes (and rebuilds) the grid.
        BeginInvoke(() =>
        {
            if (text == "(mixed)") { RefreshInspector(); return; }
            try
            {
                var cmd = new SetFieldCommand(sel, field, text);
                bool same = sel.All(x => FieldCatalog.Format(x.Info.Require(field).Def.Type, (byte[])x.Info.Require(field).Values[0]!) == text.Trim());
                if (!same) _commands.Execute(cmd); else RefreshInspector();
            }
            catch (ArgumentException ex) { Log.Write(ex.Message); RefreshInspector(); }
        });
    }

    private void RefreshTransformFields()
    {
        if (_viewport.Selection.Count != 1) return;
        var e = _viewport.Selection[0];
        SetNum(_px, e.Position.X); SetNum(_py, e.Position.Y); SetNum(_pz, e.Position.Z);
        SetNum(_yaw, e.Angle.Y * 180 / MathF.PI);
        _stSel.Text = $"{e.DisplayName}  {Fmt(e.Position)}";
    }

    private static void SetNum(NumericUpDown n, float v) => n.Value = Math.Clamp((decimal)Math.Round(v, n.DecimalPlaces), n.Minimum, n.Maximum);

    private static string Fmt(Vector3 v) => string.Create(CultureInfo.InvariantCulture, $"({v.X:F2}, {v.Y:F2}, {v.Z:F2})");

    private static string FormatValue(XfsType t, object? v)
    {
        if (v is XfsResourceRef r) return r.ToString();
        if (v is not byte[] b) return v?.ToString() ?? "null";
        var ci = CultureInfo.InvariantCulture;
        return t switch
        {
            XfsType.String => Text(b),
            XfsType.Bool => b[0] != 0 ? "true" : "false",
            XfsType.U8 => b[0].ToString(ci),
            XfsType.S32 => BitConverter.ToInt32(b).ToString(ci),
            XfsType.U32 => BitConverter.ToUInt32(b).ToString(ci),
            XfsType.U16 => BitConverter.ToUInt16(b).ToString(ci),
            XfsType.S16 => BitConverter.ToInt16(b).ToString(ci),
            XfsType.F32 => BitConverter.ToSingle(b).ToString("G7", ci),
            XfsType.Vector3 => string.Create(ci, $"({BitConverter.ToSingle(b, 0):G7}, {BitConverter.ToSingle(b, 4):G7}, {BitConverter.ToSingle(b, 8):G7})"),
            _ => Convert.ToHexString(b),
        };
        static string Text(byte[] b) => '"' + System.Text.Encoding.Latin1.GetString(b) + '"';
    }

    private void ApplyNumericTransform()
    {
        if (_viewport.Selection.Count != 1) return;
        var e = _viewport.Selection[0];
        var pos = new Vector3((float)_px.Value, (float)_py.Value, (float)_pz.Value);
        var ang = e.Angle with { Y = (float)((double)_yaw.Value * Math.PI / 180) };
        if (pos == e.Position && Math.Abs(ang.Y - e.Angle.Y) < 1e-6f) return;
        _commands.Execute(new SetTransformCommand($"Set transform {e.DisplayName}", [e],
            [SetTransformCommand.Capture(e)], [new EntityTransform(pos, ang)]));
    }

    private void OnDragCompleted(GizmoDragResult r)
    {
        var after = r.Entities.Select(SetTransformCommand.Capture).ToList();
        if (_settings.KeepOnGround && !r.Vertical && r.Description.StartsWith("Move", StringComparison.OrdinalIgnoreCase))
            after = after.Zip(r.Entities, (t, e) => WalkableSpot(e, t.Position) is { } p ? new EntityTransform(p, t.Angle) : t).ToList();
        // The viewport already shows the result; record it as one command (Do re-applies the same values).
        _commands.Execute(new SetTransformCommand(r.Description, r.Entities,
            r.Before.Select(b => new EntityTransform(b.Pos, b.Ang)).ToList(), after));
    }

    private void RestoreSelected()
    {
        var sel = _viewport.Selection.Where(e => !e.IsAdded && (e.Position != e.OriginalPosition || e.Angle != e.OriginalAngle)).ToList();
        if (sel.Count == 0) return;
        _commands.Execute(new SetTransformCommand("Restore original transform", sel,
            sel.Select(SetTransformCommand.Capture).ToList(),
            sel.Select(e => new EntityTransform(e.OriginalPosition, e.OriginalAngle)).ToList()));
    }

    private void DuplicateSelected()
    {
        if (_stage is null) return;
        var sel = _viewport.Selection.Where(StageDocument.CanDuplicate).ToList();
        if (sel.Count == 0) { Log.Write("Duplicate: select enemies, items or objects (ladders and special objects cannot be copied)."); return; }
        var cmd = new DuplicateEntitiesCommand(_stage, sel, new Vector3(100, 0, 0));
        _commands.Execute(cmd);
        Log.Write($"{cmd.Description}: created {string.Join(", ", cmd.Created.Select(c => c.DisplayName))}, each spawning wherever its source does.");
        SelectEntities(cmd.Created, true);
    }

    private void DisableSelectedSpawns()
    {
        if (_stage is null) return;
        try { _commands.Execute(new DisableSpawnsCommand(_stage, _viewport.Selection.ToList())); }
        catch (ArgumentException ex) { Log.Write(ex.Message); }
    }

    private void FillTypeMenu(ToolStripMenuItem menu)
    {
        menu.DropDownItems.Clear();
        var sel = _viewport.Selection.ToList();
        if (_stage is null || sel.Count == 0) { menu.DropDownItems.Add(new ToolStripMenuItem("(select entities)") { Enabled = false }); return; }
        var options = sel.Select(e => _stage.ReplacementCandidates(e)).Aggregate((a, b) => a.Intersect(b).ToList());
        if (options.Count == 0) { menu.DropDownItems.Add(new ToolStripMenuItem("(no compatible types)") { Enabled = false }); return; }
        foreach (var o in options)
        {
            string unit = o;
            var mi = new ToolStripMenuItem(EnemyCatalog.NameOf(unit, _settings.EnemyNames) is { } nm && sel.All(e => e.Kind == EntityKind.Enemy) ? $"{nm}  ({unit})" : unit) { Checked = sel.All(e => e.UnitClass == unit) };
            mi.Click += (_, _) =>
            {
                if (sel.All(e => e.UnitClass == unit)) return;
                _commands.Execute(new SetUnitClassCommand(_stage, sel, unit));
            };
            menu.DropDownItems.Add(mi);
        }
        // Enemy types from other maps that fit these records (type data from an original record elsewhere, M14).
        if (sel.All(e => e.Kind == EntityKind.Enemy) && _stage.ExternalTemplate is not null)
        {
            var other = EnemyTemplateLibrary.Hints.Keys.Select(k => k.Unit).Where(u => u.StartsWith("uEm", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).Where(u => !options.Contains(u) && sel.All(e => _stage.CanSetUnitClass(e, u)))
                .OrderBy(u => u, StringComparer.Ordinal).ToList();
            if (other.Count > 0)
            {
                var sub = new ToolStripMenuItem($"From other maps ({other.Count})");
                foreach (var u in other)
                {
                    string unit = u;
                    var mi = new ToolStripMenuItem(EnemyCatalog.NameOf(unit, _settings.EnemyNames) is { } n ? $"{n}  ({unit})" : unit);
                    mi.Click += (_, _) =>
                    {
                        _commands.Execute(new SetUnitClassCommand(_stage, sel, unit));
                        Log.Write($"{sel.Count} enemies are now {EnemyCatalog.NameOf(unit, _settings.EnemyNames) ?? unit}, with its health, weapons and looks from {_templates?.Log.LastOrDefault(l => l.StartsWith(unit + ":"))?.Split(" from ").LastOrDefault() ?? "another map"}. Ctrl+Z undoes it.");
                    };
                    sub.DropDownItems.Add(mi);
                }
                menu.DropDownItems.Add(sub);
            }
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("Only types that use the same kind of record are offered.") { Enabled = false });
    }

    private readonly Dictionary<string, IReadOnlyList<LineupEntry>> _lineups = [];

    private IReadOnlyList<LineupEntry>? LineupOf(string stageId)
    {
        if (_lineups.TryGetValue(stageId, out var l)) return l;
        if (_game is null || !File.Exists(_game.StageArchive(stageId))) return null;
        var doc = StageDocument.Open(_game.StageArchive(stageId), stageId);
        string v = doc.Variants.Contains(_variant) ? _variant : "merce";
        return _lineups[stageId] = EnemyLineup.Of(doc, v);
    }

    private string LineupText(IReadOnlyList<LineupEntry> l)
    {
        string Names(bool boss) => string.Join(", ", l.Where(x => x.Boss == boss).Select(x => EnemyCatalog.NameOf(x.Unit, _settings.EnemyNames) ?? x.Unit).Distinct());
        return $"{Names(false)}  —  bosses: {Names(true)}";
    }

    /// <summary>Entities → Enemies from Another Map: every enemy of this mode takes a type from the chosen map's enemies, bosses from its bosses.</summary>
    private void ShowLineup(string? stageId)
    {
        if (_stage is null || _game is null) { Log.Write("Open a map first."); return; }
        var maps = StageCatalog.Mercenaries.Where(m => m.Id != _stage.StageId && File.Exists(_game.StageArchive(m.Id))).ToList();
        if (stageId is null)
        {
            Cursor = Cursors.WaitCursor;
            var lines = maps.Select(m => (m, l: LineupOf(m.Id))).Where(x => x.l is not null).ToList();
            Cursor = Cursors.Default;
            using var f = new Form { Text = "Enemies from another map", Width = 980, Height = 400, FormBorderStyle = FormBorderStyle.FixedDialog,
                                     StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
            var lbl = new Label { Left = 12, Top = 10, Width = 940, Height = 48,
                Text = "Pick a map. The enemies here change into that map's enemies, and the bosses into its bosses.\nCtrl+Z undoes it all." };
            var list = new ListBox { Left = 12, Top = 62, Width = 940, Height = 240, HorizontalScrollbar = true };
            foreach (var (m, l) in lines)
            {
                var skip = EnemyLineup.Apply(_stage, _variant, l!, m.Name).NotUsed.Select(u => EnemyCatalog.NameOf(u, _settings.EnemyNames) ?? u).ToList();
                list.Items.Add($"{m.Name}:  {LineupText(l!)}{(skip.Count > 0 ? $"   (can't come here: {string.Join(", ", skip)})" : "")}");
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            var ok = new Button { Text = "Use these enemies", DialogResult = DialogResult.OK, Left = 702, Top = 314, Width = 150 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 860, Top = 314, Width = 92 };
            list.DoubleClick += (_, _) => { f.DialogResult = DialogResult.OK; f.Close(); };
            f.Controls.AddRange([lbl, list, ok, cancel]); f.AcceptButton = ok; f.CancelButton = cancel;
            Theme.Apply(f);
            if (f.ShowDialog(this) != DialogResult.OK || list.SelectedIndex < 0) return;
            stageId = lines[list.SelectedIndex].m.Id;
        }
        var src = LineupOf(stageId);
        if (src is null) { Log.Write($"The map file {stageId}.arc is not in your game folder."); return; }
        string name = StageCatalog.Mercenaries.FirstOrDefault(m => m.Id == stageId)?.Name ?? stageId;
        Cursor = Cursors.WaitCursor;
        try
        {
            var r = EnemyLineup.Apply(_stage, _variant, src, name);
            if (r.Command is null) { Log.Write($"Nothing changed: {name}'s enemies don't fit any enemy here."); return; }
            _commands.Execute(r.Command);
            foreach (var l in r.Log) Log.Write(l);
            Log.Write("Ctrl+Z undoes it all.");
        }
        finally { Cursor = Cursors.Default; }
    }

    private float _formationSpacing = 150;

    private ToolStripMenuItem PresetMenu()
    {
        var m = new ToolStripMenuItem("Encounter &Presets");
        foreach (var p in EncounterPreset.BuiltIn)
            m.DropDownItems.Add(new ToolStripMenuItem($"{p.Name} — {p.Description}", null, (_, _) => ApplyPreset(p)));
        m.DropDownItems.Add(new ToolStripSeparator());
        m.DropDownItems.Add(new ToolStripMenuItem("&Load Preset File…", null, (_, _) =>
        {
            using var d = new OpenFileDialog { Filter = "Encounter preset (*.axispreset)|*.axispreset|JSON|*.json", InitialDirectory = PresetFolder() };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { ApplyPreset(EncounterPreset.FromJson(File.ReadAllText(d.FileName))); }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException) { MessageBox.Show(this, ex.Message, "Resident Evil 5 The World"); }
        }));
        m.DropDownItems.Add(new ToolStripMenuItem("&Save Selected Group as Preset…", null, (_, _) =>
        {
            if (_group is null) { MessageBox.Show(this, "Select a spawn group in the hierarchy first.", "Resident Evil 5 The World"); return; }
            using var d = new SaveFileDialog { Filter = "Encounter preset (*.axispreset)|*.axispreset", InitialDirectory = PresetFolder(), FileName = $"{_stage?.StageId}_{_group.FsmName}.axispreset" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            File.WriteAllText(d.FileName, EncounterPreset.Capture(Path.GetFileNameWithoutExtension(d.FileName), _group).ToJson());
            Log.Write($"Saved preset {d.FileName}");
        }));
        return m;
    }

    private static string PresetFolder() { var f = Path.Combine(AppSettings.Folder, "presets"); Directory.CreateDirectory(f); return f; }

    /// <summary>Applies a preset to every spawn group of the current variant as one undo step.</summary>
    private void ApplyPreset(EncounterPreset p)
    {
        if (_stage is null) return;
        var groups = _stage.SpawnGroups.Where(g => g.Variant == _variant).ToList();
        try { _commands.Execute(p.CreateCommand(groups)); Log.Write($"'{p.Name}' set on {groups.Count} wave groups. Ctrl+Z undoes it."); }
        catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "Resident Evil 5 The World"); }
    }

    /// <summary>Tools → Encounter Summary: counts per spawn table for the current variant (also written to the console).</summary>
    private bool NeedStage(string what)
    {
        if (_stage is not null) return true;
        Log.Write($"{what}: open a stage first (File → Open Stage).");
        MessageBox.Show(this, $"{what} needs a stage. Open one first with File → Open Stage.", "Resident Evil 5 The World", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    private FsmGraphForm CreateGraph(string? select = null) => new(_stage!, _variant, (k, v) =>
    {
        try { _commands.Execute(new SetKillThresholdCommand(k, v)); return true; }
        catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "Resident Evil 5 The World"); return false; }
    }, select);

    private void ShowTriggerGraph()
    {
        if (!NeedStage("Trigger Graph")) return;
        using var f = CreateGraph(_kill?.FsmName ?? _group?.FsmName);
        f.ShowDialog(this);
    }

    /// <summary>
    /// Tools → Check Mod Conflicts: finds every "{stage}.arc" under a folder of other mods and lists which resources
    /// each changes and which ones overlap (with each other or with this project). Read-only.
    /// </summary>
    /// <summary>Applies the user's shortcut changes from settings; any that clash or are invalid are skipped and logged.</summary>
    private void ApplyShortcutOverrides()
    {
        foreach (var (k, text) in _settings.Shortcuts)
        {
            if (!_items.TryGetValue(k, out var mi)) continue;
            if (!Enum.TryParse<Keys>(text, out var keys)) { Log.Write($"Shortcut for {k} ignored: '{text}' is not a key."); continue; }
            if (ShortcutsForm.Check(_items, k, keys) is { } why) { Log.Write($"Shortcut for {mi.Text.Replace("&", "")} ignored: {why}"); continue; }
            mi.ShortcutKeys = keys;
        }
    }

    private void EditShortcuts()
    {
        using var f = new ShortcutsForm(_items, _defaultShortcuts);
        f.ShowDialog(this);
        _settings.Shortcuts = f.Overrides.ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
        _settings.Save();
        Log.Write(f.Overrides.Count == 0 ? "Shortcuts: all at their defaults." : $"Shortcuts: {f.Overrides.Count} changed from the defaults (saved).");
    }

    private TypeBrowserForm? _typeBrowser;

    private TypeBrowserForm ShowTypeBrowser(bool show)
    {
        if (_typeBrowser is null || _typeBrowser.IsDisposed)
            _typeBrowser = new TypeBrowserForm(() => _stage, () => _variant, (ents, frame) =>
            {
                SelectEntities(ents, true);
                if (frame) _viewport.FocusSelection();
                Log.Write($"Type browser: selected {ents.Count} × {ents.FirstOrDefault()?.UnitClass}.");
            });
        if (show) { if (!_typeBrowser.Visible) _typeBrowser.Show(this); _typeBrowser.Activate(); }
        return _typeBrowser;
    }

    private EnemyCatalogForm? _catalog;

    private EnemyCatalogForm? ShowEnemyCatalog(bool show)
    {
        if (_game is null) { Log.Write("Enemy catalogue: set the game folder first (File → Settings)."); return null; }
        _unitModels ??= new UnitModelLibrary(_game.ArchiveDir);
        if (_catalog is null || _catalog.IsDisposed)
            _catalog = new EnemyCatalogForm(_unitModels, _game.ArchiveDir, _settings, new EnemyCatalogForm.Callbacks(
                () => _stage, () => _variant, () => new VariantItem(_variant).ToString(),
                BeginAddEnemy, ApplySkin,
                () => _viewport.Selection.Where(e => e.Kind == EntityKind.Enemy).ToList()));
        if (show) { if (!_catalog.Visible) _catalog.Show(this); _catalog.Activate(); }
        return _catalog;
    }

    private void ShowEnemyCatalog() => ShowEnemyCatalog(true);

    private ItemCatalogForm? _itemCatalog;

    private ItemCatalogForm? ShowItemCatalog(bool show)
    {
        if (_game is null) { Log.Write("Item catalogue: set the game folder first (File → Settings)."); return null; }
        _unitModels ??= new UnitModelLibrary(_game.ArchiveDir);
        if (_itemCatalog is null || _itemCatalog.IsDisposed)
            _itemCatalog = new ItemCatalogForm(_unitModels, _game.ArchiveDir, _settings, new ItemCatalogForm.Callbacks(
                () => _stage, () => _variant, () => new VariantItem(_variant).ToString(), BeginAddItem));
        if (show) { if (!_itemCatalog.Visible) _itemCatalog.Show(this); _itemCatalog.Activate(); }
        return _itemCatalog;
    }

    private void ShowItemCatalog() => ShowItemCatalog(true);

    private PropCatalogForm? _propCatalog;

    private PropCatalogForm? ShowPropCatalog(bool show)
    {
        if (_game is null) { Log.Write("Prop catalogue: set the game folder first (File → Settings)."); return null; }
        _unitModels ??= new UnitModelLibrary(_game.ArchiveDir);
        if (_propCatalog is null || _propCatalog.IsDisposed)
            _propCatalog = new PropCatalogForm(_unitModels, _game.ArchiveDir, _settings, new PropCatalogForm.Callbacks(
                () => _stage, () => _variant, () => new VariantItem(_variant).ToString(), BeginAddProp));
        if (show) { if (!_propCatalog.Visible) _propCatalog.Show(this); _propCatalog.Activate(); }
        return _propCatalog;
    }

    private void ShowPropCatalog() => ShowPropCatalog(true);

    private LightingForm? _lighting;

    private LightingForm ShowLighting(bool show)
    {
        if (_lighting is null || _lighting.IsDisposed) _lighting = new LightingForm(() => _stage, c => _commands.Execute(c));
        _lighting.RefreshFromStage();
        if (show) { if (!_lighting.Visible) _lighting.Show(this); _lighting.Activate(); }
        return _lighting;
    }

    private void ShowLighting() => ShowLighting(true);

    /// <summary>Time bonuses (uOm0100) of the current mode, plus the other Mercenaries modes when "all modes" is on.</summary>
    private List<PlacedEntity> TimeBonuses(out List<string> modes)
    {
        modes = [];
        if (_stage is null) return [];
        var st = _stage;
        bool Has(string v) => st.Entities.Any(e => e.Variant == v && e.UnitClass.Equals("uOm0100", StringComparison.OrdinalIgnoreCase));
        modes = AddTargets(Has).Where(Has).ToList();
        var m = modes;
        return st.Entities.Where(e => m.Contains(e.Variant) && e.UnitClass.Equals("uOm0100", StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>One value for every time bonus on the map (in-game M19: any whole number works, e.g. 52).</summary>
    private void SetAllTimeBonuses() => SetAllTimeBonuses(null);

    private void SetAllTimeBonuses(int? seconds)
    {
        var all = TimeBonuses(out var modes);
        if (all.Count == 0) { Log.Write("Set all time bonuses: this map has no time bonuses in this mode."); return; }
        if (seconds is null)
        {
            var now = all.Select(e => e.Info.GetInteger("mLife") ?? 0).Distinct().Order().ToList();
            using var f = new Form { Text = "Set all time bonuses", Width = 440, Height = 190, FormBorderStyle = FormBorderStyle.FixedDialog,
                                     StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
            var lbl = new Label { Left = 12, Top = 12, Width = 400, Height = 52,
                Text = $"Seconds each time bonus adds ({all.Count} on this map{ModesText(modes)}).\nNow: {string.Join(", ", now)} s. The game's own sizes are 30, 60 and 90; any whole number works." };
            var box = new NumericUpDown { Left = 12, Top = 72, Width = 100, Minimum = 1, Maximum = 999, Value = Math.Clamp((int)now.Max(), 1, 999) };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 240, Top = 108, Width = 80 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 328, Top = 108, Width = 80 };
            f.Controls.AddRange([lbl, box, ok, cancel]); f.AcceptButton = ok; f.CancelButton = cancel;
            Theme.Apply(f);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            seconds = (int)box.Value;
        }
        _commands.Execute(new SetFieldCommand(all, "mLife", seconds.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Log.Write($"Every time bonus ({all.Count}{ModesText(modes)}) now adds {seconds} seconds. Ctrl+Z undoes it.");
    }

    private void BeginAddProp(string unit)
    {
        if (_stage is null) return;
        _viewport.PlaceHandler = p => AddPropAt(unit, p);
        Log.Write($"Click the ground in the 3D view where the {PropCatalog.NameOf(unit, _settings.PropNames) ?? unit} should stand (Esc cancels).");
        Activate();
        _viewport.Focus();
    }

    private PlacedEntity? AddPropAt(string unit, Vector3 p)
    {
        if (_stage is null) return null;
        try
        {
            var modes = AddTargets(v => AddPropCommand.CanAdd(_stage, v, unit));
            var all = modes.Select(v => AddPropCommand.Create(_stage, v, unit, p)).ToList();
            var cmd = all[0];
            ExecuteAdd(all, $"Add {unit}");
            if (cmd.Created is { } e)
            {
                SelectEntities([e], true);
                if (cmd.FromOtherStage) Log.Write($"{unit} is not on this map: made from a {e.OriginalUnitClass} prop here, with its type data from {_templates?.Log.LastOrDefault(l => l.StartsWith(unit + ":"))?.Split(" from ").LastOrDefault() ?? "another stage"}.");
                Log.Write($"Added {e.DisplayName} at ({p.X:0}, {p.Y:0}, {p.Z:0}){ModesText(modes)}. Ctrl+Z undoes it.");
            }
            return cmd.Created;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { Log.Write("Add prop: " + ex.Message); return null; }
    }

    private void BeginAddItem(string unit)
    {
        if (_stage is null) return;
        _viewport.PlaceHandler = p => AddItemAt(unit, p);
        Log.Write($"Click the ground in the 3D view where the {ItemCatalog.NameOf(unit, _settings.ItemNames) ?? unit} should lie (Esc cancels).");
        Activate();
        _viewport.Focus();
    }

    private PlacedEntity? AddItemAt(string unit, Vector3 p)
    {
        if (_stage is null) return null;
        try
        {
            var modes = AddTargets(v => AddItemCommand.CanAdd(_stage, v, unit));
            var all = modes.Select(v => AddItemCommand.Create(_stage, v, unit, p)).ToList();
            var cmd = all[0];
            ExecuteAdd(all, $"Add {unit}");
            if (cmd.Created is { } e) { SelectEntities([e], true); Log.Write($"Added {e.DisplayName} at ({p.X:0}, {p.Y:0}, {p.Z:0}){ModesText(modes)}. Ctrl+Z undoes it."); }
            return cmd.Created;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { Log.Write("Add item: " + ex.Message); return null; }
    }

    /// <summary>Catalogue "Add to map": the next click on the ground places the enemy (Esc cancels).</summary>
    private void BeginAddEnemy(string unit, uint skin)
    {
        if (_stage is null) return;
        _viewport.PlaceHandler = p => AddEnemyAt(unit, skin, p);
        Log.Write($"Click the ground in the 3D view where the {EnemyCatalog.NameOf(unit, _settings.EnemyNames) ?? unit} should stand (Esc cancels).");
        Activate();
        _viewport.Focus();
    }

    /// <summary>Mercenaries modes a catalogue add goes into: the shown one first, then (setting) the other Mercenaries modes of the map.</summary>
    internal static readonly string[] MercenaryModes = ["merce", "merceex", "mercedc"];

    private List<string> AddTargets(Func<string, bool> canAdd)
    {
        var t = new List<string> { _variant };
        if (_stage is not null && _settings.AddToAllModes && MercenaryModes.Contains(_variant))
            t.AddRange(MercenaryModes.Where(v => v != _variant && _stage.Variants.Contains(v) && canAdd(v)));
        return t;
    }

    private void ExecuteAdd<T>(IReadOnlyList<T> cmds, string what) where T : IEditCommand
    {
        if (cmds.Count == 1) { _commands.Execute(cmds[0]); return; }
        _commands.Execute(new CompositeCommand(what, cmds.Cast<IEditCommand>().ToList()));
    }

    private string ModesText(IReadOnlyList<string> modes) => modes.Count == 1 ? "" : $" in {modes.Count} modes ({string.Join(", ", modes.Select(m => new VariantItem(m).ToString().Split(" (")[0].Split(",")[0]))})";

    private PlacedEntity? AddEnemyAt(string unit, uint skin, Vector3 p)
    {
        if (_stage is null) return null;
        if (_nav is not null && !_nav.IsOnMesh(p) && !_quietAdd)
            Log.Write("Note: that spot is off the walkable area (navmesh); the enemy may fall or be unable to move there.");
        try
        {
            var modes = AddTargets(v => AddEnemyCommand.CanAdd(_stage, v, unit));
            var all = modes.Select(v => AddEnemyCommand.Create(_stage, v, unit, skin, p)).ToList();
            var cmd = all[0];
            ExecuteAdd(all, $"Add {unit}");
            if (cmd.Created is { } e)
            {
                SelectEntities([e], true);
                if (cmd.FromOtherStage)
                    Log.Write(cmd.NewKind
                        ? $"{unit} is a new kind of enemy for this map: its kind of record was added to the map file ({e.InfoClass}). Status: {EnemyCatalog.NewKindLabel(unit).Split('(').Last().TrimEnd(')')}. Type data from {_templates?.Log.LastOrDefault(l => l.StartsWith(unit + ":"))?.Split(" from ").LastOrDefault() ?? "another stage"}."
                        : $"{unit} is not on this map: it was made from a {e.OriginalUnitClass} record here, with its type data (health, weapons, looks) from {_templates?.Log.LastOrDefault(l => l.StartsWith(unit + ":"))?.Split(" from ").LastOrDefault() ?? "another stage"}.");
                Log.Write(cmd.JoinsWith is not null
                    ? $"Added {e.DisplayName}{(skin == AddEnemyCommand.RandomSkin ? " (usual look)" : $" in skin {skin + 1}")}. It appears when the player walks into its trigger, the light blue box around it. Drag the box corners or sides to stretch it. Ctrl+Z undoes it."
                    : $"Added {e.DisplayName}{(skin == AddEnemyCommand.RandomSkin ? " (usual look)" : $" in skin {skin + 1}")}{ModesText(modes)}; it is there when the match starts. Ctrl+Z undoes it.");
                WarnTriggerOverStart(_stage!.StoryTriggerOf(e));
            }
            return cmd.Created;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { Log.Write("Add enemy: " + ex.Message); return null; }
    }

    private void ApplySkin(string unit, uint skin)
    {
        var sel = _viewport.Selection.Where(e => e.Kind == EntityKind.Enemy && e.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase)).ToList();
        if (sel.Count == 0) { Log.Write($"Select one or more {unit} enemies in the map first."); return; }
        try
        {
            _commands.Execute(new SetFieldCommand(sel, "mMontageNo", skin.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Log.Write($"{sel.Count} × {unit}: skin set to {(skin == AddEnemyCommand.RandomSkin ? "random" : (skin + 1).ToString())}.");
        }
        catch (ArgumentException ex) { Log.Write("Set skin: " + ex.Message); }
    }

    private void ShowTypeBrowser()
    {
        if (!NeedStage("Type Browser")) return;
        ShowTypeBrowser(true);
    }

    private void RemixEncounter()
    {
        if (!NeedStage("Remix Encounter")) return;
        using var f = new RemixForm(new VariantItem(_variant).ToString());
        if (f.ShowDialog(this) != DialogResult.OK) return;
        ApplyRemix(f.Generator(_variant));
    }

    // ------------------------------------------------------------------ guided first mod

    private sealed record GuideStep(string Title, string Text, string? Button, Action? Act, Func<bool>? Done);
    private Form? _guide;

    /// <summary>A small window that walks a new user through a first mod, step by step; steps tick themselves off.</summary>
    private void ShowGuide()
    {
        if (_guide is { IsDisposed: false }) { _guide.Activate(); return; }
        int addedAtStart = 0;
        var steps = new List<GuideStep>
        {
            new("Open a map", "We'll use Public Assembly, the first Mercenaries map.", "Open Public Assembly", () => { OpenStage("s400"); }, () => _stage?.StageId == "s400"),
            new("Look around", "Hold the right mouse button and move the mouse to look. W A S D moves, Q and E go down and up. The mouse wheel zooms.", null, null, null),
            new("Add an enemy", "In the Enemy Catalogue pick any enemy (try the Chainsaw Majini), press Add to Map, then click the ground in the 3D view.", "Open the Enemy Catalogue",
                () => { addedAtStart = _stage?.Entities.Count(e => e.IsAdded) ?? 0; ShowEnemyCatalog(); }, () => _stage is not null && _stage.Entities.Count(e => e.IsAdded) > addedAtStart),
            new("Make sure it can walk", "Right-click your new enemy and pick Put on Walkable Ground. Point at anything to see its name and health.", null, null, null),
            new("Try it in the game", "Test Play saves your game's files, puts your map in and starts the game. It asks you first. Play Public Assembly in Mercenaries to see your enemy.", "Test Play", () => Guard(TestPlay), null),
            new("Put the game back", "When you're done, Build > Restore Original Game brings the normal game back. Your work stays in the editor: File > Save Project keeps it.", "Restore Original Game", () => Guard(RestoreOriginalArchive), null),
        };
        int i = 0;
        var f = new Form { Text = "Your first mod", Width = 420, Height = 300, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = false };
        f.Location = new Point(Right - f.Width - 30, Top + 120);
        var count = new Label { Left = 16, Top = 12, Width = 380, Height = 20 };
        var title = new Label { Left = 16, Top = 34, Width = 380, Height = 30, Font = new Font(Font.FontFamily, 13, FontStyle.Bold) };
        var text = new Label { Left = 16, Top = 68, Width = 380, Height = 100 };
        var act = new Button { Left = 16, Top = 176, Width = 230, Height = 32 };
        var done = new Label { Left = 16, Top = 214, Width = 250, Height = 22, ForeColor = Color.LightGreen };
        var next = new Button { Left = 300, Top = 214, Width = 96, Height = 30, Text = "Next" };
        var back = new Button { Left = 260, Top = 176, Width = 136, Height = 32, Text = "Back" };
        void Show()
        {
            var st = steps[i];
            count.Text = $"Step {i + 1} of {steps.Count}";
            title.Text = st.Title; text.Text = st.Text;
            act.Visible = st.Button is not null; act.Text = st.Button ?? "";
            back.Enabled = i > 0;
            next.Text = i == steps.Count - 1 ? "Finish" : "Next";
            done.Text = st.Done?.Invoke() == true ? "✓ Done" : "";
        }
        act.Click += (_, _) => { steps[i].Act?.Invoke(); Show(); };
        next.Click += (_, _) => { if (i == steps.Count - 1) { f.Close(); return; } i++; Show(); };
        back.Click += (_, _) => { if (i > 0) i--; Show(); };
        var timer = new System.Windows.Forms.Timer { Interval = 800 };
        timer.Tick += (_, _) => { if (steps[i].Done?.Invoke() == true && done.Text.Length == 0) { done.Text = "✓ Done. Press Next."; } };
        timer.Start();
        f.FormClosed += (_, _) => timer.Dispose();
        f.Controls.AddRange([count, title, text, act, back, done, next]);
        Theme.Apply(f);
        Show();
        _guide = f;
        f.Show(this);
        if (_args.Contains("--guide-check"))
        {
            var shots = Path.GetDirectoryName(Path.GetFullPath(_args[Array.IndexOf(_args, "--capture") + 2]))!;
            for (int k = 0; k < steps.Count; k++)
            {
                i = k; Show(); f.Refresh(); Application.DoEvents();
                if (k == 0) { act.PerformClick(); }
                Log.Write($"Guide step {k + 1}: {steps[k].Title} | button {steps[k].Button ?? "-"} | done {steps[k].Done?.Invoke().ToString() ?? "-"}");
                if (k == 0) { using var bmp = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height)); bmp.Save(Path.Combine(shots, "guide.png")); }
            }
            f.Close();
        }
    }

    // ------------------------------------------------------------------ one-click recipes

    private sealed record Recipe(string Symbol, string Title, string Text, Color Tile, Func<IEditCommand?> Make);

    /// <summary>Modes a recipe changes: every Mercenaries mode of the map (not Versus), or the one story layout.</summary>
    private List<string> RecipeModes() =>
        _stage is null ? [] : MercenaryModes.Contains(_variant) ? MercenaryModes.Where(v => _stage.Variants.Contains(v)).ToList() : [_variant];

    private IEditCommand? HealthCommand(Func<long, long> f, string what)
    {
        var modes = RecipeModes();
        var enemies = _stage!.Entities.Where(e => modes.Contains(e.Variant) && e.Kind == EntityKind.Enemy && e.Info.GetInteger("mLife") is > 0).ToList();
        if (enemies.Count == 0) return null;
        var parts = enemies.GroupBy(e => f(e.Info.GetInteger("mLife")!.Value))
            .Select(g => (IEditCommand)new SetFieldCommand(g.ToList(), "mLife", g.Key.ToString(CultureInfo.InvariantCulture))).ToList();
        return new CompositeCommand(what, parts);
    }

    private IEditCommand? RemixCommand(string what, Func<string, EncounterGenerator> gen)
    {
        var parts = new List<IEditCommand>();
        foreach (var v in RecipeModes())
        {
            var r = gen(v).Create(_stage!, _nav);
            if (r.Command is not null) parts.Add(r.Command);
        }
        return parts.Count == 0 ? null : new CompositeCommand(what, parts);
    }

    private IEditCommand? LightCommand(Func<LightingSettings, LightingSettings> f) =>
        _stage?.Lighting is { } lt ? new SetLightingCommand(lt, f(lt.Settings)) : null;

    private IReadOnlyList<Recipe> Recipes()
    {
        int seed = Random.Shared.Next(1, 1_000_000);
        return
        [
            new("1", "Enemies die in one hit", "Every enemy has 1 health.", Color.FromArgb(150, 50, 50), () => HealthCommand(_ => 1, "Recipe: one-hit enemies")),
            new("×2", "Tougher enemies", "Every enemy has twice its health.", Color.FromArgb(150, 90, 40), () => HealthCommand(h => Math.Min(h * 2, int.MaxValue), "Recipe: tougher enemies")),
            new("++", "Twice the enemies", "A copy of every enemy, close to the original.", Color.FromArgb(120, 60, 130), () => RemixCommand("Recipe: twice the enemies", v => new EncounterGenerator { Seed = seed, Variant = v, SwapChance = 0, ExtraEnemies = 1 })),
            new("!", "Bosses from the start", "Two of the map's bosses are there from the first second.", Color.FromArgb(160, 40, 90), () => RemixCommand("Recipe: bosses from the start", v => new EncounterGenerator { Seed = seed, Variant = v, SwapChance = 0, BossesAtStart = 2 })),
            new("?", "Surprise me", "Enemies change type and place.", Color.FromArgb(40, 110, 140), () => RemixCommand("Recipe: surprise me", v => new EncounterGenerator { Seed = seed, Variant = v, SwapChance = 0.6, MoveRadius = 800, BossTimingSpread = 0.3, ExtraEnemies = 0.25, MaxAtOnceFactor = 1.5 })),
            new("☠", "Chaos", "Double enemies and two bosses. Hard!", Color.FromArgb(110, 30, 30), () => RemixCommand("Recipe: chaos", v => new EncounterGenerator { Seed = seed, Variant = v, SwapChance = 0.5, MoveRadius = 600, ExtraEnemies = 1, BossesAtStart = 2, MaxAtOnceFactor = 2 })),
            new("☁", "Thick fog", "You only see a few steps ahead.", Color.FromArgb(90, 95, 105), () => LightCommand(l => l with { FogStart = 0, FogEnd = 2500, FogColor = new(0.62f, 0.63f, 0.65f, 1) })),
            new("☾", "Night", "Dark, with a deep blue haze.", Color.FromArgb(30, 45, 90), () => LightCommand(l => l with { FogStart = 400, FogEnd = 7000, FogColor = new(0.04f, 0.06f, 0.12f, 1), LightScale = 0.35f, AmbientScale = 0.5f })),
            new("⏱", "More time", "Every time bonus adds 60 seconds.", Color.FromArgb(40, 120, 70), () => TimeBonuses(out _) is { Count: > 0 } tb ? new SetFieldCommand(tb, "mLife", "60") : null),
        ];
    }

    /// <summary>Tools > One-Click Mods: big tiles, each one change to the open map (one undo step).</summary>
    private void ShowRecipes()
    {
        if (_stage is null) throw new InvalidOperationException("Open a map first.");
        using var f = new Form { Text = "One-click mods", Width = 860, Height = 560, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var head = new Label { Left = 16, Top = 12, Width = 810, Height = 40, Text = $"Click to change {MapLabel(_stage.StageId)}. Pick as many as you like; Ctrl+Z takes one back.", Font = new Font(Font.FontFamily, 10.5f) };
        var flow = new FlowLayoutPanel { Left = 12, Top = 56, Width = 836, Height = 410, AutoScroll = true, WrapContents = true };
        var status = new Label { Left = 16, Top = 474, Width = 700, Height = 24 };
        foreach (var r in Recipes())
        {
            var tile = new Button { Width = 250, Height = 124, Margin = new Padding(6), FlatStyle = FlatStyle.Flat, BackColor = r.Tile, ForeColor = Color.White, TextAlign = ContentAlignment.TopLeft, Padding = new Padding(8),
                                    Text = $"{r.Symbol}\n{r.Title}\n{r.Text}", Font = new Font(Font.FontFamily, 10f) };
            tile.FlatAppearance.BorderSize = 0;
            tile.Click += (_, _) => Guard(() =>
            {
                var cmd = r.Make();
                if (cmd is null) { status.Text = $"\"{r.Title}\" doesn't apply to this map."; return; }
                _commands.Execute(cmd);
                status.Text = $"Done: {r.Title}. Ctrl+Z undoes it.";
                Log.Write($"One-click mod: {r.Title} on {MapLabel(_stage!.StageId)}.");
            });
            flow.Controls.Add(tile);
        }
        var close = new Button { Text = "Close", Left = 742, Top = 470, Width = 90, Height = 30, DialogResult = DialogResult.OK };
        f.Controls.AddRange([head, flow, status, close]); f.AcceptButton = close;
        Theme.Apply(f);
        var tiles = Recipes().ToList();
        foreach (var (b, r) in flow.Controls.OfType<Button>().Zip(tiles)) { b.BackColor = r.Tile; b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; }
        if (_args.Contains("--recipes-check")) CaptureDialog(f, "recipes.png", () => Log.Write($"Recipes: {flow.Controls.Count} tiles."));
        f.ShowDialog(this);
    }

    private void ApplyRemix(EncounterGenerator gen)
    {
        try
        {
            var r = gen.Create(_stage!, _nav);
            foreach (var line in r.Log) Log.Write($"Remix (seed {gen.Seed}): {line}");
            if (r.Command is not null) _commands.Execute(r.Command);
        }
        catch (ArgumentException ex) { Log.Write("Remix failed: " + ex.Message); }
    }

    private void CheckModConflicts()
    {
        if (!NeedStage("Check Mod Conflicts")) return;
        using var d = new FolderBrowserDialog { Description = $"Folder with other mods (searched for {_stage!.StageId}.arc)", UseDescriptionForTitle = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var files = Directory.EnumerateFiles(d.SelectedPath, _stage.StageId + ".arc", SearchOption.AllDirectories)
                             .Where(f => !Path.GetFullPath(f).Equals(Path.GetFullPath(_stage.ArchivePath), StringComparison.OrdinalIgnoreCase))
                             .Take(50).ToList();
        if (files.Count == 0) { MessageBox.Show(this, $"No {_stage.StageId}.arc found under that folder.", "Resident Evil 5 The World"); return; }
        var mods = files.Select(f => (Path.GetRelativePath(d.SelectedPath, f), f));
        var report = RE5Editor.Core.Analysis.ModConflicts.Compare(_stage.Archive, mods, _stage.DirtyResources.Select(r => r.Entry.Key).ToList());
        string text = $"Compared with {_stage.ArchivePath} (the archive this stage was opened from).\n\n" + RE5Editor.Core.Analysis.ModConflicts.Format(report);
        Log.Write($"Mod conflicts: {files.Count} file(s) checked, {report.Conflicts.Count} place(s) where they clash.");
        using var f2 = new Form { Text = $"Mod conflicts — {_stage.StageId}", Width = 900, Height = 640, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
        f2.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10), Text = text.Replace("\r", "").Replace("\n", Environment.NewLine), BackColor = Theme.Panel, ForeColor = Theme.Text });
        f2.ShowDialog(this);
    }

    private void ToggleTriggerAreas()
    {
        if (!NeedStage("Trigger Areas")) return;
        _viewport.ShowTriggerAreas = !_viewport.ShowTriggerAreas;
        SyncChecks(); UpdateTriggerAreas();
        int n = _viewport.TriggerAreas?.Count ?? 0;
        Log.Write(_viewport.ShowTriggerAreas
            ? $"Trigger areas on: {n} boxes for {_variant} (orange = spawn group areas, yellow = selected group's area, purple/grey = other areas). Ctrl+Shift+T for a top view."
            : "Trigger areas off.");
    }

    private void ToggleDensity()
    {
        if (!NeedStage("Enemy Density Heatmap")) return;
        if (_nav is null) { Log.Write("Density heatmap: this stage has no navigation mesh to draw on."); return; }
        _viewport.ShowDensity = !_viewport.ShowDensity;
        UpdateDensity(); SyncChecks();
        Log.Write(_viewport.ShowDensity ? $"Density heatmap on for {_variant}: blue = few enemies nearby, red = many. Ctrl+Shift+T for a top view." : "Density heatmap off.");
    }

    private void ShowEncounterSummary()
    {
        if (!NeedStage("Encounter Summary")) return;
        string text = RE5Editor.Core.Analysis.EncounterSummary.Build(_stage, _variant, _triggers);
        var lines = text.Replace("\r", "").Split('\n');
        foreach (var line in lines) Log.Write(line);
        using var f = new Form { Text = $"Encounter summary — {_stage.StageId} {_variant}", Width = 760, Height = 620, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
        f.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 10), Text = string.Join(Environment.NewLine, lines), BackColor = Theme.Panel, ForeColor = Theme.Text });
        f.ShowDialog(this);
    }

    /// <summary>Recomputes the heatmap from the current variant's enemies (all placements a spawn table can bring in).</summary>
    private List<TriggerArea> _triggers = [];

    private static string AreaText(TriggerArea a) =>
        $"centre {a.Center.X:0},{a.Center.Y:0} size {a.Size.X:0}×{a.Size.Y:0} floor {a.FloorY:0} height {a.Height:0}";

    private void UpdateTriggerAreas()
    {
        // The editor's own story-map triggers are drawn on their own, with stretch handles, and only on story maps.
        _viewport.TriggerAreas = _triggers.Where(t => t.Variant == _variant && _stage?.IsStoryTrigger(t) != true).ToList();
        _viewport.StoryTriggers = _stage is not null && _variant == "(root)" ? _stage.StoryTriggers.ToList() : null;
        _viewport.HighlightFsm = _group?.FsmName;
        _viewport.Invalidate();
    }

    private void UpdateDensity()
    {
        UpdateTriggerAreas();
        if (!_viewport.ShowDensity || _stage is null || _nav is null) { _viewport.SetDensity(null, null); return; }
        var enemies = _stage.Entities.Where(e => e.Variant == _variant && e.Kind == EntityKind.Enemy && !e.IsSpawnDisabled).Select(e => e.Position);
        var values = RE5Editor.Core.Analysis.Density.PerTriangle(_nav.Mesh, enemies);
        _viewport.SetDensity(_nav.Mesh, RE5Editor.Core.Analysis.Density.Bands(values, 6));
    }
    private NavMeshQuery? _nav;

    /// <summary>Ground height for placing at (x, z): the walkable (navmesh) surface nearest <paramref name="nearY"/>, else the stage geometry below.</summary>
    private float? PlacementHeight(Vector3 p, float nearY) =>
        _nav?.SurfaceNear(p.X, p.Z, nearY) ?? _viewport.GroundBelow(p with { Y = nearY + 400 });

    private ToolStripMenuItem FormationMenu()
    {
        var m = new ToolStripMenuItem("&Arrange Selection");
        m.DropDownItems.Add(Item("fline", "In a &Line", () => ArrangeSelection(FormationKind.Line), Keys.Alt | Keys.L));
        m.DropDownItems.Add(Item("fcircle", "In a &Circle", () => ArrangeSelection(FormationKind.Circle), Keys.Alt | Keys.C));
        m.DropDownItems.Add(Item("fgrid", "In a &Grid", () => ArrangeSelection(FormationKind.Grid), Keys.Alt | Keys.G));
        m.DropDownItems.Add(new ToolStripSeparator());
        foreach (var sp in new[] { 100, 150, 250, 400 })
        {
            int v = sp;
            m.DropDownItems.Add(Item("fsp" + v, $"Spacing {v / 100.0:0.#} m", () => { _formationSpacing = v; SyncChecks(); }));
        }
        return m;
    }

    /// <summary>Lays the selection out around its centre (line across the screen), then drops each to the ground below.</summary>
    private void ArrangeSelection(FormationKind kind)
    {
        var sel = _viewport.Selection.ToList();
        if (sel.Count < 2) { Log.Write("Arrange: select two or more placements first."); return; }
        var c = sel.Aggregate(Vector3.Zero, (s, e) => s + e.Position) / sel.Count;
        var pos = Formation.Arrange(kind, sel.Count, c, _formationSpacing, _viewport.CameraRight);
        int floating = 0;
        var after = sel.Select((e, i) =>
        {
            float? y = PlacementHeight(pos[i], e.Position.Y);
            if (y is null) floating++;
            return new EntityTransform(pos[i] with { Y = y ?? pos[i].Y }, e.Angle);
        }).ToList();
        _commands.Execute(new SetTransformCommand($"Arrange {sel.Count} in a {kind.ToString().ToLowerInvariant()}", sel, sel.Select(SetTransformCommand.Capture).ToList(), after));
        Log.Write($"Arranged {sel.Count} placements in a {kind.ToString().ToLowerInvariant()}, {_formationSpacing / 100:0.#} m apart" +
                  (floating > 0 ? $"; {floating} had no ground below and kept their height." : "."));
    }

    // ------------------------------------------------------------------ right-click menu, hover, copy/paste, test play

    private readonly ToolTip _hoverTip = new() { InitialDelay = 0, ReshowDelay = 0, ShowAlways = true };

    private void ShowHoverLabel(PlacedEntity? e, Point at)
    {
        var gl = _viewport.GlControl;
        if (e is null || _stage is null) { _hoverTip.Hide(gl); return; }
        var lines = new List<string> { FriendlyName(e) is { } n ? (_settings.AdvancedMode ? $"{n}  ({e.UnitClass})" : n) : e.UnitClass };
        if (e.Kind == EntityKind.Enemy)
        {
            if (e.Info.GetInteger("mLife") is { } hp) lines.Add($"Health {hp}");
            var grp = _stage.SpawnGroups.FirstOrDefault(g => g.Variant == e.Variant && _stage.StockEntities(g).Contains(e));
            lines.Add(e.SpawnsAtStart ? "On the map when it starts" : grp is not null ? GroupNodeText(grp).Split(':')[0] : "Not in a spawn table");
        }
        else if (e.UnitClass.StartsWith("uOm") && e.Info.GetInteger("mLife") is { } sec && e.Info.Fields.Any(f => f.Def.Name == "mLife") && FriendlyName(e) is { } fn && fn.Contains("Time", StringComparison.OrdinalIgnoreCase))
            lines.Add($"Adds {sec} seconds");
        if (e.IsAdded) lines.Add("Added by you");
        else if (e.IsModified) lines.Add("Changed by you");
        _hoverTip.Show(string.Join("\n", lines), gl, at.X + 16, at.Y + 16, 4000);
    }

    private void ShowViewportMenu(Point pt, PlacedEntity? ent, Vector3? ground)
    {
        if (_stage is null) return;
        _hoverTip.Hide(_viewport.GlControl);
        if (ent is not null) _viewport.SelectAt(ent);
        var sel = _viewport.Selection.ToList();
        var m = new ContextMenuStrip();
        if (sel.Count > 0)
        {
            string what = sel.Count == 1 ? FriendlyName(sel[0]) ?? sel[0].UnitClass : $"{sel.Count} selected";
            m.Items.Add(new ToolStripMenuItem(what) { Enabled = false });
            m.Items.Add("Focus", null, (_, _) => _viewport.FocusSelection());
            m.Items.Add("Duplicate", null, (_, _) => Guard(DuplicateSelected));
            m.Items.Add("Put on Walkable Ground", null, (_, _) => Guard(() => PlaceOnWalkable(_viewport.Selection.ToList(), "Put on walkable ground")));
            var type = new ToolStripMenuItem("Change Type");
            type.DropDownItems.Add("(none)");
            type.DropDownOpening += (_, _) => FillTypeMenu(type);
            m.Items.Add(type);
            m.Items.Add("Copy", null, (_, _) => CopySelection(false));
            if (ground is { } gm)
                m.Items.Add("Move Here", null, (_, _) => Guard(() => MoveSelectionTo(gm)));
            if (sel.Any(e => !e.IsAdded && (e.Position != e.OriginalPosition || e.Angle != e.OriginalAngle)))
                m.Items.Add("Back to Original Place", null, (_, _) => Guard(RestoreSelected));
            m.Items.Add("Remove from Spawn Tables", null, (_, _) => Guard(DisableSelectedSpawns));
            m.Items.Add(new ToolStripSeparator());
        }
        if (ground is { } g)
        {
            if (_clipboard.Count > 0)
                m.Items.Add($"Paste Here ({_clipboard.Count})", null, (_, _) => Guard(() => PasteAt(g)));
            if (_stage.PlayerStarts is { Starts.Count: > 0 })
                m.Items.Add("Move Player Start Here", null, (_, _) => Guard(() => { _lastCursor = g; MoveStartToCursor(); }));
            m.Items.Add("Look Here", null, (_, _) => _viewport.FocusPoint(g));
        }
        if (m.Items.Count == 0) return;
        Theme.Apply(m);
        m.Show(_viewport.GlControl, pt);
    }

    /// <summary>Moves the selection so its centre lands on a ground point (keeping the layout), then onto the walkable ground.</summary>
    private void MoveSelectionTo(Vector3 to)
    {
        var sel = _viewport.Selection.ToList();
        if (sel.Count == 0) return;
        var c = sel.Aggregate(Vector3.Zero, (a, e) => a + e.Position) / sel.Count;
        var after = sel.Select(e => { var p = e.Position - c + to; return new EntityTransform(WalkableSpot(e, p + new Vector3(0, 80, 0)) ?? p, e.Angle); }).ToList();
        _commands.Execute(new SetTransformCommand($"Move {sel.Count} here", sel, sel.Select(SetTransformCommand.Capture).ToList(), after));
    }

    /// <summary>What was copied: kind, type, skin, health and the offset from the copied group's centre.</summary>
    private sealed record ClipEntry(EntityKind Kind, string Unit, long? Skin, long? Health, Vector3 Offset, float Yaw);
    private static List<ClipEntry> _clipboard = [];

    private void CopySelection() => CopySelection(true);

    private void CopySelection(bool fromKeyboard)
    {
        // Ctrl+C copies text only when text is actually selected in a box; otherwise it copies what is selected on
        // the map (before, any focus in the side panel or a number box made Copy do nothing).
        if (fromKeyboard && FocusedControl() is TextBoxBase { SelectionLength: > 0 } tb) { tb.Copy(); return; }
        var sel = _viewport.Selection.Where(e => e.Kind is EntityKind.Enemy or EntityKind.Item or EntityKind.Object).ToList();
        if (sel.Count == 0) { Log.Write("Copy: select enemies, items or props first."); return; }
        var c = sel.Aggregate(Vector3.Zero, (a, e) => a + e.Position) / sel.Count;
        _clipboard = sel.Select(e => new ClipEntry(e.Kind, e.UnitClass, e.Kind == EntityKind.Enemy ? e.Info.GetInteger("mMontageNo") : null,
                                                    e.Kind == EntityKind.Enemy ? e.Info.GetInteger("mLife") : null, e.Position - c, e.Angle.Y)).ToList();
        Log.Write($"Copied {sel.Count}: {string.Join(", ", sel.GroupBy(e => FriendlyName(e) ?? e.UnitClass).Select(g => $"{g.Count()}× {g.Key}"))}. Right-click the ground and Paste Here, on this map or another one.");
        _stBuild.Text = $"Copied {sel.Count}";
    }

    /// <summary>Adds the copied entities around a point (cursor when null), each on the walkable ground, in the current mode.</summary>
    private void PasteAt(Vector3? at)
    {
        if (at is null && FocusedControl() is TextBoxBase tb) { tb.Paste(); return; }
        if (_stage is null || _clipboard.Count == 0) { Log.Write("Paste: copy something first (select, Ctrl+C)."); return; }
        var anchor = at ?? _lastCursor ?? throw new InvalidOperationException("Point the mouse at the ground in the 3D view, or right-click it and pick Paste Here.");
        var made = new List<PlacedEntity>(); var failed = new List<string>();
        _quietAdd = true;
        try
        {
        foreach (var c in _clipboard)
        {
            var p = anchor + c.Offset;
            PlacedEntity? e = c.Kind switch
            {
                EntityKind.Enemy => AddEnemyAt(c.Unit, c.Skin is { } sk && sk >= 0 ? (uint)sk : AddEnemyCommand.RandomSkin, p),
                EntityKind.Item => AddItemAt(c.Unit, p),
                _ => AddPropAt(c.Unit, p),
            };
            if (e is null) { failed.Add(c.Unit); continue; }
            made.Add(e);
            if (c.Kind == EntityKind.Enemy && c.Health is { } hp && e.Info.GetInteger("mLife") != hp)
                try { _commands.Execute(new SetFieldCommand([e], "mLife", hp.ToString(CultureInfo.InvariantCulture))); } catch (ArgumentException) { }
        }
        }
        finally { _quietAdd = false; }
        if (made.Count > 0) { PlaceOnWalkable(made, "Paste onto the ground"); SelectEntities(made, true); }
        Log.Write($"Pasted {made.Count} of {_clipboard.Count}{(failed.Count > 0 ? $"; not possible on this map: {string.Join(", ", failed.Distinct())}" : "")}.");
    }

    /// <summary>The control that has the keyboard focus (inside containers).</summary>
    private Control? FocusedControl()
    {
        Control? c = this;
        while (c is ContainerControl { ActiveControl: { } inner }) c = inner;
        while (c is not null && !c.Focused && c.Controls.Cast<Control>().FirstOrDefault(x => x.ContainsFocus) is { } next) c = next;
        return c;
    }

    private bool _testPlay, _quietAdd;

    /// <summary>
    /// A placement the game never draws: its type has no model (no archive, e.g. uOmWallStick, uOmCrouch, uOmUseItem;
    /// or motions only, e.g. uOmf201). Hidden unless View > Show Invisible Helper Points.
    /// </summary>
    private bool IsHelper(PlacedEntity e) => _unitModels is not null && e.Kind is not EntityKind.Enemy && !_unitModels.HasAnyModel(e.UnitClass);

    /// <summary>Build, install (asks first, backs up) and start the game, to try the map right away.</summary>
    private void TestPlay()
    {
        if (_stage is null || _game is null) throw new InvalidOperationException("Open a map first.");
        if (_workspace is not null) { _testPlay = true; try { InstallWholeMod(); } finally { _testPlay = false; } return; }
        BuildMod();
        if (_lastBuild is null || !File.Exists(_lastBuild) || !_buildStatus.Contains("verified", StringComparison.OrdinalIgnoreCase)) return;
        _testPlay = true;
        try { InstallBuild(); } finally { _testPlay = false; }
    }

    private void StartGame()
    {
        if (_assumeYes) { Log.Write("Test play: the game would start now (self-check)."); return; }
        // Steam starts Resident Evil 5 (app 21690) with its own launcher; afterwards Build > Restore Original Game puts the game back.
        try { Process.Start(new ProcessStartInfo("steam://rungameid/21690") { UseShellExecute = true }); Log.Write("Starting Resident Evil 5 through Steam. When you are done, Build > Restore Original Game puts the normal game back."); }
        catch (System.ComponentModel.Win32Exception ex) { MessageBox.Show(this, "Installed, but Steam could not be started: " + ex.Message + "\nStart the game yourself.", "Test play"); }
    }

    /// <summary>
    /// Where an entity should stand: enemies on the nearest walkable spot (navigation mesh, same level preferred),
    /// items and props on the floor straight below (or above, when buried). Null when nothing is found nearby.
    /// </summary>
    private Vector3? WalkableSpot(PlacedEntity e, Vector3 at)
    {
        if (e.Kind == EntityKind.Enemy && _nav is not null)
        {
            // Like gravity: the walkable floor straight below (a little above counts, for slightly buried ones);
            // only when there is none here, the nearest walkable spot on the same level.
            var below = _nav.HeightsAt(at.X, at.Z).Where(h => h <= at.Y + 60).DefaultIfEmpty(float.NaN).Max();
            if (!float.IsNaN(below) && at.Y - below < 3000) return at with { Y = below };
            if (_nav.NearestPoint(at) is { } n && Vector3.Distance(n, at) < 3000) return n;
        }
        if (_viewport.GroundBelow(at) is { } y && at.Y - y < 1500) return at with { Y = y };
        if (_viewport.GroundBelow(at + new Vector3(0, 400, 0)) is { } y2) return at with { Y = y2 };   // buried a little: the floor just above
        if (_nav?.NearestPoint(at) is { } n2 && Vector3.Distance(n2, at) < 3000) return n2;
        return null;
    }

    /// <summary>True when the entity floats, is buried, or (enemies) stands off the walkable area.</summary>
    private bool NeedsFix(PlacedEntity e)
    {
        if (WalkableSpot(e, e.Position) is not { } p) return false;
        return e.Kind == EntityKind.Enemy && _nav is not null ? !_nav.IsOnMesh(e.Position, 40) && Vector3.Distance(p, e.Position) > 20
                                                              : MathF.Abs(p.Y - e.Position.Y) > 20;
    }

    private void PlaceOnWalkable(List<PlacedEntity> sel, string what)
    {
        if (sel.Count == 0) { Log.Write("Select something first."); return; }
        var moved = new List<PlacedEntity>(); var after = new List<EntityTransform>(); int none = 0;
        foreach (var e in sel)
        {
            if (WalkableSpot(e, e.Position) is not { } p) { none++; continue; }
            if (Vector3.Distance(p, e.Position) < 1) continue;
            moved.Add(e); after.Add(new EntityTransform(p, e.Angle));
        }
        if (moved.Count > 0) _commands.Execute(new SetTransformCommand(what, moved, moved.Select(SetTransformCommand.Capture).ToList(), after));
        Log.Write($"{what}: {moved.Count} moved onto the ground, {sel.Count - moved.Count - none} already fine{(none > 0 ? $", {none} with no ground nearby" : "")}.");
        _stBuild.Text = $"{moved.Count} placed on the ground";
    }

    private void FixAllPlacements()
    {
        if (_stage is null) return;
        var edited = _stage.Entities.Where(e => e.Variant == _variant && (e.IsAdded || e.Position != e.OriginalPosition)).ToList();
        var bad = edited.Where(NeedsFix).ToList();
        if (bad.Count == 0) { Log.Write($"Fix all placements: all {edited.Count} moved or added placements stand on the ground."); _stBuild.Text = "Nothing to fix"; return; }
        PlaceOnWalkable(bad, $"Fix {bad.Count} placements");
        SelectEntities(bad, true);
    }

    private void DropToGround()
    {
        var sel = _viewport.Selection.ToList();
        if (sel.Count == 0) return;
        var after = new List<EntityTransform>();
        foreach (var e in sel)
        {
            float? y = _viewport.GroundBelow(e.Position);
            if (y is null) { Log.Write($"Drop to ground: no surface below {e.DisplayName}"); return; }
            after.Add(new EntityTransform(e.Position with { Y = y.Value }, e.Angle));
        }
        _commands.Execute(new SetTransformCommand("Drop to ground", sel, sel.Select(SetTransformCommand.Capture).ToList(), after));
    }

    private void OnCommandsChanged()
    {
        UpdateDensity();
        if (_lighting is { IsDisposed: false, Visible: true }) _lighting.RefreshFromStage();
        if (_stage?.Lighting is { } stl) { _viewport.LightRig = StageLightRig.From(stl); _viewport.Invalidate(); }
        if (_stage is not null && _stage.Entities.Count(e => e.Variant == _variant) != _nodeOf.Count && _search.Text.Trim().Length == 0)
        {
            var live = _stage.Entities.ToHashSet();
            _viewport.SetSelection(_viewport.Selection.Where(live.Contains).ToList());
            RebuildTree();
        }
        RefreshAll();
    }

    private void RefreshAll()
    {
        if (_stage is null) return;
        foreach (var (ent, node) in _nodeOf)
        {
            string t = EntityNodeText(ent);
            if (node.Text != t) node.Text = t;
        }
        foreach (var (g, node) in _groupNodes)
            if (GroupNodeText(g) is var gt && node.Text != gt) node.Text = gt;
        foreach (var (k, node) in _killNodes)
            if (KillNodeText(k) is var kt && node.Text != kt) node.Text = kt;
        foreach (var (s, node) in _startNodes)
            if (StartNodeText(s) is var stt && node.Text != stt) node.Text = stt;
        if (_startAllNode is not null && _stage?.PlayerStarts is { } aps2)
        {
            string t = "Player start" + (aps2.IsModified ? " *" : "");
            if (_startAllNode.Text != t) _startAllNode.Text = t;
        }
        RefreshInspector();
        FillChanges();
        _viewport.Invalidate();
        UpdateCommandStates();
        UpdateTitle();
    }

    private void FillChanges()
    {
        _changes.BeginUpdate();
        _changes.Items.Clear();
        if (_stage is not null)
            foreach (var e in _stage.Entities.Where(e => e.IsModified))
            {
                string before = e.IsAdded ? $"(new, copy of #{e.DuplicatedFrom![(e.DuplicatedFrom.LastIndexOf('#') + 1)..]})"
                    : Fmt(e.OriginalPosition) + $" yaw {e.OriginalAngle.Y * 180 / MathF.PI:F1}°" + (e.UnitClass != e.OriginalUnitClass ? $" {e.OriginalUnitClass}" : "");
                string after = Fmt(e.Position) + $" yaw {e.Angle.Y * 180 / MathF.PI:F1}°" + (e.UnitClass != e.OriginalUnitClass ? $" {e.UnitClass}" : "")
                    + (e.IsSpawnDisabled ? "  [not spawned]" : "");
                _changes.Items.Add(new ListViewItem([$"{e.Variant}/{e.DisplayName}", before, after]) { Tag = e });
            }
        if (_stage is not null)
            foreach (var g in _stage.SpawnGroups.Where(g => g.IsModified))
            {
                var ch = g.ChangedFields.ToList();
                string Lbl(string f) => SpawnGroup.Describe(f)?.Label ?? f;
                _changes.Items.Add(new ListViewItem([$"{g.Variant}/spawn group {g.FsmName} {g.ParamName}",
                    string.Join(", ", ch.Select(f => $"{Lbl(f)} {FieldCatalog.Format(g.Node.Require(f).Def.Type, g.OriginalValues[f])}")),
                    string.Join(", ", ch.Select(f => $"{Lbl(f)} {g.Get(f)}"))]) { Tag = g });
            }
        if (_stage is not null)
            foreach (var a in _stage.TriggerAreas.Where(a => a.IsModified))
                _changes.Items.Add(new ListViewItem([$"{a.Variant}/area {a.Label}", "moved or resized", AreaText(a)]));
        if (_stage is not null)
            foreach (var k in _stage.KillTriggers.Where(k => k.IsModified))
                _changes.Items.Add(new ListViewItem([$"{k.Variant}/{k.FsmName} {k.ToState}", $"after {k.OriginalKills} kills", $"after {k.Kills} kills"]));
        foreach (var s in _stage?.PlayerStarts?.Starts.Where(s => s.IsModified) ?? [])
            _changes.Items.Add(new ListViewItem([$"player {s.Label}", $"({s.OriginalPosition.X:0}, {s.OriginalPosition.Y:0}, {s.OriginalPosition.Z:0}) {s.OriginalAngle * 180f / MathF.PI:0}°", $"({s.Position.X:0}, {s.Position.Y:0}, {s.Position.Z:0}) {s.Angle * 180f / MathF.PI:0}°"]));
        _changes.EndUpdate();
        _history.BeginUpdate();
        _history.Items.Clear();
        int i = 1;
        foreach (var c in _commands.History) _history.Items.Add(new ListViewItem([(i++).ToString(CultureInfo.InvariantCulture), c.Description]));
        _history.EndUpdate();
    }

    /// <summary>Opens the selected archive resource in the read-only binary inspector (double-click in Resources).</summary>
    private void InspectResource()
    {
        if (_stage is null || _resources.SelectedItems.Count == 0) return;
        int idx = int.Parse(_resources.SelectedItems[0].Text, CultureInfo.InvariantCulture);
        var e = _stage.Archive.Entries.First(x => x.Index == idx);
        using var f = new HexInspectorForm(e.Path, e.TypeName, _stage.Archive.Extract(e));
        f.ShowDialog(this);
    }

    private void FillResources()
    {
        _resources.BeginUpdate();
        _resources.Items.Clear();
        if (_stage is not null)
            foreach (var e in _stage.Archive.Entries)
                _resources.Items.Add(new ListViewItem([e.Index.ToString(CultureInfo.InvariantCulture), e.TypeName, e.DecompressedSize.ToString("N0"), e.CompressedSize.ToString("N0"), e.Path]));
        _resources.EndUpdate();
    }

    // ------------------------------------------------------------------ validation & build

    private List<Diagnostic> RunValidation()
    {
        if (_stage is null) return [];
        var diags = Validator.Run(_stage, _viewport.GeometryBounds, _nav);
        _validation.BeginUpdate();
        _validation.Items.Clear();
        foreach (var d in diags.OrderBy(d => d.Severity))
            _validation.Items.Add(new ListViewItem([d.Severity.ToString(), d.Code, d.Message]) { Tag = d, ForeColor = d.Severity switch
            {
                Severity.Error => Color.FromArgb(240, 90, 90), Severity.Warning => Color.FromArgb(230, 190, 80),
                Severity.Unverified => Color.FromArgb(160, 160, 220), _ => Theme.Text,
            } });
        _validation.EndUpdate();
        int errors = diags.Count(d => d.Severity == Severity.Error), warnings = diags.Count(d => d.Severity == Severity.Warning);
        if (errors + warnings > 0) Log.Write($"Check: {errors} problem(s) to fix, {warnings} to look at. See the Problems tab.");
        Log.Detail($"Validation: {errors} error(s), {warnings} warning(s), {diags.Count(d => d.Severity == Severity.Information)} info, {diags.Count(d => d.Severity == Severity.Unverified)} unverified.");
        return diags;
    }

    private void NavigateDiagnostic()
    {
        if (_validation.SelectedItems.Count != 1 || _validation.SelectedItems[0].Tag is not Diagnostic { EntityId: { } id } || _stage is null) return;
        var e = _stage.Entities.FirstOrDefault(x => x.Id == id);
        if (e is null) return;
        if (e.Variant != _variant) SelectVariant(e.Variant);
        SelectEntities([e], true);
        _viewport.FocusSelection();
    }

    private void BuildMod()
    {
        if (_stage is null || _game is null) throw new InvalidOperationException("Open a stage first.");
        var diags = RunValidation();
        if (diags.Any(d => d.Severity == Severity.Error))
        {
            _bottomTabs.SelectedIndex = 1;
            throw new InvalidOperationException("There are problems to fix first. The Problems tab lists them; double-click one to go to it.");
        }
        if (!_stage.Entities.Any(e => e.IsModified) && !_stage.SpawnGroups.Any(g => g.IsModified) && !_stage.TriggerAreas.Any(a => a.IsModified) && !_stage.KillTriggers.Any(k => k.IsModified) && _stage.PlayerStarts?.IsModified != true &&
            MessageBox.Show(this, "You haven't changed anything yet. Build the map anyway?", "Build", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;
        string root = Path.Combine(_settings.EffectiveBuildRoot, _stage.StageId);
        Cursor = Cursors.WaitCursor;
        BuildResult result;
        try { result = ModBuilder.Build(_stage, root, _game.Contains); }
        finally { Cursor = Cursors.Default; }
        _buildOutput.Text = result.Report.Replace("\n", Environment.NewLine);
        _bottomTabs.SelectedIndex = 4;
        _buildStatus = result.Success ? BuiltOk : "Build failed";
        if (result.Success) { _lastBuild = result.OutputArchive; _lastCoreBuild = result.CoreArchive; _lastSubBuild = result.SubArchive; }
        Log.Write(result.Success ? "Built and checked. Ready to install or share." : "The build failed. The Build tab says why.");
        Log.Detail($"Build {(result.Success ? "verified" : "failed")}: {result.OutputArchive}");
        if (_project is not null) _project.History.Add(new HistoryEntry { UtcTime = DateTime.UtcNow, Action = $"Build {(result.Success ? "verified" : "failed")}: {result.OutputArchive}" });
        UpdateCommandStates();
    }

    private void VerifySourceRoundTrip()
    {
        if (_stage is null) throw new InvalidOperationException("Open a stage first.");
        Cursor = Cursors.WaitCursor;
        try
        {
            byte[] original = File.ReadAllBytes(_stage.ArchivePath);
            var arc = ArcArchive.Parse(original);
            byte[] rebuilt = ArcWriter.Build(arc.Entries.Select(e => ArcWriteEntry.Preserve(arc, e)).ToList());
            var report = ArcIntegrity.Compare(original, rebuilt);
            int xfsOk = 0, xfsTotal = 0;
            foreach (var e in arc.Entries)
            {
                var d = arc.Extract(e);
                if (!XfsDocument.IsXfs(d)) continue;
                xfsTotal++;
                if (XfsDocument.Parse(d).Serialize().AsSpan().SequenceEqual(d)) xfsOk++;
            }
            _buildOutput.Text = (report.ToText() + $"Rebuilt archive byte-identical: {report.OriginalSha256 == report.RebuiltSha256}\nXFS resources re-serialized identically: {xfsOk}/{xfsTotal}\n")
                .Replace("\n", Environment.NewLine);
            _bottomTabs.SelectedIndex = 4;
        }
        finally { Cursor = Cursors.Default; }
    }

    private string BackupPathFor(string stageId, string sha) => Path.Combine(AppSettings.BackupFolder, $"{stageId}.{sha[..16]}.arc");

    private void InstallBuild()
    {
        if (_stage is null || _game is null || _lastBuild is null || !File.Exists(_lastBuild))
            throw new InvalidOperationException("Build the mod first (Build > Build Mod).");
        var files = new List<(string Built, string Target, string ExpectedSha, string Backup)>();
        string target = _game.StageArchive(_stage.StageId);
        string currentSha = ArcIntegrity.Sha256File(target);
        if (!_game.Contains(_stage.ArchivePath)) { InstallModMap(target, currentSha); return; }
        if (!string.Equals(currentSha, _stage.ArchiveSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This map was changed in your game after you opened it (another mod?). Use Build > Restore Original Game, then open the map again.");
        if (ArcIntegrity.Sha256File(_lastBuild) != currentSha) // e.g. a Reunion-only edit leaves the main map file unchanged
            files.Add((_lastBuild, target, currentSha, BackupPathFor(_stage.StageId, currentSha)));
        if (_lastSubBuild is not null && File.Exists(_lastSubBuild) && _stage.SubArchivePath is { } subPath)
        {
            string subSha = ArcIntegrity.Sha256File(subPath);
            if (!string.Equals(subSha, _stage.SubArchiveSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("This map was changed in your game after you opened it (another mod?). Use Build > Restore Original Game, then open the map again.");
            files.Add((_lastSubBuild, subPath, subSha, Path.Combine(AppSettings.BackupFolder, $"{StageDocument.SubArchiveName(_stage.StageId)[..^4]}.{subSha[..16]}.arc")));
        }
        if (_lastCoreBuild is not null && File.Exists(_lastCoreBuild) && _stage.PlayerStarts is { } ps)
        {
            string coreTarget = Path.Combine(_game.ArchiveDir, PlayerStartSet.ArchiveName);
            string coreSha = ArcIntegrity.Sha256File(coreTarget);
            if (!string.Equals(coreSha, ps.ArchiveSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The start points in your game were changed after you opened this map (another mod?). Use Build > Restore Original Game, then open the map again.");
            files.Add((_lastCoreBuild, coreTarget, coreSha, Path.Combine(AppSettings.BackupFolder, $"CoreResource.{coreSha[..16]}.arc")));
        }
        if (files.Count == 0) { MessageBox.Show(this, "Your game already has these changes.", "Install"); return; }
        string msg = "Put your changes into the game?\n\n" + FileList(files) + ConflictText(files)
                   + "\n\nYour game's files are saved first. Build > Restore Original Game puts them back."
                   + (files.Any(f => f.Target.EndsWith(PlayerStartSet.ArchiveName, StringComparison.OrdinalIgnoreCase)) ? "\nIf the game is running, restart it." : "");
        if (!_assumeYes && !_testPlay && MessageBox.Show(this, msg, "Install", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (_testPlay && !_assumeYes && MessageBox.Show(this, msg + "\n\nThe game starts after installing.", "Test Play", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        CopyIntoGame(files, MapLabel(_stage.StageId) + " (your edits)");
    }

    /// <summary>App self-check only (--install-check, on a copy of the game folder): answer Yes to the install and restore questions.</summary>
    private bool _assumeYes;

    /// <summary>
    /// Install for a map opened from a mod folder: the edited map plus the mod's other archives from the same folder (its
    /// sNNNSub.arc, CoreResource.arc, menu archives…), because the map was made to run with them. Every replaced game file is
    /// backed up first and listed in the backup folder's install list, so Restore Original puts all of them back.
    /// </summary>
    private void InstallModMap(string target, string currentSha)
    {
        var files = new List<(string Built, string Target, string ExpectedSha, string Backup)>();
        if (ArcIntegrity.Sha256File(_lastBuild!) != currentSha) files.Add((_lastBuild!, target, currentSha, BackupPathFor(_stage!.StageId, currentSha)));
        var skipped = new List<string>();
        foreach (var modFile in Directory.GetFiles(Path.GetDirectoryName(_stage!.ArchivePath)!, "*.arc"))
        {
            string name = Path.GetFileName(modFile);
            if (name.Equals(Path.GetFileName(_stage.ArchivePath), StringComparison.OrdinalIgnoreCase)) continue;
            string built = name.Equals(StageDocument.SubArchiveName(_stage.StageId), StringComparison.OrdinalIgnoreCase) && _lastSubBuild is not null && File.Exists(_lastSubBuild) ? _lastSubBuild
                         : name.Equals(PlayerStartSet.ArchiveName, StringComparison.OrdinalIgnoreCase) && _lastCoreBuild is not null && File.Exists(_lastCoreBuild) ? _lastCoreBuild
                         : modFile;
            string tgt = Path.Combine(_game!.ArchiveDir, name);
            if (!File.Exists(tgt)) { skipped.Add(name); continue; }
            string sha = ArcIntegrity.Sha256File(tgt);
            if (ArcIntegrity.Sha256File(built) == sha) continue;
            files.Add((built, tgt, sha, Path.Combine(AppSettings.BackupFolder, $"{name[..^4]}.{sha[..16]}.arc")));
        }
        if (files.Count == 0) { MessageBox.Show(this, "Your game already has these files.", "Install"); return; }
        string msg = "Put this mod's map, with your changes, into the game? The mod's other files come with it.\n\n" + FileList(files) + ConflictText(files)
                   + (skipped.Count > 0 ? $"\n\nLeft out (your game doesn't have them): {string.Join(", ", skipped.Select(FileWords))}" : "")
                   + "\n\nYour game's files are saved first. Build > Restore Original Game puts them back."
                   + "\nMusic and other files outside the game's Archive folder are not installed; see the mod's own notes.";
        if (!_assumeYes && MessageBox.Show(this, msg, "Install", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        CopyIntoGame(files, Path.GetFileName(Path.GetDirectoryName(_stage.ArchivePath)) + " (with your edits)");
    }

    private static string InstallListPath => Path.Combine(AppSettings.BackupFolder, "last-install.txt");

    private static string InstalledModsPath => Path.Combine(AppSettings.BackupFolder, "installed-mods.txt");

    /// <summary>Which mod put each game file there: file name → (SHA-256 it installed, mod title).</summary>
    private static Dictionary<string, (string Sha, string Title)> InstalledMods()
    {
        var d = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(InstalledModsPath))
            foreach (var line in File.ReadAllLines(InstalledModsPath))
                if (line.Split('|', 3) is [var n, var sha, var t]) d[n] = (sha, t);
        return d;
    }

    /// <summary>A game file in words: "Mercenaries: The Mines", "Start points (all maps)", "Game text"…</summary>
    private string FileWords(string fileName)
    {
        string n = Path.GetFileNameWithoutExtension(fileName);
        if (n.Equals("CoreResource", StringComparison.OrdinalIgnoreCase)) return "Start points (all maps)";
        if (n.StartsWith("Msg", StringComparison.OrdinalIgnoreCase)) return "Game text";
        var m = System.Text.RegularExpressions.Regex.Match(n, @"^(s\d{3})(Sub)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (m.Success) return MapLabel(m.Groups[1].Value.ToLowerInvariant()) + (m.Groups[2].Success ? " (Reunion part)" : "");
        return fileName;
    }

    private string FileList(List<(string Built, string Target, string ExpectedSha, string Backup)> files) =>
        string.Join("\n", files.Select(f => "•  " + FileWords(Path.GetFileName(f.Target))).Distinct());

    /// <summary>Warns when another mod already changed one of these files: installing replaces that mod there.</summary>
    private string ConflictText(List<(string Built, string Target, string ExpectedSha, string Backup)> files)
    {
        var mods = InstalledMods();
        var history = new InstallHistory(AppSettings.BackupFolder);
        var lines = new List<string>();
        foreach (var f in files)
        {
            string name = Path.GetFileName(f.Target);
            if (mods.TryGetValue(name, out var m) && m.Sha.Equals(f.ExpectedSha, StringComparison.OrdinalIgnoreCase))
                lines.Add($"•  {FileWords(name)}: changed by \"{m.Title}\"");
            else if (history.Originals.TryGetValue(name, out var orig) && !orig.Equals(f.ExpectedSha, StringComparison.OrdinalIgnoreCase))
                lines.Add($"•  {FileWords(name)}: changed by another mod");
        }
        return lines.Count == 0 ? "" : "\n\nWarning: another mod already changed this:\n" + string.Join("\n", lines.Distinct())
                                        + "\nInstalling replaces those changes, so that mod may stop working on these maps.";
    }

    private void CopyIntoGame(List<(string Built, string Target, string ExpectedSha, string Backup)> files, string title)
    {
        Directory.CreateDirectory(AppSettings.BackupFolder);
        var history = new InstallHistory(AppSettings.BackupFolder);
        foreach (var f in files)
            if (!File.Exists(f.Backup) || ArcIntegrity.Sha256File(f.Backup) != f.ExpectedSha)
            {
                File.Copy(f.Target, f.Backup + ".tmp", overwrite: true);
                if (ArcIntegrity.Sha256File(f.Backup + ".tmp") != f.ExpectedSha) { File.Delete(f.Backup + ".tmp"); throw new IOException("Backup verification failed; nothing was installed."); }
                File.Move(f.Backup + ".tmp", f.Backup, overwrite: true);
            }
        // Stage every file first, then swap them in, so a failed copy installs nothing.
        var staged = new List<(string Staged, string Target)>();
        foreach (var f in files)
        {
            string st = f.Target + ".re5editor.tmp";
            File.Copy(f.Built, st, overwrite: true);
            if (ArcIntegrity.Sha256File(st) != ArcIntegrity.Sha256File(f.Built))
            {
                foreach (var x in staged.Append((st, f.Target))) File.Delete(x.Item1);
                throw new IOException("Copy verification failed; nothing was installed.");
            }
            staged.Add((st, f.Target));
        }
        foreach (var f in files) history.NoteReplacing(Path.GetFileName(f.Target), f.ExpectedSha);
        foreach (var (st, t) in staged) File.Move(st, t, overwrite: true);
        foreach (var f in files) history.NoteInstalled(Path.GetFileName(f.Target), ArcIntegrity.Sha256File(f.Target));
        foreach (var f in files) { Log.Write($"Installed: {FileWords(Path.GetFileName(f.Target))}. The original is saved."); Log.Detail($"{f.Target} backed up to {f.Backup} (SHA-256 {f.ExpectedSha[..16]}…)."); }
        // What this install replaced, so Restore Original can put every file back (mod maps replace more than the stage).
        File.WriteAllLines(InstallListPath, files.Select(f => $"{f.Backup}|{f.Target}"));
        var mods = InstalledMods();
        foreach (var f in files) mods[Path.GetFileName(f.Target)] = (ArcIntegrity.Sha256File(f.Target), title.Replace('|', '/'));
        File.WriteAllLines(InstalledModsPath, mods.Select(kv => $"{kv.Key}|{kv.Value.Sha}|{kv.Value.Title}"));
        _buildStatus = "Installed in game";
        if (_testPlay) { _testPlay = false; StartGame(); return; }
        if (!_assumeYes) MessageBox.Show(this, "Installed. Start the game to try it.", "Install", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RestoreOriginalArchive()
    {
        if (_game is null) throw new InvalidOperationException("Select the game folder first.");
        string stageId = _stage?.StageId ?? "s400";
        var restores = new List<(string Backup, string Target, string Sha)>();
        string? Latest(string pattern) => Directory.Exists(AppSettings.BackupFolder)
            ? Directory.GetFiles(AppSettings.BackupFolder, pattern).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
        void Add(string backup, string target)
        {
            string expectedPrefix = Path.GetFileNameWithoutExtension(backup).Split('.')[1];
            string sha = ArcIntegrity.Sha256File(backup);
            if (!sha.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)) throw new IOException($"Backup {backup} is corrupt (fingerprint mismatch). Restore aborted.");
            if (File.Exists(target) && ArcIntegrity.Sha256File(target) == sha) return; // already original
            restores.Add((backup, target, sha));
        }
        // Every game file the editor has replaced goes back to its original: the content it had before the editor first
        // replaced it (InstallHistory), however many installs happened since.
        var history = new InstallHistory(AppSettings.BackupFolder);
        foreach (var name in history.Originals.Keys)
            if (history.OriginalBackup(name) is { } ob) Add(ob, Path.Combine(_game.ArchiveDir, name));
        bool Known(string target) => restores.Any(r => r.Target.Equals(target, StringComparison.OrdinalIgnoreCase)) || history.Originals.ContainsKey(Path.GetFileName(target));
        // Older backups, made before the history was kept: the newest one of each file, as before.
        if (!Known(_game.StageArchive(stageId)) && Latest(stageId + ".*.arc") is { } sb) Add(sb, _game.StageArchive(stageId));
        if (!Known(Path.Combine(_game.ArchiveDir, StageDocument.SubArchiveName(stageId))) && Latest(stageId + "Sub.*.arc") is { } subB) Add(subB, Path.Combine(_game.ArchiveDir, StageDocument.SubArchiveName(stageId)));
        if (!Known(Path.Combine(_game.ArchiveDir, PlayerStartSet.ArchiveName)) && Latest("CoreResource.*.arc") is { } cb) Add(cb, Path.Combine(_game.ArchiveDir, PlayerStartSet.ArchiveName));
        if (File.Exists(InstallListPath))
            foreach (var line in File.ReadAllLines(InstallListPath).Select(l => l.Split('|')).Where(p => p.Length == 2 && File.Exists(p[0])))
                if (Path.GetFullPath(Path.GetDirectoryName(p0(line))!).Equals(Path.GetFullPath(_game.ArchiveDir), StringComparison.OrdinalIgnoreCase) && !Known(line[1]))
                    Add(line[0], line[1]);
        static string p0(string[] l) => l[1];
        if (restores.Count == 0) { if (!_assumeYes) MessageBox.Show(this, "Your game is already back to normal.", "Restore original game"); return; }
        string list = string.Join("\n", restores.Select(r => "•  " + FileWords(Path.GetFileName(r.Target))).Distinct());
        if (!_assumeYes && MessageBox.Show(this, $"Put the normal game back?\n\nEvery change installed with Resident Evil 5 The World is undone:\n{list}", "Restore original game", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        foreach (var (backup, target, sha) in restores)
        {
            string staged = target + ".re5editor.tmp";
            File.Copy(backup, staged, overwrite: true);
            if (ArcIntegrity.Sha256File(staged) != sha) { File.Delete(staged); throw new IOException("Copy verification failed; nothing more was changed."); }
            File.Move(staged, target, overwrite: true);
            Log.Write($"Put back: {FileWords(Path.GetFileName(target))}.");
            Log.Detail($"Restored {target} from {backup} (SHA-256 {sha[..16]}…).");
        }
        _buildStatus = "Original restored";
        var mods = InstalledMods();
        foreach (var r in restores) mods.Remove(Path.GetFileName(r.Target));
        if (File.Exists(InstalledModsPath)) File.WriteAllLines(InstalledModsPath, mods.Select(kv => $"{kv.Key}|{kv.Value.Sha}|{kv.Value.Title}"));
        if (!_assumeYes) MessageBox.Show(this, "Done. Your game is back to normal.", "Restore original game");
    }

    // ------------------------------------------------------------------ misc commands

    private void SetOrtho(bool on) { _viewport.Orthographic = on; SyncChecks(); }
    private void SetWire(bool on) { _viewport.Wireframe = on; SyncChecks(); _viewport.Invalidate(); }
    private void SetSnap(float s) { _viewport.GridSnap = s; SyncChecks(); }

    private void ToggleKind(EntityKind k)
    {
        if (!_hiddenKinds.Remove(k)) _hiddenKinds.Add(k);
        RebuildTree();
        SyncChecks();
        _viewport.Invalidate();
    }

    private ToolStripMenuItem LightingMenu()
    {
        var m = new ToolStripMenuItem("&Lighting");
        void Set(bool game, float bright)
        {
            _viewport.GameLighting = _settings.GameLighting = game;
            _viewport.Brightness = _settings.Brightness = Math.Clamp(bright, 0.5f, 3f);
            _settings.Save(); SyncChecks(); _viewport.Invalidate();
        }
        m.DropDownItems.AddRange(
        [
            Item("lgame", "&Game Shadows (as in the game)", () => Set(true, _viewport.Brightness)),
            Item("leven", "&Even Lighting (easier to see dark places)", () => Set(false, _viewport.Brightness)),
            new ToolStripSeparator(),
            Item("lbright", "&Brighter", () => Set(_viewport.GameLighting, _viewport.Brightness + 0.25f)),
            Item("ldark", "&Darker", () => Set(_viewport.GameLighting, _viewport.Brightness - 0.25f)),
            Item("lreset", "&Normal Brightness", () => Set(_viewport.GameLighting, 1f)),
            new ToolStripSeparator(),
            Item("lsee", "&See Inside from Outside (hide the back of walls)", () => { _viewport.SeeThroughWalls = _settings.SeeThroughWalls = !_viewport.SeeThroughWalls; _settings.Save(); SyncChecks(); _viewport.Invalidate(); }),
        ]);
        return m;
    }

    private void SyncChecks()
    {
        _items["helpers"].Checked = _settings.ShowHelpers;
        _items["advanced"].Checked = _settings.AdvancedMode;
        _items["keepground"].Checked = _settings.KeepOnGround; _items["lsee"].Checked = _viewport.SeeThroughWalls; _items["lgame"].Checked = _viewport.GameLighting; _items["leven"].Checked = !_viewport.GameLighting;
        foreach (var sp in new[] { 100, 150, 250, 400 }) _items["fsp" + sp].Checked = _formationSpacing == sp;
        _items["persp"].Checked = !_viewport.Orthographic; _items["ortho"].Checked = _viewport.Orthographic;
        _items["solid"].Checked = !_viewport.Wireframe && !_viewport.Textured; _items["textured"].Checked = !_viewport.Wireframe && _viewport.Textured; _items["wire"].Checked = _viewport.Wireframe;
        _items["geo"].Checked = _viewport.ShowGeometry; _items["dirs"].Checked = _viewport.ShowDirections; _items["posenat"].Checked = _viewport.PoseMotion is not null; _items["collision"].Checked = _viewport.ShowCollision; _items["density"].Checked = _viewport.ShowDensity; _items["triggers"].Checked = _viewport.ShowTriggerAreas; _items["originals"].Checked = _viewport.ShowOriginals; _items["navmesh"].Checked = _viewport.ShowNavMesh; _items["units"].Checked = _viewport.ShowUnitModels;
        _items["tmove"].Checked = _viewport.Mode == GizmoMode.Translate; _items["trot"].Checked = _viewport.Mode == GizmoMode.Rotate;
        _items["snap0"].Checked = _viewport.GridSnap == 0; _items["snap10"].Checked = _viewport.GridSnap == 10;
        _items["snap50"].Checked = _viewport.GridSnap == 50; _items["snap100"].Checked = _viewport.GridSnap == 100;
        _items["rsnap"].Checked = _viewport.RotationSnapDegrees > 0;
        _items["showEnemy"].Checked = !_hiddenKinds.Contains(EntityKind.Enemy);
        _items["showItem"].Checked = !_hiddenKinds.Contains(EntityKind.Item);
        _items["showObject"].Checked = !_hiddenKinds.Contains(EntityKind.Object);
        _items["wleft"].Checked = !_hSplitLeft.Panel1Collapsed; _items["wright"].Checked = !_hSplitRight.Panel2Collapsed;
        _items["wbottom"].Checked = !_vSplit.Panel2Collapsed;
    }

    private void UpdateCommandStates()
    {
        bool stage = _stage is not null;
        _items["undo"].Enabled = _commands.CanUndo;
        _items["undo"].Text = _commands.UndoText is { } u ? $"&Undo {u}" : "&Undo";
        _items["redo"].Enabled = _commands.CanRedo;
        _items["redo"].Text = _commands.RedoText is { } r ? $"&Redo {r}" : "&Redo";
        foreach (var k in new[] { "new", "save", "saveas", "validate", "validatemod", "build", "stageinfo", "reload", "verifyarc", "drop" })
            _items[k].Enabled = stage;
        _items["restore"].Enabled = _viewport.Selection.Any(e => e.IsModified);
        _items["drop"].Enabled = _viewport.Selection.Count > 0;
        _items["dup"].Enabled = _viewport.Selection.Any(StageDocument.CanDuplicate);
        _items["nospawn"].Enabled = _viewport.Selection.Any(e => e.SpawnsAtStart || e.References.Any());
        _items["changetype"].Enabled = _viewport.Selection.Count > 0;
        _items["install"].Enabled = _lastBuild is not null && _game is not null;
        _items["restoreorig"].Enabled = _game is not null;
    }

    private void UpdateStatus()
    {
        UpdateStartPanel();
        _stStage.Text = _stage is null ? "No map open" : $"{MapLabel(_stage.StageId)} · {new VariantItem(_variant)}";
        if (_viewport.Selection.Count == 0) _stSel.Text = "Nothing selected";
        else if (_viewport.Selection.Count > 1) _stSel.Text = $"{_viewport.Selection.Count} selected";
        else _stSel.Text = _settings.AdvancedMode ? $"{_viewport.Selection[0].DisplayName}  {Fmt(_viewport.Selection[0].Position)}" : FriendlyName(_viewport.Selection[0]) ?? _viewport.Selection[0].UnitClass;
        _stFps.Text = $"{_viewport.Fps:F0} fps · speed {_viewport.CameraSpeed:F0}";
        int mods = (_stage?.Entities.Count(e => e.IsModified) ?? 0) + (_stage?.SpawnGroups.Count(g => g.IsModified) ?? 0) + (_stage?.TriggerAreas.Count(a => a.IsModified) ?? 0) + (_stage?.KillTriggers.Count(k => k.IsModified) ?? 0) + (_stage?.PlayerStarts?.Starts.Count(s => s.IsModified) ?? 0);
        _stDirty.Text = HasUnsavedChanges ? $"Not saved ({mods} changed)" : mods > 0 ? $"Saved ({mods} changed)" : "No changes";
        _stBuild.Text = _buildStatus;
    }

    private void UpdateTitle()
    {
        string proj = _projectPath is null ? "(unsaved project)" : Path.GetFileName(_projectPath);
        string where = _stage is null ? "" : StageCatalog.Mercenaries.FirstOrDefault(m => m.Id == _stage.StageId) is { } mm ? $"{_stage.StageId} {mm.Name}"
                     : StoryCatalog.Find(_stage.StageId) is { } sm ? $"{_stage.StageId} {sm.Group}: {StoryCatalog.Label(sm)}" : _stage.StageId;
        if (_workspace is not null) proj = $"Mod: {_workspace.Name}{(_workspaceDirty || HasUnsavedChanges ? " *" : "")}";
        Text = _stage is null ? (_workspace is null ? "Resident Evil 5 The World" : $"{proj} — Resident Evil 5 The World") : $"{proj}{(_workspace is null && HasUnsavedChanges ? " *" : "")} — {where} — Resident Evil 5 The World";
    }

    private void ShowStageInfo()
    {
        if (_stage is null) return;
        var s = _stage;
        string text = $"Stage {s.StageId}\nArchive: {s.ArchivePath}\nSHA-256: {s.ArchiveSha256}\nEntries: {s.Archive.Entries.Count}\n" +
                      $"Layout resources: {s.Layouts.Count}\nPlacements: {s.Entities.Count}\nSpawn references: {s.SpawnReferences.Count}\n" +
                      $"Variants: {string.Join(", ", s.Variants)}\n\nVariant meanings are not yet verified (merce = standard Mercenaries is likely; merceex, vsm and vss are presumed No Mercy and Versus modes).";
        MessageBox.Show(this, text, "Stage information");
    }

    private void ShowControls() => MessageBox.Show(this,
        "Wheel: zoom toward the mouse pointer    Double-click: fly to that spot\n" +
        "Arrow keys: move    Page Up / Page Down: up / down\n" +
        "Middle mouse drag: pan (grab the map)    Alt + left drag: orbit around the spot under the pointer\n" +
        "Right mouse + move: look around    Right mouse + W A S D: fly, Q/E: down/up, Shift: faster, wheel: speed\nLeft click: select    Ctrl + click: add/remove    Shift + drag: box select\n" +
        "W / E: move / rotate gizmo    F: focus selection    Home: whole stage    + / -: camera speed\nCtrl+Z / Ctrl+Y: undo / redo    Ctrl+G: drop to ground    Ctrl+R: restore original\n" +
        "Ctrl+Shift+T / F / R: top / front / side view    Ctrl+1–4: go to camera bookmark    Ctrl+Shift+1–4: save bookmark\n" +
        "Alt+L / Alt+C / Alt+G: arrange selection in a line / circle / grid    Ctrl+Shift+C: collision    Ctrl+Shift+N: navigation mesh",
        "Viewport controls");

    private void ShowAbout() => MessageBox.Show(this,
        $"Resident Evil 5 The World {EditorVersion}\nStandalone stage and encounter editor for Resident Evil 5 PC.\n\n" +
        "Reads game data from your own installation; never modifies it without confirmation.\nSee THIRD_PARTY_NOTICES.md for attributions.",
        "About");

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }
}

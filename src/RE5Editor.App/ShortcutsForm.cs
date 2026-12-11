namespace RE5Editor.App;

/// <summary>
/// Help → Keyboard Shortcuts: every menu command with its shortcut. Select a row and press the new key combination
/// to change it; a combination another command already uses, or one the 3D view needs, is refused. Changes are
/// stored in settings as overrides of the built-in defaults.
/// </summary>
internal sealed class ShortcutsForm : Form
{
    /// <summary>Keys the 3D view handles itself (camera movement, gizmo modes, focus); never given to a menu command.</summary>
    public static readonly HashSet<Keys> Reserved =
    [
        Keys.W, Keys.E, Keys.F, Keys.A, Keys.S, Keys.D, Keys.Home, Keys.PageUp, Keys.PageDown,
        Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.Escape, Keys.Oemplus, Keys.OemMinus, Keys.Add, Keys.Subtract,
    ];

    private readonly IReadOnlyDictionary<string, ToolStripMenuItem> _items;
    private readonly IReadOnlyDictionary<string, Keys> _defaults;
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, MultiSelect = false, HideSelection = false };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 4, 8, 4) };
    private readonly TextBox _filter = new() { PlaceholderText = "Search commands…", Width = 240 };
    private bool _capturing;

    /// <summary>Overrides after the dialog (command key → shortcut); only entries that differ from the default.</summary>
    public Dictionary<string, Keys> Overrides { get; } = [];

    public ShortcutsForm(IReadOnlyDictionary<string, ToolStripMenuItem> items, IReadOnlyDictionary<string, Keys> defaults)
    {
        _items = items; _defaults = defaults;
        Text = "Keyboard shortcuts";
        Width = 720; Height = 640; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; KeyPreview = true;
        _list.Columns.Add("Menu", 110); _list.Columns.Add("Command", 330); _list.Columns.Add("Shortcut", 200);
        var change = new Button { Text = "Change…", AutoSize = true };
        var clear = new Button { Text = "Remove", AutoSize = true };
        var reset = new Button { Text = "Reset", AutoSize = true };
        var resetAll = new Button { Text = "Reset all", AutoSize = true };
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };
        change.Click += (_, _) => StartCapture();
        clear.Click += (_, _) => { if (Selected() is { } k) Assign(k, Keys.None); };
        reset.Click += (_, _) => { if (Selected() is { } k) Assign(k, _defaults.GetValueOrDefault(k)); };
        resetAll.Click += (_, _) => { foreach (var k in _items.Keys) _items[k].ShortcutKeys = _defaults.GetValueOrDefault(k); Fill(); Say("All shortcuts reset to the defaults."); };
        _list.DoubleClick += (_, _) => StartCapture();
        _filter.TextChanged += (_, _) => Fill();
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(4) };
        top.Controls.AddRange([_filter, change, clear, reset, resetAll]);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
        bottom.Controls.Add(close);
        Controls.Add(_list); Controls.Add(_status); Controls.Add(top); Controls.Add(bottom);
        AcceptButton = close;
        Theme.Apply(this);
        Fill();
        Say("Select a command and press Change (or double-click), then press the new keys. Esc cancels.");
        FormClosing += (_, _) => Collect();
    }

    private void Fill()
    {
        string f = _filter.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var (key, mi) in _items.OrderBy(kv => Menu(kv.Value)).ThenBy(kv => kv.Value.Text))
        {
            string cmd = mi.Text.Replace("&", "");
            if (f.Length > 0 && !cmd.Contains(f, StringComparison.OrdinalIgnoreCase) && !Menu(mi).Contains(f, StringComparison.OrdinalIgnoreCase)) continue;
            string sc = mi.ShortcutKeys == Keys.None ? "" : Describe(mi.ShortcutKeys);
            if (mi.ShortcutKeys != _defaults.GetValueOrDefault(key)) sc += "  (changed)";
            _list.Items.Add(new ListViewItem([Menu(mi), cmd, sc]) { Tag = key });
        }
        _list.EndUpdate();
    }

    private static string Menu(ToolStripMenuItem mi)
    {
        var parts = new List<string>();
        for (var o = mi.OwnerItem; o is not null; o = o.OwnerItem) parts.Insert(0, o.Text?.Replace("&", "") ?? "");
        return string.Join(" › ", parts);
    }

    public static string Describe(Keys k) => new KeysConverter().ConvertToString(k) ?? k.ToString();

    private string? Selected() => _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as string : null;

    private void StartCapture()
    {
        if (Selected() is not { } k) { Say("Select a command first."); return; }
        _capturing = true;
        Say($"Press the new shortcut for “{_items[k].Text.Replace("&", "")}” (Esc cancels).");
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_capturing) return base.ProcessCmdKey(ref msg, keyData);
        var code = keyData & Keys.KeyCode;
        if (code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.None) return true; // wait for the real key
        _capturing = false;
        if (keyData == Keys.Escape) { Say("Cancelled."); return true; }
        if (Selected() is { } k) Assign(k, keyData);
        return true;
    }

    /// <summary>Checks a shortcut for a command; null when allowed, else the reason.</summary>
    public static string? Check(IReadOnlyDictionary<string, ToolStripMenuItem> items, string key, Keys keys)
    {
        if (keys == Keys.None) return null;
        if (Reserved.Contains(keys)) return $"{Describe(keys)} is used by the 3D view (camera or gizmo).";
        if (!ToolStripManager.IsValidShortcut(keys)) return $"{Describe(keys)} cannot be a menu shortcut (add Ctrl or Alt, or use a function key).";
        var clash = items.FirstOrDefault(kv => kv.Key != key && kv.Value.ShortcutKeys == keys);
        return clash.Value is null ? null : $"{Describe(keys)} is already used by “{clash.Value.Text.Replace("&", "")}”.";
    }

    private void Assign(string key, Keys keys)
    {
        if (Check(_items, key, keys) is { } why) { Say(why); return; }
        _items[key].ShortcutKeys = keys;
        Fill();
        foreach (ListViewItem it in _list.Items) if (Equals(it.Tag, key)) { it.Selected = true; it.EnsureVisible(); }
        Say(keys == Keys.None ? "Shortcut removed." : $"Set to {Describe(keys)}.");
    }

    private void Collect()
    {
        Overrides.Clear();
        foreach (var (k, mi) in _items)
            if (mi.ShortcutKeys != _defaults.GetValueOrDefault(k)) Overrides[k] = mi.ShortcutKeys;
    }

    private void Say(string s) => _status.Text = s;
}

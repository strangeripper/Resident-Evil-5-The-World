using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;

namespace RE5Editor.App;

/// <summary>
/// Entities → Type Browser (Ctrl+T): every unit type in the current variant with counts. Selecting a row selects
/// every placement of that type in the 3D view; double-click also frames them. Modeless; refreshes on demand.
/// </summary>
internal sealed class TypeBrowserForm : Form
{
    private readonly Func<StageDocument?> _stage;
    private readonly Func<string> _variant;
    private readonly Action<IReadOnlyList<PlacedEntity>, bool> _select;
    private readonly ListView _list = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false };
    private readonly TextBox _filter = new() { PlaceholderText = "Filter types…", Width = 200 };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(6, 4, 0, 0) };

    public TypeBrowserForm(Func<StageDocument?> stage, Func<string> variant, Action<IReadOnlyList<PlacedEntity>, bool> select)
    {
        _stage = stage; _variant = variant; _select = select;
        Text = "Type browser"; Width = 760; Height = 520; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        foreach (var (h, w) in new[] { ("Type", 90), ("Name", 170), ("Kind", 70), ("Placed", 60), ("At start", 65), ("In groups", 70), ("Bosses", 60), ("Changed", 65) })
            _list.Columns.Add(h, w);
        var refresh = new Button { Text = "Refresh", AutoSize = true };
        refresh.Click += (_, _) => Fill();
        _filter.TextChanged += (_, _) => Fill();
        _list.SelectedIndexChanged += (_, _) => Pick(false);
        _list.DoubleClick += (_, _) => Pick(true);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(4) };
        top.Controls.AddRange([_filter, refresh, new Label { Text = "Click: select all of a type · double-click: also frame them", AutoSize = true, Padding = new Padding(8, 7, 0, 0), ForeColor = Theme.TextDim }]);
        Controls.Add(_list); Controls.Add(_status); Controls.Add(top);
        Theme.Apply(this);
        Activated += (_, _) => Fill();
        Fill();
    }

    public void Fill()
    {
        var st = _stage();
        string sel = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Text : "";
        _list.BeginUpdate();
        _list.Items.Clear();
        if (st is not null)
        {
            string f = _filter.Text.Trim();
            foreach (var e in TypeCatalog.Build(st, _variant()))
            {
                if (f.Length > 0 && !e.UnitClass.Contains(f, StringComparison.OrdinalIgnoreCase) && !(e.Name ?? "").Contains(f, StringComparison.OrdinalIgnoreCase)
                    && !e.Kind.ToString().Contains(f, StringComparison.OrdinalIgnoreCase)) continue;
                var it = new ListViewItem([e.UnitClass, e.Name ?? "", e.Kind.ToString(), N(e.Placed), N(e.AtStart), N(e.InGroups), N(e.Bosses), N(e.Modified)]) { Tag = e };
                if (e.UnitClass == sel) it.Selected = true;
                _list.Items.Add(it);
            }
            _status.Text = $"{st.StageId} · {_variant()}: {_list.Items.Count} types. Names are shown only for types identified in game tests.";
        }
        else _status.Text = "Open a stage first.";
        _list.EndUpdate();
    }

    private static string N(int v) => v == 0 ? "" : v.ToString();

    private void Pick(bool frame)
    {
        if (_stage() is not { } st || _list.SelectedItems.Count != 1 || _list.SelectedItems[0].Tag is not TypeCatalog.Entry e) return;
        var ents = st.Entities.Where(x => x.Variant == _variant() && x.UnitClass == e.UnitClass && x.Kind == e.Kind).ToList();
        _select(ents, frame);
    }
}

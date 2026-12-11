using System.Globalization;
using RE5Editor.Core.Analysis;

namespace RE5Editor.App;

/// <summary>
/// Read-only binary inspector for one archive resource: virtual hex rows, value interpretation at an offset and byte
/// search. Nothing here writes; edits still go through the typed editors and the command stack.
/// </summary>
internal sealed class HexInspectorForm : Form
{
    private readonly byte[] _data;
    private readonly ListView _rows = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, VirtualMode = true, Font = new Font("Consolas", 10) };
    private readonly ListView _values = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, Font = new Font("Consolas", 10) };
    private readonly NumericUpDown _offset = new() { Hexadecimal = true, Minimum = 0, Width = 110 };
    private readonly TextBox _search = new() { Width = 220, PlaceholderText = "4C 4D 54  or  \"text\"" };
    private readonly Label _status = new() { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };

    public HexInspectorForm(string path, string typeName, byte[] data)
    {
        _data = data;
        Text = $"Binary inspector — {path} ({typeName}, {data.Length:N0} bytes, read-only)";
        Width = 1320; Height = 760; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        _offset.Maximum = Math.Max(0, data.Length - 1);
        _rows.Columns.Add("Offset", 100); _rows.Columns.Add("Hex", 470); _rows.Columns.Add("ASCII", 170);
        _values.Columns.Add("Type", 110); _values.Columns.Add("Value", 300);
        _rows.VirtualListSize = HexDump.RowCount(data.Length);
        _rows.RetrieveVirtualItem += (_, e) =>
        {
            var (o, h, a) = HexDump.Row(_data, e.ItemIndex);
            e.Item = new ListViewItem([o, h, a]);
        };
        _rows.SelectedIndexChanged += (_, _) =>
        {
            if (_rows.SelectedIndices.Count > 0) _offset.Value = Math.Min(_offset.Maximum, _rows.SelectedIndices[0] * HexDump.RowBytes);
        };
        _offset.ValueChanged += (_, _) => ShowValues();

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(4) };
        var find = new Button { Text = "Find next", AutoSize = true };
        find.Click += (_, _) => FindNext();
        _search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { FindNext(); e.SuppressKeyPress = true; } };
        top.Controls.AddRange([new Label { Text = "Offset (hex)", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _offset,
                               new Label { Text = "Find", AutoSize = true, Padding = new Padding(12, 6, 0, 0) }, _search, find, _status]);
        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 780 };
        split.Panel1.Controls.Add(_rows);
        split.Panel2.Controls.Add(_values);
        Controls.Add(split);
        Controls.Add(top);
        Theme.Apply(this);
        ShowValues();
    }

    private void ShowValues()
    {
        int off = (int)_offset.Value;
        _values.BeginUpdate();
        _values.Items.Clear();
        foreach (var (t, v) in HexDump.Interpret(_data, off)) _values.Items.Add(new ListViewItem([t, v]));
        _values.EndUpdate();
        _status.Text = $"0x{off:X} = {off.ToString("N0", CultureInfo.InvariantCulture)}";
    }

    private void FindNext()
    {
        if (HexDump.ParsePattern(_search.Text) is not { } p) { _status.Text = "Pattern: hex bytes (4C 4D 54) or \"text\"."; return; }
        int at = HexDump.Find(_data, p, (int)_offset.Value + 1);
        if (at < 0) { _status.Text = "Not found."; return; }
        _offset.Value = at;
        int row = at / HexDump.RowBytes;
        _rows.SelectedIndices.Clear();
        _rows.SelectedIndices.Add(row);
        _rows.EnsureVisible(row);
        _offset.Value = at;
    }
}

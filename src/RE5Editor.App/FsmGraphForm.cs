using System.Drawing.Drawing2D;
using RE5Editor.Core.Stage;

namespace RE5Editor.App;

/// <summary>
/// Node graph of the stage's AI state machines (Tools → Trigger Graph): states as boxes with their actions,
/// transitions as arrows labelled with their conditions. Kill-count conditions (orange) can be edited by clicking
/// them; everything else is read-only.
/// </summary>
internal sealed class FsmGraphForm : Form
{
    private readonly StageDocument _stage;
    private readonly string _variant;
    private readonly Func<KillTrigger, int, bool> _setKills;
    private readonly ComboBox _pick = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly GraphPanel _panel = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Label _hint = new() { AutoSize = true, Padding = new Padding(10, 6, 0, 0) };
    private List<LayoutResource> _fsms = [];
    private FsmGraph? _graph;
    private readonly List<(RectangleF Box, KillTrigger Kill)> _killLabels = [];

    private const int BoxW = 210, ActionH = 16, HeadH = 24;

    public FsmGraphForm(StageDocument stage, string variant, Func<KillTrigger, int, bool> setKills, string? select = null)
    {
        _stage = stage; _variant = variant; _setKills = setKills;
        Text = $"Trigger graph — {stage.StageId} {variant}";
        Width = 1100; Height = 820; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        _fsms = stage.Fsms.Where(f => f.Entry.Path.Contains($@"\{variant}\", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var f in _fsms) _pick.Items.Add(f.Document.Root.GetString("mFSMName") ?? f.Entry.Path);
        _pick.SelectedIndexChanged += (_, _) => ShowFsm(_pick.SelectedIndex);
        _hint.Text = "Orange labels are kill counts: click one to change it. Other conditions are read-only.";
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(4) };
        top.Controls.AddRange([new Label { Text = "State machine", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _pick, _hint]);
        Controls.Add(_panel);
        Controls.Add(top);
        _panel.Paint += (_, e) => Draw(e.Graphics);
        _panel.MouseClick += OnClick;
        _panel.MouseMove += (_, e) => _panel.Cursor = HitKill(e.Location) is null ? Cursors.Default : Cursors.Hand;
        Theme.Apply(this);
        _panel.BackColor = Color.FromArgb(28, 28, 30);
        if (_fsms.Count > 0)
        {
            int idx = select is null ? -1 : _pick.Items.IndexOf(select);
            _pick.SelectedIndex = idx >= 0 ? idx : 0;
        }
    }

    private void ShowFsm(int i)
    {
        _graph = i >= 0 && i < _fsms.Count ? FsmGraph.Build(_fsms[i], _stage.KillTriggers) : null;
        if (_graph is not null)
        {
            int maxX = _graph.States.Max(s => s.X) + BoxW + 420, maxY = _graph.States.Max(s => s.Y + NodeHeight(s)) + 120;
            _panel.AutoScrollMinSize = new Size(maxX, maxY);
        }
        _panel.Invalidate();
    }

    private static int NodeHeight(FsmGraph.State s) => HeadH + Math.Max(1, s.Actions.Count) * ActionH + 6;

    private Rectangle Box(FsmGraph.State s) => new(s.X + 40, s.Y + 30, BoxW, NodeHeight(s));

    private void Draw(Graphics g)
    {
        _killLabels.Clear();
        if (_graph is null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(_panel.AutoScrollPosition.X, _panel.AutoScrollPosition.Y);
        using var font = new Font("Segoe UI", 9f);
        using var bold = new Font("Segoe UI Semibold", 9.5f);
        var boxes = _graph.States.ToDictionary(s => s.Name, Box);
        // Transitions: downward ones straight, upward (loops back) as curves on the right.
        int back = 0;
        foreach (var t in _graph.Transitions)
        {
            if (!boxes.TryGetValue(t.From, out var a) || !boxes.TryGetValue(t.To, out var b)) continue;
            var col = t.Kill is not null ? Color.FromArgb(255, 150, 50) : Color.FromArgb(150, 170, 200);
            using var pen = new Pen(col, 1.6f) { CustomEndCap = new AdjustableArrowCap(4, 5) };
            PointF labelAt;
            if (b.Top > a.Bottom)
            {
                var p0 = new PointF(a.Left + a.Width / 2f, a.Bottom); var p1 = new PointF(b.Left + b.Width / 2f, b.Top);
                if (Math.Abs(a.Left - b.Left) < 4) { p0.X -= 30; p1.X -= 30; }
                g.DrawLine(pen, p0, p1);
                labelAt = new PointF((p0.X + p1.X) / 2 - 110, (p0.Y + p1.Y) / 2 - 8);
            }
            else
            {
                float off = 40 + 26 * back++;
                var p0 = new PointF(a.Right, a.Top + a.Height / 2f); var p1 = new PointF(b.Right, b.Top + b.Height / 2f);
                g.DrawBezier(pen, p0, new PointF(p0.X + off, p0.Y), new PointF(p1.X + off, p1.Y), p1);
                labelAt = new PointF(Math.Max(p0.X, p1.X) + off * 0.75f + 4, (p0.Y + p1.Y) / 2 - 8);
            }
            string text = t.Condition;
            var size = g.MeasureString(text, font);
            var rect = new RectangleF(labelAt, size);
            using (var bg = new SolidBrush(Color.FromArgb(220, 28, 28, 30))) g.FillRectangle(bg, rect);
            using (var tb = new SolidBrush(col)) g.DrawString(text, t.Kill is not null ? bold : font, tb, labelAt);
            if (t.Kill is not null) _killLabels.Add((rect, t.Kill));
        }
        foreach (var s in _graph.States)
        {
            var r = boxes[s.Name];
            using var fill = new SolidBrush(s.IsInitial ? Color.FromArgb(40, 70, 110) : Color.FromArgb(50, 50, 56));
            using var border = new Pen(s.Actions.Any(a => a.Name is "EnemySet" or "EnemyAdd") ? Color.FromArgb(220, 90, 70) : Color.FromArgb(110, 110, 120), 1.5f);
            g.FillRectangle(fill, r); g.DrawRectangle(border, r);
            g.DrawString(s.Name + (s.IsInitial ? "  (start)" : ""), bold, Brushes.White, r.Left + 6, r.Top + 4);
            int y = r.Top + HeadH;
            foreach (var a in s.Actions)
            {
                g.DrawString($"{a.Name}{(a.Param.Length > 0 ? "  " + a.Param : "")}", font, Brushes.Gainsboro, r.Left + 10, y);
                y += ActionH;
            }
            if (s.Actions.Count == 0) g.DrawString("(no actions)", font, Brushes.Gray, r.Left + 10, y);
        }
    }

    private KillTrigger? HitKill(Point p)
    {
        var q = new PointF(p.X - _panel.AutoScrollPosition.X, p.Y - _panel.AutoScrollPosition.Y);
        return _killLabels.FirstOrDefault(k => k.Box.Contains(q)).Kill;
    }

    private void OnClick(object? sender, MouseEventArgs e)
    {
        if (HitKill(e.Location) is not { } k) return;
        string? input = Prompt($"{k.FsmName}: {k.ToState} happens after how many kills? (was {k.OriginalKills} in the game)", k.Kills.ToString());
        if (input is null) return;
        if (!int.TryParse(input.Trim(), out int v)) { MessageBox.Show(this, "Enter a whole number.", "Resident Evil 5 The World"); return; }
        if (_setKills(k, v)) ShowFsm(_pick.SelectedIndex);
    }

    private string? Prompt(string question, string value)
    {
        using var f = new Form { Text = "Kills needed", Width = 460, Height = 160, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var lbl = new Label { Text = question, Left = 12, Top = 12, Width = 420, Height = 34 };
        var box = new TextBox { Text = value, Left = 12, Top = 50, Width = 120 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 260, Top = 76, Width = 80 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 348, Top = 76, Width = 80 };
        f.Controls.AddRange([lbl, box, ok, cancel]);
        f.AcceptButton = ok; f.CancelButton = cancel;
        Theme.Apply(f);
        return f.ShowDialog(this) == DialogResult.OK ? box.Text : null;
    }

    private sealed class GraphPanel : Panel
    {
        public GraphPanel() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
    }
}

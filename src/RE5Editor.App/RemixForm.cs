using RE5Editor.Core.Editing;

namespace RE5Editor.App;

/// <summary>Tools → Remix Encounter: options for the seeded <see cref="EncounterGenerator"/>.</summary>
internal sealed class RemixForm : Form
{
    private readonly NumericUpDown _seed = new() { Minimum = 0, Maximum = int.MaxValue, Width = 120 };
    private readonly NumericUpDown _swap = new() { Minimum = 0, Maximum = 100, Value = 50, Width = 70 };
    private readonly NumericUpDown _move = new() { Minimum = 0, Maximum = 5000, Increment = 100, Value = 0, Width = 70 };
    private readonly NumericUpDown _boss = new() { Minimum = 0, Maximum = 90, Value = 0, Width = 70 };
    private readonly NumericUpDown _extra = new() { Minimum = 0, Maximum = 200, Increment = 25, Value = 0, Width = 70 };
    private readonly NumericUpDown _startBosses = new() { Minimum = 0, Maximum = 6, Value = 0, Width = 70 };
    private readonly NumericUpDown _keep = new() { Minimum = 1, Maximum = 4, Increment = 0.5m, DecimalPlaces = 1, Value = 1, Width = 70 };
    private readonly CheckBox _bosses = new() { Text = "Also change bosses (type and position)", AutoSize = true };

    /// <param name="modeName">Plain name of the mode being remixed, e.g. "Reunion (mercedc)".</param>
    public RemixForm(string modeName)
    {
        Text = $"Remix encounter — {modeName}";
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _seed.Value = Random.Shared.Next(1, 1_000_000);
        var dice = new Button { Text = "New seed", AutoSize = true };
        dice.Click += (_, _) => _seed.Value = Random.Shared.Next(1, 1_000_000);
        var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Padding = new Padding(12), Dock = DockStyle.Fill };
        void Row(string label, Control c, Control? extra = null, string? help = null)
        {
            var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 8, 0) };
            grid.Controls.Add(l); grid.Controls.Add(c); grid.Controls.Add(extra ?? new Label { Text = help ?? "", AutoSize = true, ForeColor = Theme.TextDim, Padding = new Padding(4, 6, 0, 0) });
        }
        // One-click starting points for people new to modding; every value can still be changed below.
        var quick = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 0, 0, 8) };
        quick.Controls.Add(new Label { Text = "Quick start:", AutoSize = true, Padding = new Padding(0, 7, 6, 0) });
        void Quick(string text, string tip, int swap, int move, int boss, int extra, int startBosses, decimal keep, bool bosses)
        {
            var b = new Button { Text = text, AutoSize = true };
            new ToolTip().SetToolTip(b, tip);
            b.Click += (_, _) =>
            {
                _swap.Value = swap; _move.Value = move; _boss.Value = boss; _extra.Value = extra;
                _startBosses.Value = startBosses; _keep.Value = keep; _bosses.Checked = bosses;
            };
            quick.Controls.Add(b);
        }
        Quick("Light shuffle", "Some enemies change type and move a little. Feels like the normal map with a twist.", 30, 400, 0, 0, 0, 1, false);
        Quick("Randomizer", "Most enemies change type and place, boss timing varies, a few more enemies.", 60, 800, 30, 25, 0, 1.5m, false);
        Quick("Chaos", "Twice the enemies, two bosses from the start, many more at once. Hard!", 50, 600, 0, 100, 2, 2, false);
        Quick("Reset", "Back to no changes.", 0, 0, 0, 0, 0, 1, false);
        grid.Controls.Add(quick); grid.SetColumnSpan(quick, 3);
        Row("Seed", _seed, dice);
        Row("Change enemy types (%)", _swap, help: "picks from the types already on this map");
        Row("Move enemies up to (units)", _move, help: "stays on walkable ground; 0 = don't move");
        Row("Vary boss timing (± %)", _boss, help: "kills needed for each boss; 0 = unchanged");
        Row("Extra enemies (%)", _extra, help: "copies of enemies near the originals; 100 = twice as many");
        Row("Bosses at the start", _startBosses, help: "copies of this map's boss, out from the first second");
        Row("Max enemies at once (×)", _keep, help: "for every spawn group, up to 40");
        grid.Controls.Add(_bosses); grid.SetColumnSpan(_bosses, 3);
        var note = new Label { Text = "Same seed and settings always give the same result. The whole remix is one undo step.", AutoSize = true, ForeColor = Theme.TextDim, Padding = new Padding(0, 8, 0, 8) };
        grid.Controls.Add(note); grid.SetColumnSpan(note, 3);
        var ok = new Button { Text = "Remix", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, ok]);
        grid.Controls.Add(buttons); grid.SetColumnSpan(buttons, 3);
        Controls.Add(grid);
        AcceptButton = ok; CancelButton = cancel;
        Theme.Apply(this);
    }

    public EncounterGenerator Generator(string variant) => new()
    {
        Seed = (int)_seed.Value, Variant = variant, SwapChance = (double)_swap.Value / 100,
        MoveRadius = (float)_move.Value, BossTimingSpread = (double)_boss.Value / 100, IncludeBosses = _bosses.Checked,
        ExtraEnemies = (double)_extra.Value / 100, BossesAtStart = (int)_startBosses.Value, MaxAtOnceFactor = (double)_keep.Value,
    };
}

namespace RE5Editor.App;

/// <summary>Dark charcoal editor theme with flat, sharp-edged controls.</summary>
internal static class Theme
{
    public static readonly Color Back = Color.FromArgb(37, 37, 38);
    public static readonly Color Panel = Color.FromArgb(45, 45, 48);
    public static readonly Color Field = Color.FromArgb(30, 30, 30);
    public static readonly Color Border = Color.FromArgb(63, 63, 70);
    public static readonly Color Text = Color.FromArgb(220, 220, 220);
    public static readonly Color TextDim = Color.FromArgb(150, 150, 150);
    public static readonly Color Accent = Color.FromArgb(0, 122, 204);
    public static readonly Color Selection = Color.FromArgb(51, 83, 120);
    public static readonly Font UiFont = new("Segoe UI", 9f);
    public static readonly Font MonoFont = new("Consolas", 9f);

    /// <summary>The app's icon (built into the .exe from app.ico), shown on every window.</summary>
    public static Icon? AppIcon { get; set; } = LoadIcon();

    private static Icon? LoadIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { return null; }
    }

    public static void Apply(Control root)
    {
        if (root is Form f && AppIcon is not null) f.Icon = AppIcon;
        Style(root);
        foreach (Control c in root.Controls) Apply(c);
    }

    private static void Style(Control c)
    {
        c.ForeColor = Text;
        switch (c)
        {
            case TextBox or RichTextBox or ListBox or NumericUpDown or ComboBox:
                c.BackColor = Field;
                if (c is TextBox t) t.BorderStyle = BorderStyle.FixedSingle;
                if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
                break;
            case TreeView tv:
                tv.BackColor = Field; tv.BorderStyle = BorderStyle.None; tv.LineColor = Border;
                break;
            case ListView lv:
                lv.BackColor = Field; lv.BorderStyle = BorderStyle.None;
                break;
            case DataGridView g:
                g.BackgroundColor = Field; g.GridColor = Border; g.BorderStyle = BorderStyle.None;
                g.DefaultCellStyle.BackColor = Field; g.DefaultCellStyle.ForeColor = Text;
                g.DefaultCellStyle.SelectionBackColor = Selection; g.DefaultCellStyle.SelectionForeColor = Text;
                g.ColumnHeadersDefaultCellStyle.BackColor = Panel; g.ColumnHeadersDefaultCellStyle.ForeColor = TextDim;
                g.EnableHeadersVisualStyles = false; g.RowHeadersVisible = false;
                g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                break;
            case Button b:
                b.FlatStyle = FlatStyle.Flat; b.BackColor = Panel; b.FlatAppearance.BorderColor = Border;
                break;
            case MenuStrip or ToolStrip or StatusStrip:
                c.BackColor = Panel;
                ((ToolStrip)c).Renderer = new ToolStripProfessionalRenderer(new DarkColors());
                break;
            case TabControl:
                c.BackColor = Back;
                break;
            case SplitContainer s:
                s.BackColor = Border;
                s.Panel1.BackColor = Back; s.Panel2.BackColor = Back;
                break;
            default:
                c.BackColor = Back;
                break;
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Selection;
        public override Color MenuItemBorder => Accent;
        public override Color MenuBorder => Border;
        public override Color MenuItemSelectedGradientBegin => Selection;
        public override Color MenuItemSelectedGradientEnd => Selection;
        public override Color MenuItemPressedGradientBegin => Panel;
        public override Color MenuItemPressedGradientEnd => Panel;
        public override Color ToolStripDropDownBackground => Panel;
        public override Color ImageMarginGradientBegin => Panel;
        public override Color ImageMarginGradientMiddle => Panel;
        public override Color ImageMarginGradientEnd => Panel;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Border;
        public override Color ToolStripBorder => Border;
        public override Color ToolStripGradientBegin => Panel;
        public override Color ToolStripGradientMiddle => Panel;
        public override Color ToolStripGradientEnd => Panel;
        public override Color StatusStripGradientBegin => Panel;
        public override Color StatusStripGradientEnd => Panel;
        public override Color ButtonSelectedHighlight => Selection;
        public override Color ButtonSelectedGradientBegin => Selection;
        public override Color ButtonSelectedGradientEnd => Selection;
        public override Color ButtonCheckedGradientBegin => Accent;
        public override Color ButtonCheckedGradientEnd => Accent;
        public override Color CheckBackground => Accent;
        public override Color CheckSelectedBackground => Accent;
    }

    /// <summary>Owner-draws tab headers so the dark theme covers them.</summary>
    public static void DarkTabs(TabControl tabs)
    {
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.DrawItem += (_, e) =>
        {
            var page = tabs.TabPages[e.Index];
            bool sel = e.Index == tabs.SelectedIndex;
            using var b = new SolidBrush(sel ? Back : Panel);
            e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, page.Text, UiFont, e.Bounds, sel ? Text : TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (sel) using (var p = new Pen(Accent, 2)) e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        };
    }
}

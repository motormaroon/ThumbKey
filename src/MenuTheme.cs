using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ThumbKey {
internal static class MenuTheme {
    static readonly Font MenuFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
    internal static bool IsSystemLight() {
        try {
            using(var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k != null && k.GetValue("SystemUsesLightTheme") is int && (int)k.GetValue("SystemUsesLightTheme") != 0;
        } catch { return false; }
    }
    internal static void Apply(ContextMenuStrip menu, int choice) {
        bool light = choice == 1 || (choice == 0 && IsSystemLight());
        var renderer = SystemInformation.HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() : new MenuRenderer(light);
        ApplyLayout(menu, renderer);
    }
    internal static void ApplyDialog(Form form, int choice) {
        if(SystemInformation.HighContrast) return;
        bool light = choice == 1;
        if(choice == 0) {
            try {
                using(var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    light = k != null && k.GetValue("AppsUseLightTheme") is int && (int)k.GetValue("AppsUseLightTheme") != 0;
            } catch { light = true; }
        }
        form.BackColor = light ? Color.White : Color.FromArgb(20,24,30);
        form.ForeColor = light ? Color.Black : Color.White;
    }
    static void ApplyLayout(ToolStrip strip, ToolStripRenderer renderer) {
        strip.Renderer = renderer;
        strip.Font = MenuFont;
        strip.Padding = new Padding(2, 6, 2, 6);
        foreach(ToolStripItem item in strip.Items) {
            if(item is ToolStripSeparator) {
                item.Margin = new Padding(0, 4, 0, 4);
                continue;
            }
            item.Padding = new Padding(6, 5, 12, 5);
            var parent = item as ToolStripMenuItem;
            if(parent != null && parent.HasDropDownItems) ApplyLayout(parent.DropDown, renderer);
        }
    }
    sealed class MenuRenderer : ToolStripProfessionalRenderer {
        readonly bool light;
        internal MenuRenderer(bool light) : base(new Colors(light)) { this.light = light; RoundedEdges = false; }
        Color Fore { get { return light ? Color.FromArgb(23, 39, 43) : Color.FromArgb(237, 248, 247); } }
        Color Accent { get { return light ? Color.FromArgb(0, 102, 89) : Color.FromArgb(114, 230, 207); } }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            e.TextColor = e.Item.Enabled ? Fore : Accent;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
            e.ArrowColor = Accent;
            base.OnRenderArrow(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
            TextRenderer.DrawText(e.Graphics, "\u2713", e.Item.Font, e.ImageRectangle, Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
    sealed class Colors : ProfessionalColorTable {
        readonly Color back, line, hover;
        internal Colors(bool light) {
            UseSystemColors = false;
            back = light ? Color.FromArgb(250, 253, 252) : Color.FromArgb(20, 30, 34);
            line = light ? Color.FromArgb(190, 212, 207) : Color.FromArgb(69, 91, 95);
            hover = light ? Color.FromArgb(218, 242, 236) : Color.FromArgb(28, 69, 66);
        }
        public override Color ToolStripDropDownBackground { get { return back; } }
        public override Color ImageMarginGradientBegin { get { return back; } }
        public override Color ImageMarginGradientMiddle { get { return back; } }
        public override Color ImageMarginGradientEnd { get { return back; } }
        public override Color MenuBorder { get { return line; } }
        public override Color MenuItemBorder { get { return hover; } }
        public override Color MenuItemSelected { get { return hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return hover; } }
        public override Color MenuItemPressedGradientBegin { get { return hover; } }
        public override Color MenuItemPressedGradientMiddle { get { return hover; } }
        public override Color MenuItemPressedGradientEnd { get { return hover; } }
        public override Color SeparatorDark { get { return line; } }
        public override Color SeparatorLight { get { return back; } }
        public override Color CheckBackground { get { return back; } }
        public override Color CheckSelectedBackground { get { return hover; } }
        public override Color CheckPressedBackground { get { return hover; } }
    }
}
}

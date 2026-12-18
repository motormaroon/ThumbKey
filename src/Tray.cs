using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ThumbKey {
internal sealed class Tray : ApplicationContext {
    readonly Controller controller;
    readonly NotifyIcon icon;
    Icon statusPicture;
    int displayedKey = -1;
    readonly ContextMenuStrip quick = new ContextMenuStrip();
    readonly ContextMenuStrip full = new ContextMenuStrip();
    readonly Timer timer = new Timer();
    readonly ToolStripMenuItem quickEnabled = new ToolStripMenuItem("Enabled");
    readonly ToolStripMenuItem fullEnabled = new ToolStripMenuItem("Enabled");
    readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
    readonly ToolStripMenuItem quickStatus = new ToolStripMenuItem { Enabled = false };
    readonly ToolStripMenuItem quickShortcut = new ToolStripMenuItem { Enabled = false };
    readonly ToolStripMenuItem shortcut = new ToolStripMenuItem();
    readonly ToolStripMenuItem startup = new ToolStripMenuItem("Start with Windows");
    readonly ToolStripMenuItem[] themes = new ToolStripMenuItem[3];
    int theme;
    bool closed;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    internal Tray(Controller controller) {
        this.controller = controller;
        using(var k = Registry.CurrentUser.OpenSubKey(Controller.Config))
            if(k != null && k.GetValue("Theme") is int) theme = Math.Max(0, Math.Min(2, (int)k.GetValue("Theme")));
        quickEnabled.Click += Toggle;
        fullEnabled.Click += Toggle;
        quick.Items.Add(quickStatus);
        quick.Items.Add(quickShortcut);
        quick.Items.Add(new ToolStripSeparator());
        quick.Items.Add(quickEnabled);
        quick.Items.Add("Reconnect", null, delegate { controller.Reconnect(); });
        quick.Items.Add("Settings", null, delegate { full.Show(Cursor.Position); });
        full.Items.Add(status);
        full.Items.Add(new ToolStripSeparator());
        full.Items.Add(fullEnabled);
        full.Items.Add("Reconnect", null, delegate { controller.Reconnect(); });
        full.Items.Add(shortcut);
        shortcut.Click += delegate {
            using(var dialog = new ShortcutDialog(controller.Shortcut, theme))
                if(dialog.ShowDialog() == DialogResult.OK) controller.Shortcut = dialog.Selected;
            RefreshState();
        };
        full.Items.Add(new ToolStripSeparator());
        full.Items.Add(startup);
        startup.Click += delegate {
            try {
                using(var k = Registry.CurrentUser.CreateSubKey(RunKey)) {
                    if(startup.Checked) k.DeleteValue("ThumbKey", false);
                    else k.SetValue("ThumbKey", StartupCommand, RegistryValueKind.String);
                }
            } catch(Exception e) { Error(e); }
            RefreshState(); RefreshStartup();
        };
        var appearance = new ToolStripMenuItem("Theme");
        string[] names = { "System", "Light", "Dark" };
        for(int i = 0; i < names.Length; i++) {
            int selected = i;
            themes[i] = new ToolStripMenuItem(names[i]);
            themes[i].Click += delegate {
                theme = selected;
                try { using(var k = Registry.CurrentUser.CreateSubKey(Controller.Config)) k.SetValue("Theme", theme, RegistryValueKind.DWord); }
                catch(Exception e) { Error(e); }
                ApplyTheme();
            };
            appearance.DropDownItems.Add(themes[i]);
        }
        full.Items.Add(appearance);
        full.Items.Add(new ToolStripSeparator());
        var update = new ToolStripMenuItem("Check for updates…");
        full.Items.Add(update);
        update.Click += async delegate {
            update.Enabled = false;
            try { await Updater.Check(theme); }
            finally { update.Enabled = true; }
        };
        full.Items.Add("About ThumbKey", null, delegate {
            using(var dialog = new AboutDialog(theme)) dialog.ShowDialog();
        });
        full.Items.Add("Exit", null, delegate { ExitThread(); });
        quick.Opening += delegate { RefreshState(); };
        full.Opening += delegate { RefreshState(); RefreshStartup(); };
        icon = new NotifyIcon { Text = "ThumbKey", ContextMenuStrip = full };
        icon.MouseClick += delegate(object sender, MouseEventArgs e) {
            if(e.Button == MouseButtons.Left) quick.Show(Cursor.Position);
        };
        ApplyTheme();
        RefreshState();
        icon.Visible = true;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        timer.Interval = 1000;
        timer.Tick += delegate { if(full.Visible || quick.Visible) RefreshState(); else RefreshTip(); };
        timer.Start();
    }
    static string StartupCommand { get { return "\"" + Application.ExecutablePath + "\" --startup"; } }
    static void Error(Exception e) {
        MessageBox.Show(e.Message, "ThumbKey", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    void Toggle(object sender, EventArgs e) { controller.Enabled = !controller.Enabled; RefreshState(); }
    void RefreshState() {
        RefreshTip();
        quickEnabled.Checked = fullEnabled.Checked = controller.Enabled;
        quickStatus.Text = CurrentStatus;
        int presses = controller.Presses;
        status.Text = quickStatus.Text + " · " + presses + (presses == 1 ? " press" : " presses");
        quickShortcut.Text = "Shortcut: " + FormatKeys(controller.Shortcut);
        shortcut.Text = "Change shortcut (" + FormatKeys(controller.Shortcut) + ")…";
    }
    void RefreshStartup() {
        try {
            using(var k = Registry.CurrentUser.OpenSubKey(RunKey))
                startup.Checked = k != null && string.Equals(k.GetValue("ThumbKey") as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
        } catch { startup.Checked = false; }
    }
    string CurrentStatus { get { return controller.Enabled ? controller.Status : "Paused"; } }
    void RefreshTip() {
        string current = CurrentStatus;
        UpdateStatusIcon(!controller.Enabled ? 0 : (current.StartsWith("M720 connected", StringComparison.Ordinal) || current == "M720 reconnected") ? 2 : 1);
        string tip = "ThumbKey: " + current;
        if(tip.Length > 63) tip = tip.Substring(0, 63);
        if(icon.Text != tip) icon.Text = tip;
    }
    void UpdateStatusIcon(int state) {
        var iconSize = SystemInformation.SmallIconSize;
        int s = Math.Max(16, Math.Min(iconSize.Width, iconSize.Height));
        bool highContrast = SystemInformation.HighContrast;
        bool light = !highContrast && MenuTheme.IsSystemLight();
        int key = (s << 4) | ((highContrast ? 1 : 0) << 3) | ((light ? 1 : 0) << 2) | (state & 3);
        if(displayedKey == key) return;
        using(var bitmap = RenderTrayIcon(s, state, light, highContrast)) {
            IntPtr handle = bitmap.GetHicon();
            try {
                using(var borrowed = Icon.FromHandle(handle)) {
                    var replacement = (Icon)borrowed.Clone();
                    icon.Icon = replacement;
                    if(statusPicture != null) statusPicture.Dispose();
                    statusPicture = replacement;
                    displayedKey = key;
                }
            } finally { DestroyIcon(handle); }
        }
    }
    static Bitmap RenderTrayIcon(int size, int state, bool light, bool highContrast) {
        Color bodyColor, accentColor;
        if(highContrast) {
            bodyColor = state == 0 ? SystemColors.GrayText : SystemColors.WindowText;
            accentColor = state == 0 ? SystemColors.GrayText : SystemColors.Highlight;
        } else if(light) {
            bodyColor = state == 0 ? Color.FromArgb(175, 58, 72, 88) : Color.FromArgb(255, 24, 37, 55);
            accentColor = state == 2 ? Color.FromArgb(255, 10, 166, 150)
                : state == 1 ? Color.FromArgb(255, 217, 130, 0) : Color.FromArgb(255, 134, 146, 158);
        } else {
            bodyColor = state == 0 ? Color.FromArgb(165, 208, 220, 230) : Color.FromArgb(255, 240, 246, 250);
            accentColor = state == 2 ? Color.FromArgb(255, 56, 224, 198)
                : state == 1 ? Color.FromArgb(255, 255, 196, 77) : Color.FromArgb(255, 142, 156, 168);
        }

        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using(var g = Graphics.FromImage(bitmap)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float sf = size;
            int splitW = size <= 22 ? 1 : 2;
            int wheelW = size <= 22 ? 3 : 4;
            int divH = size <= 22 ? 1 : 2;

            int margin = Math.Max(1, (int)Math.Round(sf * 0.06f));
            int my = margin;
            int mw = (int)Math.Round(sf * 0.60f);
            if((mw & 1) != (splitW & 1)) mw++;
            int mx = size - mw - margin;
            int mh = size - 2 * my;

            using(var mouse = CreateCapsule(mx, my, mw, mh))
            using(var bodyBrush = new SolidBrush(bodyColor))
                g.FillPath(bodyBrush, mouse);

            g.CompositingMode = CompositingMode.SourceCopy;
            int splitX = mx + (mw - splitW) / 2;
            int hy = my + (int)Math.Round(mh * 0.42f);

            g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(Brushes.Transparent, splitX, my, splitW, hy - my);
            g.FillRectangle(Brushes.Transparent, mx, hy, mw, divH);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int wx = mx + (mw - wheelW) / 2;
            int wy = my + (int)Math.Round(mh * 0.14f);
            int wh = Math.Max(3, (int)Math.Round(mh * 0.24f));
            using(var wheel = CreateCapsule(wx, wy, wheelW, wh))
                g.FillPath(Brushes.Transparent, wheel);

            float gap = size <= 18 ? 1.25f : size <= 26 ? 1.6f : 2.1f;
            int bw = (int)Math.Round(sf * 0.34f);
            int bh = (int)Math.Round(sf * 0.48f);
            int bx = (int)Math.Round(sf * 0.04f);
            int by = my + (int)Math.Round(mh * 0.38f);
            g.FillEllipse(Brushes.Transparent, bx - gap, by - gap, bw + 2f * gap, bh + 2f * gap);

            g.CompositingMode = CompositingMode.SourceOver;
            using(var accentBrush = new SolidBrush(accentColor))
                g.FillEllipse(accentBrush, bx, by, bw, bh);
        }
        return bitmap;
    }
    static GraphicsPath CreateCapsule(float x, float y, float w, float h) {
        var path = new GraphicsPath();
        if(h >= w) {
            path.AddArc(x, y, w, w, 180, 180);
            path.AddArc(x, y + h - w, w, w, 0, 180);
        } else {
            path.AddArc(x, y, h, h, 90, 180);
            path.AddArc(x + w - h, y, h, h, 270, 180);
        }
        path.CloseFigure();
        return path;
    }
    void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) {
        if(closed) return;
        if(e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color) {
            if(theme == 0) ApplyTheme();
            RefreshTip();
        }
    }
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
    internal static string FormatKeys(Keys keys) {
        string s = "";
        if((keys & Keys.Control) != 0) s += "Ctrl+";
        if((keys & Keys.Alt) != 0) s += "Alt+";
        if((keys & Keys.Shift) != 0) s += "Shift+";
        return s + (keys & Keys.KeyCode).ToString();
    }
    void ApplyTheme() {
        for(int i = 0; i < themes.Length; i++) themes[i].Checked = i == theme;
        MenuTheme.Apply(quick, theme);
        MenuTheme.Apply(full, theme);
    }
    protected override void ExitThreadCore() {
        if(!closed) {
            closed = true;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            timer.Dispose();
            icon.Visible = false;
            icon.Dispose();
            quick.Dispose();
            full.Dispose();
            if(statusPicture != null) statusPicture.Dispose();
        }
        base.ExitThreadCore();
    }
}
}

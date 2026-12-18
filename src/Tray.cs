using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ThumbKey {
internal sealed class Tray : ApplicationContext {
    readonly Controller controller;
    readonly NotifyIcon icon;
    readonly Icon picture;
    Icon statusPicture;
    int displayedState = -1;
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
        picture = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon = new NotifyIcon { Icon = picture, Text = "ThumbKey", ContextMenuStrip = full, Visible = true };
        icon.MouseClick += delegate(object sender, MouseEventArgs e) {
            if(e.Button == MouseButtons.Left) quick.Show(Cursor.Position);
        };
        ApplyTheme();
        RefreshState();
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
        if(displayedState == state || picture == null) return;
        var size = SystemInformation.SmallIconSize;
        using(var bitmap = new Bitmap(size.Width, size.Height))
        using(var graphics = Graphics.FromImage(bitmap)) {
            graphics.DrawIcon(picture, new Rectangle(Point.Empty, size));
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float diameter = Math.Max(7f, size.Width * 0.43f);
            float x = size.Width - diameter;
            float y = size.Height - diameter;
            graphics.FillEllipse(Brushes.Black, x, y, diameter, diameter);
            Color color = state == 2 ? Color.FromArgb(64, 231, 195)
                : state == 1 ? Color.FromArgb(255, 193, 84) : Color.FromArgb(199, 209, 214);
            using(var brush = new SolidBrush(color))
                graphics.FillEllipse(brush, x + 1, y + 1, diameter - 2, diameter - 2);
            IntPtr handle = bitmap.GetHicon();
            try {
                using(var borrowed = Icon.FromHandle(handle)) {
                    var replacement = (Icon)borrowed.Clone();
                    icon.Icon = replacement;
                    if(statusPicture != null) statusPicture.Dispose();
                    statusPicture = replacement;
                    displayedState = state;
                }
            } finally { DestroyIcon(handle); }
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
            timer.Dispose();
            icon.Visible = false;
            icon.Dispose();
            quick.Dispose();
            full.Dispose();
            if(statusPicture != null) statusPicture.Dispose();
            if(picture != null) picture.Dispose();
        }
        base.ExitThreadCore();
    }
}
}

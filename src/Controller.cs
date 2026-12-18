using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ThumbKey {
internal sealed class Controller : IDisposable {
    readonly AutoResetEvent restart = new AutoResetEvent(false);
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly Thread worker;
    int reported = -1;
    volatile bool stopping;
    volatile bool enabled = true;
    volatile string current = "Connecting...";
    string status {
        get { return current; }
        set {
            if(current == value && reported == presses) return;
            reported = presses;
            current = value;
            try {
                var dir = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ThumbKey"));
                File.WriteAllText(Path.Combine(dir.FullName,"status.txt"), DateTime.Now.ToString("s")+" "+value+" · presses "+presses);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
    volatile int presses;
    volatile int shortcut = (int)(Keys.Control | Keys.Space);
    internal const string Config = @"Software\ThumbKey";
    internal string Status { get { return status; } }
    internal int Presses { get { return presses; } }
    internal bool Enabled { get { return enabled; } set { enabled = value; Reconnect(); } }
    internal Keys Shortcut {
        get { return (Keys)shortcut; }
        set {
            using(var k = Registry.CurrentUser.CreateSubKey(Config)) k.SetValue("Shortcut",(int)value);
            shortcut = (int)value;
            Reconnect();
        }
    }
    internal Controller() {
        using(var k = Registry.CurrentUser.OpenSubKey(Config))
            if(k != null && k.GetValue("Shortcut") is int) shortcut = (int)k.GetValue("Shortcut");
        worker = new Thread(Run) { IsBackground = true };
        SystemEvents.PowerModeChanged += Power;
        worker.Start();
    }
    void Power(object sender, PowerModeChangedEventArgs e) { Reconnect(); }
    internal void Reconnect() { restart.Set(); wake.Set(); }
    internal static bool OptionsRunning() {
        var agents = Process.GetProcessesByName("logioptionsplus_agent");
        foreach(var p in agents) p.Dispose();
        return agents.Length != 0;
    }
    readonly AutoResetEvent linkChanged = new AutoResetEvent(false);
    volatile bool disconnected;
    LinkMonitor monitor;
    void OnLink(bool connected) {
        disconnected = !connected;
        linkChanged.Set();
        wake.Set();
    }
    void Run() {
        using(monitor = new LinkMonitor(OnLink)) RunLoop();
    }
    void RunLoop() {
        var signals = new WaitHandle[] { restart, linkChanged };
        while(!stopping) {
            try {
                if (!enabled) status = "Paused";
                else if(OptionsRunning()) status = "Waiting for Logi Options+ to exit";
                else Connect();
            } catch(Exception e) { status = e.Message; }
            if(!stopping) WaitHandle.WaitAny(signals,enabled ? (monitor.Active ? 3000 : 1000) : Timeout.Infinite);
        }
    }
    void Connect() {
        var devices = HidDevice.OpenM720();
        try {
            if(devices.Count != 1) {
                status = devices.Count == 0 ? "Waiting for M720" : "Multiple M720 interfaces";
                return;
            }
            var d = devices[0];
            try { monitor.Attach(d.Path); }
            catch(Exception) { /* Timed HID checks still work without a Bluetooth watcher. */ }
            var mouse = new HidPlusPlus(d);
            mouse.Initialize();
            if(stopping || !enabled || OptionsRunning()) return;
            var keys = new KeySender();
            try {
                mouse.EnableDiversion();
                disconnected = false;
                status = monitor.Active ? "M720 connected" : "M720 connected (polling)";
                var health = Stopwatch.StartNew();
                var heldFor = new Stopwatch();
                while(!stopping && enabled && !restart.WaitOne(0)) {
                    // A power cycle resets CID reporting without necessarily closing the HID handle.
                    // Check before reads too, so unrelated packets cannot starve recovery.
                    bool change = linkChanged.WaitOne(0);
                    if(change && disconnected) {
                        keys.Release();
                        status = "Waiting for M720 Bluetooth";
                        return;
                    }
                    int interval = monitor.Active ? 10000 : 1000;
                    if(change || health.ElapsedMilliseconds >= interval) {
                        if(OptionsRunning()) return;
                        if(!mouse.IsDiverted()) {
                            keys.Release();
                            status = "Restoring thumb button";
                            mouse.EnableDiversion();
                            status = "M720 reconnected";
                        }
                        health.Restart();
                    }
                    if(keys.Held && heldFor.ElapsedMilliseconds >= 120000)
                        throw new IOException("Hold timed out");
                    bool down;
                    if(!mouse.TryDequeueButtonState(out down)) {
                        var packet = d.Read(Math.Max(1, interval - (int)health.ElapsedMilliseconds), wake);
                        if(packet == null) continue;
                        if(!mouse.TryGetButtonState(packet,out down)) continue;
                    }
                    if(down && !keys.Held) {
                        keys.Press(Shortcut);
                        heldFor.Restart();
                        presses++;
                        status = "M720 connected";
                    } else if(!down) keys.Release();
                }
            } finally {
                try { keys.Release(); } finally { if(!disconnected && !OptionsRunning()) mouse.RestoreDiversion(); }
                if(disconnected && enabled && !stopping) status = "Waiting for M720 Bluetooth";
                else status = stopping ? "Stopped" : enabled ? "Reconnecting..." : "Paused";
                if (!stopping && !disconnected) restart.Set();
            }
        } finally { foreach(var d in devices) d.Dispose(); }
    }
    public void Dispose() {
        SystemEvents.PowerModeChanged -= Power;
        stopping = true;
        Reconnect();
        if(worker.Join(5000)) { restart.Dispose(); wake.Dispose(); linkChanged.Dispose(); }
    }
}
}

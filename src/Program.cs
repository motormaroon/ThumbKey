using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
[assembly: AssemblyVersion("0.1.6.0")]
[assembly: AssemblyInformationalVersion("0.1.6")]
[assembly: AssemblyProduct("ThumbKey")]
[assembly: AssemblyTitle("ThumbKey")]
namespace ThumbKey {
static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [STAThread]
    static void Main(string[] args) {
        bool first;
        using(var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ThumbKey.Exit", out first)) {
            if(Array.IndexOf(args,"--exit")>=0) { if(!first) {
                    quit.Set();
                    using(var done = new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\ThumbKey.Stopped"))
                        done.WaitOne(6500);
                }
                return; }
            if(!first) return;
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch(EntryPointNotFoundException) {}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var done = new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\ThumbKey.Stopped")) {
            done.Reset();
            using(var controller = new Controller())
            using(var tray = new Tray(controller))
            using(var dispatcher = new Control()) {
                dispatcher.CreateControl();
                var registration = ThreadPool.RegisterWaitForSingleObject(quit, delegate {
                    try { dispatcher.BeginInvoke(new Action(tray.ExitThread)); }
                    catch(InvalidOperationException) { }
                }, null, Timeout.Infinite, true);
                try { Application.Run(tray); }
                finally { registration.Unregister(null); }
            }
            done.Set();
            }
        }
    }
}
}

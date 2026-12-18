using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ThumbKey {
internal static class Updater {
    const string Repo = "motormaroon/ThumbKey";
    static string Quote(string value) { return "\"" + value + "\""; }
    static string FindGh() {
        var paths = new List<string>();
        paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GitHub CLI"));
        paths.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
        foreach(string dir in paths) {
            try { string p = Path.Combine(dir.Trim('"'), "gh.exe"); if(File.Exists(p)) return p; }
            catch(ArgumentException) { }
        }
        throw new InvalidOperationException("GitHub CLI was not found. Install it and sign in to access the private repository.");
    }
    static string Run(string args) {
        using(var p = Process.Start(new ProcessStartInfo(FindGh(), args) { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true })) {
            var output = p.StandardOutput.ReadToEndAsync();
            var error = p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(60000)) { p.Kill(); throw new TimeoutException("The GitHub request timed out."); }
            Task.WaitAll(output,error);
            if(p.ExitCode != 0) throw new InvalidOperationException("GitHub could not access the release. Check that GitHub CLI is signed in and has access to ThumbKey.");
            return output.Result;
        }
    }
    internal static async Task Check(int theme) {
        try {
            var data = await Task.Run(() => new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Run("release view --repo " + Repo + " --json tagName")));
            string tag = (string)data["tagName"];
            Version latest;
            if(!Version.TryParse(tag.TrimStart('v'), out latest) || tag != "v" + latest.ToString()) throw new InvalidOperationException("The latest release has an unexpected version tag.");
            if(latest <= new Version(Application.ProductVersion)) { Show(theme,"You're up to date", "ThumbKey " + Application.ProductVersion + " is the latest version.",false); return; }
            string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ThumbKey", "ThumbKey.exe");
            bool isInstalled = String.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(installed), StringComparison.OrdinalIgnoreCase);
            if(!isInstalled) {
                if(Show(theme,"Update available", "ThumbKey " + latest + " is available. Open the release page?",true)) Process.Start("https://github.com/" + Repo + "/releases/tag/" + tag);
                return;
            }
            if(!Show(theme,"Update available", "ThumbKey " + latest + " is available. Install it now? ThumbKey will restart.",true)) return;
            string setup = await Task.Run(() => Download(tag));
            bool startup;
            using(var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                startup = key != null && String.Equals(key.GetValue("ThumbKey") as string, Quote(installed) + " --startup", StringComparison.OrdinalIgnoreCase);
            Process.Start(new ProcessStartInfo(setup, "/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /THUMBKEYUPDATE /TASKS=" + (startup ? "startup" : "!startup")) { UseShellExecute=true });
        } catch(Exception e) { Show(theme,"Update unavailable",e.Message,false); }
    }
    static string Download(string tag) {
        string folder = Path.Combine(Path.GetTempPath(), "ThumbKey-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string name = "ThumbKey-Setup-" + tag.Substring(1) + ".exe";
        Run("release download " + tag + " --repo " + Repo + " --dir " + Quote(folder) + " --pattern " + Quote(name) + " --pattern SHA256SUMS.txt");
        string setup = Path.Combine(folder,name), expected = null;
        foreach(string line in File.ReadAllLines(Path.Combine(folder,"SHA256SUMS.txt"))) {
            if(line.Length > 64 && line.Substring(64).Trim().TrimStart('*') == name) {
                string hash = line.Substring(0,64);
                if(expected != null || !System.Text.RegularExpressions.Regex.IsMatch(hash,@"\A[0-9a-fA-F]{64}\z")) throw new InvalidOperationException("The checksum entry is invalid.");
                expected = hash;
            }
        }
        if(expected == null) throw new InvalidOperationException("The release does not contain the installer checksum.");
        string actual;
        using(var sha = SHA256.Create()) using(var file = File.OpenRead(setup)) actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        if(!String.Equals(expected,actual,StringComparison.OrdinalIgnoreCase)) { File.Delete(setup); throw new InvalidOperationException("The installer checksum did not match."); }
        return setup;
    }
    static bool Show(int theme,string title,string message,bool ask) { using(var d = new UpdateDialog(theme,title,message,ask)) return d.ShowDialog() == DialogResult.OK; }
}
internal sealed class UpdateDialog : ThemedDialog {
    readonly string heading, message;
    internal UpdateDialog(int theme,string heading,string message,bool ask) : base(theme) {
        this.heading=heading; this.message=message; Text="ThumbKey updates";
        Configure(save,ask ? "Continue" : "OK",DialogResult.OK);
        if(ask) Configure(cancel,"Not now",DialogResult.Cancel);
        AcceptButton=save; CancelButton=ask ? cancel : save; LayoutDialog();
    }
    protected override void LayoutDialog() { ClientSize=new System.Drawing.Size(U(450),U(220)); save.Bounds=Box(320,156,106,40); cancel.Bounds=Box(204,156,106,40); }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); Draw(e.Graphics,heading,Box(24,20,402,32),22,ink,false,true);
        using(var font=new System.Drawing.Font("Segoe UI",16*scale,System.Drawing.GraphicsUnit.Pixel))
            TextRenderer.DrawText(e.Graphics,message,font,Box(24,64,402,80),ink,TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
    }
}
}

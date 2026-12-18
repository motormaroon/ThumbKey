using System;
using System.Text.RegularExpressions;
using Windows.Devices.Bluetooth;

namespace ThumbKey {
    // Observe the existing paired link. Windows can retain the same HID handle
    // through a power cycle even though the mouse forgets temporary settings.
    internal sealed class LinkMonitor : IDisposable {
        BluetoothLEDevice device;
        readonly Action<bool> changed;
        internal LinkMonitor(Action<bool> changed) { this.changed = changed; }
        internal bool Active { get { return device != null; } }
        internal void Attach(string path) {
            if (Active) return;
            var match = Regex.Match(path, @"_([0-9a-fA-F]{12})&col", RegexOptions.IgnoreCase);
            if (!match.Success) return;
            var op = BluetoothLEDevice.FromBluetoothAddressAsync(Convert.ToUInt64(match.Groups[1].Value, 16));
            var task = op.AsTask();
            if (!task.Wait(1200)) {
                task.ContinueWith(t => {
                    if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result != null)
                        t.Result.Dispose();
                });
                return;
            }
            device = task.Result;
            if (device != null) device.ConnectionStatusChanged += Changed;
        }
        void Changed(BluetoothLEDevice sender, object args) {
            try { changed(sender.ConnectionStatus == BluetoothConnectionStatus.Connected); }
            catch (ObjectDisposedException) {}
            catch (System.Runtime.InteropServices.COMException) {}
        }
        public void Dispose() {
            if(device == null) return;
            device.ConnectionStatusChanged -= Changed;
            device.Dispose();
            device = null;
        }
    }
}

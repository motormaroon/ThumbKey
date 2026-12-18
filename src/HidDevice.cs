using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace ThumbKey
{
    internal sealed class HidDevice : IDisposable
    {
        private const int DeviceNotConnected = 1167;
        private const int IoPending = 997;
        private const int OperationAborted = 995;
        private readonly SafeFileHandle handle;
        private readonly object gate = new object();

        private HidDevice(string path, SafeFileHandle handle, Caps caps)
        {
            Path = path;
            this.handle = handle;
            InputLength = caps.InputLength;
            OutputLength = caps.OutputLength;
        }

        public string Path { get; private set; }
        public int InputLength { get; private set; }
        public int OutputLength { get; private set; }

        public static List<HidDevice> OpenM720()
        {
            Guid guid;
            HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            var devices = new List<HidDevice>();
            try
            {
                for (uint index = 0; ; index++)
                {
                    var data = new InterfaceData { Size = Marshal.SizeOf(typeof(InterfaceData)) };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == 259)
                            break;
                        throw new Win32Exception(error);
                    }

                    int required;
                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required <= 0)
                        continue;

                    IntPtr detail = Marshal.AllocHGlobal(required);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, required, out required, IntPtr.Zero))
                            continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        HidDevice device = TryOpen(path);
                        if (device != null)
                            devices.Add(device);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detail);
                    }
                }
                return devices;
            }
            catch
            {
                foreach (HidDevice device in devices)
                    device.Dispose();
                throw;
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
        }

        private static HidDevice TryOpen(string path)
        {
            Caps caps;
            using (SafeFileHandle probe = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (probe.IsInvalid)
                    return null;
                var attributes = new Attributes { Size = Marshal.SizeOf(typeof(Attributes)) };
                bool matchesAttributes = HidD_GetAttributes(probe, ref attributes) &&
                    attributes.Vendor == 0x046D && attributes.Product == 0xB015;
                bool matchesBluetoothPath = path.IndexOf("VID&02046D_PID&B015", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!matchesAttributes && !matchesBluetoothPath)
                    return null;

                IntPtr preparsed;
                if (!HidD_GetPreparsedData(probe, out preparsed))
                    return null;
                try
                {
                    if (HidP_GetCaps(preparsed, out caps) != 0x00110000 ||
                        caps.UsagePage < 0xFF00 || caps.InputLength < 7 || caps.OutputLength < 7)
                        return null;
                }
                finally
                {
                    HidD_FreePreparsedData(preparsed);
                }
            }

            SafeFileHandle io = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (io.IsInvalid)
            {
                io.Dispose();
                return null;
            }
            return new HidDevice(path, io, caps);
        }

        public byte[] Read(int timeoutMs)
        {
            return Read(timeoutMs, null);
        }

        public byte[] Read(int timeoutMs, WaitHandle wake)
        {
            var buffer = new byte[InputLength];
            int count = Transfer(buffer, timeoutMs, false, wake);
            if (count == 0)
                return null;
            if (count != buffer.Length)
                Array.Resize(ref buffer, count);
            return buffer;
        }

        public void Write(byte[] report)
        {
            Write(report, 1000);
        }

        public void Write(byte[] report, int timeoutMs)
        {
            if (report == null)
                throw new ArgumentNullException("report");
            if (report.Length == 0 || report.Length > OutputLength)
                throw new ArgumentException("Invalid HID report length.", "report");

            var buffer = new byte[OutputLength];
            Buffer.BlockCopy(report, 0, buffer, 0, report.Length);
            int count = Transfer(buffer, timeoutMs, true);
            if (count == 0)
                throw new TimeoutException("The HID write timed out.");
            if (count != buffer.Length)
                throw new System.IO.IOException("The HID write returned an incomplete report.");
        }

        private int Transfer(byte[] buffer, int timeoutMs, bool write, WaitHandle wake = null)
        {
            if (timeoutMs < Timeout.Infinite)
                throw new ArgumentOutOfRangeException("timeoutMs");

            lock (gate)
            {
                if (handle.IsClosed)
                    throw new ObjectDisposedException("HidDevice");

                if (wake != null && wake.WaitOne(0))
                    return 0;

                using (var completed = new EventWaitHandle(false, EventResetMode.ManualReset))
                {
                    var overlapped = new OverlappedData { Event = completed.SafeWaitHandle.DangerousGetHandle() };
                    IntPtr native = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(OverlappedData)));
                    GCHandle pinned = default(GCHandle);
                    bool pending = false;
                    try
                    {
                        pinned = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                        Marshal.StructureToPtr(overlapped, native, false);
                        int count;
                        bool success = write
                            ? WriteFile(handle, pinned.AddrOfPinnedObject(), buffer.Length, out count, native)
                            : ReadFile(handle, pinned.AddrOfPinnedObject(), buffer.Length, out count, native);
                        if (success)
                            return count;
                        int error = Marshal.GetLastWin32Error();
                        if (error != IoPending)
                            throw new Win32Exception(error);

                        pending = true;
                        int result = wake == null
                            ? (completed.WaitOne(timeoutMs) ? 1 : WaitHandle.WaitTimeout)
                            : WaitHandle.WaitAny(new[] { wake, completed }, timeoutMs);
                        bool woken = result == 0;
                        bool timedOut = result == WaitHandle.WaitTimeout;
                        if (woken || timedOut)
                            CancelIoEx(handle, native);

                        // The buffer and OVERLAPPED must stay alive until cancellation has completed.
                        success = GetOverlappedResult(handle, native, out count, true);
                        error = Marshal.GetLastWin32Error();
                        pending = false;
                        if (success)
                            return count;
                        if (woken && error == OperationAborted)
                            return 0;
                        if (timedOut && error == OperationAborted)
                            return 0;
                        if (error == DeviceNotConnected)
                            throw new System.IO.IOException("The HID device disconnected.", new Win32Exception(error));
                        throw new Win32Exception(error);
                    }
                    finally
                    {
                        if (pending)
                        {
                            // A managed wait can throw after the native request has started.
                            CancelIoEx(handle, native);
                            int ignored;
                            GetOverlappedResult(handle, native, out ignored, true);
                        }
                        if (pinned.IsAllocated)
                            pinned.Free();
                        Marshal.FreeHGlobal(native);
                    }
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
                handle.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct InterfaceData
        {
            public int Size;
            public Guid ClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Attributes
        {
            public int Size;
            public ushort Vendor;
            public ushort Product;
            public ushort Version;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Caps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputLength;
            public ushort OutputLength;
            public ushort FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)]
            public ushort[] Remaining;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OverlappedData
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr Event;
        }

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("hid.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetAttributes(SafeFileHandle handle, ref Attributes attributes);

        [DllImport("hid.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsed);

        [DllImport("hid.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_FreePreparsedData(IntPtr preparsed);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr preparsed, out Caps caps);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr window, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr device, ref Guid guid,
            uint index, ref InterfaceData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data,
            IntPtr detail, int size, out int required, IntPtr device);

        [DllImport("setupapi.dll")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security,
            uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle handle, IntPtr buffer, int length, out int count,
            IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle handle, IntPtr buffer, int length, out int count,
            IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(SafeFileHandle handle, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(SafeFileHandle handle, IntPtr overlapped, out int count,
            bool wait);
    }
}

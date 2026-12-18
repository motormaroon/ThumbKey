using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace ThumbKey
{
    internal sealed class HidPlusPlus
    {
        private const byte LongReport = 0x11;
        private const byte DirectDevice = 0xFF;
        private const byte ThumbControl = 0xD0;
        private const byte Divertable = 0x20;
        private const byte Diverted = 0x01;
        private const byte DivertedValid = 0x02;
        private const int ReportLength = 20;
        private const int TimeoutMs = 1000;

        private readonly HidDevice device;
        private readonly Queue<bool> pendingButtonStates = new Queue<bool>();
        private byte featureIndex;
        private byte softwareId = 7;
        private bool restorePending;


        public HidPlusPlus(HidDevice device)
        {
            this.device = device;
        }

        public void Initialize()
        {
            if (device.InputLength < ReportLength || device.OutputLength < ReportLength)
                throw new IOException("The HID collection does not support HID++ long reports.");

            // Root.GetFeature and REPROG_CONTROLS_V4.GetCount/GetCidInfo.
            featureIndex = Request(0, 0, 0x1B, 0x04)[4];
            if (featureIndex == 0)
                throw new NotSupportedException("The mouse does not expose HID++ feature 0x1B04.");

            int count = Request(featureIndex, 0)[4];
            for (int index = 0; index < count; index++)
            {
                byte[] info = Request(featureIndex, 1, (byte)index);
                if (ReadControlId(info, 4) != ThumbControl)
                    continue;
                if ((info[8] & Divertable) == 0)
                    throw new NotSupportedException("Thumb control 0x00D0 does not support temporary diversion.");

                IsDiverted();
                return;
            }

            throw new NotSupportedException("The mouse does not expose thumb control 0x00D0.");
        }

        public bool IsDiverted()
        {
            if (featureIndex == 0)
                throw new InvalidOperationException("HID++ feature discovery must run first.");

            byte[] reporting = Request(featureIndex, 2, 0, ThumbControl);
            if (ReadControlId(reporting, 4) != ThumbControl)
                throw new IOException("HID++ returned reporting settings for a different control.");
            return (reporting[6] & Diverted) != 0;
        }

        public void EnableDiversion()
        {
            bool currentlyDiverted = IsDiverted();
            // Options+ leaves diversion active after its agent exits. Adopt it until shutdown.
            if (currentlyDiverted) { restorePending = true; return; }

            // A write can reach the mouse even if its acknowledgement is lost.
            restorePending = true;
            SetDiversion(true);
        }

        public void RestoreDiversion()
        {
            if (!restorePending)
                return;

            SetDiversion(false);
            restorePending = false;
        }

        public bool TryGetButtonState(byte[] report, out bool down)
        {
            down = false;
            if (!IsLongDirectReport(report) || featureIndex == 0 ||
                report[2] != featureIndex || report[3] != 0)
                return false;

            // DivertedButtonsEvent contains four big-endian CIDs currently held.
            for (int offset = 4; offset < 12; offset += 2)
            {
                if (ReadControlId(report, offset) == ThumbControl)
                    down = true;
            }

            return true;
        }

        public bool TryDequeueButtonState(out bool down)
        {
            down = false;
            if (pendingButtonStates.Count == 0)
                return false;

            down = pendingButtonStates.Dequeue();
            return true;
        }

        private void SetDiversion(bool enabled)
        {
            // Only the temporary diversion bit is valid; a zero target leaves the mapping alone.
            byte reporting = enabled ? (byte)(DivertedValid | Diverted) : DivertedValid;
            Request(featureIndex, 3, 0, ThumbControl, reporting, 0, 0);

            if (IsDiverted() != enabled)
                throw new IOException("HID++ did not confirm the requested temporary diversion state.");
        }

        private byte[] Request(byte feature, byte function, params byte[] parameters)
        {
            byte address = (byte)((function << 4) | softwareId);
            softwareId = softwareId == 15 ? (byte)1 : (byte)(softwareId + 1);
            var outgoing = new byte[device.OutputLength];
            outgoing[0] = LongReport;
            outgoing[1] = DirectDevice;
            outgoing[2] = feature;
            outgoing[3] = address;
            Array.Copy(parameters, 0, outgoing, 4, parameters.Length);

            device.Write(outgoing, TimeoutMs);
            Stopwatch timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < TimeoutMs)
            {
                int remainingMs = TimeoutMs - (int)timer.ElapsedMilliseconds;
                byte[] incoming = device.Read(Math.Max(1, remainingMs));
                if (incoming == null)
                    break;
                if (!IsLongDirectReport(incoming))
                    continue;
                if (incoming[2] == feature && incoming[3] == address)
                    return incoming;
                if (incoming[2] == 0xFF && incoming[3] == feature && incoming[4] == address)
                    throw new IOException(string.Format(
                        "HID++ feature index 0x{0:X2}, function {1}, returned error 0x{2:X2}.",
                        feature, function, incoming[5]));

                bool down;
                if (TryGetButtonState(incoming, out down))
                    pendingButtonStates.Enqueue(down);
            }

            throw new TimeoutException(string.Format(
                "HID++ feature index 0x{0:X2}, function {1}, did not respond.", feature, function));
        }

        private static bool IsLongDirectReport(byte[] report)
        {
            return report != null && report.Length >= ReportLength &&
                report[0] == LongReport && report[1] == DirectDevice;
        }

        private static int ReadControlId(byte[] report, int offset)
        {
            return (report[offset] << 8) | report[offset + 1];
        }
    }
}

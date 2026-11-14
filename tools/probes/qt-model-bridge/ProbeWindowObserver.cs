using System;
using System.Runtime.InteropServices;

namespace NsightAnalyzer.Probes
{
    // Read-only native lifecycle verification. No screenshots, input or focus changes.
    public sealed class WindowObservation
    {
        public int TopLevelWindows;
        public int PerceivableWindows;
        public bool OwnsForeground;
    }

    public static class ProbeWindowObserver
    {
        public static WindowObservation Sample(int processId)
        {
            var result = new WindowObservation();
            uint foregroundPid;
            GetWindowThreadProcessId(GetForegroundWindow(), out foregroundPid);
            result.OwnsForeground = foregroundPid == (uint)processId;
            EnumWindows((window, unused) =>
            {
                uint ownerPid;
                GetWindowThreadProcessId(window, out ownerPid);
                if (ownerPid != (uint)processId) return true;
                result.TopLevelWindows++;
                if (!IsWindowVisible(window)) return true;
                int cloaked;
                if (DwmGetWindowAttribute(window, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;
                uint color, flags;
                byte alpha;
                if (GetLayeredWindowAttributes(window, out color, out alpha, out flags) &&
                    (flags & 2) != 0 && alpha == 0)
                    return true;
                Rect bounds;
                if (GetWindowRect(window, out bounds) &&
                    bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
                    result.PerceivableWindows++;
                return true;
            }, IntPtr.Zero);
            return result;
        }

        private delegate bool EnumWindowCallback(IntPtr window, IntPtr parameter);
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
        [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr window, out uint color, out byte alpha, out uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
}

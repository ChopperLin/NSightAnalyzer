using System.Runtime.InteropServices;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerProcessRelationships
{
    private const uint SnapshotProcesses = 0x00000002;
    private static readonly IntPtr InvalidHandle = new(-1);

    public static int? ParentProcessId(int processId)
    {
        var relationships = SnapshotParentProcessIds();
        return relationships.TryGetValue(processId, out var parentId)
            ? parentId
            : null;
    }

    public static IReadOnlyDictionary<int, int> SnapshotParentProcessIds()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new Dictionary<int, int>();
        }

        var snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
        if (snapshot == InvalidHandle)
        {
            return new Dictionary<int, int>();
        }
        try
        {
            var relationships = new Dictionary<int, int>();
            var entry = new ProcessEntry32
            {
                Size = (uint)Marshal.SizeOf<ProcessEntry32>(),
            };
            if (!Process32FirstW(snapshot, ref entry))
            {
                return relationships;
            }
            do
            {
                relationships[checked((int)entry.ProcessId)] =
                    checked((int)entry.ParentProcessId);
            }
            while (Process32NextW(snapshot, ref entry));
            return relationships;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public IntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExecutableFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(
        IntPtr snapshot,
        ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(
        IntPtr snapshot,
        ref ProcessEntry32 entry);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}

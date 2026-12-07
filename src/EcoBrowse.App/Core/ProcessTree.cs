using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EcoBrowse.Core;

/// <summary>
/// Measures the real memory cost of our WebView2 process tree (browser, GPU, renderers,
/// utility processes). Other apps using WebView2 have their own tree, so summing every
/// msedgewebview2.exe on the machine would be wrong.
/// </summary>
internal static class ProcessTree
{
    private const uint TH32CS_SNAPPROCESS = 0x00000002;
    private static readonly IntPtr InvalidHandleValue = new(-1);

    public static long TotalWorkingSetMB(int rootPid, out int processCount)
    {
        var result = Snapshot(rootPid);
        processCount = result.Count + 1; // include ourselves

        long bytes = 0;
        try
        {
            using var self = Process.GetCurrentProcess();
            bytes += self.WorkingSet64;
        }
        catch
        {
            // ignore
        }

        foreach (var pid in result)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                bytes += process.WorkingSet64;
            }
            catch
            {
                // process exited between snapshot and query
            }
        }

        return bytes / (1024 * 1024);
    }

    private static List<int> Snapshot(int rootPid)
    {
        var children = new Dictionary<int, List<int>>();
        var handle = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (handle == InvalidHandleValue) return new List<int>();

        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (!Process32FirstW(handle, ref entry)) return new List<int>();

            do
            {
                if (!children.TryGetValue((int)entry.th32ParentProcessID, out var list))
                {
                    list = new List<int>();
                    children[(int)entry.th32ParentProcessID] = list;
                }

                list.Add((int)entry.th32ProcessID);
                entry.dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>();
            }
            while (Process32NextW(handle, ref entry));
        }
        finally
        {
            CloseHandle(handle);
        }

        var result = new List<int>();
        var queue = new Queue<int>();
        queue.Enqueue(rootPid);
        while (queue.Count > 0)
        {
            var pid = queue.Dequeue();
            if (children.TryGetValue(pid, out var list))
            {
                foreach (var child in list)
                {
                    if (child == rootPid || result.Contains(child)) continue;
                    result.Add(child);
                    queue.Enqueue(child);
                }
            }
        }

        return result;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}

// Author: Faizan Baig (@faizan-2005)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RamClear
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PERFORMANCE_INFORMATION
        {
            public uint cb;
            public UIntPtr CommitTotal;
            public UIntPtr CommitLimit;
            public UIntPtr CommitPeak;
            public UIntPtr PhysicalTotal;
            public UIntPtr PhysicalAvailable;
            public UIntPtr SystemCache;
            public UIntPtr KernelTotal;
            public UIntPtr KernelPaged;
            public UIntPtr KernelNonpaged;
            public UIntPtr PageSize;
            public uint HandleCount;
            public uint ProcessCount;
            public uint ThreadCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        internal static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "K32EmptyWorkingSet")]
        internal static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("ntdll.dll")]
        internal static extern int NtSetSystemInformation(int SystemInformationClass, int[] SystemInformation, int SystemInformationLength);

        [DllImport("kernel32.dll")]
        internal static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        internal static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll")]
        internal static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
    }

    internal sealed class MemSnapshot
    {
        public long TotalBytes;
        public long AvailBytes;
        public long UsedBytes;
        public long CommitUsedBytes;
        public long CommitLimitBytes;
        public long CacheBytes;

        public double UsedPercent
        {
            get
            {
                if (TotalBytes <= 0) return 0;
                return UsedBytes * 100.0 / TotalBytes;
            }
        }

        public static MemSnapshot Read()
        {
            MemSnapshot m = new MemSnapshot();
            try
            {
                Native.MEMORYSTATUSEX ms = new Native.MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX));
                if (Native.GlobalMemoryStatusEx(ref ms))
                {
                    m.TotalBytes = (long)ms.ullTotalPhys;
                    m.AvailBytes = (long)ms.ullAvailPhys;
                    m.UsedBytes = m.TotalBytes - m.AvailBytes;
                }
                Native.PERFORMANCE_INFORMATION pi;
                uint size = (uint)Marshal.SizeOf(typeof(Native.PERFORMANCE_INFORMATION));
                if (Native.GetPerformanceInfo(out pi, size))
                {
                    ulong page = pi.PageSize.ToUInt64();
                    if (page == 0) page = 4096;
                    m.CommitUsedBytes = (long)(pi.CommitTotal.ToUInt64() * page);
                    m.CommitLimitBytes = (long)(pi.CommitLimit.ToUInt64() * page);
                    m.CacheBytes = (long)(pi.SystemCache.ToUInt64() * page);
                }
            }
            catch
            {
            }
            if (m.TotalBytes <= 0)
            {
                m.TotalBytes = 1;
                m.AvailBytes = 1;
                m.UsedBytes = 0;
            }
            return m;
        }
    }

    internal sealed class CleanResult
    {
        public MemSnapshot Before;
        public MemSnapshot After;
        public int Trimmed;
        public long ReleasedBytes;
        public bool StandbyPurged;
        public double RunMs;
    }

    internal static class RamEngine
    {
        private static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "MemCompression", "Memory Compression", "Secure System",
            "smss", "csrss", "wininit", "services", "lsass", "winlogon", "fontdrvhost", "dwm", "RamClear"
        };

        internal static bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        internal static bool RelaunchElevated()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static CleanResult Clean(bool deep, int selfPid, ICollection<string> exclude)
        {
            CleanResult r = new CleanResult();
            r.Before = MemSnapshot.Read();
            Stopwatch sw = Stopwatch.StartNew();
            int trimmed = 0;
            long released = 0;
            Process[] procs = null;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    int id = p.Id;
                    if (id <= 4 || id == selfPid) continue;
                    string name = p.ProcessName;
                    if (Skip.Contains(name)) continue;
                    if (exclude != null && exclude.Contains(name)) continue;
                    long before = 0;
                    try { before = p.WorkingSet64; } catch { }
                    IntPtr h = Native.OpenProcess(0x0400 | 0x0100, false, id);
                    if (h == IntPtr.Zero) continue;
                    bool ok = false;
                    try { ok = Native.EmptyWorkingSet(h); }
                    finally { Native.CloseHandle(h); }
                    if (!ok) continue;
                    trimmed++;
                    long after = 0;
                    try { p.Refresh(); after = p.WorkingSet64; } catch { }
                    if (before > after) released += (before - after);
                }
                catch
                {
                }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            if (deep && IsAdmin())
            {
                Thread.Sleep(100);
                r.StandbyPurged = PurgeStandby();
            }
            Thread.Sleep(120);
            sw.Stop();
            r.Trimmed = trimmed;
            r.ReleasedBytes = released;
            r.RunMs = sw.Elapsed.TotalMilliseconds;
            r.After = MemSnapshot.Read();
            return r;
        }

        private static bool PurgeStandby()
        {
            try
            {
                IntPtr token;
                if (!Native.OpenProcessToken(Native.GetCurrentProcess(), 0x0020 | 0x0008, out token)) return false;
                try
                {
                    Native.LUID luid;
                    if (!Native.LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out luid)) return false;
                    Native.TOKEN_PRIVILEGES tp = new Native.TOKEN_PRIVILEGES();
                    tp.PrivilegeCount = 1;
                    tp.Luid = luid;
                    tp.Attributes = 0x00000002;
                    if (!Native.AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero)) return false;
                    if (Marshal.GetLastWin32Error() != 0) return false;
                }
                finally
                {
                    Native.CloseHandle(token);
                }
                int[] cmds = new int[] { 2, 3, 4 };
                int status = Native.NtSetSystemInformation(80, cmds, cmds.Length * 4);
                return status == 0;
            }
            catch
            {
                return false;
            }
        }
    }

    internal static class ProcessExclusions
    {
        private static readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RamClear");
                return Path.Combine(dir, "exclude.txt");
            }
        }

        internal static int Count
        {
            get { return names.Count; }
        }

        internal static void Load()
        {
            names.Clear();
            try
            {
                string path = FilePath;
                if (File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string n = lines[i].Trim();
                        if (n.Length > 0) names.Add(n);
                    }
                }
            }
            catch
            {
            }
        }

        internal static void Save()
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                List<string> list = new List<string>(names);
                list.Sort(StringComparer.OrdinalIgnoreCase);
                File.WriteAllLines(path, list.ToArray());
            }
            catch
            {
            }
        }

        internal static bool Contains(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return names.Contains(name);
        }

        internal static bool Add(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            bool added = names.Add(name);
            if (added) Save();
            return added;
        }

        internal static bool Remove(string name)
        {
            bool removed = names.Remove(name);
            if (removed) Save();
            return removed;
        }

        internal static bool Toggle(string name)
        {
            if (Contains(name))
            {
                Remove(name);
                return false;
            }
            Add(name);
            return true;
        }

        internal static List<string> All()
        {
            List<string> list = new List<string>(names);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }
    }

    internal static class AppSettings
    {
        internal static ThemeMode Theme = ThemeMode.System;
        internal static bool DeepClean = true;
        internal static bool AutoClean = false;
        internal static int Threshold = 85;

        private static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RamClear");
                return Path.Combine(dir, "settings.txt");
            }
        }

        internal static void Load()
        {
            Theme = ThemeMode.System;
            DeepClean = true;
            AutoClean = false;
            Threshold = 85;
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    if (key == "theme")
                    {
                        if (val.Equals("light", StringComparison.OrdinalIgnoreCase)) Theme = ThemeMode.Light;
                        else if (val.Equals("dark", StringComparison.OrdinalIgnoreCase)) Theme = ThemeMode.Dark;
                        else Theme = ThemeMode.System;
                    }
                    else if (key == "deep") DeepClean = ParseBool(val, true);
                    else if (key == "auto") AutoClean = ParseBool(val, false);
                    else if (key == "threshold")
                    {
                        int t;
                        if (int.TryParse(val, out t)) Threshold = Math.Max(60, Math.Min(95, t));
                    }
                }
            }
            catch
            {
            }
        }

        internal static void Save()
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string[] lines = new string[]
                {
                    "theme=" + Theme.ToString().ToLowerInvariant(),
                    "deep=" + (DeepClean ? "true" : "false"),
                    "auto=" + (AutoClean ? "true" : "false"),
                    "threshold=" + Threshold.ToString()
                };
                File.WriteAllLines(path, lines);
            }
            catch
            {
            }
        }

        private static bool ParseBool(string s, bool fallback)
        {
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1") return true;
            if (s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0") return false;
            return fallback;
        }
    }

    internal sealed class LogEntry
    {
        public DateTime When;
        public int Kind;
        public string Text;
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool headless = false;
            string shotPath = null;
            string themeArg = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--clean" || args[i] == "-c") headless = true;
                else if (args[i] == "--shot" && i + 1 < args.Length) shotPath = args[i + 1];
                else if (args[i] == "--theme" && i + 1 < args.Length) themeArg = args[i + 1];
            }

            ProcessExclusions.Load();
            AppSettings.Load();

            if (headless)
            {
                RunHeadless();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (shotPath != null)
            {
                MainForm f = new MainForm();
                if (themeArg == "light") f.SetThemeMode(ThemeMode.Light);
                else if (themeArg == "dark") f.SetThemeMode(ThemeMode.Dark);
                else if (themeArg == "system") f.SetThemeMode(ThemeMode.System);
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(60, 60);
                f.Show();
                for (int i = 0; i < 60; i++)
                {
                    Application.DoEvents();
                    Thread.Sleep(20);
                }
                f.SaveShot(shotPath);
                f.Close();
                return;
            }

            Application.Run(new MainForm());
        }

        private static void RunHeadless()
        {
            Native.AttachConsole(-1);
            CleanResult r = RamEngine.Clean(true, Process.GetCurrentProcess().Id, ProcessExclusions.All());
            MemSnapshot b = r.Before;
            MemSnapshot a = r.After;
            long freed = Math.Max(0, a.AvailBytes - b.AvailBytes);
            long cacheDrop = Math.Max(0, b.CacheBytes - a.CacheBytes);
            Console.WriteLine("RAM Clear " + UiTheme.Version + "  |  github.com/" + UiTheme.RepoOwner + "/" + UiTheme.RepoName);
            Console.WriteLine("Mode: " + (RamEngine.IsAdmin() ? "Administrator" : "Standard user"));
            Console.WriteLine(string.Format("Before: used {0:0.00} GB / {1:0.00} GB ({2:0.0}%), avail {3:0.00} GB, commit {4:0.0}/{5:0.0} GB, cache {6:0.0} GB",
                b.UsedBytes / 1073741824.0, b.TotalBytes / 1073741824.0, b.UsedPercent, b.AvailBytes / 1073741824.0,
                b.CommitUsedBytes / 1073741824.0, b.CommitLimitBytes / 1073741824.0, b.CacheBytes / 1073741824.0));
            Console.WriteLine(string.Format("Trimmed {0} processes, released {1:0} MB from working sets", r.Trimmed, r.ReleasedBytes / 1048576.0));
            if (ProcessExclusions.Count > 0)
            {
                Console.WriteLine(string.Format("Excluded from cleaning: {0} process(es)", ProcessExclusions.Count));
            }
            if (r.StandbyPurged)
            {
                Console.WriteLine(string.Format("Standby purge: ok (cache -{0:0} MB)", cacheDrop / 1048576.0));
            }
            else
            {
                Console.WriteLine("Standby purge: skipped (needs administrator)");
            }
            Console.WriteLine(string.Format("After:  used {0:0.00} GB / {1:0.00} GB ({2:0.0}%), avail {3:0.00} GB, commit {4:0.0}/{5:0.0} GB, cache {6:0.0} GB",
                a.UsedBytes / 1073741824.0, a.TotalBytes / 1073741824.0, a.UsedPercent, a.AvailBytes / 1073741824.0,
                a.CommitUsedBytes / 1073741824.0, a.CommitLimitBytes / 1073741824.0, a.CacheBytes / 1073741824.0));
            Console.WriteLine(string.Format("Freed available: {0:0} MB in {1:0} ms", freed / 1048576.0, r.RunMs));
        }
    }
}

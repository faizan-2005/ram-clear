// Author: Faizan Baig (@faizan-2005)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace RamClear
{
    internal sealed class ProcInfo
    {
        public string Name;
        public string Raw;
        public long Bytes;
    }

    internal sealed partial class MainForm : Form
    {
        private readonly float sc;
        private readonly int selfPid;
        private bool admin;

        private Icon appIcon;
        private Image logo;
        private System.Windows.Forms.Timer uiTimer;
        private int lastRefreshTick;
        private int lastProcTick;
        private MemSnapshot snapshot;
        private double targetUsage;
        private double displayUsage;
        private int animTick;
        private ThemeMode themeMode = ThemeMode.System;
        private int hoverThemeSeg = -1;


        private bool isCleaning;
        private DateTime lastCleanUtc = DateTime.MinValue;
        private bool deepClean = true;
        private bool autoClean;
        private int threshold = 85;
        private int activeTab;
        private long totalFreedMb;

        private bool hoverClose, hoverMin, hoverAdmin, hoverBoost;
        private bool hoverDeep, hoverDeepT, hoverAuto, hoverAutoT;
        private bool hoverMinus, hoverPlus, hoverAppsTab, hoverActivityTab, hoverExcludedTab, hoverRepo;
        private int hoverProcRow = -1;
        private int hoverProcBtn = -1;

        private readonly List<LogEntry> logs = new List<LogEntry>();
        private readonly List<double> history = new List<double>();
        private readonly List<ProcInfo> topProcs = new List<ProcInfo>();

        private RectangleF closeRect, minRect, adminRect, chartRect, boostRect;
        private RectangleF deepRowRect, autoRowRect, deepToggleRect, autoToggleRect;
        private RectangleF stepperRect, minusRect, plusRect;
        private RectangleF appsTabRect, activityTabRect, excludedTabRect, repoRect;
        private RectangleF themeRect, themeLightRect, themeDarkRect, themeSystemRect;

        private Font fontTitle, fontHero, fontBody, fontBold, fontSmall, fontButton;

        private static readonly StringFormat Typo = StringFormat.GenericTypographic;

        private static readonly Dictionary<string, string> PrettyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Code", "VS Code" }, { "chrome", "Chrome" }, { "msedge", "Edge" },
            { "explorer", "Explorer" }, { "WindowsTerminal", "Terminal" }, { "Taskmgr", "Task Manager" },
            { "SearchHost", "Windows Search" }, { "ShellExperienceHost", "Windows Shell" },
            { "StartMenuExperienceHost", "Start Menu" }, { "ShellHost", "Windows Shell" },
            { "TextInputHost", "Input Service" }, { "msedgewebview2", "WebView2" },
            { "WhatsApp", "WhatsApp" }, { "ollama app", "Ollama" }, { "ollama", "Ollama" },
            { "dwm", "Window Manager" }, { "MsMpEng", "Windows Security" },
            { "SecurityHealthService", "Security Health" }, { "RuntimeBroker", "Runtime Broker" },
            { "dllhost", "COM Host" }, { "SearchIndexer", "Search Indexer" }, { "conhost", "Console Host" },
            { "OneDrive", "OneDrive" }, { "Discord", "Discord" }, { "Telegram", "Telegram" },
            { "Spotify", "Spotify" }, { "steam", "Steam" }, { "powershell", "PowerShell" },
            { "pwsh", "PowerShell" }, { "firefox", "Firefox" }, { "brave", "Brave" }
        };

        private static readonly HashSet<string> SkipProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "MemCompression", "Memory Compression", "Secure System", "ram-clear", "RamClear"
        };

        internal MainForm()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
            KeyPreview = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Text = UiTheme.AppName + " - " + UiTheme.Tagline;
            BackColor = UiTheme.Background;
            DoubleBuffered = true;

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                sc = g.DpiX / 96f;
            }
            if (sc < 1f || sc > 4f) sc = 1f;

            try
            {
                appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null) Icon = appIcon;
            }
            catch { }
            logo = LoadLogo();
            themeMode = AppSettings.Theme;
            deepClean = AppSettings.DeepClean;
            autoClean = AppSettings.AutoClean;
            threshold = AppSettings.Threshold;
            ApplyTheme();

            selfPid = Process.GetCurrentProcess().Id;
            admin = RamEngine.IsAdmin();
            snapshot = MemSnapshot.Read();
            targetUsage = snapshot.UsedPercent / 100.0;
            displayUsage = targetUsage;
            for (int i = 0; i < 60; i++) history.Add(snapshot.UsedPercent);

            ClientSize = new Size((int)Math.Round(L(440)), (int)Math.Round(L(702)));
            InitFonts();
            BuildLayout();
            UpdateRegion();
            RefreshTopProcesses();
            AddLog(0, string.Format("Ready | RAM {0:0}% in use | {1:0.00} GB free", snapshot.UsedPercent, snapshot.AvailBytes / 1073741824.0));

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 33;
            uiTimer.Tick += OnTick;
            uiTimer.Start();
        }

        private float L(float v) { return v * sc; }

        private RectangleF ProcRowRect(int i)
        {
            return R(12, 560 + i * 24, 408, 24);
        }

        private RectangleF ProcBtnRect(int i)
        {
            return R(300, 561 + i * 24, 58, 22);
        }

        private RectangleF R(float x, float y, float w, float h)
        {
            return new RectangleF(L(x), L(y), L(w), L(h));
        }

        private static Color C(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        private void InitFonts()
        {
            fontTitle = new Font("Segoe UI", 10f, FontStyle.Bold);
            fontHero = new Font("Segoe UI", 28f, FontStyle.Regular);
            fontBody = new Font("Segoe UI", 9f, FontStyle.Regular);
            fontBold = new Font("Segoe UI", 9f, FontStyle.Bold);
            fontSmall = new Font("Segoe UI", 8f, FontStyle.Regular);
            fontButton = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        }

        private void BuildLayout()
        {
            adminRect = R(270, 13, 90, 26);
            minRect = R(372, 12, 28, 28);
            closeRect = R(404, 12, 28, 28);
            chartRect = R(20, 258, 400, 70);
            boostRect = R(20, 348, 400, 42);
            deepRowRect = R(20, 408, 400, 52);
            autoRowRect = R(20, 460, 270, 52);
            deepToggleRect = R(384, 424, 36, 20);
            stepperRect = R(294, 473, 74, 26);
            minusRect = R(294, 473, 24, 26);
            plusRect = R(344, 473, 24, 26);
            autoToggleRect = R(384, 476, 36, 20);
            appsTabRect = R(20, 520, 68, 32);
            activityTabRect = R(100, 520, 60, 32);
            excludedTabRect = R(172, 520, 100, 32);
            themeRect = R(112, 13, 150, 26);
            themeLightRect = R(115, 16, 48, 20);
            themeDarkRect = R(163, 16, 48, 20);
            themeSystemRect = R(211, 16, 48, 20);
        }

        private static Image LoadLogo()
        {
            try
            {
                using (System.IO.Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("logo.png"))
                {
                    if (s != null) return Image.FromStream(s);
                }
            }
            catch { }
            return null;
        }

        internal void SetThemeMode(ThemeMode mode)
        {
            themeMode = mode;
            ApplyTheme();
            Invalidate();
        }

        private void ApplyTheme()
        {
            bool dark = themeMode == ThemeMode.Dark || (themeMode == ThemeMode.System && UiTheme.SystemPrefersDark());
            UiTheme.Apply(dark);
        }

        private void UpdateRegion()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            using (GraphicsPath path = RoundRect(0, 0, ClientSize.Width, ClientSize.Height, L(10)))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        internal static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            if (r <= 0f || w <= 0f || h <= 0f)
            {
                p.AddRectangle(new RectangleF(x, y, w, h));
                return p;
            }
            float d = Math.Min(r * 2f, Math.Min(w, h));
            p.AddArc(x, y, d, d, 180f, 90f);
            p.AddArc(x + w - d, y, d, d, 270f, 90f);
            p.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            p.AddArc(x, y + h - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }

        internal static GraphicsPath RR(RectangleF r, float radius)
        {
            return RoundRect(r.X, r.Y, r.Width, r.Height, radius);
        }

        internal static void FillCircle(Graphics g, Brush b, float cx, float cy, float radius)
        {
            g.FillEllipse(b, cx - radius, cy - radius, radius * 2f, radius * 2f);
        }

        private static string FormatBytes(long b)
        {
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("0.00") + " GB";
            return Math.Max(1L, (long)Math.Round(b / 1048576.0)).ToString("0") + " MB";
        }

        private static string Pretty(string n)
        {
            string v;
            if (PrettyNames.TryGetValue(n, out v)) return v;
            if (n.Length == 0) return n;
            return char.ToUpper(n[0]) + n.Substring(1);
        }

        private void RefreshTopProcesses()
        {
            List<ProcInfo> all = new List<ProcInfo>();
            Process[] procs = null;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    if (p.Id <= 4 || p.Id == selfPid) continue;
                    string name = p.ProcessName;
                    if (SkipProcs.Contains(name)) continue;
                    long ws = p.WorkingSet64;
                    if (ws < 16L * 1024 * 1024) continue;
                    ProcInfo pi = new ProcInfo();
                    pi.Name = Pretty(name);
                    pi.Raw = name;
                    pi.Bytes = ws;
                    all.Add(pi);
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }
            all.Sort(delegate(ProcInfo a, ProcInfo b) { return b.Bytes.CompareTo(a.Bytes); });
            topProcs.Clear();
            for (int i = 0; i < all.Count && i < 4; i++) topProcs.Add(all[i]);
        }

        private void AddLog(int kind, string text)
        {
            LogEntry e = new LogEntry();
            e.When = DateTime.Now;
            e.Kind = kind;
            e.Text = text;
            logs.Insert(0, e);
            if (logs.Count > 4) logs.RemoveAt(logs.Count - 1);
        }

        private void PushHistory(double pct)
        {
            history.Add(pct);
            while (history.Count > 60) history.RemoveAt(0);
        }
    }
}

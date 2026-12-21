// Author: Faizan Baig (@faizan-2005)

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;

namespace RamClear
{
    internal sealed partial class MainForm
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        private void OnTick(object sender, EventArgs e)
        {
            bool dirty = false;
            animTick++;
            int now = Environment.TickCount;
            if (unchecked(now - lastRefreshTick) >= 1000)
            {
                lastRefreshTick = now;
                snapshot = MemSnapshot.Read();
                targetUsage = snapshot.UsedPercent / 100.0;
                PushHistory(snapshot.UsedPercent);
                dirty = true;
                if (themeMode == ThemeMode.System)
                {
                    bool dark = UiTheme.SystemPrefersDark();
                    if (dark != UiTheme.IsDark)
                    {
                        UiTheme.Apply(dark);
                    }
                }
                if (autoClean && !isCleaning && snapshot.UsedPercent >= threshold && (DateTime.UtcNow - lastCleanUtc).TotalSeconds > 20.0)
                {
                    StartClean(true);
                }
            }
            if (unchecked(now - lastProcTick) >= 2000)
            {
                lastProcTick = now;
                RefreshTopProcesses();
                dirty = true;
            }
            double diff = targetUsage - displayUsage;
            if (Math.Abs(diff) > 0.0005)
            {
                displayUsage += diff * 0.14;
                dirty = true;
            }
            else if (displayUsage != targetUsage)
            {
                displayUsage = targetUsage;
                dirty = true;
            }
            if (isCleaning) dirty = true;
            if (dirty) Invalidate();
        }

        private void StartClean(bool auto)
        {
            if (isCleaning) return;
            isCleaning = true;
            Invalidate();
            bool deep = deepClean && admin;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                CleanResult res = null;
                Exception err = null;
                try { res = RamEngine.Clean(deep, selfPid); }
                catch (Exception ex) { err = ex; }
                try
                {
                    BeginInvoke((Action)delegate { OnCleanDone(res, err, auto); });
                }
                catch { }
            });
        }

        private void OnCleanDone(CleanResult res, Exception err, bool auto)
        {
            isCleaning = false;
            if (err != null)
            {
                AddLog(3, "Clean failed: " + err.Message);
            }
            else
            {
                snapshot = MemSnapshot.Read();
                targetUsage = snapshot.UsedPercent / 100.0;
                PushHistory(snapshot.UsedPercent);
                RefreshTopProcesses();
                long availDelta = res.After.AvailBytes - res.Before.AvailBytes;
                long freedMB = Math.Max(0, availDelta) / (1024 * 1024);
                long cacheDropMB = Math.Max(0, res.Before.CacheBytes - res.After.CacheBytes) / (1024 * 1024);
                totalFreedMb += freedMB;
                StringBuilder sb = new StringBuilder();
                if (auto) sb.Append("Auto: ");
                sb.AppendFormat("Freed {0} MB", freedMB);
                sb.AppendFormat(" | {0} apps trimmed", res.Trimmed);
                if (res.StandbyPurged) sb.AppendFormat(" | cache -{0} MB", cacheDropMB);
                int kind = (availDelta > 16 * 1024 * 1024 || cacheDropMB > 16 || res.StandbyPurged) ? 1 : 0;
                AddLog(kind, sb.ToString());
                lastCleanUtc = DateTime.UtcNow;
            }
            Invalidate();
        }

        private void Elevate()
        {
            AddLog(2, "Requesting administrator rights...");
            Invalidate();
            Application.DoEvents();
            if (RamEngine.RelaunchElevated())
            {
                Close();
            }
            else
            {
                AddLog(3, "Elevation cancelled");
                Invalidate();
            }
        }

        private void OpenRepo()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = UiTheme.RepoUrl,
                    UseShellExecute = true
                });
                AddLog(0, "Opening " + UiTheme.RepoOwner + "/" + UiTheme.RepoName + " on GitHub");
            }
            catch
            {
                AddLog(3, "Could not open browser");
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = new PointF(e.X, e.Y);
            bool hClose = closeRect.Contains(p);
            bool hMin = minRect.Contains(p);
            bool hAdmin = adminRect.Contains(p) && !admin;
            bool hBoost = boostRect.Contains(p);
            bool hDeepT = deepToggleRect.Contains(p);
            bool hDeep = deepRowRect.Contains(p);
            bool hAutoT = autoToggleRect.Contains(p);
            bool hAuto = autoRowRect.Contains(p);
            bool hMinus = minusRect.Contains(p);
            bool hPlus = plusRect.Contains(p);
            bool hApps = appsTabRect.Contains(p);
            bool hAct = activityTabRect.Contains(p);
            bool hRepo = repoRect.Contains(p);
            int hTheme = -1;
            if (themeLightRect.Contains(p)) hTheme = 0;
            else if (themeDarkRect.Contains(p)) hTheme = 1;
            else if (themeSystemRect.Contains(p)) hTheme = 2;

            Cursor = (hClose || hMin || hAdmin || hBoost || hDeep || hAutoT || hAuto || hMinus || hPlus || hApps || hAct || hRepo || hTheme >= 0) ? Cursors.Hand : Cursors.Default;

            if (hClose != hoverClose || hMin != hoverMin || hAdmin != hoverAdmin || hBoost != hoverBoost ||
                hDeep != hoverDeep || hDeepT != hoverDeepT || hAuto != hoverAuto || hAutoT != hoverAutoT ||
                hMinus != hoverMinus || hPlus != hoverPlus || hApps != hoverAppsTab || hAct != hoverActivityTab ||
                hRepo != hoverRepo || hTheme != hoverThemeSeg)
            {
                hoverClose = hClose;
                hoverMin = hMin;
                hoverAdmin = hAdmin;
                hoverBoost = hBoost;
                hoverDeep = hDeep;
                hoverDeepT = hDeepT;
                hoverAuto = hAuto;
                hoverAutoT = hAutoT;
                hoverMinus = hMinus;
                hoverPlus = hPlus;
                hoverAppsTab = hApps;
                hoverActivityTab = hAct;
                hoverRepo = hRepo;
                hoverThemeSeg = hTheme;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverClose || hoverMin || hoverAdmin || hoverBoost || hoverDeep || hoverDeepT ||
                hoverAuto || hoverAutoT || hoverMinus || hoverPlus || hoverAppsTab || hoverActivityTab || hoverRepo || hoverThemeSeg >= 0)
            {
                hoverClose = hoverMin = hoverAdmin = hoverBoost = false;
                hoverDeep = hoverDeepT = hoverAuto = hoverAutoT = false;
                hoverMinus = hoverPlus = hoverAppsTab = hoverActivityTab = false;
                hoverRepo = false;
                hoverThemeSeg = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = new PointF(e.X, e.Y);

            if (closeRect.Contains(p))
            {
                Close();
                return;
            }
            if (minRect.Contains(p))
            {
                WindowState = FormWindowState.Minimized;
                return;
            }
            if (adminRect.Contains(p))
            {
                if (!admin) Elevate();
                return;
            }
            if (themeLightRect.Contains(p))
            {
                SetThemeMode(ThemeMode.Light);
                return;
            }
            if (themeDarkRect.Contains(p))
            {
                SetThemeMode(ThemeMode.Dark);
                return;
            }
            if (themeSystemRect.Contains(p))
            {
                SetThemeMode(ThemeMode.System);
                return;
            }
            if (repoRect.Contains(p))
            {
                OpenRepo();
                return;
            }
            if (p.Y < L(52))
            {
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, 0x2, 0);
                return;
            }
            if (boostRect.Contains(p))
            {
                StartClean(false);
                return;
            }
            if (appsTabRect.Contains(p))
            {
                activeTab = 0;
                Invalidate();
                return;
            }
            if (activityTabRect.Contains(p))
            {
                activeTab = 1;
                Invalidate();
                return;
            }
            if (deepRowRect.Contains(p))
            {
                if (!admin)
                {
                    AddLog(2, "Deep clean needs admin, elevating...");
                    Invalidate();
                    Application.DoEvents();
                    Elevate();
                }
                else
                {
                    deepClean = !deepClean;
                    Invalidate();
                }
                return;
            }
            if (minusRect.Contains(p))
            {
                if (threshold > 60) threshold -= 5;
                Invalidate();
                return;
            }
            if (plusRect.Contains(p))
            {
                if (threshold < 95) threshold += 5;
                Invalidate();
                return;
            }
            if (autoToggleRect.Contains(p) || autoRowRect.Contains(p))
            {
                autoClean = !autoClean;
                Invalidate();
                return;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.Alt && e.KeyCode == Keys.F4) Close();
        }

        internal void SaveShot(string path)
        {
            using (Bitmap bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (uiTimer != null)
                {
                    uiTimer.Stop();
                    uiTimer.Dispose();
                    uiTimer = null;
                }
                Font[] fonts = new Font[] { fontTitle, fontHero, fontBody, fontBold, fontSmall, fontButton };
                for (int i = 0; i < fonts.Length; i++)
                {
                    if (fonts[i] != null) fonts[i].Dispose();
                }
                if (appIcon != null)
                {
                    appIcon.Dispose();
                    appIcon = null;
                }
                if (logo != null)
                {
                    logo.Dispose();
                    logo = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}

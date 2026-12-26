// Author: Faizan Baig (@faizan-2005)

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace RamClear
{
    internal sealed partial class MainForm
    {
        private float TextWidth(Graphics g, string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            return g.MeasureString(s, f, 10000, Typo).Width;
        }

        private void DrawText(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (SolidBrush b = new SolidBrush(c))
            {
                g.DrawString(s, f, b, x, y, Typo);
            }
        }

        private void TextMid(Graphics g, string s, Font f, Color c, float x, float centerY, float maxW)
        {
            if (maxW > 0f && TextWidth(g, s, f) > maxW) s = FitText(g, s, f, maxW);
            float h = f.GetHeight(g);
            DrawText(g, s, f, c, x, centerY - h / 2f);
        }

        private void TextMidCenter(Graphics g, string s, Font f, Color c, float cx, float cy)
        {
            float w = TextWidth(g, s, f);
            float h = f.GetHeight(g);
            DrawText(g, s, f, c, cx - w / 2f, cy - h / 2f);
        }

        private string FitText(Graphics g, string s, Font f, float maxW)
        {
            if (TextWidth(g, s, f) <= maxW) return s;
            for (int len = s.Length - 1; len > 0; len--)
            {
                string t = s.Substring(0, len).TrimEnd() + "…";
                if (TextWidth(g, t, f) <= maxW) return t;
            }
            return "…";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Background);

            DrawHeader(g);
            DrawUsage(g);
            DrawChart(g);
            DrawBoost(g);
            DrawOptions(g);
            DrawList(g);
            DrawFooter(g);

            using (GraphicsPath p = RoundRect(L(0.5f), L(0.5f), ClientSize.Width - L(1f), ClientSize.Height - L(1f), L(10)))
            using (Pen pen = new Pen(UiTheme.Line, L(1f)))
                g.DrawPath(pen, p);
        }

        private void Fill(Graphics g, RectangleF r, float radius, Color c)
        {
            using (GraphicsPath p = RR(r, radius))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        private void Rule(Graphics g, float y)
        {
            using (Pen pen = new Pen(UiTheme.Line, L(1f)))
                g.DrawLine(pen, L(20), L(y), L(420), L(y));
        }

        private void TextRight(Graphics g, string s, Font f, Color c, float right, float centerY)
        {
            TextMid(g, s, f, c, right - TextWidth(g, s, f), centerY, 0);
        }

        private static string Gb(long bytes)
        {
            return (bytes / 1073741824.0).ToString("0.0") + " GB";
        }

        private void DrawHeader(Graphics g)
        {
            DrawLogo(g);
            TextMid(g, UiTheme.AppName, fontTitle, UiTheme.Text, L(46), L(26), 0);
            DrawThemeSwitch(g);

            if (hoverAdmin && !admin) Fill(g, adminRect, L(6), UiTheme.Surface);
            string mode = admin ? "Administrator" : "Run as admin";
            TextRight(g, mode, fontSmall, admin ? UiTheme.TextMuted : UiTheme.Warn, adminRect.Right - L(6), L(26));

            DrawWindowButton(g, minRect, hoverMin, false);
            DrawWindowButton(g, closeRect, hoverClose, true);
            Rule(g, 52);
        }

        private void DrawLogo(Graphics g)
        {
            if (logo != null)
            {
                float box = L(24);
                float ratio = Math.Min(box / logo.Width, box / logo.Height);
                float w = logo.Width * ratio;
                float h = logo.Height * ratio;
                g.DrawImage(logo, new RectangleF(L(16) + (box - w) / 2f, L(14) + (box - h) / 2f, w, h));
                return;
            }
            Fill(g, R(20, 18, 16, 16), L(4), UiTheme.Accent);
            Fill(g, R(25, 23, 6, 6), L(1), UiTheme.Background);
        }

        private void DrawThemeSwitch(Graphics g)
        {
            Fill(g, themeRect, L(6), UiTheme.Surface);
            DrawThemeSeg(g, themeLightRect, "Light", themeMode == ThemeMode.Light, hoverThemeSeg == 0);
            DrawThemeSeg(g, themeDarkRect, "Dark", themeMode == ThemeMode.Dark, hoverThemeSeg == 1);
            DrawThemeSeg(g, themeSystemRect, "System", themeMode == ThemeMode.System, hoverThemeSeg == 2);
        }

        private void DrawThemeSeg(Graphics g, RectangleF r, string label, bool active, bool hover)
        {
            if (active) Fill(g, r, L(5), UiTheme.Accent);
            else if (hover) Fill(g, r, L(5), UiTheme.Line);
            Color c = active ? Color.White : (hover ? UiTheme.Text : UiTheme.TextSecondary);
            TextMidCenter(g, label, fontSmall, c, r.X + r.Width / 2f, r.Y + r.Height / 2f);
        }

        private void DrawWindowButton(Graphics g, RectangleF r, bool hover, bool isClose)
        {
            if (hover) Fill(g, r, L(6), isClose ? UiTheme.Danger : UiTheme.Surface);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, a = L(4);
            using (Pen pen = new Pen(hover ? UiTheme.Text : UiTheme.TextSecondary, L(1.2f)))
            {
                if (isClose)
                {
                    g.DrawLine(pen, cx - a, cy - a, cx + a, cy + a);
                    g.DrawLine(pen, cx + a, cy - a, cx - a, cy + a);
                }
                else g.DrawLine(pen, cx - a, cy, cx + a, cy);
            }
        }

        private void DrawUsage(Graphics g)
        {
            double pct = snapshot.UsedPercent;
            Color state = UiTheme.StatusColor(pct);
            string status = pct < 65.0 ? "Healthy" : (pct < 85.0 ? "Busy" : "High");

            TextMid(g, Gb(snapshot.UsedBytes), fontHero, UiTheme.Text, L(18), L(94), 0);
            TextMid(g, "in use of " + Gb(snapshot.TotalBytes), fontBody, UiTheme.TextSecondary, L(21), L(128), 0);
            TextRight(g, Math.Round(displayUsage * 100).ToString("0") + "%", fontHero, state, L(422), L(94));
            TextRight(g, status, fontBody, UiTheme.TextSecondary, L(420), L(128));

            RectangleF track = R(20, 146, 400, 8);
            Fill(g, track, L(4), UiTheme.Line);
            float w = (float)(track.Width * Math.Max(0, Math.Min(1, displayUsage)));
            if (w >= track.Height) Fill(g, new RectangleF(track.X, track.Y, w, track.Height), L(4), state);

            DrawStat(g, 20, "Available", Gb(snapshot.AvailBytes));
            DrawStat(g, 160, "Committed", (snapshot.CommitUsedBytes / 1073741824.0).ToString("0.0") + " / " + Gb(snapshot.CommitLimitBytes));
            DrawStat(g, 320, "System cache", Gb(snapshot.CacheBytes));
            Rule(g, 222);
        }

        private void DrawStat(Graphics g, float x, string label, string value)
        {
            TextMid(g, label, fontSmall, UiTheme.TextMuted, L(x), L(178), 0);
            TextMid(g, value, fontBold, UiTheme.Text, L(x), L(199), 0);
        }

        private void DrawChart(Graphics g)
        {
            TextMid(g, "Last 60 seconds", fontSmall, UiTheme.TextMuted, L(20), L(240), 0);
            int n = history.Count;
            if (n < 2) return;

            double lo = 100, hi = 0;
            foreach (double v in history)
            {
                lo = Math.Min(lo, v);
                hi = Math.Max(hi, v);
            }
            lo = Math.Max(0, lo - 5);
            hi = Math.Min(100, hi + 5);
            TextRight(g, string.Format("Range {0:0}% to {1:0}%", lo, hi), fontSmall, UiTheme.TextMuted, L(420), L(240));

            RectangleF cr = chartRect;
            PointF[] pts = new PointF[n];
            for (int i = 0; i < n; i++)
                pts[i] = new PointF(cr.X + cr.Width * i / (n - 1f), cr.Bottom - cr.Height * (float)((history[i] - lo) / Math.Max(1, hi - lo)));

            using (GraphicsPath area = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(Color.FromArgb(28, UiTheme.Accent)))
            {
                area.AddLines(pts);
                area.AddLine(cr.Right, cr.Bottom, cr.X, cr.Bottom);
                area.CloseFigure();
                g.FillPath(b, area);
            }
            using (Pen pen = new Pen(UiTheme.Accent, L(1.5f)))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, pts);
            }
        }

        private void DrawBoost(Graphics g)
        {
            Color bg = isCleaning ? UiTheme.Line : (hoverBoost ? UiTheme.AccentHover : UiTheme.Accent);
            Fill(g, boostRect, L(6), bg);
            float cx = boostRect.X + boostRect.Width / 2f, cy = boostRect.Y + boostRect.Height / 2f;
            TextMidCenter(g, isCleaning ? "Cleaning..." : "Free up memory", fontButton, Color.White, cx, cy);
            if (isCleaning)
            {
                using (Pen pen = new Pen(Color.White, L(2f)))
                    g.DrawArc(pen, cx - L(76), cy - L(7), L(14), L(14), (animTick * 10f) % 360f, 100f);
            }
        }

        private void DrawToggle(Graphics g, RectangleF r, bool on, bool hover)
        {
            Color bg = on ? (hover ? UiTheme.AccentHover : UiTheme.Accent) : (hover ? UiTheme.TextMuted : UiTheme.Line);
            Fill(g, r, r.Height / 2f, bg);
            float d = r.Height - L(6);
            float x = on ? r.Right - L(3) - d : r.X + L(3);
            using (SolidBrush b = new SolidBrush(on ? Color.White : UiTheme.TextSecondary))
                g.FillEllipse(b, x, r.Y + L(3), d, d);
        }

        private void DrawOptions(Graphics g)
        {
            Rule(g, 408);
            TextMid(g, "Deep clean", fontBold, UiTheme.Text, L(20), L(425), 0);
            string sub = !admin ? "Needs administrator. Click to enable." : "Also purges the Windows standby cache";
            TextMid(g, sub, fontSmall, UiTheme.TextMuted, L(20), L(444), 0);
            DrawToggle(g, deepToggleRect, deepClean && admin, hoverDeep || hoverDeepT);

            Rule(g, 460);
            TextMid(g, "Auto-clean", fontBold, UiTheme.Text, L(20), L(477), 0);
            TextMid(g, "Runs when usage reaches " + threshold + "%", fontSmall, UiTheme.TextMuted, L(20), L(496), 0);

            Fill(g, stepperRect, L(6), UiTheme.Surface);
            float cy = stepperRect.Y + stepperRect.Height / 2f;
            TextMidCenter(g, "-", fontBody, hoverMinus ? UiTheme.Text : UiTheme.TextMuted, minusRect.X + minusRect.Width / 2f, cy);
            TextMidCenter(g, "+", fontBody, hoverPlus ? UiTheme.Text : UiTheme.TextMuted, plusRect.X + plusRect.Width / 2f, cy);
            TextMidCenter(g, threshold + "%", fontSmall, UiTheme.Text, stepperRect.X + stepperRect.Width / 2f, cy);
            DrawToggle(g, autoToggleRect, autoClean, hoverAuto || hoverAutoT);
            Rule(g, 512);
        }

        private void DrawTab(Graphics g, RectangleF r, string text, bool active, bool hover)
        {
            Color c = active || hover ? UiTheme.Text : UiTheme.TextMuted;
            TextMid(g, text, active ? fontBold : fontBody, c, r.X, r.Y + r.Height / 2f, 0);
            if (active) Fill(g, new RectangleF(r.X, r.Bottom - L(2), TextWidth(g, text, fontBold), L(2)), 0, UiTheme.Accent);
        }

        private void DrawRowButton(Graphics g, RectangleF r, string label, bool hover, bool include)
        {
            Color baseColor = include ? UiTheme.Ok : UiTheme.Danger;
            if (hover) Fill(g, r, L(5), baseColor);
            else
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(32, baseColor)))
                using (GraphicsPath p = RR(r, L(5)))
                    g.FillPath(b, p);
            }
            Color textColor = hover ? Color.White : baseColor;
            TextMidCenter(g, label, fontSmall, textColor, r.X + r.Width / 2f, r.Y + r.Height / 2f);
        }

        private void DrawList(Graphics g)
        {
            Rule(g, 552);
            DrawTab(g, appsTabRect, "Top apps", activeTab == 0, hoverAppsTab);
            DrawTab(g, activityTabRect, "Activity", activeTab == 1, hoverActivityTab);
            string exLabel = ProcessExclusions.Count > 0 ? "Excluded (" + ProcessExclusions.Count + ")" : "Excluded";
            DrawTab(g, excludedTabRect, exLabel, activeTab == 2, hoverExcludedTab);

            if (activeTab == 0)
            {
                for (int i = 0; i < topProcs.Count; i++)
                {
                    if (hoverProcRow == i) Fill(g, ProcRowRect(i), L(4), UiTheme.Surface);
                    float cy = L(572 + i * 24);
                    bool ex = ProcessExclusions.Contains(topProcs[i].Raw);
                    TextMid(g, topProcs[i].Name, fontBody, ex ? UiTheme.TextMuted : UiTheme.TextSecondary, L(20), cy, L(258));
                    DrawRowButton(g, ProcBtnRect(i), ex ? "Include" : "Exclude", hoverProcBtn == i, ex);
                    TextRight(g, FormatBytes(topProcs[i].Bytes), fontBody, ex ? UiTheme.TextSecondary : UiTheme.Text, L(420), cy);
                }
            }
            else if (activeTab == 1)
            {
                for (int i = 0; i < logs.Count; i++)
                {
                    float cy = L(572 + i * 24);
                    TextMid(g, logs[i].When.ToString("HH:mm"), fontSmall, UiTheme.TextMuted, L(20), cy, 0);
                    TextMid(g, logs[i].Text, fontBody, UiTheme.LogColor(logs[i].Kind), L(62), cy, L(358));
                }
            }
            else
            {
                List<string> ex = ProcessExclusions.All();
                if (ex.Count == 0)
                {
                    TextMid(g, "No excluded processes. Use Exclude in Top apps.", fontSmall, UiTheme.TextMuted, L(20), L(572), L(400));
                }
                else
                {
                    for (int i = 0; i < ex.Count && i < 4; i++)
                    {
                        if (hoverProcRow == i) Fill(g, ProcRowRect(i), L(4), UiTheme.Surface);
                        float cy = L(572 + i * 24);
                        TextMid(g, Pretty(ex[i]), fontBody, UiTheme.TextSecondary, L(20), cy, L(258));
                        DrawRowButton(g, ProcBtnRect(i), "Include", hoverProcBtn == i, true);
                    }
                }
            }
        }

        private void DrawFooter(Graphics g)
        {
            Rule(g, 668);
            TextMid(g, UiTheme.Version + ", MIT License", fontSmall, UiTheme.TextMuted, L(20), L(685), 0);
            string repo = "github.com/" + UiTheme.RepoOwner + "/" + UiTheme.RepoName;
            float w = TextWidth(g, repo, fontSmall);
            repoRect = new RectangleF(L(420) - w, L(673), w, L(24));
            TextRight(g, repo, fontSmall, hoverRepo ? UiTheme.AccentHover : UiTheme.TextSecondary, L(420), L(685));
        }
    }
}

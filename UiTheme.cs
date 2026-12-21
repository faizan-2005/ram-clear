// Author: Faizan Baig (@faizan-2005)

using System;
using System.Drawing;
using Microsoft.Win32;

namespace RamClear
{
    internal enum ThemeMode
    {
        Light = 0,
        Dark = 1,
        System = 2
    }

    internal static class UiTheme
    {
        public const string AppName = "RAM Clear";
        public const string RepoOwner = "faizan-2005";
        public const string RepoName = "ram-clear";
        public const string RepoUrl = "https://github.com/faizan-2005/ram-clear";
        public const string Version = "v1.1.0";
        public const string Tagline = "Lightweight Windows memory optimizer";

        public static bool IsDark { get; private set; }

        public static Color Background;
        public static Color Surface;
        public static Color Line;
        public static Color Text;
        public static Color TextSecondary;
        public static Color TextMuted;
        public static Color Accent;
        public static Color AccentHover;
        public static Color Ok;
        public static Color Warn;
        public static Color Danger;

        static UiTheme()
        {
            Apply(true);
        }

        public static void Apply(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Background = C(0x111317);
                Surface = C(0x191C22);
                Line = C(0x272B33);
                Text = C(0xECEEF2);
                TextSecondary = C(0x9AA1AD);
                TextMuted = C(0x6B7280);
                Accent = C(0x3B7DF0);
                AccentHover = C(0x5592F5);
                Ok = C(0x3FB97F);
                Warn = C(0xD9A03F);
                Danger = C(0xE5645E);
            }
            else
            {
                Background = C(0xF6F7F9);
                Surface = C(0xE9ECF1);
                Line = C(0xD9DDE5);
                Text = C(0x171A20);
                TextSecondary = C(0x5A6270);
                TextMuted = C(0x8A90A0);
                Accent = C(0x2F6FE0);
                AccentHover = C(0x1F5FD0);
                Ok = C(0x2E9D6A);
                Warn = C(0xB97A1B);
                Danger = C(0xD6453F);
            }
        }

        public static bool SystemPrefersDark()
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", null);
                if (v is int) return (int)v == 0;
            }
            catch
            {
            }
            return true;
        }

        public static Color StatusColor(double pct)
        {
            if (pct < 65.0) return Ok;
            if (pct < 85.0) return Warn;
            return Danger;
        }

        public static Color LogColor(int kind)
        {
            if (kind == 1) return Ok;
            if (kind == 2) return Warn;
            if (kind == 3) return Danger;
            return TextSecondary;
        }

        private static Color C(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }
    }
}
